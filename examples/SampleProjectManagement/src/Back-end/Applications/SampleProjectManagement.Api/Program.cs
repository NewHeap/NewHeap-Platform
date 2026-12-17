using Hangfire;
using Hangfire.PostgreSql;
using NewHeap.Platform.AspNet.Common.SqlServer;
using NewHeap.Platform.AspNet.Common.PostgreSql;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using DotNetCore.CAP;
using NewHeap.Platform.AspNet;
using NewHeap.Platform.AspNet.Common;
using NewHeap.Platform.AspNet.Common.DAL;
using NewHeap.Platform.AspNet.Common.Authentication.TwoFactor;
using NewHeap.Platform.AspNet.Common.DAL.Entities;
using NewHeap.Platform.AspNet.Common.Models.Mutate;
using NewHeap.Platform.AspNet.Common.Models.Options;
using NewHeap.Platform.AspNet.Common.Models.View;
using NewHeap.Platform.AspNet.Common.OpenApiSchemaTransformers;
using NewHeap.Platform.AspNet.Common.Services;
using NewHeap.Platform.AspNet.Common.Services.BackgroundOperations;
using NewHeap.Platform.AI.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Mcp;
using ModelContextProtocol.Server;
using NewHeap.Platform.Common;
using NewHeap.Platform.Common.Identity.Claims;
using NewHeap.Platform.Events.Cap;
using NewHeap.Media;
using Scalar.AspNetCore;
using SampleProjectManagement.Api.Authorization;
using SampleProjectManagement.Api.Composition;
using SampleProjectManagement.Api.Services;
using SampleProjectManagement.Api.Jobs;
using SampleProjectManagement.Api.Events;
using SampleProjectManagement.Core;
using SampleProjectManagement.Core.Services;
using SampleProjectManagement.Core.Events;
using SampleProjectManagement.Core.Utilities;
using SampleProjectManagement.DAL;
using System.Security.Claims;
using System.Globalization;
using Microsoft.AspNetCore.Localization;

// SPM-420: `agent-package to-files` and `to-json` convert an agent package between its JSON and the folder
// of files the application keeps in its repository, without building the host.
if (SampleAgentPackageCommand.Matches(args))
{
    Environment.ExitCode = await SampleAgentPackageCommand.RunAsync(args, Console.Out);
    return;
}

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.UseNewHeapAspnetCommonConfiguration(args);
builder.AddNewHeapPlatformCachingDefault(options =>
{
    options.DefaultEntryOptions.Duration = TimeSpan.FromMinutes(2);
    options.DefaultEntryOptions.JitterMaxDuration = TimeSpan.FromSeconds(10);
});
builder.Services.AddOpenApi("v1", options =>
{
    options.AddSchemaTransformer<OneOfSchemaTransformer>();
    options.AddOperationTransformer<SampleProjectManagement.Api.Models.ProjectCollectionOpenApiTransformer>();
});
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    var supportedCultures = new[]
    {
        CultureInfo.GetCultureInfo("en-US"),
        CultureInfo.GetCultureInfo("nl-NL")
    };
    options.DefaultRequestCulture = new RequestCulture(supportedCultures[0]);
    options.SupportedCultures = supportedCultures;
    options.SupportedUICultures = supportedCultures;
});

var databaseProvider = builder.Configuration.GetDatabaseProvider();
var connectionString = builder.Configuration.GetDatabaseConnectionString();
var rabbitMqConnectionString = builder.Configuration.GetConnectionString("rabbitmq")
    ?? throw new InvalidOperationException(
        "Connection string 'rabbitmq' is required. Start the API through the Aspire AppHost.");
var rabbitMqUri = new Uri(rabbitMqConnectionString);
var rabbitMqCredentials = rabbitMqUri.UserInfo.Split(':', 2);
var mediaStoragePath = Path.Combine(
    Path.GetTempPath(),
    "NewHeap",
    "SampleProjectManagement",
    "media");

