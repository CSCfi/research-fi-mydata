using api.Background;
using api.Controllers;
using api.Services;
using api.Models;
using api.Models.Ttv;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using Microsoft.IdentityModel.Logging;
using Microsoft.AspNetCore.HttpOverrides;
using System;
using IdentityModel.Client;
using Microsoft.Net.Http.Headers;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Serilog;
using OpenAI;
using OpenAI.Chat;
using System.ClientModel;
using System.Net.Http;
using Azure.Core.Pipeline;
using api.Services.Profiledata;

namespace api
{
    public class Startup
    {
        public Startup(IConfiguration configuration, IWebHostEnvironment environment)
        {
            Configuration = configuration;
            Environment = environment;
        }

        public IConfiguration Configuration { get; }
        public IWebHostEnvironment Environment { get; }

        // This method gets called by the runtime. Use this method to add services to the container.
        public void ConfigureServices(IServiceCollection services)
        {
            services.AddResponseCompression();
            string connectionString = Configuration.GetConnectionString("DefaultConnection");

            // SQL Server options.
            // Enable retry on failure.
            // Split LINQ queriers into multiple SQL queries.
            services.AddDbContext<TtvContext>(options =>
                options.UseSqlServer(
                    connectionString,
                    options =>
                    {
                        options.EnableRetryOnFailure();
                        options.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery);
                    }
                )
            );

            if (Environment.IsDevelopment())
            {
                // Capture database-related exceptions that can be resolved by using Entity Framework migrations
                services.AddDatabaseDeveloperPageExceptionFilter();
            }

            if (Configuration.GetValue<bool>("Features:AiPocEnabled"))
            {
                services.AddControllersWithViews()
                    .ConfigureApplicationPartManager(manager =>
                        manager.FeatureProviders.Add(new AiPocControllerFeatureProvider()));
            }
            else
            {
                services.AddControllers();
            }

            // OpenAPI documentation
            if (Environment.IsDevelopment())
            {
                services.AddOpenApi();
            }

            services.AddAuthentication("Bearer")
                .AddJwtBearer("Bearer", options =>
                {
                    options.Authority = Configuration["KEYCLOAK:REALM"];
                    options.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateAudience = false
                    };
                });

            // Authorization
            services.AddAuthorization(options =>
            {
                /*
                 * Policy RequireScopeApi1AndClaimOrcid requires
                 *    - Authenticated user
                 *    - scope "api1"
                 *    - claim "orcid"
                 */
                options.AddPolicy("RequireScopeApi1AndClaimOrcid", policy =>
                {
                    policy.RequireAuthenticatedUser();
                    // Required claim "orcid"
                    policy.RequireClaim("orcid");
                    // Required scope "api1". The following allows presence of other scopes.
                    string[] scopes = new[] { "api1" };
                    policy.RequireAssertion(context => {
                        System.Security.Claims.Claim claim = context.User.FindFirst("scope");
                        if (claim == null) { return false; }
                        return claim.Value.Split(' ').Any(s =>
                           scopes.Contains(s, StringComparer.Ordinal)
                        );
                    });
                });
            });

            // CORS policies
            services.AddCors(options =>
            {
                // Development
                options.AddPolicy("development", builder =>
                {
                    builder.WithOrigins(
                        "https://*.csc.fi",
                        "https://*.2.rahtiapp.fi",
                        "https://localhost:5003",
                        "http://localhost:8080",
                        "http://localhost:6001"
                    )
                    .SetIsOriginAllowedToAllowWildcardSubdomains()
                    .AllowAnyHeader()
                    .AllowAnyMethod();
                });

                // Production
                options.AddPolicy("production", builder =>
                {
                    builder.WithOrigins(
                        "https://tiedejatutkimus.fi",
                        "https://forskning.fi",
                        "https://research.fi",
                        "https://www.tiedejatutkimus.fi",
                        "https://www.forskning.fi",
                        "https://www.research.fi",
                        "https://researchfi-qa.2.rahtiapp.fi",
                        "https://researchfi-qa-sv.2.rahtiapp.fi",
                        "https://researchfi-qa-en.2.rahtiapp.fi"
                    )
                    .SetIsOriginAllowedToAllowWildcardSubdomains()
                    .AllowAnyHeader()
                    .AllowAnyMethod();
                });
            });

