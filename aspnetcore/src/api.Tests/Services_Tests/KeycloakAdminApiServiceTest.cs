using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using api.Models.Log;
using api.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using Xunit;

namespace api.Tests.Services_Tests
{
    public class KeycloakAdminApiServiceTest
    {
        [Theory]
        [InlineData(HttpStatusCode.NoContent, HttpStatusCode.NoContent)]
        [InlineData(HttpStatusCode.Forbidden, HttpStatusCode.NoContent)]
        [InlineData(HttpStatusCode.NoContent, HttpStatusCode.Forbidden)]
        public async Task RemoveOrcidAttributeAndLogout_EndsSessionsOnlyAfterRemovingTheAttribute(
            HttpStatusCode updateStatus, HttpStatusCode logoutStatus)
        {
            List<HttpMethod> requests = new();
            using HttpClient client = CreateHttpClient(new StubHttpMessageHandler(async request =>
            {
                requests.Add(request.Method);
                if (request.Method == HttpMethod.Get)
                {
                    Assert.Equal("/admin/realms/mydata/users/", request.RequestUri.AbsolutePath);
                    Assert.Contains("q=orcid:0000-0001-0001-0001", Uri.UnescapeDataString(request.RequestUri.Query));
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent("""
                            [
                              {"id":"other","attributes":{"orcid":["0000-0001-0001-0002"]}},
                              {"id":"matched","username":"researcher","email":"researcher@example.test","enabled":true,
                               "attributes":{"orcid":["0000-0001-0001-0001"],"custom":["first","second"]}}
                            ]
                            """)
                    };
                }

                if (request.Method == HttpMethod.Post)
                {
                    Assert.EndsWith("/users/matched/logout", request.RequestUri.AbsolutePath);
                    return new HttpResponseMessage(logoutStatus);
                }

                Assert.Equal(HttpMethod.Put, request.Method);
                Assert.EndsWith("/users/matched", request.RequestUri.AbsolutePath);
                using JsonDocument body = JsonDocument.Parse(await request.Content.ReadAsStringAsync());
                JsonElement user = body.RootElement;
                Assert.Equal("researcher", user.GetProperty("username").GetString());
                Assert.Equal("researcher@example.test", user.GetProperty("email").GetString());
                Assert.False(user.TryGetProperty("enabled", out _));
                Assert.False(user.GetProperty("attributes").TryGetProperty("orcid", out _));
                Assert.Equal(new[] { "first", "second" },
                    user.GetProperty("attributes").GetProperty("custom").EnumerateArray().Select(value => value.GetString()));
                return new HttpResponseMessage(updateStatus);
            }));
            Mock<IHttpClientFactory> factory = new();
            factory.Setup(value => value.CreateClient("keycloakClient")).Returns(client);
            RecordingLogger<KeycloakAdminApiService> logger = new();

            bool success = await CreateService(factory, logger).RemoveOrcidAttributeAndLogout("0000-0001-0001-0001", new());

            bool updated = updateStatus == HttpStatusCode.NoContent;
            Assert.Equal(updated && logoutStatus == HttpStatusCode.NoContent, success);
            Assert.Equal(updated ? new[] { HttpMethod.Get, HttpMethod.Put, HttpMethod.Post }
                : new[] { HttpMethod.Get, HttpMethod.Put }, requests);
            if (!success)
            {
                LoggedEntry failure = Assert.Single(logger.Entries, entry => entry.LogLevel == LogLevel.Error);
                Assert.Equal(updated ? LogContent.Action.KEYCLOAK_USER_LOGOUT : LogContent.Action.KEYCLOAK_REMOVE_ORCID_ATTRIBUTE,
                    GetLogApiInfo(failure).Action);
            }
        }