var platformOptions = NewHeapAspNetCommonOptions
    .Builder(builder.Configuration)
    // SPM-097: controllers share the one endpoint-routing table with every other endpoint, so their
    // authorization, CORS and other endpoint metadata apply as for minimal APIs.
    .UseEndpointRoutingOnly()
    .ConfigureAutoMapper(options => options.AddMaps(typeof(AutomapperProfileConfiguration).Assembly))
    .ConfigureAuthorization(options =>
    {
        options.AddPolicy(
            "app.project.view",
            policy => policy.RequireClaim(NhPlatformClaimTypes.Permission, "app.project.view"));

        options.AddPolicy(
            "app.project.manage",
            policy => policy.RequireClaim(NhPlatformClaimTypes.Permission, "app.project.manage"));

        options.AddPolicy(
            "app.project.edit-or-admin",
            policy => policy.RequireAssertion(context =>
                context.User.HasClaim(NhPlatformClaimTypes.Permission, "app.project.manage") ||
                context.User.IsInRole("administrator")));

        // The assistant endpoints and hub use this policy as their access policy. Minimal APIs
        // do not inherit the bearer scheme of NhBaseController, and WithIdentity makes the
        // Identity cookie the default scheme, so the policy names the bearer scheme itself.
        options.AddPolicy(
            "app.active-division.project.view",
            policy => policy
                .AddAuthenticationSchemes(JwtBearerDefaults.AuthenticationScheme)
                .RequireActiveDivisionAccess(
                    null,
                    new Claim(NhPlatformClaimTypes.DivisionPermission, "project.view")));

        options.AddPolicy(
            "app.active-division.project.manage",
            policy => policy.RequireActiveDivisionAccess(
                null,
                new Claim(NhPlatformClaimTypes.DivisionPermission, "project.manage")));

        // SPM-211: the policies of the division membership endpoints. As division policies they
        // let a division manager work in the active division only.
        options.AddSampleDivisionPolicies();

        options.AddPolicy(
            SampleAuthorizationPolicies.ProjectConfidentialView,
            policy => policy.RequireAnyProjectActiveDivisionAccess("confidential.view"));

        options.AddPolicy(
            SampleAuthorizationPolicies.BackgroundOperationAdministration,
            policy => policy.RequireClaim(
                NhPlatformClaimTypes.Permission,
                SampleAuthorizationPolicies.BackgroundOperationAdministration));

        options.AddPolicy(
            SampleAuthorizationPolicies.TwoFactorAdministration,
            policy => policy.RequireClaim(
                NhPlatformClaimTypes.Permission,
                SampleAuthorizationPolicies.TwoFactorAdministration));
    })
    .Build();