            /*
             * HTTP client: ORCID member API
             */
            services.AddHttpClient("ORCID_MEMBER_API", httpClient =>
            {
                httpClient.BaseAddress = new Uri(Configuration["ORCID:MEMBERAPI"]);
                httpClient.DefaultRequestHeaders.Add(HeaderNames.Accept, "application/json");
            });

            /*
             * HTTP client: ORCID public API
             */
            services.AddHttpClient("ORCID_PUBLIC_API", httpClient =>
            {
                httpClient.BaseAddress = new Uri(Configuration["ORCID:PUBLICAPI"]);
                httpClient.DefaultRequestHeaders.Add(HeaderNames.Accept, "application/json");
            });

            /*
             * HTTP client: ORCID webhook API
             */
            services.AddHttpClient("ORCID_WEBHOOK_API", httpClient =>
            {
                httpClient.BaseAddress = new Uri(Configuration["ORCID:WEBHOOK:API"]);
                httpClient.DefaultRequestHeaders.Add(HeaderNames.Accept, "application/json");
            });

            /*
             * HTTP client: ORCID token revoke
             * https://info.orcid.org/ufaqs/how-can-i-revoke-tokens/
             */
            if (Environment.IsProduction())
            {
                services.AddHttpClient("ORCID_TOKEN_REVOKE_API", httpClient =>
                {
                    httpClient.BaseAddress = new Uri("https://orcid.org/oauth/revoke");
                });
            }
            else
            {
                services.AddHttpClient("ORCID_TOKEN_REVOKE_API", httpClient =>
                {
                    httpClient.BaseAddress = new Uri("https://sandbox.orcid.org/oauth/revoke");
                });
            }

            /*
             * HTTP client: Keycloak Admin user token management (client credentials flow).
             * https://identitymodel.readthedocs.io/en/latest/aspnetcore/worker.html
             */
            services.AddClientAccessTokenManagement(options =>
            {
                options.Clients.Add("keycloakAdminTokenClient", new ClientCredentialsTokenRequest
                {
                    Address = Configuration["KEYCLOAK:TOKENENDPOINT"],
                    ClientId = Configuration["KEYCLOAK:ADMIN:CLIENTID"],
                    ClientSecret = Configuration["KEYCLOAK:ADMIN:CLIENTSECRET"]
                });
            });

            /*
             * HTTP client: Keycloak Admin API
             * https://www.keycloak.org/docs-api/15.0/rest-api/index.html
             * Access token management is provided by "keycloakAdminTokenClient".
             */
            services.AddClientAccessTokenHttpClient(clientName: "keycloakClient", tokenClientName: "keycloakAdminTokenClient", configureClient: client =>
            {
                client.BaseAddress = new Uri(Configuration["KEYCLOAK:ADMIN:REALMUSERSENDPOINT"]);
            });

            /*
             * HTTP client: Keycloak user's external IDP token retrieval.
             * https://wjw465150.gitbooks.io/keycloak-documentation/content/server_admin/topics/identity-broker/tokens.html
             * For retrieving user's external IDP (ORCID) access tokens from Keycloak.
             */
            services.AddHttpClient("keycloakUserOrcidTokens", httpClient =>
            {
                httpClient.BaseAddress = new Uri(Configuration["KEYCLOAK:ORCIDTOKENENDPOINT"]);
                httpClient.DefaultRequestHeaders.Add(HeaderNames.Accept, "application/json");
            });

            /*
             * HTTP client: Admin API
             */
            services.AddHttpClient("ADMIN_API", httpClient =>
            {
                httpClient.DefaultRequestHeaders.Add(HeaderNames.Accept, "application/json");
                httpClient.DefaultRequestHeaders.Add("ADMINTOKEN", Configuration["ADMINTOKEN"]);
            });

