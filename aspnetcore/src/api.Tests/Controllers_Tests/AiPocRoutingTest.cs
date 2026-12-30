using System.IO;
using System.Security.Claims;
using System.Threading.Tasks;
using api.Models.Ttv;
using api.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using Xunit;

namespace api.Tests;

public class AiPocRoutingTest
{
    [Theory]
    [InlineData(null, false)]
    [InlineData("false", false)]
    [InlineData("true", true)]
    public async Task AiPocRoutes_RequireExplicitOptIn(string flagValue, bool enabled)
    {
        var configuration = new ConfigurationManager();
        if (flagValue != null)
        {
            configuration["Features:AiPocEnabled"] = flagValue;
        }
        configuration["OpenAIOptions:BaseUrl"] = "https://hidden-user:hidden-password@ai.example.test:8443/hidden-path?token=hidden-query#hidden-fragment";
        configuration["OpenAIOptions:Model"] = "playground-test-model";
        configuration["OpenAIOptions:ApiKey"] = "hidden-api-key";

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(Startup).Assembly.GetName().Name,
            EnvironmentName = Environments.Production
        });
        var startup = new Startup(configuration, builder.Environment);
        startup.ConfigureServices(builder.Services);
        const string orcid = "0000-0001-2345-6789";
        var userProfileService = new Mock<IUserProfileService>(MockBehavior.Strict);
        userProfileService.Setup(service => service.GetUserprofileIdForOrcidId(orcid)).ReturnsAsync((true, 1));
        builder.Services.AddSingleton(userProfileService.Object);

        await using var app = builder.Build();
        var dataSource = new DimRegisteredDataSource { DimOrganization = new DimOrganization() };
        var startupHelper = new Mock<IStartupHelperService>();
        startupHelper.Setup(service => service.GetDimRegisteredDataSourceId_OnStartup_ORCID()).Returns(dataSource);
        startupHelper.Setup(service => service.GetDimRegisteredDataSourceId_OnStartup_TTV()).Returns(dataSource);
        var pipeline = new ApplicationBuilder(app.Services);
        startup.Configure(pipeline, startupHelper.Object, Mock.Of<IDataSourceHelperService>());
        var requestDelegate = pipeline.Build();

        int pageStatus = enabled ? StatusCodes.Status200OK : StatusCodes.Status404NotFound;
        int emptyPostStatus = enabled ? StatusCodes.Status400BadRequest : StatusCodes.Status404NotFound;
        var page = await SendRequest(HttpMethods.Get, "/AiPoc", pageStatus);
        if (enabled)
        {
            Assert.Contains("Research.fi AI playground</h1>", page);
            AssertDisplaysActiveChatSettings(page);
            Assert.DoesNotContain("hidden-", page);

            configuration["OpenAIOptions:BaseUrl"] = "https://another.example.test";
            configuration["OpenAIOptions:Model"] = "another-model";
        }

        var indexPage = await SendRequest(HttpMethods.Get, "/AiPoc/Index", pageStatus);
        if (enabled)
        {
            AssertDisplaysActiveChatSettings(indexPage);
        }
        await SendRequest(HttpMethods.Post, "/AiPoc/GetProfileDataForPrompt", emptyPostStatus);
        await SendRequest(HttpMethods.Post, "/AiPoc/QueryAiModel", emptyPostStatus);
        await SendRequest(HttpMethods.Post, "/AiPoc/TranslateUsingAiModel", emptyPostStatus);
        await SendRequest(HttpMethods.Get, "/api/biography/generate/en", StatusCodes.Status401Unauthorized);

        var user = new ClaimsPrincipal(new ClaimsIdentity(
            new[] { new Claim("orcid", orcid), new Claim("scope", "api1") },
            authenticationType: "Test"));
        var biographyError = await SendRequest(
            HttpMethods.Get, "/api/biography/generate/unsupported", StatusCodes.Status400BadRequest, user);
        Assert.Contains("Target language must be one of: fi, en, sv", biographyError);

        static void AssertDisplaysActiveChatSettings(string html)
        {
            Assert.Contains(">https://ai.example.test:8443</code>", html);
            Assert.Contains(">playground-test-model</code>", html);
        }

        async Task<string> SendRequest(string method, string path, int expectedStatus, ClaimsPrincipal? user = null)
        {
            await using var scope = app.Services.CreateAsyncScope();
            using var body = new MemoryStream();
            var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            context.Request.Method = method;
            context.Request.Path = path;
            context.Response.Body = body;
            if (user != null)
            {
                context.User = user;
            }

            await requestDelegate(context);

            Assert.Equal(expectedStatus, context.Response.StatusCode);
            body.Position = 0;
            using var reader = new StreamReader(body);
            return await reader.ReadToEndAsync();
        }
    }
}
