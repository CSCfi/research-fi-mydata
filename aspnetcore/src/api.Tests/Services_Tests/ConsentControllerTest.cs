using System;
using System.Collections.Generic;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using api.Controllers;
using api.Models.Api;
using api.Models.Common;
using api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Moq;
using Xunit;

namespace api.Tests
{
    public class ConsentControllerTests
    {
        private static ConsentController CreateController(
            Mock<IConsentService> consentService,
            Mock<IUserProfileService> userProfileService,
            IMemoryCache cache = null,
            string orcidId = "0000-0000-0000-0001")
        {
            var controller = new ConsentController(consentService.Object, userProfileService.Object, cache ?? new MemoryCache(new MemoryCacheOptions()))
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = new ClaimsPrincipal(new ClaimsIdentity(new[]
                        {
                            new Claim("orcid", orcidId)
                        }, "test"))
                    }
                }
            };
            return controller;
        }

        [Fact]
        public async Task GetTargets_SharesTargetsWithoutSharingPersonalConsents()
        {
            using var cache = new MemoryCache(new MemoryCacheOptions());
            var consentService = new Mock<IConsentService>();
            var profiles = new Mock<IUserProfileService>();
            profiles.Setup(service => service.GetUserprofileIdForOrcidId("0000-0000-0000-0001")).ReturnsAsync((true, 42));
            profiles.Setup(service => service.GetUserprofileIdForOrcidId("0000-0000-0000-0002")).ReturnsAsync((true, 43));
            consentService.Setup(service => service.GetTargetsAsync(It.IsAny<string>(), null, It.IsAny<CancellationToken>()))
                .ReturnsAsync((string ror, int? _, CancellationToken _) => new List<ConsentTargetResponse>
                {
                    new(1, new ConsentControllerResponse(null, ror), new List<ConsentPurposeResponse>(), new ConsentDetailsResponse(null, null, null, null))
                });
            consentService.Setup(service => service.GetConsentsAsync(42, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<ConsentTargetResponse>
                {
                    new(1, null, null, new ConsentDetailsResponse(new DateTime(2026, 1, 1), null, null, true))
                });
            consentService.Setup(service => service.GetConsentsAsync(43, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<ConsentTargetResponse>());
            var controller = CreateController(consentService, profiles, cache);
            var otherUser = CreateController(consentService, profiles, cache, "0000-0000-0000-0002");

            var firstTarget = Assert.IsType<ApiResponseConsentTargetsGet>(((OkObjectResult)await controller.GetTargets("a", CancellationToken.None)).Value);
            var cachedTarget = Assert.IsType<ApiResponseConsentTargetsGet>(((OkObjectResult)await controller.GetTargets("a", CancellationToken.None)).Value);
            var otherTarget = Assert.IsType<ApiResponseConsentTargetsGet>(((OkObjectResult)await otherUser.GetTargets("a", CancellationToken.None)).Value);
            var cachedConsent = Assert.IsType<ApiResponseConsentGet>(((OkObjectResult)await controller.GetConsents(CancellationToken.None)).Value);
            var filtered = Assert.IsType<ApiResponseConsentTargetsGet>(((OkObjectResult)await controller.GetTargets("b", CancellationToken.None)).Value);

            Assert.False(firstTarget.FromCache);
            Assert.True(cachedTarget.FromCache);
            Assert.True(cachedConsent.FromCache);
            Assert.Equal(new DateTime(2026, 1, 1), Assert.Single(firstTarget.Data).Consent.ConsentGrantedDate);
            Assert.Null(Assert.Single(firstTarget.Data).Consent.ConsentActive);
            Assert.Null(Assert.Single(otherTarget.Data).Consent.ConsentGrantedDate);
            Assert.Equal("b", Assert.Single(filtered.Data).ConsentController.Ror);
            Assert.False(filtered.FromCache);
            Assert.True(cache.TryGetValue("0000-0000-0000-0001-consent", out _));
            consentService.Verify(service => service.GetTargetsAsync("a", null, It.IsAny<CancellationToken>()), Times.Once);
            consentService.Verify(service => service.GetConsentsAsync(42, It.IsAny<CancellationToken>()), Times.Once);
            consentService.Verify(service => service.GetConsentsAsync(43, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task SuccessfulMutation_InvalidatesPersonalConsentsButKeepsSharedTargets(bool grant)
        {
            using var cache = new MemoryCache(new MemoryCacheOptions());
            var consentService = new Mock<IConsentService>();
            var profiles = new Mock<IUserProfileService>();
            profiles.Setup(service => service.GetUserprofileIdForOrcidId(It.IsAny<string>())).ReturnsAsync((true, 42));
            consentService.Setup(service => service.GetTargetsAsync(null, null, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<ConsentTargetResponse>());
            consentService.Setup(service => service.GetConsentsAsync(42, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<ConsentTargetResponse>());
            consentService.Setup(service => service.GrantConsentAsync(42, 1, It.IsAny<CancellationToken>())).ReturnsAsync(ConsentGrantResult.Created);
            consentService.Setup(service => service.WithdrawConsentAsync(42, 1, It.IsAny<CancellationToken>())).ReturnsAsync(true);
            var controller = CreateController(consentService, profiles, cache);

            await controller.GetTargets(null, CancellationToken.None);
            await controller.GetConsents(CancellationToken.None);
            if (grant)
                await controller.GrantConsent(new CreateConsentRequest { OrgNodeId = 1 }, CancellationToken.None);
            else
                await controller.WithdrawConsent(1, CancellationToken.None);
            await controller.GetTargets(null, CancellationToken.None);
            await controller.GetConsents(CancellationToken.None);

            consentService.Verify(service => service.GetTargetsAsync(null, null, It.IsAny<CancellationToken>()), Times.Once);
            consentService.Verify(service => service.GetConsentsAsync(42, It.IsAny<CancellationToken>()), Times.Exactly(2));
        }

        [Fact]
        public async Task InFlightRead_DoesNotRepopulateCacheAfterMutation()
        {
            using var cache = new MemoryCache(new MemoryCacheOptions());
            var consentService = new Mock<IConsentService>();
            var profiles = new Mock<IUserProfileService>();
            profiles.Setup(service => service.GetUserprofileIdForOrcidId(It.IsAny<string>())).ReturnsAsync((true, 42));
            var pending = new TaskCompletionSource<IReadOnlyList<ConsentTargetResponse>>();
            consentService.SetupSequence(service => service.GetConsentsAsync(42, It.IsAny<CancellationToken>()))
                .Returns(pending.Task)
                .ReturnsAsync(new List<ConsentTargetResponse>());
            consentService.Setup(service => service.WithdrawConsentAsync(42, 1, It.IsAny<CancellationToken>())).ReturnsAsync(true);
            var controller = CreateController(consentService, profiles, cache);

            var read = controller.GetConsents(CancellationToken.None);
            await controller.WithdrawConsent(1, CancellationToken.None);
            pending.SetResult(new List<ConsentTargetResponse>());
            await read;
            var response = Assert.IsType<ApiResponseConsentGet>(((OkObjectResult)await controller.GetConsents(CancellationToken.None)).Value);

            Assert.False(response.FromCache);
            consentService.Verify(service => service.GetConsentsAsync(42, It.IsAny<CancellationToken>()), Times.Exactly(2));
        }

        [Fact]
        public async Task GetTargets_ExcludesInactiveWithdrawnAndExpiredConsents()
        {
            using var cache = new MemoryCache(new MemoryCacheOptions());
            var consentService = new Mock<IConsentService>();
            var profiles = new Mock<IUserProfileService>();
            profiles.Setup(service => service.GetUserprofileIdForOrcidId(It.IsAny<string>())).ReturnsAsync((true, 42));
            var emptyConsent = new ConsentDetailsResponse(null, null, null, null);
            consentService.Setup(service => service.GetTargetsAsync(null, null, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<ConsentTargetResponse>
                {
                    new(1, null, null, emptyConsent),
                    new(2, null, null, emptyConsent),
                    new(3, null, null, emptyConsent),
                    new(4, null, null, emptyConsent)
                });
            var granted = new DateTime(2026, 1, 1);
            consentService.Setup(service => service.GetConsentsAsync(42, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<ConsentTargetResponse>
                {
                    new(1, null, null, new ConsentDetailsResponse(granted, null, DateTime.UtcNow.AddSeconds(-1), true)),
                    new(2, null, null, new ConsentDetailsResponse(granted, DateTime.UtcNow, null, true)),
                    new(3, null, null, new ConsentDetailsResponse(granted, null, null, false)),
                    new(4, null, null, new ConsentDetailsResponse(granted, null, DateTime.UtcNow.AddMinutes(1), true))
                });
            var controller = CreateController(consentService, profiles, cache);

            var response = Assert.IsType<ApiResponseConsentTargetsGet>(((OkObjectResult)await controller.GetTargets(null, CancellationToken.None)).Value);

            Assert.Null(response.Data[0].Consent.ConsentGrantedDate);
            Assert.Null(response.Data[1].Consent.ConsentGrantedDate);
            Assert.Null(response.Data[2].Consent.ConsentGrantedDate);
            Assert.Equal(granted, response.Data[3].Consent.ConsentGrantedDate);
        }

        [Theory]
        [InlineData(true, 42)]
        [InlineData(false, 0)]
        public async Task GetTargets_UsesSharedTargetsAndResolvesProfile(bool profileExists, int profileId)
        {
            var consentService = new Mock<IConsentService>();
            var userProfileService = new Mock<IUserProfileService>();
            userProfileService
                .Setup(service => service.GetUserprofileIdForOrcidId("0000-0000-0000-0001"))
                .ReturnsAsync((profileExists, profileId));
            using var cancellation = new CancellationTokenSource();
            consentService
                .Setup(service => service.GetTargetsAsync("ror", null, cancellation.Token))
                .ReturnsAsync(new List<ConsentTargetResponse>());
            consentService
                .Setup(service => service.GetConsentsAsync(profileId, cancellation.Token))
                .ReturnsAsync(new List<ConsentTargetResponse>());
            var controller = CreateController(consentService, userProfileService);

            var result = Assert.IsType<OkObjectResult>(await controller.GetTargets("ror", cancellation.Token));

            Assert.IsType<ApiResponseConsentTargetsGet>(result.Value);
            consentService.Verify(service => service.GetTargetsAsync("ror", null, cancellation.Token), Times.Once);
            consentService.Verify(service => service.GetConsentsAsync(profileId, cancellation.Token), profileExists ? Times.Once() : Times.Never());
        }

        [Fact]
        public async Task GetConsents_ResolvesProfileFromOrcidClaim()
        {
            var consentService = new Mock<IConsentService>();
            var userProfileService = new Mock<IUserProfileService>();
            userProfileService
                .Setup(service => service.GetUserprofileIdForOrcidId("0000-0000-0000-0001"))
                .ReturnsAsync((true, 42));
            consentService
                .Setup(service => service.GetConsentsAsync(42, It.IsAny<CancellationToken>()))
                .ReturnsAsync(new List<ConsentTargetResponse>());
            var controller = CreateController(consentService, userProfileService);

            var result = Assert.IsType<OkObjectResult>(await controller.GetConsents(CancellationToken.None));

            Assert.IsType<ApiResponseConsentGet>(result.Value);
            userProfileService.Verify(service => service.GetUserprofileIdForOrcidId("0000-0000-0000-0001"), Times.Once);
            consentService.Verify(service => service.GetConsentsAsync(42, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task GrantConsent_ReturnsFailureForUnknownTarget()
        {
            var consentService = new Mock<IConsentService>();
            var userProfileService = new Mock<IUserProfileService>();
            userProfileService
                .Setup(service => service.GetUserprofileIdForOrcidId("0000-0000-0000-0001"))
                .ReturnsAsync((true, 42));
            consentService
                .Setup(service => service.GrantConsentAsync(42, 999, It.IsAny<CancellationToken>()))
                .ReturnsAsync(ConsentGrantResult.TargetNotFound);
            var controller = CreateController(consentService, userProfileService);

            var result = Assert.IsType<OkObjectResult>(await controller.GrantConsent(
                new CreateConsentRequest { OrgNodeId = 999 },
                CancellationToken.None));

            var response = Assert.IsType<ApiResponse>(result.Value);
            Assert.False(response.Success);
            Assert.Equal(Constants.ApiResponseReasons.CONSENT_TARGET_NOT_FOUND, response.Reason);
            consentService.Verify(service => service.GrantConsentAsync(42, 999, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task WithdrawConsent_ReturnsNotFoundForConsentNotOwnedByCaller()
        {
            var consentService = new Mock<IConsentService>();
            var userProfileService = new Mock<IUserProfileService>();
            userProfileService
                .Setup(service => service.GetUserprofileIdForOrcidId("0000-0000-0000-0001"))
                .ReturnsAsync((true, 42));
            consentService
                .Setup(service => service.WithdrawConsentAsync(42, 456, It.IsAny<CancellationToken>()))
                .ReturnsAsync(false);
            var controller = CreateController(consentService, userProfileService);

            var result = Assert.IsType<OkObjectResult>(await controller.WithdrawConsent(456, CancellationToken.None));

            var response = Assert.IsType<ApiResponse>(result.Value);
            Assert.False(response.Success);
            Assert.Equal(Constants.ApiResponseReasons.CONSENT_NOT_FOUND, response.Reason);
            consentService.Verify(service => service.WithdrawConsentAsync(42, 456, It.IsAny<CancellationToken>()), Times.Once);
        }

        [Fact]
        public async Task GetConsents_ReturnsProfileNotFoundWithoutCallingConsentService()
        {
            var consentService = new Mock<IConsentService>();
            var userProfileService = new Mock<IUserProfileService>();
            userProfileService
                .Setup(service => service.GetUserprofileIdForOrcidId("0000-0000-0000-0001"))
                .ReturnsAsync((false, 0));
            var controller = CreateController(consentService, userProfileService);

            var result = Assert.IsType<OkObjectResult>(await controller.GetConsents(CancellationToken.None));

            var response = Assert.IsType<ApiResponse>(result.Value);
            Assert.False(response.Success);
            Assert.Equal(Constants.ApiResponseReasons.PROFILE_NOT_FOUND, response.Reason);
            consentService.Verify(service => service.GetConsentsAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()), Times.Never);
        }

        [Fact]
        public void ControllerRequiresExistingProfileEditorAuthorizationPolicy()
        {
            var attribute = Assert.Single(typeof(ConsentController).GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true));

            Assert.Equal("RequireScopeApi1AndClaimOrcid", ((AuthorizeAttribute)attribute).Policy);
        }
    }
}