            /*
             * OpenAI client for AI features.
             */
            services.AddSingleton(_ => new OpenAiChatSettings(
                endpoint: new Uri(Configuration["OpenAIOptions:BaseUrl"]),
                modelName: Configuration["OpenAIOptions:Model"]));
            services.AddSingleton<ChatClient>(sp =>
            {
                var settings = sp.GetRequiredService<OpenAiChatSettings>();
                var clientOptions = new OpenAIClientOptions()
                {
                    Endpoint = settings.Endpoint,
                    RetryPolicy = new System.ClientModel.Primitives.ClientRetryPolicy(maxRetries: 0)
                };

                // Optionally allow self-signed certificates
                if (Configuration.GetValue<bool>("OpenAIOptions:AllowSelfSignedCertificate"))
                {
                    var handler = new System.Net.Http.HttpClientHandler
                    {
                        ServerCertificateCustomValidationCallback = System.Net.Http.HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
                    };
                    clientOptions.Transport = new System.ClientModel.Primitives.HttpClientPipelineTransport(new System.Net.Http.HttpClient(handler));
                }

                return new ChatClient(
                    model: settings.ModelName,
                    credential: new ApiKeyCredential(Configuration["OpenAIOptions:ApiKey"]),
                    options: clientOptions
                );
            });

            services.AddResponseCompression();
            services.AddScoped<IAdminService, AdminService>();
            services.AddScoped<IOrcidApiService, OrcidApiService>();
            services.AddScoped<IOrcidImportService, OrcidImportService>();
            services.AddScoped<IOrcidJsonParserService, OrcidJsonParserService>();
            services.AddScoped<IOrganizationHandlerService, OrganizationHandlerService>();
            services.AddScoped<IUserProfileService, UserProfileService>();
            services.AddScoped<ILanguageService, LanguageService>();
            services.AddScoped<ITtvSqlService, TtvSqlService>();
            services.AddScoped<ITokenService, TokenService>();
            services.AddScoped<IKeycloakAdminApiService, KeycloakAdminApiService>();
            services.AddScoped<IDuplicateHandlerService, DuplicateHandlerService>();
            services.AddScoped<IStartupHelperService, StartupHelperService>();
            services.AddSingleton<IElasticsearchService, ElasticsearchService>();
            services.AddSingleton<IUtilityService, UtilityService>();    
            services.AddSingleton<IDataSourceHelperService, DataSourceHelperService>();
            services.AddScoped<IBiographyService, BiographyService>();
            services.AddScoped<IAffiliationService, AffiliationService>();
            services.AddScoped<IEducationService, EducationService>();
            services.AddScoped<IEmailService, EmailService>();
            services.AddScoped<IExternalIdentifierService, ExternalIdentifierService>();
            services.AddScoped<IKeywordService, KeywordService>();
            services.AddScoped<INameService, NameService>();
            services.AddScoped<IPublicationService, PublicationService>();
            services.AddScoped<IResearcherDescriptionService, ResearcherDescriptionService>();
            services.AddScoped<ITelephoneNumberService, TelephoneNumberService>();
            services.AddScoped<IWebLinkService, WebLinkService>();
            services.AddScoped<IFundingDecisionService, FundingDecisionService>();
            services.AddScoped<IResearchDatasetService, ResearchDatasetService>();
            services.AddScoped<IResearchActivityService, ResearchActivityService>();
            services.AddScoped<IUniqueDataSourcesService, UniqueDataSourcesService>();
            services.AddScoped<ISettingsService, SettingsService>();
            services.AddScoped<ICooperationChoicesService, CooperationChoicesService>();
            services.AddScoped<IConsentService, ConsentService>();
            services.AddScoped<IPublicApiService, PublicApiService>();
            services.AddMemoryCache();

