using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using api.Models.Api;
using api.Models.Common;
using api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;

namespace api.Controllers
{
    /// <summary>
    /// Grants activate consent; GetConsents returns active and inactive consents. Withdrawal deactivates consent
    /// and records the UTC withdrawal date. Later grants create new rows, preserving inactive history.
    /// The nightly expiry job deactivates expired consents at midnight Helsinki time without recording a withdrawal.
    /// </summary>
    [Route("api/consent")]
    [ApiController]
    [Authorize(Policy = "RequireScopeApi1AndClaimOrcid")]
    public sealed class ConsentController : TtvControllerBase
    {
        private readonly IConsentService _consentService;
        private readonly IUserProfileService _userProfileService;
        private readonly IMemoryCache _cache;

        public ConsentController(IConsentService consentService, IUserProfileService userProfileService, IMemoryCache cache)
        {
            _consentService = consentService;
            _userProfileService = userProfileService;
            _cache = cache;
        }

        private sealed class CachedConsentData
        {
            public int UserProfileId { get; init; }
            public IReadOnlyList<ConsentTargetResponse> Consents { get; set; }
        }

        private sealed class CachedTargetData
        {
            public string RorId { get; set; }
            public IReadOnlyList<ConsentTargetResponse> Targets { get; set; }
        }

        private CachedConsentData GetCachedData(string orcidId, int userProfileId)
        {
            string key = $"{orcidId}-consent";
            if (_cache.TryGetValue(key, out CachedConsentData cached) && cached.UserProfileId == userProfileId)
            {
                return cached;
            }

            var data = new CachedConsentData { UserProfileId = userProfileId };
            return _cache.Set(key, data, TimeSpan.FromSeconds(Constants.Cache.MEMORY_CACHE_EXPIRATION_SECONDS));
        }

        private async Task<(IReadOnlyList<ConsentTargetResponse> Consents, bool FromCache)> GetConsentsData(
            string orcidId, int userProfileId, CancellationToken cancellationToken)
        {
            var cached = GetCachedData(orcidId, userProfileId);
            lock (cached)
            {
                if (cached.Consents != null)
                {
                    return (cached.Consents, true);
                }
            }

            var consents = await _consentService.GetConsentsAsync(userProfileId, cancellationToken);
            lock (cached)
            {
                cached.Consents = consents;
            }
            return (consents, false);
        }

