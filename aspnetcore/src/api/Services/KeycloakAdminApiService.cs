using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Net.Http.Headers;
using Microsoft.Extensions.Configuration;
using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Microsoft.Extensions.Logging;
using api.Models.Log;
using api.Models.Keycloak;

namespace api.Services
{
    /*
     * KeycloakAdminApiService implements Keycloak Admin API calls.
     * https://www.keycloak.org/docs-api/15.0/rest-api/index.html
     */
    public class KeycloakAdminApiService : IKeycloakAdminApiService
    {
        private readonly ITokenService _tokenService;
        public IConfiguration Configuration { get; }
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<KeycloakAdminApiService> _logger;

        private void LogAdminApiFailure(
            LogUserIdentification logUserIdentification,
            string action,
            HttpStatusCode? statusCode = null,
            Exception exception = null)
        {
            string message = statusCode.HasValue
                ? $"HTTP {(int)statusCode.Value} {statusCode.Value}"
                : "Keycloak Admin API request failed before receiving a response";
            LogApiInfo logApiInfo = new(
                action: action,
                state: LogContent.ActionState.FAILED,
                error: true,
                message: message)
            {
                HttpStatusCode = statusCode.HasValue ? (int)statusCode.Value : null
            };

            if (exception == null)
            {
                _logger.LogError(LogContent.MESSAGE_TEMPLATE, logUserIdentification, logApiInfo);
            }
            else
            {
                _logger.LogError(exception, LogContent.MESSAGE_TEMPLATE, logUserIdentification, logApiInfo);
            }
        }