        [Fact]
        public async Task UpdateKeycloakUser_LogsHttpStatusWhenAdminApiRejectsRequest()
        {
            RecordingLogger<KeycloakAdminApiService> logger = new();
            HttpClient httpClient = CreateHttpClient(
                new StubHttpMessageHandler(_ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized))));
            Mock<IHttpClientFactory> httpClientFactory = new();
            httpClientFactory.Setup(factory => factory.CreateClient("keycloakClient")).Returns(httpClient);

            KeycloakAdminApiService service = CreateService(httpClientFactory, logger);

            bool success = await service.UpdateKeycloakUser("user-id", "{}", new LogUserIdentification());

            Assert.False(success);
            LoggedEntry failure = Assert.Single(logger.Entries, entry => entry.LogLevel == LogLevel.Error);
            LogApiInfo logApiInfo = GetLogApiInfo(failure);
            Assert.Equal((int)HttpStatusCode.Unauthorized, logApiInfo.HttpStatusCode);
            Assert.Contains("HTTP 401 Unauthorized", logApiInfo.Message);
        }

        [Fact]
        public async Task UpdateKeycloakUser_LogsExceptionWhenNoHttpResponseIsReceived()
        {
            RecordingLogger<KeycloakAdminApiService> logger = new();
            HttpClient httpClient = CreateHttpClient(
                new StubHttpMessageHandler(_ => Task.FromException<HttpResponseMessage>(
                    new HttpRequestException("Connection failed"))));
            Mock<IHttpClientFactory> httpClientFactory = new();
            httpClientFactory.Setup(factory => factory.CreateClient("keycloakClient")).Returns(httpClient);

            KeycloakAdminApiService service = CreateService(httpClientFactory, logger);

            bool success = await service.UpdateKeycloakUser("user-id", "{}", new LogUserIdentification());

            Assert.False(success);
            LoggedEntry failure = Assert.Single(logger.Entries, entry => entry.LogLevel == LogLevel.Error);
            LogApiInfo logApiInfo = GetLogApiInfo(failure);
            Assert.Null(logApiInfo.HttpStatusCode);
            Assert.IsType<HttpRequestException>(failure.Exception);
        }

        private static LogApiInfo GetLogApiInfo(LoggedEntry entry)
        {
            IEnumerable<KeyValuePair<string, object>> values =
                Assert.IsAssignableFrom<IEnumerable<KeyValuePair<string, object>>>(entry.State);
            LogApiInfo logApiInfo = values.Select(value => value.Value).OfType<LogApiInfo>().FirstOrDefault();
            Assert.True(logApiInfo != null, $"LogApiInfo was not captured in state: {entry.FormattedMessage}");
            return logApiInfo;
        }

        private static KeycloakAdminApiService CreateService(
            Mock<IHttpClientFactory> httpClientFactory,
            RecordingLogger<KeycloakAdminApiService> logger)
        {
            return new KeycloakAdminApiService(
                Mock.Of<ITokenService>(),
                new ConfigurationBuilder().Build(),
                httpClientFactory.Object,
                logger);
        }

        private static HttpClient CreateHttpClient(HttpMessageHandler handler)
        {
            return new HttpClient(handler)
            {
                BaseAddress = new Uri("https://keycloak.example/admin/realms/mydata/users/")
            };
        }

        private sealed class StubHttpMessageHandler : HttpMessageHandler
        {
            private readonly Func<HttpRequestMessage, Task<HttpResponseMessage>> _sendAsync;

            public StubHttpMessageHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> sendAsync)
            {
                _sendAsync = sendAsync;
            }

            protected override Task<HttpResponseMessage> SendAsync(
                HttpRequestMessage request,
                CancellationToken cancellationToken)
            {
                return _sendAsync(request);
            }
        }

        private sealed class RecordingLogger<T> : ILogger<T>
        {
            public List<LoggedEntry> Entries { get; } = new();

            public IDisposable BeginScope<TState>(TState state) where TState : notnull
            {
                return null;
            }

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(
                LogLevel logLevel,
                EventId eventId,
                TState state,
                Exception exception,
                Func<TState, Exception, string> formatter)
            {
                Entries.Add(new LoggedEntry(logLevel, state, exception, formatter(state, exception)));
            }
        }

        private sealed record LoggedEntry(LogLevel LogLevel, object State, Exception Exception, string FormattedMessage);
    }
}