        /// <summary>
        /// Gets consent targets with a ROR identifier and the signed-in researcher's active consent,
        /// optionally filtered by a bare ROR identifier.
        /// </summary>
        [HttpGet("targets")]
        [ProducesResponseType(typeof(ApiResponseConsentTargetsGet), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetTargets([FromQuery] string rorId, CancellationToken cancellationToken)
        {
            var cached = _cache.GetOrCreate("consent-targets", entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(Constants.Cache.MEMORY_CACHE_EXPIRATION_SECONDS);
                return new CachedTargetData();
            });
            IReadOnlyList<ConsentTargetResponse> targets;
            lock (cached)
            {
                targets = cached.RorId == rorId ? cached.Targets : null;
            }
            bool targetsFromCache = targets != null;
            if (!targetsFromCache)
            {
                targets = await _consentService.GetTargetsAsync(rorId, null, cancellationToken);
                lock (cached)
                {
                    cached.RorId = rorId;
                    cached.Targets = targets;
                }
            }

            string orcidId = GetOrcidId();
            (bool profileExists, int userProfileId) = await _userProfileService.GetUserprofileIdForOrcidId(orcidId);
            bool consentsFromCache = true;
            if (profileExists)
            {
                var (consents, fromCache) = await GetConsentsData(orcidId, userProfileId, cancellationToken);
                consentsFromCache = fromCache;
                DateTime utcNow = DateTime.UtcNow;
                var activeConsents = consents
                    .Where(item => item.Consent.ConsentActive == true
                        && item.Consent.ConsentWithdrawnDate == null
                        && (item.Consent.ConsentExpireDate == null || item.Consent.ConsentExpireDate >= utcNow))
                    .GroupBy(item => item.OrgNodeId)
                    .ToDictionary(group => group.Key, group => group.First().Consent);
                targets = targets.Select(target => activeConsents.TryGetValue(target.OrgNodeId, out var consent)
                    ? target with { Consent = consent with { ConsentActive = null } }
                    : target).ToList();
            }
            else
            {
                _cache.Remove($"{orcidId}-consent");
            }

            return Ok(new ApiResponseConsentTargetsGet(success: true, reason: "", data: targets)
            {
                FromCache = targetsFromCache && consentsFromCache
            });
        }

        /// <summary>
        /// Gets each active and inactive consent for the signed-in researcher with its ROR-identified target.
        /// </summary>
        [HttpGet]
        [ProducesResponseType(typeof(ApiResponseConsentGet), StatusCodes.Status200OK)]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
        public async Task<IActionResult> GetConsents(CancellationToken cancellationToken)
        {
            string orcidId = GetOrcidId();
            (bool profileExists, int userProfileId) = await _userProfileService.GetUserprofileIdForOrcidId(orcidId);
            if (!profileExists)
            {
                _cache.Remove($"{orcidId}-consent");
                return Ok(new ApiResponse(success: false, reason: Constants.ApiResponseReasons.PROFILE_NOT_FOUND));
            }

            var (consents, fromCache) = await GetConsentsData(orcidId, userProfileId, cancellationToken);
            return Ok(new ApiResponseConsentGet(success: true, reason: "", data: consents) { FromCache = fromCache });
        }

        /// <summary>
        /// Grants consent for the controller organization associated with the selected target.
        /// </summary>
        [HttpPost]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
        public async Task<IActionResult> GrantConsent([FromBody] CreateConsentRequest request, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid || request == null || request.OrgNodeId <= 0)
            {
                return Ok(new ApiResponse(success: false, reason: Constants.ApiResponseReasons.INVALID_REQUEST));
            }

            (bool profileExists, int userProfileId) = await _userProfileService.GetUserprofileIdForOrcidId(GetOrcidId());
            if (!profileExists)
            {
                return Ok(new ApiResponse(success: false, reason: Constants.ApiResponseReasons.PROFILE_NOT_FOUND));
            }

            ConsentGrantResult result = await _consentService.GrantConsentAsync(userProfileId, request.OrgNodeId, cancellationToken);
            if (result == ConsentGrantResult.Created)
            {
                _cache.Remove($"{GetOrcidId()}-consent");
            }
            return result switch
            {
                ConsentGrantResult.Created => Ok(new ApiResponse(success: true)),
                ConsentGrantResult.TargetNotFound => Ok(new ApiResponse(success: false, reason: Constants.ApiResponseReasons.CONSENT_TARGET_NOT_FOUND)),
                ConsentGrantResult.ConsentAlreadyExists => Ok(new ApiResponse(success: false, reason: Constants.ApiResponseReasons.CONSENT_ALREADY_EXISTS)),
                _ => throw new InvalidOperationException($"Unexpected consent grant result: {result}.")
            };
        }

        /// <summary>
        /// Withdraws the signed-in researcher's consent using an organization node identifier.
        /// </summary>
        [HttpDelete("{orgNodeId:int}")]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
        public async Task<IActionResult> WithdrawConsent(int orgNodeId, CancellationToken cancellationToken)
        {
            if (orgNodeId <= 0)
            {
                return Ok(new ApiResponse(success: false, reason: Constants.ApiResponseReasons.INVALID_REQUEST));
            }

            (bool profileExists, int userProfileId) = await _userProfileService.GetUserprofileIdForOrcidId(GetOrcidId());
            if (!profileExists)
            {
                return Ok(new ApiResponse(success: false, reason: Constants.ApiResponseReasons.PROFILE_NOT_FOUND));
            }

            bool withdrawn = await _consentService.WithdrawConsentAsync(userProfileId, orgNodeId, cancellationToken);
            if (withdrawn)
            {
                _cache.Remove($"{GetOrcidId()}-consent");
            }
            return withdrawn
                ? Ok(new ApiResponse(success: true))
                : Ok(new ApiResponse(success: false, reason: Constants.ApiResponseReasons.CONSENT_NOT_FOUND));
        }
    }
}
