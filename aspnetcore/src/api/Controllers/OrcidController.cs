using api.Services;
using api.Models.Api;
using api.Models.Orcid;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Http;
using System;
using Microsoft.AspNetCore.Hosting;
using api.Models.Log;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using api.Models.Ttv;
using System.Collections.Generic;
using System.Linq;
using Microsoft.EntityFrameworkCore;
using api.Models.Common;
using System.Diagnostics;
using System.Net;
using System.Net.Http;

namespace api.Controllers
{
    /*
     * OrcidController handles ORCID api related actions, such as getting ORCID record and saving ORCID data into database.
     */
    [Route("api/orcid")]
    [ApiController]
    [Authorize(Policy = "RequireScopeApi1AndClaimOrcid")]
    public class OrcidController : TtvControllerBase
    {
        private readonly IUserProfileService _userProfileService;
        private readonly IOrcidApiService _orcidApiService;
        private readonly IOrcidImportService _orcidImportService;
        private readonly ITokenService _tokenService;
        private readonly ILogger<OrcidController> _logger;
        private readonly IWebHostEnvironment _webHostEnvironment;
        private readonly IMemoryCache _cache;
        private readonly IBackgroundTaskQueue _taskQueue;
        private readonly IServiceScopeFactory _serviceScopeFactory;
        private readonly IKeycloakAdminApiService _keycloakAdminApiService;

        public OrcidController(IUserProfileService userProfileService,
            IOrcidApiService orcidApiService,
            IOrcidImportService orcidImportService,
            ILogger<OrcidController> logger,
            ITokenService tokenService,
            IWebHostEnvironment webHostEnvironment,
            IMemoryCache memoryCache,
            IBackgroundTaskQueue taskQueue,
            IServiceScopeFactory serviceScopeFactory,
            IKeycloakAdminApiService keycloakAdminApiService)
        {
            _userProfileService = userProfileService;
            _orcidApiService = orcidApiService;
            _orcidImportService = orcidImportService;
            _tokenService = tokenService;
            _logger = logger;
            _webHostEnvironment = webHostEnvironment;
            _cache = memoryCache;
            _taskQueue = taskQueue;
            _serviceScopeFactory = serviceScopeFactory;
            _keycloakAdminApiService = keycloakAdminApiService;
        }