            // Background processing related services.
            services.AddTransient<IBackgroundProfiledata, BackgroundProfiledata>();
            services.AddHostedService<QueuedHostedService>();
            services.AddHostedService<RuntimeStatusLoggerService>();
            services.AddHostedService<ConsentExpiryService>();
            services.AddSingleton<IBackgroundTaskQueue>(ctx =>
            {
                return new BackgroundTaskQueue();
            });
        }

        // This method gets called by the runtime. Use this method to configure the HTTP request pipeline.
        public void Configure(IApplicationBuilder app, IStartupHelperService startupHelperService, IDataSourceHelperService dataSourceHelperService)
        {
            // Init services, which depend on database values
            SetServiceValuesFromDatabase(startupHelperService, dataSourceHelperService);

            // Response compression.
            app.UseResponseCompression();

            // Use Forwarded Headers Middleware to enable client ip address detection behind load balancer.
            // Must run this before other middleware.
            app.UseForwardedHeaders(new ForwardedHeadersOptions
            {
                ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
            });

            // Development environment settings
            if (Environment.IsDevelopment())
            {
                app.UseDeveloperExceptionPage();
                //IdentityModelEventSource.ShowPII = true;
                app.UseCors("development");
            }

            // Production environment settings
            if (Environment.IsProduction())
            {
                app.UseCors("production");
            }

            //app.UseSerilogRequestLogging();
            app.UseRouting();
            app.UseAuthentication();
            app.UseAuthorization();

            app.UseEndpoints(endpoints =>
            {
                endpoints.MapControllers();
                if (Environment.IsDevelopment())
                {
                    endpoints.MapOpenApi();
                }
            });
        }

        private sealed class AiPocControllerFeatureProvider : IApplicationFeatureProvider<ControllerFeature>
        {
            public void PopulateFeature(IEnumerable<ApplicationPart> parts, ControllerFeature feature)
            {
                feature.Controllers.Add(typeof(AiPocController).GetTypeInfo());
            }
        }

        /*
         * Initialize services, which depend on database specific database entries.
         * 
         * The services store common values, which are used for all users.
         * Values are queried once on application startup and later used via services when processing user requests.
         * The aim is to reduce overall database load, since the same values are no longer queried for every user.
         * Also this should function as a requirement check on application startup.
         * The application will not function properly, if the database is not populated correctly.
         */
        public void SetServiceValuesFromDatabase(IStartupHelperService startupHelperService, IDataSourceHelperService dataSourceHelperService)
        {
            DimRegisteredDataSource dimRegisteredDataSource_ORCID = startupHelperService.GetDimRegisteredDataSourceId_OnStartup_ORCID();
            DimRegisteredDataSource dimRegisteredDataSource_TTV = startupHelperService.GetDimRegisteredDataSourceId_OnStartup_TTV();

            dataSourceHelperService.DimRegisteredDataSourceId_ORCID = dimRegisteredDataSource_ORCID.Id;
            dataSourceHelperService.DimRegisteredDataSourceName_ORCID = dimRegisteredDataSource_ORCID.Name;
            dataSourceHelperService.DimOrganizationId_ORCID = dimRegisteredDataSource_ORCID.DimOrganization.Id;
            dataSourceHelperService.DimOrganizationNameFi_ORCID = dimRegisteredDataSource_ORCID.DimOrganization.NameFi;
            dataSourceHelperService.DimOrganizationNameEn_ORCID = dimRegisteredDataSource_ORCID.DimOrganization.NameEn;
            dataSourceHelperService.DimOrganizationNameSv_ORCID = dimRegisteredDataSource_ORCID.DimOrganization.NameSv;

            dataSourceHelperService.DimRegisteredDataSourceId_TTV = dimRegisteredDataSource_TTV.Id;
            dataSourceHelperService.DimRegisteredDataSourceName_TTV = dimRegisteredDataSource_TTV.Name;
            dataSourceHelperService.DimOrganizationId_TTV = dimRegisteredDataSource_TTV.DimOrganization.Id;
            dataSourceHelperService.DimOrganizationNameFi_TTV = dimRegisteredDataSource_TTV.DimOrganization.NameFi;
            dataSourceHelperService.DimOrganizationNameEn_TTV = dimRegisteredDataSource_TTV.DimOrganization.NameEn;
            dataSourceHelperService.DimOrganizationNameSv_TTV = dimRegisteredDataSource_TTV.DimOrganization.NameSv;

            // TODO: Uncomment when sharing permissions feature is enabled.
            // dataSourceHelperService.DimPurposeId_TTV = dimPurpose_TTV.Id;
        }
    }
}