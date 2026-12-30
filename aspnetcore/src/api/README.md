# Mydata API

This ASP.NET Core application implements the Research.fi Mydata API. It uses SQL Server through
Entity Framework Core and Dapper, and integrates with Keycloak and ORCID. Elasticsearch can be
enabled by configuration; the application also configures an OpenAI-compatible client for its AI
features.

## Runtime requirements

- .NET 10 / ASP.NET Core 10.
- A SQL Server connection and a database containing the data expected by the application. This
  repository does not include instructions for provisioning or populating that database.
- Deployment-specific endpoint and credential settings for the integrations used in the
  deployment. Configure these through environment variables or .NET user secrets; do not commit
  secrets.

The API container listens on port `8080`. OpenAPI endpoints are registered only in the Development
environment.

## Configuration

The application loads `appsettings.json`, .NET user secrets, and environment variables. In
environment variable names, `__` separates nested configuration keys; the number of underscores
is significant. The settings below are read by the application or ASP.NET Core. Which integration
settings are needed depends on the features and services enabled in a deployment.

| Name | Purpose |
| :--- | :--- |
| `ADMINTOKEN` | Token sent in requests to the configured admin API. |
| `ASPNETCORE_ENVIRONMENT` | ASP.NET Core environment name; controls Development- and Production-specific behavior. |
| `ASPNETCORE_FORWARDEDHEADERS_ENABLED` | ASP.NET Core forwarded-header setting for proxy/load-balancer deployments. |
| `ASPNETCORE_URLS` | Addresses and ports on which ASP.NET Core listens. |
| `CONNECTIONSTRINGS__DEFAULTCONNECTION` | SQL Server connection string. |
| `ELASTICSEARCH__ENABLED` | Set to `true` to enable the Elasticsearch integration. |
| `ELASTICSEARCH__PASSWORD` | Elasticsearch HTTP basic-auth password, when required. |
| `ELASTICSEARCH__URL` | Elasticsearch URL. |
| `ELASTICSEARCH__USERNAME` | Elasticsearch HTTP basic-auth username, when required. |
| `Features__AiPocEnabled` | Registers the `/AiPoc` test page and its POST endpoints. Defaults to `false`; enabled only in the QA OpenShift deployment. |
| `KEYCLOAK__ORCIDTOKENENDPOINT` | Keycloak endpoint used to retrieve a user's external ORCID identity-provider token. |
| `KEYCLOAK__REALM` | Keycloak realm URL used for bearer-token validation. |
| `KEYCLOAK__TOKENENDPOINT` | Keycloak token endpoint used by the admin client. |
| `KEYCLOAK__ADMIN__CLIENTID` | Keycloak admin client ID. |
| `KEYCLOAK__ADMIN__CLIENTSECRET` | Keycloak admin client secret. |
| `KEYCLOAK__ADMIN__REALMUSERSENDPOINT` | Keycloak Admin API users endpoint. |
| `LOGSERVER__PASSWORD` | HTTP basic-auth password for the log server. |
| `LOGSERVER__USERNAME` | HTTP basic-auth username for the log server. |
| `OPENAIOPTIONS__ALLOWSELFSIGNEDCERTIFICATE` | Allow the OpenAI-compatible API client to accept self-signed certificates; defaults to `false`. |
| `OPENAIOPTIONS__APIKEY` | API key for the OpenAI-compatible API. |
| `OPENAIOPTIONS__BASEURL` | Base URL for the OpenAI-compatible API. |
| `OPENAIOPTIONS__MODEL` | Model name used by AI features. |
| `ORCID__CLIENTID` | ORCID member API client ID. |
| `ORCID__CLIENTSECRET` | ORCID member API client secret. |
| `ORCID__MEMBERAPI` | ORCID member API base URL. |
| `ORCID__PUBLICAPI` | ORCID public API base URL. |
| `ORCID__WEBHOOK__ACCESSTOKEN` | Access token used for the ORCID webhook API. |
| `ORCID__WEBHOOK__API` | ORCID webhook API base URL. |
| `ORCID__WEBHOOK__ENABLED` | Enables the ORCID webhook integration when set to `true` and its API URL and access token are also configured. |
| `PORTAL__URL__EN` | English-language portal URL used to construct consent-management links. |
| `PORTAL__URL__FI` | Finnish-language portal URL used to construct consent-management links. |
| `PORTAL__URL__SV` | Swedish-language portal URL used to construct consent-management links. |
| `PUBLICAPITOKEN` | Shared token required in the `publicapitoken` request header for `POST /api/publicapi/profile`. |
| `RUNTIMESTATUSLOGGING__INTERVALSECONDS` | Interval in seconds for runtime status logs; defaults to `300`. Set to `0` or a negative value to disable. |
| `SERILOG__WRITETO__HTTPSINK__ARGS__REQUESTURI` | URL to which the HTTP log sink sends log events. |
| `SERVICEURL` | Public application URL used when registering ORCID webhooks. |

The AI test page flag is read at startup and does not change `ASPNETCORE_ENVIRONMENT` or the
existing biography API. When the flag is off, the page and its POST endpoints return `404`.
When enabled, the page shows the model in use and the backend origin (scheme, host, and port
when non-default). It does not show the API key or the rest of the configured base URL.

## Public API profile endpoint

`POST /api/publicapi/profile` requires the configured `PUBLICAPITOKEN` in the `publicapitoken`
header. The request accepts one or two person identifiers of type `ORCID` or `HETU`, plus a
`controllerROR`. The endpoint implementation validates these fields; see
[`PublicApiController`](./Controllers/PublicApiController.cs) for the request checks.

## ORCID import

The import reconciles each parsable section independently. A section that fails to parse is
logged and its existing data is preserved; an explicitly empty section still removes existing
ORCID data. Research activity deletions require both affiliation activities and works to parse,
since both contribute to the same set of profile facts.

The import saves person data, activities, and works batches separately. If a later save fails,
the next import reconciles the profile from the already committed changes.

## ORCID access revocation

If the ORCID member API returns `401 Unauthorized` when fetching a record during a webhook or manual
import, the API clears the stored ORCID tokens if the rejected access token is still current. It
then removes the `orcid` user attribute through the Keycloak Admin API and, once the removal
succeeds, ends all Keycloak sessions for that user. The Research.fi profile and Keycloak user are
not deleted. The admin client needs permission to search and update users and to end their
sessions. Keycloak failures are logged and do not restore the rejected tokens.

## Nightly consent expiry

The hosted consent expiry service runs on the `Europe/Helsinki` schedule and processes active
data-sharing consents whose expiry is earlier than the current UTC time. If the API is down at a
scheduled run, overdue consents are handled at a later run.
