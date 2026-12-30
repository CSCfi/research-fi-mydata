using System.IO;
using System.Threading.Tasks;
using api.Models.Ttv;
using api.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using OpenAI.Chat;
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

        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(Startup).Assembly.GetName().Name,
            EnvironmentName = Environments.Production
        });
        var startup = new Startup(configuration, builder.Environment);
        startup.ConfigureServices(builder.Services);
        builder.Services.AddSingleton(Mock.Of<ChatClient>(MockBehavior.Strict));
        builder.Services.AddSingleton(Mock.Of<IBiographyService>(MockBehavior.Strict));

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
        }

        await SendRequest(HttpMethods.Get, "/AiPoc/Index", pageStatus);
        await SendRequest(HttpMethods.Post, "/AiPoc/GetProfileDataForPrompt", emptyPostStatus);
        await SendRequest(HttpMethods.Post, "/AiPoc/QueryAiModel", emptyPostStatus);
        await SendRequest(HttpMethods.Post, "/AiPoc/TranslateUsingAiModel", emptyPostStatus);
        await SendRequest(HttpMethods.Get, "/api/biography/generate/en", StatusCodes.Status401Unauthorized);

        async Task<string> SendRequest(string method, string path, int expectedStatus)
        {
            await using var scope = app.Services.CreateAsyncScope();
            using var body = new MemoryStream();
            var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
            context.Request.Method = method;
            context.Request.Path = path;
            context.Response.Body = body;

            await requestDelegate(context);

            Assert.Equal(expectedStatus, context.Response.StatusCode);
            body.Position = 0;
            using var reader = new StreamReader(body);
            return await reader.ReadToEndAsync();
        }
    }
}