builder.Services
    .AddNewHeapPlatformAspNetCommon<
        NhUser,
        NhUserRole,
        NhDivision,
        NhDivisionUser,
        NhDivisionRole,
        NhDivisionUserRole,
        NhDivisionRoleClaim,
        NhLog,
        NhLogMessageArgument,
        NhLogFile,
        NhLogMessageTranslated,
        NhDbLogService,
        SampleProjectManagementDbContext,
        NhUserManager,
        NhDivisionService,
        NhDivisionMutateModel,
        NhDivisionUserService,
        NhDivisionUserMutateModel>(platformOptions)
    .AddAuthentication<NhUserViewModel<NhDivisionViewModel>, NhDivisionViewModel, NhClaimViewModel>(options =>
    {
        options.WithAuthenticationService<SampleAuthenticationService>();
        // SPM-062: see SampleMicrosoftOAuthComposition for the callback and return-URL setup.
        options.AddMicrosoftOAuth(oauth => oauth.Settings.ConfigureSampleMicrosoftOAuth(builder.Configuration));
        options.AddUserNamePasswordAuthentication(authentication =>
        {
            authentication.EnableRefreshToken = true;
            authentication.EnableDivisions = true;
            authentication.EnableImpersonate = true;
            // SPM-067: an impersonation has no refresh token and ends when this token expires.
            authentication.ExpirationTimespanImpersonationToken = TimeSpan.FromHours(1);
            authentication.AccessTokenCookieName = "sample_project_management_auth";
            authentication.RefreshTokenCookieName = "sample_project_management_refresh";
            authentication.Enabled = true;
        });
        // Authenticator, recovery codes, e-mail codes, passkeys, remembered devices and the
        // security-officer requirement; see SampleTwoFactorComposition.
        options.AddTwoFactor(twoFactor => twoFactor.ConfigureSampleTwoFactor(builder.Configuration));
    })
    .ConfigureCommon(common =>
    {
        // SPM-355: the mail settings name their SMTP security mode; see SampleMailComposition.
        common.WithSampleMail(builder.Configuration);
    })
    .WithEvents(events =>
    {
        // AddCap registers an NhTransactionFactoryAsync: the service's
        // StartOrGetTransactionScopeAsync opens its transaction with
        // BeginTransactionAsync and the service's cancellation token, and the
        // CAP outbox joins that transaction (SPM-195).
        events.AddCap(cap =>
        {
            cap.WithOptions(options =>
                {
                    // CAP persists the event in the same SQL transaction as the
                    // domain write. RabbitMQ is only contacted after commit.
                    options.UseConfiguredEntityFramework<SampleProjectManagementDbContext>(databaseProvider);
                    options.UseRabbitMQ(rabbitMq =>
                    {
                        rabbitMq.HostName = rabbitMqUri.Host;
                        rabbitMq.Port = rabbitMqUri.Port;
                        rabbitMq.UserName = Uri.UnescapeDataString(rabbitMqCredentials[0]);
                        rabbitMq.Password = rabbitMqCredentials.Length > 1
                            ? Uri.UnescapeDataString(rabbitMqCredentials[1])
                            : "";
                        rabbitMq.VirtualHost = string.IsNullOrWhiteSpace(rabbitMqUri.AbsolutePath.Trim('/'))
                            ? "/"
                            : Uri.UnescapeDataString(rabbitMqUri.AbsolutePath.Trim('/'));
                    });
                    options.UseStorageLock = true;
                    options.FailedRetryCount = 3;
                })
                .WithPublishing()
                .AddSubscriber<ProjectEventConsumer, ProjectCreatedEvent>()
                .AddSubscriber<ProjectTaskEventConsumer, ProjectTaskUpdatedEvent>()
                .AddSubscriber<ProjectStatusEventConsumer, ProjectStatusChangedEvent>()
                .AddCustomTopicSubscriber<PriorityProjectEventConsumer>();
        });
    })
    .WithIdentityEntityFramework(options =>
    {
        switch (databaseProvider)
        {
            case DatabaseProvider.SqlServer:
                options.UseNewHeapSqlServer(connectionString);
                break;
            case DatabaseProvider.PostgreSql:
                // SPM-016: collection search and the LIKE filter match case-insensitively (ILIKE), so
                // the playground finds the same projects as on SQL Server's default collation.
                // postgres.UseNewHeapCaseSensitiveCollectionTextMatch() would keep PostgreSQL's
                // case-sensitive LIKE instead.
                options.UseNewHeapPostgreSql(connectionString, postgres =>
                {
                    var migrationsAssembly = builder.Configuration["Database:PostgreSqlMigrationsAssembly"];
                    if (!string.IsNullOrWhiteSpace(migrationsAssembly))
                    {
                        postgres.MigrationsAssembly(migrationsAssembly);
                    }
                });
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(databaseProvider));
        }
    })
    .WithIdentity(_ => { })
    .WithDbLogService(options =>
    {
        builder.Configuration
            .GetSection($"{NewHeapAspNetCommonOptions.DefaultSettingsPrefix}:DbLogServiceSettings")
            .Bind(options);
    })
    .WithHangfire(options =>
    {
        switch (databaseProvider)
        {
            case DatabaseProvider.SqlServer:
                options.UseSqlServerStorage(connectionString);
                break;
            case DatabaseProvider.PostgreSql:
                options.UsePostgreSqlStorage(storage => storage.UseNpgsqlConnection(connectionString));
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(databaseProvider));
        }
    })
    .WithBackgroundOperations(operations =>
    {
        operations.Options.OperationUrlPrefix = "/background-operations";
        // The live-update hub keeps its default path, /hub/background-operations, which the Angular
        // client's hubUrlSuffix follows. HubPath may be any absolute application path outside the
        // operations' API under /background-operations, such as /hubs/background-operations; the
        // bearer token is read from the query string at that path (SPM-083).
        // On ASP.NET Core 11 a connection may refresh its authentication at
        // /hub/background-operations/refresh instead of reconnecting when its token expires; the hub
        // keeps it only for the same person while that person may still use the connection's active
        // division. On ASP.NET Core 10 the setting changes nothing (SPM-083).
        operations.Options.HubAuthenticationRefresh = true;
        // The hub validates every open connection's session again with NewHeap Identity's session
        // validator (HubSessionCheckEnabled, on by default), so a deleted user, or one whose password
        // change or revoked sessions changed the security stamp, stops receiving operation changes at
        // the next check instead of when the token expires. After a refresh it checks the refreshed
        // token. The interval follows the application's clock; one minute is the default (SPM-083).
        operations.Options.HubSessionCheckInterval = TimeSpan.FromMinutes(1);
        operations.Options.ProgressFlushInterval = TimeSpan.FromMilliseconds(250);
        operations
            .WithGlobalConcurrency(8)
            .WithDefaultQueueConcurrency(6)
            // Notifies only outcomes and requests for attention (NewHeap default) and
            // threads repeated portfolio work per division.
            .UseNotificationPolicy<ProjectOperationNotificationPolicy>()
            // Lets administrators list, inspect, cancel and retry every user's
            // operations in the active division under /background-operations/administration.
            .UseAdministrationPolicy(SampleAuthorizationPolicies.BackgroundOperationAdministration);
        operations.Add<ProjectPortfolioAnalysisRequest, ProjectPortfolioAnalysisOperation>(
            "sample-project-portfolio-analysis",
            operation => operation
                .WithRetry(2)
                .WithSoftTimeout(TimeSpan.FromMinutes(5))
                .WithTypeConcurrency(4)
                .ExclusivePer(
                    request => NhBackgroundOperationResourceKey.ForDivisionAction(
                        "analyze-project-portfolio",
                        request.DivisionId),
                    NhBackgroundOperationConflictBehavior.ReturnExisting)
                .RequireIdempotency(NhBackgroundOperationIdempotency.IdempotentWithKey));
        // No fan-out-specific registration is needed. The child inherits
        // owner/division/priority/correlation and uses its normal handler queue.
        // SPM-325: the child stores its analysis in ProjectAnalysisArchive, another system
        // registered below, outside a step.
        operations.Add<ProjectAnalysisChildRequest, ProjectAnalysisChildOperation>(
            "sample-project-analysis-child");
        // Enrollment reminders and session revocation for the two-factor policy.
        operations.AddTwoFactorOperations<NhUser>();
        operations.Add<ProjectAiPortfolioReportRequest, ProjectAiPortfolioReportOperation>(
            "sample-project-ai-portfolio-report",
            operation => operation
                .WithSoftTimeout(TimeSpan.FromMinutes(5))
                .ExclusivePer(
                    request => NhBackgroundOperationResourceKey.ForDivisionAction(
                        "generate-ai-portfolio-report",
                        request.DivisionId),
                    NhBackgroundOperationConflictBehavior.ReturnExisting)
                .RequireIdempotency(NhBackgroundOperationIdempotency.IdempotentWithKey));
        // Headless agent runs and the execution of approved agent proposals; see
        // SampleIntakeReviewerComposition. SPM-326: they work on a queue of their own that keeps
        // two of the eight slots for itself and runs at most four operations at the same time.
        operations.AddSampleAgentRuns();
    })
    .WithNotifications(NotificationProcessingSample.Configure)
    .ConfigureEmailNotificationSettings(options =>
    {
        options.AllowDefaultFromAddress = true;
        options.DefaultFromAddress = "no-reply@sample.local";
        options.DefaultFromName = "Sample Project Management";
    });