        /// <summary>
        /// Trigger backend to get ORCID record and save data into TTV database.
        /// </summary>
        [HttpGet]
        [ProducesResponseType(typeof(ApiResponse), StatusCodes.Status200OK)]
        public async Task<IActionResult> Get()
        {
            // Get ORCID id.
            string orcidId = this.GetOrcidId();

            // Check that userprofile exists.
            (bool userprofileExists, int userprofileId) = await _userProfileService.GetUserprofileIdForOrcidId(orcidId);
            if (!userprofileExists)
            {
                return Ok(new ApiResponse(success: false, reason: Constants.ApiResponseReasons.PROFILE_NOT_FOUND));
            }

            // Get ORCID record from ORCID member or public API.
            // If environment is not "Production" and user access token has claim "use_orcid_public_api",
            // then the record is requested from public API.
            // In all other cases the ORCID member API will be used.
            string orcidRecordJson = "";
            OrcidTokens orcidTokens = new();

            LogUserIdentification logUserIdentification = this.GetLogUserIdentification();

            bool useOrcidPublicApi = _webHostEnvironment.EnvironmentName != "Production" && this.GetOrcidPublicApiFlag() != null;
            if (useOrcidPublicApi)
            {
                // ORCID public API should be used
                try
                {
                    _logger.LogInformation(
                        LogContent.MESSAGE_TEMPLATE,
                        logUserIdentification,
                        new LogApiInfo(
                            action: LogContent.Action.ORCID_RECORD_GET_PUBLIC_API,
                            state: LogContent.ActionState.START));

                    // Get ORCID record from ORCID public API
                    orcidRecordJson = await _orcidApiService.GetRecordFromPublicApi(orcidId);

                    _logger.LogInformation(
                        LogContent.MESSAGE_TEMPLATE,
                        logUserIdentification,
                        new LogApiInfo(
                            action: LogContent.Action.ORCID_RECORD_GET_PUBLIC_API,
                            state: LogContent.ActionState.COMPLETE));
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        LogContent.MESSAGE_TEMPLATE,
                        logUserIdentification,
                        new LogApiInfo(
                            action: LogContent.Action.ORCID_RECORD_GET_PUBLIC_API,
                            state: LogContent.ActionState.FAILED,
                            error: true,
                            message: ex.ToString()));

                    return Ok(new ApiResponse(success: false));
                }
            }
            else
            {
                // ORCID member API should be used

                // User's ORCID access token handling
                //OrcidTokens orcidTokens;
                try
                {
                    _logger.LogInformation(
                        LogContent.MESSAGE_TEMPLATE,
                        logUserIdentification,
                        new LogApiInfo(
                            action: LogContent.Action.KEYCLOAK_GET_ORCID_TOKENS,
                            state: LogContent.ActionState.START));

                    // Get ORCID access token from Keycloak
                    string orcidTokensJson = await _tokenService.GetOrcidTokensJsonFromKeycloak(this.GetBearerTokenFromHttpRequest());
                    // Parse json from Keycloak into EF model
                    orcidTokens = _tokenService.ParseOrcidTokensJson(orcidTokensJson);
                    // Update ORCID tokens in TTV database. 
                    await _userProfileService.UpdateOrcidTokensInDimUserProfile(userprofileId, orcidTokens);

                    _logger.LogInformation(
                        LogContent.MESSAGE_TEMPLATE,
                        logUserIdentification,
                        new LogApiInfo(
                            action: LogContent.Action.KEYCLOAK_GET_ORCID_TOKENS,
                            state: LogContent.ActionState.COMPLETE));
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        LogContent.MESSAGE_TEMPLATE,
                        logUserIdentification,
                        new LogApiInfo(
                            action: LogContent.Action.KEYCLOAK_GET_ORCID_TOKENS,
                            state: LogContent.ActionState.FAILED,
                            error: true,
                            message: ex.ToString()));
                    return Ok(new ApiResponse(success: false));
                }

                // Get record json from ORCID member API
                try
                {
                    _logger.LogInformation(
                        LogContent.MESSAGE_TEMPLATE,
                        logUserIdentification,
                        new LogApiInfo(
                            action: LogContent.Action.ORCID_RECORD_GET_MEMBER_API,
                            state: LogContent.ActionState.START));

                    // Get ORCID record from ORCID member API
                    orcidRecordJson = await _orcidApiService.GetRecordFromMemberApi(orcidId, orcidTokens.AccessToken);

                    _logger.LogInformation(
                        LogContent.MESSAGE_TEMPLATE,
                        logUserIdentification,
                        new LogApiInfo(
                            action: LogContent.Action.ORCID_RECORD_GET_MEMBER_API,
                            state: LogContent.ActionState.COMPLETE));
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        LogContent.MESSAGE_TEMPLATE,
                        logUserIdentification,
                        new LogApiInfo(
                            action: LogContent.Action.ORCID_RECORD_GET_MEMBER_API,
                            state: LogContent.ActionState.FAILED,
                            error: true,
                            message: ex.ToString()));

                    if (ex is HttpRequestException { StatusCode: HttpStatusCode.Unauthorized } &&
                        !string.IsNullOrWhiteSpace(orcidTokens.AccessToken) &&
                        await _userProfileService.ClearOrcidTokensIfCurrent(userprofileId, orcidTokens.AccessToken))
                    {
                        await _keycloakAdminApiService.RemoveOrcidAttributeAndLogout(orcidId, logUserIdentification);
                    }