        public KeycloakAdminApiService(ITokenService tokenService, IConfiguration configuration,
            IHttpClientFactory httpClientFactory, ILogger<KeycloakAdminApiService> logger)
        {
            _tokenService = tokenService;
            Configuration = configuration;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        /*
         * Get access token from HttpRequest header Authorization.
         */
        public String GetAccessTokenFromHttpRequest(HttpRequest httpRequest)
        {
            return httpRequest.Headers[HeaderNames.Authorization].ToString().Replace("Bearer ", "");
        }

        /*
         * Get Keycloak user ID from access token.
         */
        public String GetKeycloakUserIdFromAccessToken(HttpRequest httpRequest)
        {
            return httpRequest.Headers[HeaderNames.Authorization].ToString().Replace("Bearer ", "");
        }

        /*
         * Get user data from Keycloak Admin API.
         * Use name HttpClient "keycloakClient".
         * https://www.keycloak.org/docs-api/latest/rest-api/
         */
        public async Task<string> GetRawUserDataFromKeycloakAdminApi(string keycloakUserId, LogUserIdentification logUserIdentification)
        {
            _logger.LogInformation(
                LogContent.MESSAGE_TEMPLATE,
                logUserIdentification,
                new LogApiInfo(
                    action: LogContent.Action.KEYCLOAK_GET_RAW_USER_DATA,
                    state: LogContent.ActionState.START));

            HttpClient keycloakAdminApiHttpClient = _httpClientFactory.CreateClient("keycloakClient");
            HttpRequestMessage request = new(method: HttpMethod.Get, requestUri: keycloakUserId);
            try
            {
                using HttpResponseMessage response = await keycloakAdminApiHttpClient.SendAsync(request);
                if (!response.IsSuccessStatusCode)
                {
                    LogAdminApiFailure(logUserIdentification, LogContent.Action.KEYCLOAK_GET_RAW_USER_DATA, response.StatusCode);
                    return "";
                }

                string responseBody = await response.Content.ReadAsStringAsync();
                _logger.LogInformation(
                    LogContent.MESSAGE_TEMPLATE,
                    logUserIdentification,
                    new LogApiInfo(
                        action: LogContent.Action.KEYCLOAK_GET_RAW_USER_DATA,
                        state: LogContent.ActionState.COMPLETE));

                return responseBody;
            }
            catch (HttpRequestException exception)
            {
                LogAdminApiFailure(
                    logUserIdentification,
                    LogContent.Action.KEYCLOAK_GET_RAW_USER_DATA,
                    exception.StatusCode,
                    exception);
                return "";
            }
            catch (OperationCanceledException exception)
            {
                LogAdminApiFailure(
                    logUserIdentification,
                    LogContent.Action.KEYCLOAK_GET_RAW_USER_DATA,
                    exception: exception);
                return "";
            }
        }

        /*
         * Update Keycloak user data using Keycloak Admin API.
         * Use name HttpClient "keycloakClient".
         * https://www.keycloak.org/docs-api/latest/rest-api/
         */
        public Task<bool> UpdateKeycloakUser(string keycloakUserId, string keycloakUserModelSerialized, LogUserIdentification logUserIdentification)
        {
            return UpdateKeycloakUser(keycloakUserId, keycloakUserModelSerialized, logUserIdentification,
                LogContent.Action.KEYCLOAK_SET_ORCID_ATTRIBUTE);
        }

        private async Task<bool> UpdateKeycloakUser(string keycloakUserId, string keycloakUserModelSerialized,
            LogUserIdentification logUserIdentification, string action)
        {
            _logger.LogInformation(
                LogContent.MESSAGE_TEMPLATE,
                logUserIdentification,
                new LogApiInfo(
                    action: action,
                    state: LogContent.ActionState.START));

            HttpClient keycloakAdminApiHttpClient = _httpClientFactory.CreateClient("keycloakClient");
            HttpRequestMessage request = new(method: HttpMethod.Put, requestUri: keycloakUserId);
            request.Content = new StringContent(keycloakUserModelSerialized, Encoding.UTF8, "application/json");
            try
            {
                using HttpResponseMessage response = await keycloakAdminApiHttpClient.SendAsync(request);
                if (!response.IsSuccessStatusCode)
                {
                    LogAdminApiFailure(logUserIdentification, action, response.StatusCode);
                    return false;
                }

                _logger.LogInformation(
                    LogContent.MESSAGE_TEMPLATE,
                    logUserIdentification,
                    new LogApiInfo(
                        action: action,
                        state: LogContent.ActionState.COMPLETE));

                return true;
            }
            catch (HttpRequestException exception)
            {
                LogAdminApiFailure(
                    logUserIdentification,
                    action,
                    exception.StatusCode,
                    exception);
                return false;
            }
            catch (OperationCanceledException exception)
            {
                LogAdminApiFailure(
                    logUserIdentification,
                    action,
                    exception: exception);
                return false;
            }
        }

        public async Task<bool> RemoveOrcidAttributeAndLogout(string orcidId, LogUserIdentification logUserIdentification)
        {
            const string action = LogContent.Action.KEYCLOAK_REMOVE_ORCID_ATTRIBUTE;
            HttpClient client = _httpClientFactory.CreateClient("keycloakClient");
            try
            {
                string query = Uri.EscapeDataString($"orcid:{orcidId}");
                using HttpResponseMessage response = await client.GetAsync($"?q={query}&briefRepresentation=false");
                if (!response.IsSuccessStatusCode)
                {
                    LogAdminApiFailure(logUserIdentification, action, response.StatusCode);
                    return false;
                }

                using JsonDocument users = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
                JsonElement matchedUser = default;
                foreach (JsonElement user in users.RootElement.EnumerateArray())
                {
                    if (!user.TryGetProperty("attributes", out JsonElement attributes) ||
                        attributes.ValueKind == JsonValueKind.Null ||
                        !attributes.TryGetProperty("orcid", out JsonElement orcids))
                    {
                        continue;
                    }

                    if (!orcids.EnumerateArray().Any(orcid =>
                        orcid.ValueKind == JsonValueKind.String && orcid.GetString() == orcidId))
                    {
                        continue;
                    }

                    if (matchedUser.ValueKind != JsonValueKind.Undefined)
                    {
                        _logger.LogError(LogContent.MESSAGE_TEMPLATE, logUserIdentification,
                            new LogApiInfo(action: action, state: LogContent.ActionState.FAILED, error: true,
                                message: "More than one Keycloak user has this ORCID attribute"));
                        return false;
                    }

                    matchedUser = user;
                }

                if (matchedUser.ValueKind == JsonValueKind.Undefined)
                {
                    _logger.LogInformation(LogContent.MESSAGE_TEMPLATE, logUserIdentification,
                        new LogApiInfo(action: action, state: LogContent.ActionState.COMPLETE,
                            message: "No matching Keycloak ORCID attribute found"));
                    return true;
                }

                if (!matchedUser.TryGetProperty("id", out JsonElement id) ||
                    id.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(id.GetString()))
                {
                    throw new JsonException("Matching Keycloak user has no ID");
                }

                JsonObject representation = JsonNode.Parse(matchedUser.GetRawText()).AsObject();
                JsonObject attributesUpdate = representation["attributes"].AsObject();
                attributesUpdate.Remove("orcid");
                // Keycloak replaces profile attributes on PUT, including these top-level profile fields.
                JsonObject userUpdate = new()
                {
                    ["username"] = representation["username"]?.DeepClone(),
                    ["firstName"] = representation["firstName"]?.DeepClone(),
                    ["lastName"] = representation["lastName"]?.DeepClone(),
                    ["email"] = representation["email"]?.DeepClone(),
                    ["attributes"] = attributesUpdate.DeepClone()
                };
                string keycloakUserId = id.GetString();
                if (!await UpdateKeycloakUser(Uri.EscapeDataString(keycloakUserId), userUpdate.ToJsonString(),
                    logUserIdentification, action))
                {
                    return false;
                }

                return await LogoutUserById(keycloakUserId, logUserIdentification);
            }
            catch (HttpRequestException exception)
            {
                LogAdminApiFailure(logUserIdentification, action, exception.StatusCode, exception);
                return false;
            }
            catch (OperationCanceledException exception)
            {
                LogAdminApiFailure(logUserIdentification, action, exception: exception);
                return false;
            }
            catch (Exception exception) when (exception is JsonException or InvalidOperationException)
            {
                _logger.LogError(exception, LogContent.MESSAGE_TEMPLATE, logUserIdentification,
                    new LogApiInfo(action: action, state: LogContent.ActionState.FAILED, error: true,
                        message: "Unexpected Keycloak user search response"));
                return false;
            }
        }

        /*
         * Set attribute "orcid" for Keycloak user.
         */
        public async Task<bool> SetOrcidAttributedInKeycloak(JwtSecurityToken jwtFromUser, LogUserIdentification logUserIdentification)
        {
            /*
             * Check is "orcid" already in token
             * yes:
             *    return
             * no:
             *    get sub (=kc user id)
             *    get userdata from kc
             *    update user attribute in kc
             *    return
             */
            if (!TokenService.JwtContainsOrcid(jwtFromUser))
            {
                // Get Keycloak user id.
                string keycloakUserId = _tokenService.GetKeycloakUserIdFromJwt(jwtFromUser);

                // Get Keycloak user data.
                string keycloakUserDataRaw = await this.GetRawUserDataFromKeycloakAdminApi(keycloakUserId, logUserIdentification);

                // Stop if Keycloak user data was not received.
                if (keycloakUserDataRaw == "")
                {
                    return false;
                }

                // Parse Keycloak user data.
                // https://www.keycloak.org/docs-api/latest/rest-api/#UserRepresentation
                KeycloakUserDTO? keycloakUserDTO = new();
                try {
                    keycloakUserDTO = JsonSerializer.Deserialize<KeycloakUserDTO>(keycloakUserDataRaw);
                }
                catch (JsonException exception)
                {
                    _logger.LogError(exception,
                        LogContent.MESSAGE_TEMPLATE,
                        logUserIdentification,
                        new LogApiInfo(
                            action: LogContent.Action.KEYCLOAK_SET_ORCID_ATTRIBUTE,
                            error: true,
                            state: LogContent.ActionState.FAILED,
                            message: "Failed to parse Keycloak user model JSON"));
                    return false;
                }

                // Search ORCID ID from federated identities list.
                string orcidId = "";
                if (keycloakUserDTO?.FederatedIdentities != null)
                {
                    foreach (FederatedIdentity federatedIdentity in keycloakUserDTO.FederatedIdentities)
                    {
                        if (federatedIdentity.IdentityProvider == "orcid")
                        {
                            orcidId = federatedIdentity.UserId;
                            break;
                        }
                    }
                }

                // Stop if ORCID ID was not found.
                if (string.IsNullOrWhiteSpace(orcidId))
                {
                    _logger.LogError(
                        LogContent.MESSAGE_TEMPLATE,
                        logUserIdentification,
                        new LogApiInfo(
                            action: LogContent.Action.KEYCLOAK_SET_ORCID_ATTRIBUTE,
                            state: LogContent.ActionState.FAILED,
                            error: true,
                            message: "No linked ORCID identity was found in the Keycloak user representation"));
                    return false;
                }

                // Set ORCID ID as Keycloak user attribute.
                keycloakUserDTO.Attributes = new UserAttributes()
                {
                    Orcid = new() { orcidId }
                };

                // Serialize Keycloak user data.
                string keycloakUserModelSerialized = JsonSerializer.Serialize(keycloakUserDTO);

                // Update user in Keycloak.
                return await this.UpdateKeycloakUser(keycloakUserId, keycloakUserModelSerialized, logUserIdentification);
            }
            return true;
        }

        /*
         *  Logout Keycloak user.
         *  Remove all user sessions associated with the user by sending Keycloak admin api message:
         *      POST /{realm}/users/{id}/logout
         */
        public async Task<bool> LogoutUser(String tokenStr, LogUserIdentification logUserIdentification)
        {
            JwtSecurityToken jwtFromUser = _tokenService.GetJwtFromString(tokenStr);
            string keycloakUserId = _tokenService.GetKeycloakUserIdFromJwt(jwtFromUser);
            return await LogoutUserById(keycloakUserId, logUserIdentification);
        }

        private async Task<bool> LogoutUserById(string keycloakUserId, LogUserIdentification logUserIdentification)
        {
            _logger.LogInformation(
                LogContent.MESSAGE_TEMPLATE,
                logUserIdentification,
                new LogApiInfo(
                    action: LogContent.Action.KEYCLOAK_USER_LOGOUT,
                    state: LogContent.ActionState.START));

            HttpClient keycloakAdminApiHttpClient = _httpClientFactory.CreateClient("keycloakClient");
            using HttpRequestMessage request = new(method: HttpMethod.Post, requestUri: Uri.EscapeDataString(keycloakUserId) + "/logout");
            try
            {
                using HttpResponseMessage response = await keycloakAdminApiHttpClient.SendAsync(request);
                if (!response.IsSuccessStatusCode)
                {
                    LogAdminApiFailure(logUserIdentification, LogContent.Action.KEYCLOAK_USER_LOGOUT, response.StatusCode);
                    return false;
                }

                _logger.LogInformation(
                    LogContent.MESSAGE_TEMPLATE,
                    logUserIdentification,
                    new LogApiInfo(
                        action: LogContent.Action.KEYCLOAK_USER_LOGOUT,
                        state: LogContent.ActionState.COMPLETE));

                return true;
            }
            catch (HttpRequestException exception)
            {
                LogAdminApiFailure(
                    logUserIdentification,
                    LogContent.Action.KEYCLOAK_USER_LOGOUT,
                    exception.StatusCode,
                    exception);
                return false;
            }
            catch (OperationCanceledException exception)
            {
                LogAdminApiFailure(
                    logUserIdentification,
                    LogContent.Action.KEYCLOAK_USER_LOGOUT,
                    exception: exception);
                return false;
            }
        }

        /*
         *  Remove Keycloak user.
         *      DELETE /{realm}/users/{id}
         */
        public async Task<bool> RemoveUser(String tokenStr, LogUserIdentification logUserIdentification)
        {
            _logger.LogInformation(
                LogContent.MESSAGE_TEMPLATE,
                logUserIdentification,
                new LogApiInfo(
                    action: LogContent.Action.KEYCLOAK_USER_DELETE,
                    state: LogContent.ActionState.START));

            // Get jwt from string
            JwtSecurityToken jwtFromUser = _tokenService.GetJwtFromString(tokenStr);

            // Get Keycloak user id.
            string keycloakUserId = _tokenService.GetKeycloakUserIdFromJwt(jwtFromUser);

            HttpClient keycloakAdminApiHttpClient = _httpClientFactory.CreateClient("keycloakClient");
            HttpRequestMessage request = new(method: HttpMethod.Delete, requestUri: keycloakUserId);
            try
            {
                using HttpResponseMessage response = await keycloakAdminApiHttpClient.SendAsync(request);
                if (!response.IsSuccessStatusCode)
                {
                    LogAdminApiFailure(logUserIdentification, LogContent.Action.KEYCLOAK_USER_DELETE, response.StatusCode);
                    return false;
                }

                _logger.LogInformation(
                    LogContent.MESSAGE_TEMPLATE,
                    logUserIdentification,
                    new LogApiInfo(
                        action: LogContent.Action.KEYCLOAK_USER_DELETE,
                        state: LogContent.ActionState.COMPLETE));

                return true;
            }
            catch (HttpRequestException exception)
            {
                LogAdminApiFailure(
                    logUserIdentification,
                    LogContent.Action.KEYCLOAK_USER_DELETE,
                    exception.StatusCode,
                    exception);
                return false;
            }
            catch (OperationCanceledException exception)
            {
                LogAdminApiFailure(
                    logUserIdentification,
                    LogContent.Action.KEYCLOAK_USER_DELETE,
                    exception: exception);
                return false;
            }
        }
    }
}