builder.Services.AddSampleProjectManagementCore();
builder.Services.AddSampleProjectManagementAi();
builder.Services.AddNewHeapPlatformAIAspNet(ai => ai
    .UseToolInvocationPurpose("project-assistance")
    .AddActiveDivisionScope("app.active-division.project.view")
    .AddCapabilityGrant(
        ProjectAiTools.ReadCapability,
        "app.active-division.project.view")
    .AddCapabilityGrant(
        ProjectAiTools.ManageCapability,
        "app.active-division.project.manage"));
builder.Services.AddSampleAiBridge();
// SPM-290: the project planner reads through the gateway in headless runs with the project owner's
// rights; the built-in issuer creates the owner's short-lived token with the NewHeap authentication service.
builder.Services.AddNewHeapPlatformAIDelegatedReads();
builder.Services.AddSampleAssistant(builder.Environment, builder.Configuration);
// SPM-371: the portal's own setting switches compositions and scripts per environment and agent.
builder.Services.AddSampleAssistantCompositions();
builder.Services.AddSampleIntakeReviewer();
// SPM-356 and SPM-357: the intake review needs four eyes only while the approver directory finds a second approver.
builder.Services.AddSampleApprovalPolicySelection();
// SPM-314: the order desk executes the intake reviewer's approved equipment orders and reports how they went.
builder.Services.AddSampleEquipmentOrders();
builder.Services.AddSampleStatusAdvisor();
// SPM-343: the chat helper works in people's chats only, with its skills and questions.
builder.Services.AddSampleChatHelper();
// SPM-294: the closer answers to the technical account in configuration, when there is one.
builder.Services.AddSampleProjectCloser(builder.Configuration[SampleProjectCloserComposition.ServiceAccountKey]);
builder.Services.AddSampleProjectPlanner();
builder.Services.AddSampleProjectPlannerVariant();
// SPM-320: skills defined as data may take their instructions from the sample's own text assets.
builder.Services.AddSampleInstructionAssets();
builder.Services.AddSampleProjectStarterBlocks();
// SPM-327: the approval digest counts what waits per status, and the whole application lists its people.
builder.Services.AddSampleDecisionDigest();
// SPM-318 and SPM-319: hand-offs and shadow variants administrators define as data, within ceilings in code.
builder.Services.AddSampleAgentLinksAsData();
// SPM-305: assistant turns read files of the media library: chat uploads and project documents.
builder.Services.AddSampleAssistantFiles();
// SPM-306: the document reader reads a project's documents when one is added; it opts in to files.
builder.Services.AddSampleProjectDocumentReader();
// SPM-359: the quick answers agent runs on a profile for internal data only, so it offers no uploads.
builder.Services.AddSampleQuickAnswers();
// SPM-363: the project chat answers in a person's chat about one project, checked on every turn.
builder.Services.AddSampleProjectChat();
// SPM-372: the project overview chains three reads of the project assistant into one tool.
builder.Services.AddSampleProjectOverview();
// SPM-222: the long-running MCP tool over the portfolio analysis, a task for MCP clients with tasks.
builder.Services.AddSamplePortfolioAnalysisTools();
// SPM-362: the planning service's one reviewed MCP tool, offered as the API's own code-owned tool.
builder.Services.AddSamplePlanningMilestones(builder.Configuration);
// SPM-375: a project tool with a due date and a time of day, which a script passes as strings.
builder.Services.AddSampleProjectDeadlines();
// SPM-364 and SPM-370: the project page's status request as an MCP tool. Its proposal sends an MCP client
// that supports links to the portal's intake reviews (NewHeap:AI:Assistant:Mcp:ApprovalLinkTemplate).
builder.Services.AddSampleProjectStatusRequestTool();
// SPM-392: the deadline watch's rules warn people about a project due today, as an alert of a kind in code.
builder.Services.AddSampleDeadlineAlerts();
// SPM-393: the document check's rules are a rule script an administrator writes, dry-runs and sets live.
builder.Services.AddSampleRuleScripts();
// SPM-409 to SPM-411: the task keeper's rule script ticks off routine tasks and schedules their follow-ups
// without approval once an administrator's switches are live, within the application's bounds.
builder.Services.AddSampleRoutineTasks();
// SPM-414 and SPM-415: the delivery check reads a supplier's API through a named HTTP connection, and asks it for a
// new date only through a proposal; the hosts come from NewHeap:AI:Assistant:HttpConnections:AllowedHosts.
builder.Services.AddSampleHttpConnections();
// SPM-408: the limits of agent work raised at setup: longer rule scripts, larger trigger payloads and more
// dry run subjects; NewHeap:AI:Assistant:Limits chooses within them per installation.
builder.Services.AddSampleWorkLimits();
// SPM-416: administrators may give the intake reviewer webhook triggers as data, signed with a secret the
// platform gives out once, within the limits code sets here.
builder.Services.AddSampleWebhookTriggers();
// SPM-418: the procurement flow starts the planner's delivery estimate as a step with typed input, and continues on
// its typed result once the platform signals that the run ended.
builder.Services.AddSampleProcurementFlow();
// SPM-417: administrators compose subject sets over the gateway's project resources, which data schedules
// read with the delegated gateway reads of the agent they start.
builder.Services.AddSampleSubjectSets();
// SPM-395: an agent created in the administration lists the alert kinds it may raise in its run settings.
builder.Services.AddSampleAlertKindsAsData();
// SPM-394: the agent builder helps administrators build agents and their rule scripts, each change after their approval.
builder.Services.AddSampleAgentBuilder();
// SPM-396: the agent builder builds an application-wide weekly count through the gateway that warns above ten.
builder.Services.AddSampleWeeklyCount();
// SPM-400: client tools of the project assistant open a project's page or the create-task form in the portal.
builder.Services.AddSampleClientTools();
// SPM-421 and SPM-422: a project's team channel reaches the team channel assistant's thread on the project
// (UseChannelThreads), with guests as external authors and messages without a mention kept as context.
builder.Services.AddSampleTeamChannel();
if (builder.Environment.IsDevelopment())
{
    // After the assistant's own start-up work: its schema exists when the project starter is created.
    builder.Services.AddHostedService<SampleRuntimeAgentSeeder>();
}
// SPM-370: with SampleProjectManagement:McpSignIn, MCP clients outside the application sign in to
// /mcp through the application's authorization server; its own clients keep their NewHeap token.
// With :Applications, other applications sign in at /applications/mcp, a protected resource of its own.
// As an alternative, :ServiceTokens adds the application's own scheme for tokens whose audience is /mcp,
// which it marks as never passed on.
builder.Services.AddAuthentication().AddSampleMcpServiceTokens(builder.Configuration);
builder.Services.AddMcpServer()
    .WithHttpTransport(options => options.Stateless = true)
    // SPM-371: MCP clients may use the script tool where the portal's setting of the exposure has it on.
    // SPM-372: compositions such as the project overview are part of the exposure as well; the switch decides.
    // SPM-222: MCP clients with the MCP Tasks extension call projects.analyze-portfolio as a task; the
    // tasks live in the assistant's store, which every instance of the API shares.
    .WithNewHeapPlatformAITools(exposure => exposure.WithSampleMcpSignIn(builder.Configuration).AllowScripts().AllowCompositions().UseTasks());