                    return Ok(new ApiResponse(success: false));
                }
            }

            // Import record json into userprofile
            bool importSuccess = false;
            try
            {
                var importTimer = Stopwatch.StartNew();
                _logger.LogInformation(
                                    LogContent.MESSAGE_TEMPLATE,
                                    logUserIdentification,
                                    new LogApiInfo(
                                        action: LogContent.Action.ORCID_RECORD_IMPORT,
                                        state: LogContent.ActionState.START));

                OrcidImportStatistics statistics = await _orcidImportService.ImportOrcidRecordJsonIntoUserProfile(userprofileId, orcidRecordJson, logUserIdentification);
                importSuccess = true;

                _logger.LogInformation(
                    LogContent.MESSAGE_TEMPLATE,
                    logUserIdentification,
                    new LogApiInfo(
                        action: LogContent.Action.ORCID_RECORD_IMPORT,
                        state: LogContent.ActionState.COMPLETE,
                        message: statistics.ToMessage(importTimer.Elapsed)));
            }
            catch (Exception ex)
            {
                importSuccess = false;
                _logger.LogError(
                    LogContent.MESSAGE_TEMPLATE,
                    logUserIdentification,
                    new LogApiInfo(
                        action: LogContent.Action.ORCID_RECORD_IMPORT,
                        state: LogContent.ActionState.FAILED,
                        error: true,
                        message: ex.ToString()));

                return Ok(new ApiResponse(success: false));
            }

            // Link TTV publications to user profile by matching DOIs from ORCID publications
            if (importSuccess)
            {
                await _userProfileService.AddTtvPublicationsByDoiToUserProfile(userprofileId, logUserIdentification);
            }

            // Import additional data in a background task
            // Get ORCID data in a background task.
            if (importSuccess)
            {
                await _taskQueue.QueueBackgroundWorkItemAsync(async token =>
                {
                    // Create service scope and get required services.
                    // Do not use services from controller scope in a background task.
                    using IServiceScope scope = _serviceScopeFactory.CreateScope();
                    IOrcidImportService localOrcidImportService = scope.ServiceProvider.GetRequiredService<IOrcidImportService>();
                    TtvContext localTtvContext = scope.ServiceProvider.GetRequiredService<TtvContext>();

                    try
                    {
                        var importTimer = Stopwatch.StartNew();
                        _logger.LogInformation(
                            LogContent.MESSAGE_TEMPLATE,
                            logUserIdentification,
                            new LogApiInfo(
                                action: LogContent.Action.ORCID_RECORD_IMPORT_ADDITIONAL,
                                state: LogContent.ActionState.START));

                        List<FactFieldValue> ffvs = await localTtvContext.FactFieldValues.Where(
                                ffv =>
                                    ffv.DimUserProfileId == userprofileId &&
                                    ffv.DimPidIdOrcidPutCode > 0 &&
                                    ffv.DimProfileOnlyFundingDecisionId > 0
                                )
                            .Include(ffv => ffv.DimProfileOnlyFundingDecision)
                            .Include(ffv => ffv.DimPidIdOrcidPutCodeNavigation).ToListAsync();

                        OrcidImportStatistics statistics = await localOrcidImportService.ImportAdditionalData(factFieldValues: ffvs, orcidAccessToken: orcidTokens.AccessToken, logUserIdentification: logUserIdentification, useOrcidPublicApi: useOrcidPublicApi);
                        statistics.CaptureChanges(localTtvContext);
                        await localTtvContext.SaveChangesAsync();

                        _logger.LogInformation(
                            LogContent.MESSAGE_TEMPLATE,
                            logUserIdentification,
                            new LogApiInfo(
                                action: LogContent.Action.ORCID_RECORD_IMPORT_ADDITIONAL,
                                state: LogContent.ActionState.COMPLETE,
                                message: statistics.ToMessage(importTimer.Elapsed)));
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(
                            LogContent.MESSAGE_TEMPLATE,
                            logUserIdentification,
                            new LogApiInfo(
                                action: LogContent.Action.ORCID_RECORD_IMPORT_ADDITIONAL,
                                error: true,
                                message: ex.ToString(),
                                state: LogContent.ActionState.FAILED));
                    }
                });
            }

            // Remove cached profile data response. Cache key is ORCID ID.
            _cache.Remove(orcidId);

            return Ok(new ApiResponse(success: true));
        }
    }
}