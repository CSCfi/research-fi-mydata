using System;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using api.Controllers;
using api.Models.Log;
using api.Models.Ttv;
using api.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Xunit;

namespace api.Tests;

public class WebhookControllerTest
{
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, false, true)]
    [InlineData(HttpStatusCode.Unauthorized, true, false)]
    [InlineData(HttpStatusCode.Forbidden, false, false)]
    [InlineData(HttpStatusCode.InternalServerError, false, false)]
    public async Task HandleOrcidWebhook_ClearsOnlyTheCurrentTokenRejectedWithUnauthorized(
        HttpStatusCode status, bool tokenChangedWhileQueued, bool expectRevocation)
    {
        const string orcid = "0000-0001-0001-0001";
        const string rejectedToken = "rejected-token";
        var expires = new DateTime(2030, 1, 1);
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=False");
        await connection.OpenAsync();
        var orcidApi = new Mock<IOrcidApiService>();
        orcidApi.Setup(service => service.GetRecordFromMemberApi(orcid, rejectedToken))
            .ThrowsAsync(new HttpRequestException("ORCID rejected the request", null, status));
        var keycloak = new Mock<IKeycloakAdminApiService>();
        keycloak.Setup(service => service.RemoveOrcidAttributeAndLogout(orcid, It.IsAny<LogUserIdentification>()))
            .ReturnsAsync(true);
        var sql = new Mock<ITtvSqlService>();
        sql.Setup(service => service.GetSqlQuery_Update_DimUserProfile_Modified(1)).Returns("SELECT 1");
        await using var services = new ServiceCollection()
            .AddDbContext<TtvContext>(options => options.UseSqlite(connection))
            .AddScoped<IUserProfileService>(provider => new UserProfileService(
                provider.GetRequiredService<TtvContext>(), sql.Object, NullLogger<UserProfileService>.Instance))
            .AddSingleton(orcidApi.Object)
            .AddSingleton(keycloak.Object)
            .AddSingleton(Mock.Of<IOrcidImportService>(MockBehavior.Strict))
            .BuildServiceProvider(validateScopes: true);
        await using var requestScope = services.CreateAsyncScope();
        var context = requestScope.ServiceProvider.GetRequiredService<TtvContext>();
        await context.Database.EnsureCreatedAsync();
        var profile = new DimUserProfile
        {
            Id = 1, OrcidId = orcid, SourceId = "test",
            OrcidAccessToken = rejectedToken, OrcidRefreshToken = "refresh",
            OrcidTokenScope = "/read-limited", OrcidTokenExpires = expires
        };
        context.DimUserProfiles.Add(profile);
        await context.SaveChangesAsync();
        var queue = new BackgroundTaskQueue();
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var controller = new WebhookController(
            requestScope.ServiceProvider.GetRequiredService<IUserProfileService>(), sql.Object,
            NullLogger<OrcidController>.Instance, queue, services.GetRequiredService<IServiceScopeFactory>(),
            Mock.Of<IElasticsearchService>(), Mock.Of<IBackgroundProfiledata>(), cache);

        Assert.IsType<NoContentResult>(await controller.HandleOrcidWebhook(orcid));
        if (tokenChangedWhileQueued)
        {
            profile.OrcidAccessToken = "replacement-token";
            await context.SaveChangesAsync();
        }

        Assert.Equal(1, queue.Count);
        var work = await queue.DequeueAsync(CancellationToken.None);
        await work(CancellationToken.None);
        var saved = await context.DimUserProfiles.AsNoTracking().SingleAsync();
        Assert.Equal(orcid, saved.OrcidId);
        if (expectRevocation)
        {
            Assert.Null(saved.OrcidAccessToken);
            Assert.Null(saved.OrcidRefreshToken);
            Assert.Null(saved.OrcidTokenScope);
            Assert.Null(saved.OrcidTokenExpires);
            Assert.IsType<NoContentResult>(await controller.HandleOrcidWebhook(orcid));
            Assert.Equal(0, queue.Count);
        }
        else
        {
            Assert.Equal(tokenChangedWhileQueued ? "replacement-token" : rejectedToken, saved.OrcidAccessToken);
            Assert.Equal("refresh", saved.OrcidRefreshToken);
            Assert.Equal("/read-limited", saved.OrcidTokenScope);
            Assert.Equal(expires, saved.OrcidTokenExpires);
        }

        keycloak.Verify(service => service.RemoveOrcidAttributeAndLogout(orcid, It.IsAny<LogUserIdentification>()),
            expectRevocation ? Times.Once() : Times.Never());
    }
}