builder.Services.AddScoped<IClaimsTransformation, SampleRuntimeClaimsTransformation>();
builder.Services.AddSingleton<IAuthorizationHandler, ProjectAccessHandler>();
// SPM-325: the stand-in for the other system that keeps every project's latest analysis.
builder.Services.AddSingleton(new ProjectAnalysisArchive(TimeSpan.Zero));
builder.Services.AddSingleton<SampleEventLog>();
builder.Services.AddSingleton<SampleStartupState>();
builder.Services.AddSingleton<SampleMediaEventLog>();
builder.Services.AddSingleton<SampleMediaThumbnailStore>();
builder.Services.AddSingleton<SampleMediaAuthorizationLog>();
builder.Services.AddNhMedia(media =>
{
    // The library owns its PostgreSQL schema and migrations. The sample deliberately
    // adds no DAL migration and uses the temporary file-system store only for binary content.
    media.UsePostgreSqlFileStructureStorage(connectionString, options =>
    {
        options.Scheme = "samplemedia";
        options.RunMigrations = true;
    });
    media.UseFileSystemMediaStorage(mediaStoragePath, createDirectoryIfNotExists: true);
    media.AddAuthentication<ProjectMediaAuthorizationModule>();
    media.AddThumbnailService<ProjectMediaThumbnailService>();
    media.AddEventHandler<ProjectMediaEventHandler>();
    // SPM-306: a document added to a project's documents folder starts the document reader.
    media.AddEventHandler<ProjectDocumentEventHandler>();
});
builder.Services.AddScoped<ProjectMediaSampleService>();
// SPM-075: the recovery mail links to the reset page on the configured application origin.
builder.Services.AddSampleAccountRecovery(builder.Configuration);
builder.Services.AddScoped<AccountSampleService>();
builder.Services.AddScoped<OperationsSampleService>();
builder.Services.AddScoped<SampleAgentMaintenanceService>();
// SPM-326: the intake review a project's creation started, for the maintenance page.
builder.Services.AddScoped<SampleIntakeReviewLookup>();
// SPM-282: an import that removes projects without the application's deletion closes their proposals.
builder.Services.AddScoped<SampleProjectImport>();
builder.Services.AddScoped<SampleAgentConfigurationService>();
builder.Services.AddScoped<SampleInstructionAssetService>();
// SPM-329 and SPM-330: agents read as in effect, changed from code and a shadow variant promoted.
builder.Services.AddScoped<SampleAgentDefinitionService>();
// SPM-331: the operations code connects MCP servers, finds who uses a text and compares packages through services.
builder.Services.AddScoped<SampleAssistantOperationsService>();
// SPM-268: approvers answer the intake reviewer's proposals with a messaging reply, which decides
// as that person through the platform's proposal decision service.
builder.Services.AddScoped<SampleApprovalReplyChannel>();
// SPM-364: a person asks on the project page for another project status; the API records it as the intake
// reviewer's deferred proposal for that person, without a run, through INhAssistantProposals.
builder.Services.AddScoped<SampleProjectStatusRequests>();
// SPM-332: people continue a chat with the project assistant in a messaging app, whose turns run as
// that person through the platform's INhAssistantConversationTurns. SPM-358: the messaging app also
// lists the person's chats and agents and uploads their attachments through INhAssistantConversations.
builder.Services.AddScoped<SampleAssistantMessagingChannel>();
// SPM-425: the messaging channel receives what its chats get after every turn, at least once and numbered per
// chat and person, and posts it to the messaging app in order, without waiting for the turn.
builder.Services.AddSampleAssistantChannelDeliveries();
builder.Services.AddScoped<ObservabilitySampleService>();
builder.Services.AddSingleton<NewHeap.Platform.AspNet.Common.Utilities.IStartupConfiguration, SampleStartupConfiguration>();
builder.Services.AddScoped<ProjectMaintenanceJob>();

// SPM-402: the read-only switch for maintenance windows. Its value lives in a file outside the published
// folder, so it turns on and off without a restart and a deployment does not reset it. While it is on,
// writes answer 423 and ProjectMaintenanceJob leaves its work for the next run.
builder.Configuration.AddNewHeapReadOnlyModeFile(
    builder.Configuration["SampleMaintenance:ReadOnlyModeFile"]
    ?? Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "SampleProjectManagement",
        "read-only-mode.json"));
builder.Services.AddNewHeapReadOnlyMode();
builder.Services.AddNhApiClient<SampleProjectManagementApi>(
    builder.Configuration.GetSection("ApiClients:SampleProjectManagement"));
builder.Services.AddScoped<
    ISampleProjectManagementApiService,
    SampleProjectManagementApiService>();

var app = builder.Build();

app.UseRequestLocalization();

await using (var scope = app.Services.CreateAsyncScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<SampleProjectManagementDbContext>();

    if (app.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("Database:ResetOnStartup"))
    {
        await dbContext.Database.EnsureDeletedAsync();
    }

    await dbContext.Database.MigrateAsync();

    if (app.Environment.IsDevelopment())
    {
        await SampleDevelopmentIdentitySeeder.SeedAsync(scope.ServiceProvider);
    }
}

app.UseNewHeapPlatformAspNetCommon(
        app.Environment,
        app.Services,
        NewHeapPlatformAspNetCommonApplicationBuilderOptions.Builder
            .UseHsTs(!app.Environment.IsDevelopment())
            .UseHttpsRedirection(!app.Environment.IsDevelopment())
            .UseEndpoints(endpoints =>
            {
                endpoints.MapOpenApi();
                endpoints.MapSampleMcp(builder.Configuration);
                endpoints.MapSampleAssistant();
                endpoints.MapScalarApiReference("/scalar", options =>
                {
                    options.WithOpenApiRoutePattern("/openapi/{documentName}.json");
                    options.Servers =
                    [
                        new ScalarServer(builder.Configuration[
                            "NewHeap:PlatformAspNetCommon:Settings:SelfBaseUrl"]!)
                    ];
                    options.Layout = ScalarLayout.Modern;
                    options.Theme = ScalarTheme.BluePlanet;
                    options.Title = "Sample Project Management API";
                    options.Authentication = new ScalarAuthenticationOptions
                    {
                        PreferredSecuritySchemes = ["bearer"]
                    };
                });
            })
            .Build())
    .UseNhAuthentication<
        NhUser,
        NhDivision,
        NhDivisionUser,
        NhDivisionRole,
        NhDivisionUserRole,
        NhDivisionRoleClaim,
        NhUserViewModel<NhDivisionViewModel>,
        NhDivisionViewModel,
        NhClaimViewModel>(authentication =>
    {
        authentication.AddUserNamePasswordEndpoint();
        authentication.AddMicrosoftOauthEndpoints();
        authentication.AddTwoFactorEndpoints();
        authentication.AddPasskeyEndpoints();
    });

// SPM-181: the media routes admit signed-in users; the authorization module checks each path's division.
app.MapSampleProjectMedia();

app.MapDefaultEndpoints();
app.Run();
