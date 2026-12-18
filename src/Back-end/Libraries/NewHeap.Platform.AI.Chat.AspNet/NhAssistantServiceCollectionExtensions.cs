using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NewHeap.Platform.AI.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.AspNet.Live;
using NewHeap.Platform.AI.Chat.AspNet.Mcp;
using NewHeap.Platform.AI.Chat.AspNet.Notifications;
using NewHeap.Platform.AI.Chat.Collaboration;
using NewHeap.Platform.AI.Chat.Governance;
using NewHeap.Platform.AI.Chat.Live;
using NewHeap.Platform.AI.Chat.Notifications;
using NewHeap.Platform.AI.Chat.Runtime;
using NewHeap.Platform.AI.Mcp;
using Microsoft.AspNetCore.DataProtection;

namespace NewHeap.Platform.AI.Chat.AspNet;

public static class NhAssistantServiceCollectionExtensions
{
    /// <summary>
    /// Registers the NewHeap assistant: durable conversations, the agent turn runner, approvals
    /// with exact NewHeap proposals, durable budget and idempotency managers, content-free audit
    /// relay and the options bound from <c>NewHeap:AI:Assistant</c>. Call it after
    /// <c>AddNewHeapPlatformAIAspNet</c> and after the application's own AI registrations, and map
    /// the endpoints with <c>MapNewHeapAssistant</c>. Repeated calls are idempotent.
    /// </summary>
    public static IServiceCollection AddNewHeapAssistant(
        this IServiceCollection services,
        Action<NhAssistantBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);
        var firstRegistration = !services.Any(descriptor =>
            descriptor.ServiceType == typeof(NhAssistantRegistrationState));
        var state = NhAssistantServiceRegistration.EnsureRegistered(services);
        if (firstRegistration)
        {
            // The ASP.NET host runs agents whose run settings are data as well as those in code.
            state.DataAgentRunsEnabled = true;
            services.AddOptions<NhAssistantOptions>().BindConfiguration(NhAssistantOptions.SectionName);
            services.TryAddScoped<NhAssistantAgentAccess>();
            // A person's upload, with the same checks for the endpoint and the channel services (FB23).
            services.TryAddScoped<NhAssistantConversationUploads>();
            services.AddDataProtection();
            services.AddNewHeapPlatformAIMcp();
            // The MCP exposure asks the application's composition switch for the MCP channel.
            services.Replace(ServiceDescriptor.Scoped<INhAiMcpCompositionGate, NhAssistantMcpCompositionGate>());
            // An exported call that left proposals may send the MCP client's person to the approval page
            // (Mcp:ApprovalLinkTemplate); without the template it changes nothing.
            services.TryAddEnumerable(ServiceDescriptor.Scoped<INhAiMcpCallStep, NhAssistantMcpApprovalElicitation>());
            // The MCP exposure's tasks (UseTasks) live in the assistant's store, which every instance shares;
            // an explicit UseInMemoryStore() of the exposure wins.
            services.TryAddSingleton<INhAiMcpTaskRecords, NhAssistantMcpTaskRecords>();
            services.TryAddSingleton<NhAssistantMcpSecretProtector>();
            services.TryAddSingleton<NhAssistantMcpHostGuard>();
            services.TryAddSingleton<NhAssistantMcpContextBindings>();
            // The consultation chain across applications: the application's name and reviewed callers (FB28).
            services.TryAddSingleton<NhAssistantMcpChains>();
            services.TryAddScoped<NhAssistantMcpChainReader>();
            // Chain callers and context bindings the application stores, next to those in code (FB59).
            services.TryAddSingleton<NhAssistantMcpLinkCache>();
            services.TryAddSingleton<INhAssistantMcpClientFactory, NhAssistantHttpMcpClientFactory>();
            services.TryAddSingleton<NhAssistantMcpConnectionCache>();
            services.TryAddSingleton<NhAssistantMcpSecretSource>();
            services.TryAddSingleton<NhAssistantMcpClientCertificates>();
            services.TryAddSingleton<NhAssistantMcpAuthModeCatalog>();
            services.TryAddScoped<NhAssistantMcpConnectionService>();
            services.TryAddScoped<NhAssistantMcpDelegatedTokenLedger>();
            // OAuth connections: discovery, the host as client, flows and tokens (M3, M4).
            services.TryAddSingleton<NhAssistantMcpOAuthHttp>();
            services.TryAddSingleton<NhAssistantMcpDiscovery>();
            services.TryAddSingleton<NhAssistantMcpTokenProtector>();
            services.TryAddSingleton<NhAssistantMcpTokenCache>();
            services.TryAddSingleton<NhAssistantMcpRenewalGate>();
            services.TryAddScoped<NhAssistantMcpOAuthClient>();
            services.TryAddScoped<NhAssistantMcpOAuthConnections>();
            services.TryAddScoped<NhAssistantMcpAuthorizationFlows>();
            services.TryAddScoped<NhAssistantMcpOwnerSweep>();
            services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, NhAssistantMcpMaintenance>());
            services.TryAddEnumerable(ServiceDescriptor.Singleton<INhAssistantMcpCredentialProvider, NhAssistantMcpOAuthCredentialProvider>());
            // Delegated MCP tokens that this host mints are never accepted by the host itself.
            services.AddNewHeapPlatformAIMcpDelegatedTokens();
            // Credentials are asked per request; a cached connection keeps only singleton providers.
            services.TryAddEnumerable(ServiceDescriptor.Singleton<INhAssistantMcpCredentialProvider, NhAssistantMcpStaticCredentialProvider>());
            services.TryAddEnumerable(ServiceDescriptor.Scoped<INhAssistantMcpCredentialProvider, NhAssistantMcpForwardedTokenCredentialProvider>());
            services.TryAddScoped<NhAssistantMcpConnectionPlanner>();
            services.TryAddScoped<NhAssistantMcpAdministration>();
            // MCP servers, their tools and agent assignments for the application's own code (LS28).
            services.TryAddScoped<NhAssistantMcpServerService>();
            services.TryAddScoped<INhAssistantMcpServers>(provider => provider.GetRequiredService<NhAssistantMcpServerService>());
            services.Replace(ServiceDescriptor.Scoped<INhAssistantMcpToolSource, NhAssistantMcpToolSource>());
            // MCP servers set up as readers turn files into text with the same consent and credential
            // rules as the turn's MCP tools.
            services.TryAddScoped<NhAssistantMcpToolSource>();
            services.Replace(ServiceDescriptor.Scoped<INhAssistantMcpFileReader, NhAssistantMcpFileReader>());

            // Live updates through a SignalR hub, invitation links protected with Data Protection and
            // Web Push sent directly after a turn; the core library keeps no-op defaults.
            services.AddSignalR();
            services.Replace(ServiceDescriptor.Singleton<INhAssistantLiveUpdateTransport, NhAssistantSignalRLiveUpdateTransport>());
            // Hub connections end with their session, not only when their token expires.
            services.TryAddSingleton<NewHeap.Platform.AspNet.Common.Authentication.NhHubSessions>();
            // The NewHeap bearer setup reads the query token for the hub at its configured path (LS27).
            services.TryAddEnumerable(ServiceDescriptor.Singleton<NewHeap.Platform.AspNet.Common.Authentication.INhLibraryHubPath, NhAssistantHubPath>());
            services.TryAddSingleton<INhAssistantShareTokenProtector, NhAssistantShareTokenProtector>();
            // The text a reading tool made of a file is kept per conversation, protected with Data
            // Protection, and removed once it expired (D32).
            services.TryAddSingleton<INhAssistantReaderTextProtector, NhAssistantReaderTextProtector>();
            services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, NhAssistantReaderTextMaintenance>());
            services.Replace(ServiceDescriptor.Scoped<INhAssistantNotifier, NhAssistantWebPushNotifier>());
            // Live updates and notifications rebuild their recipients with the application's principal
            // factory, as headless runs do, to check the agent's policy at send time.
            services.Replace(ServiceDescriptor.Scoped<INhAssistantRecipientRules, NhAssistantPrincipalRecipientRules>());
            // One content-free warning per person and hour when the factory rebuilds nobody for them (FB89).
            services.TryAddSingleton<NhAssistantUnrebuiltRecipientWarnings>();
            services.AddHttpClient(NhAssistantWebPushNotifier.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
                {
                    // A push service answers directly; following a redirect would post elsewhere.
                    AllowAutoRedirect = false,
                    UseCookies = false
                });
            services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, NhAssistantStartupValidator>());
            // Approvals are presented in every supported UI culture of the application.
            services.Replace(ServiceDescriptor.Singleton<Runtime.INhAssistantPresentationCultures, NhAssistantRequestPresentationCultures>());

            // Agent runs: triggers, headless runs as background operations, approval decisions,
            // subject access to the operations and the maintenance job.
            services.TryAddScoped<NhAssistantAgentTurnFactory>();
            services.TryAddScoped<NhAssistantAgentTriggers>();
            services.TryAddScoped<INhAssistantAgentTriggers>(provider => provider.GetRequiredService<NhAssistantAgentTriggers>());
            // The run or the waiting input of a trigger event, for the application (LS13).
            services.TryAddScoped<INhAssistantAgentRunLookup, NhAssistantAgentRunLookup>();
            services.TryAddScoped<NhAssistantHandOffService>();
            services.TryAddScoped<NhAssistantEvaluationService>();
            services.TryAddScoped<NhAssistantReplayService>();
            services.TryAddScoped<INhAssistantHandOffs>(provider => provider.GetRequiredService<NhAssistantHandOffService>());
            services.TryAddScoped<NhAssistantApproverCheck>();
            services.TryAddScoped<NhAssistantManualStarts>();
            services.TryAddScoped<NhAssistantObjectAgents>();
            services.TryAddScoped<NhAssistantRunHistory>();
            services.TryAddScoped<NhAssistantAccounts>();
            services.TryAddScoped<NhAssistantAgentGroups>();
            services.TryAddScoped<INhAssistantAgentGroups>(provider => provider.GetRequiredService<NhAssistantAgentGroups>());
            services.TryAddScoped<NhAssistantAgentBoards>();
            services.TryAddScoped<NhAssistantInboxVisits>();
            // A person's alerts (FB87): the list, the badge's counts, read and dismiss.
            services.TryAddScoped<NhAssistantAlertList>();
            // The administration of alert kinds (FB87 phase 2): settings within the code's bounds, and numbers.
            services.TryAddScoped<NhAssistantAdminAlertKinds>();
            services.TryAddScoped<NhAssistantSystemApprovers>();
            services.TryAddSingleton<NhAssistantSystemRoleCache>();
            services.TryAddScoped<NhAssistantAgentWorkWatchers>();
            services.TryAddScoped<NhAssistantProposalDecisions>();
            // AO-3: a proposal a live switch approved executes as after a person's approval.
            services.TryAddScoped<Governance.INhAssistantApprovedProposalQueue, NhAssistantApprovedProposalQueue>();
            services.TryAddScoped<NhAssistantBulkDecisions>();
            // The same decision for the application's own channels, such as a messaging reply.
            services.TryAddScoped<INhAssistantProposalDecisionService, NhAssistantProposalDecisionService>();
            // An administrator's last resort for a proposal nobody can decide.
            services.TryAddScoped<INhAssistantProposalWithdrawal, NhAssistantProposalWithdrawal>();
            // Who may approve under a policy or a proposal's policy copy, for the application's code (FB20).
            services.TryAddScoped<INhAssistantApproverDirectory, NhAssistantApproverDirectory>();
            // A deferred proposal the application records for a person without a run (FB21).
            services.TryAddScoped<INhAssistantProposals, NhAssistantProposals>();
            // A person's turns in their chat for the application's own channels, without their request (LS19).
            services.TryAddScoped<INhAssistantConversationTurns, NhAssistantConversationTurns>();
            // EC-4: what the conversations those turns reached get, for the application's delivery handlers.
            services.TryAddScoped<NhAssistantConversationDeliveries>();
            services.TryAddScoped<Runtime.INhAssistantConversationDeliveryQueue>(provider => provider.GetRequiredService<NhAssistantConversationDeliveries>());
            // Creating, reading and stopping a person's chat for the same channels (FB5).
            services.TryAddScoped<INhAssistantConversations, NhAssistantConversations>();
            // The person of the turn, for the application's tools, policies and turn context providers.
            services.TryAddSingleton<INhAiTurnPerson, NewHeap.Platform.AI.AspNet.NhAiAspNetTurnPerson>();
            // What a person's inbox lists, counted per status for the application's digests (LS14).
            services.TryAddScoped<INhAssistantProposalCounts, NhAssistantProposalCounts>();
            services.TryAddScoped<NhAssistantProposalFeedbackService>();
            // FB82: the administrators' view per kind of action with its candidates.
            services.TryAddScoped<NhAssistantProposalKindReport>();
            services.TryAddScoped<INhAssistantSubjectWork, NhAssistantSubjectWork>();
            services.TryAddScoped<NhAssistantProposalReads>();
            services.TryAddScoped<NhAssistantProposalExecution>();
            // Proposals of tools the application executes: the hand-off, the application's reports and
            // the report deadline.
            services.TryAddScoped<NhAssistantApplicationExecutions>();
            services.TryAddScoped<INhAssistantProposalExecutionReports>(provider => provider.GetRequiredService<NhAssistantApplicationExecutions>());
            // AO-20: a proposal's status by id for the application's own flows, without a person.
            services.TryAddScoped<INhAssistantProposalStatus, NhAssistantProposalStatusReader>();
            // A person's inline approval of a tool declared with AlsoInline is handed off the same way (LS17).
            services.TryAddScoped<Runs.INhAssistantInlineHandOffs>(provider => provider.GetRequiredService<NhAssistantApplicationExecutions>());
            // The report of such an approval continues the person's chat with ContinueChatAfterReport (FB61).
            services.TryAddSingleton<NhAssistantChatFollowUps>();
            services.TryAddScoped<INhAiProposalPrecondition, NhAssistantSubjectVersionPrecondition>();
            services.TryAddScoped<Runs.INhAssistantInlineRunWaker, NhAssistantInlineRunWaker>();
            services.TryAddScoped<NhAssistantRunCancellation>();
            services.TryAddScoped<NhAssistantRunEnding>();
            // A completed request posts its answer where it was asked (FB29).
            services.TryAddScoped<NhAssistantRequestAnswers>();
            services.TryAddScoped<NhAssistantServiceAccountBinding>();
            services.TryAddScoped<INhAssistantLentToolsCheck>(provider => provider.GetRequiredService<NhAssistantServiceAccountBinding>());
            services.TryAddScoped<NhAssistantAgentRightsGate>();
            services.TryAddScoped<INhAssistantAgentRightsGate>(provider => provider.GetRequiredService<NhAssistantAgentRightsGate>());
            services.TryAddScoped<NhAssistantAgentControl>();
            services.TryAddScoped<INhAssistantAgentControl>(provider => provider.GetRequiredService<NhAssistantAgentControl>());
            // FB82: an administrator's switches that let one agent run a tool without approval.
            // AO-19: a switch stays above off only for a person who could approve a proposal of its tool.
            services.TryAddScoped<NhAssistantWithoutApprovalApprovers>();
            services.TryAddScoped<NhAssistantWithoutApprovalService>();
            services.TryAddScoped<INhAssistantWithoutApprovalSwitches>(provider => provider.GetRequiredService<NhAssistantWithoutApprovalService>());
            // AO-5: what ran without approval across agents, for the view "Ran on its own" (AO-12).
            services.TryAddScoped<INhAssistantWithoutApprovalReport, NhAssistantWithoutApprovalReportService>();
            // AO-12: what starts the agents when across agents, for the view "Schedule".
            services.TryAddScoped<INhAssistantScheduleReport, NhAssistantScheduleReportService>();
            // FB87-9: an administrator's switches that let one agent's model raise alerts of one kind.
            services.TryAddScoped<INhAssistantAlertModelSwitches, NhAssistantAlertModelSwitchService>();
            services.TryAddScoped<INhAiSubjectRetention, NhAssistantSubjectRetention>();
            services.TryAddScoped<NhAssistantScheduledTriggerJob>();
            // The recurring jobs of schedules in code; a host with RunSchedules false adds none (LS11).
            services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, NhAssistantScheduleRegistration>());

            // The whole application as a subject, for agents that work on it: app-wide, or per
            // division when the application lists its divisions.
            services.TryAddEnumerable(ServiceDescriptor.Scoped<INhAiSubjectAccessResolver, NhAssistantSystemSubjectResolver>());
            state.AddSubjectType(NhAssistantSystemSubjectType.CreateOptions(typeof(NhAssistantSystemSubjectResolver)));

            // Run configuration as data: the administration service, the recurring jobs of data
            // schedules and the background refresh of the snapshot.
            services.TryAddScoped<NhAssistantAgentConfiguration>();
            services.TryAddScoped<INhAssistantAgentConfiguration>(provider => provider.GetRequiredService<NhAssistantAgentConfiguration>());
            // Webhook triggers as data (AO-10): their secrets, protected and given out once, and the
            // endpoint's checks of their calls.
            services.TryAddSingleton<NhAssistantWebhookSecretFactory>();
            services.TryAddScoped<INhAssistantWebhookTriggerSecrets, NhAssistantWebhookTriggerSecrets>();
            services.TryAddScoped<NhAssistantDataWebhookReceiver>();
            // AO-9: subject sets composed in the administration over the gateway resources code declares,
            // read with the agent's own delegated gateway reads at every tick.
            services.TryAddScoped<NhAssistantSubjectSets>();
            services.TryAddScoped<INhAssistantSubjectSets>(provider => provider.GetRequiredService<NhAssistantSubjectSets>());
            services.TryAddScoped<INhAssistantDataSubjectSetReader, NhAssistantGatewaySubjectSetReader>();
            services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, NhAssistantGatewaySubjectSourceCheck>());
            NhAiAspNetStartupChecks.Register(services);
            // Hand-offs as data within UseHandOffsAsData and the shadow variants of an agent.
            services.TryAddScoped<NhAssistantDataHandOffs>();
            services.TryAddScoped<INhAssistantDataHandOffs>(provider => provider.GetRequiredService<NhAssistantDataHandOffs>());
            services.TryAddScoped<NhAssistantShadowVariants>();
            // Agent definitions changed from code and agents read as they are in effect (LS23, LS24).
            services.TryAddScoped<NhAssistantAgentDefinitions>();
            services.TryAddScoped<INhAssistantAgentDefinitions>(provider => provider.GetRequiredService<NhAssistantAgentDefinitions>());
            services.TryAddScoped<NhAssistantAgentDirectory>();
            services.TryAddScoped<INhAssistantAgentDirectory>(provider => provider.GetRequiredService<NhAssistantAgentDirectory>());
            // Agent packages: export, preview, import and unlink, and the links the administration shows.
            services.TryAddScoped<NhAssistantAgentPackageLinks>();
            services.TryAddScoped<NhAssistantAgentPackageService>();
            services.TryAddScoped<INhAssistantAgentPackages>(provider => provider.GetRequiredService<NhAssistantAgentPackageService>());
            // Which data skills and agents name a text asset of the application (LS30).
            services.TryAddScoped<INhAssistantInstructionAssetUsage, NhAssistantInstructionAssetUsageService>();
            services.TryAddSingleton<NhAssistantDataScheduleSync>();
            services.TryAddEnumerable(ServiceDescriptor.Singleton<INhAssistantRunSnapshotListener, NhAssistantDataScheduleSync>(
                provider => provider.GetRequiredService<NhAssistantDataScheduleSync>()));
            services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, NhAssistantRunConfigurationRefresh>());
            services.TryAddEnumerable(ServiceDescriptor.Scoped<
                NewHeap.Platform.AspNet.Common.Services.BackgroundOperations.INhBackgroundOperationAccess,
                NhAssistantBackgroundOperationAccess>());
            // The run maintenance: one instance runs every MaintenanceInterval and serves a pass on
            // demand through INhAssistantMaintenance, for tests and operator tools.
            services.TryAddSingleton<NhAssistantRunMaintenance>();
            services.TryAddEnumerable(ServiceDescriptor.Singleton<IHostedService, NhAssistantRunMaintenance>(
                provider => provider.GetRequiredService<NhAssistantRunMaintenance>()));
            services.TryAddSingleton<INhAssistantMaintenance>(provider => provider.GetRequiredService<NhAssistantRunMaintenance>());

            // Consultations: the generated consult and request tools of every AllowConsultation.
            services.TryAddScoped<NhAssistantConsultationToolHandler>();
            services.TryAddEnumerable(ServiceDescriptor.Singleton<INhAiToolCatalog, NhAssistantConsultationToolCatalog>());
            // They act for a person: an agent turn uses them only with a delegating initiator's rights.
            services.TryAddEnumerable(ServiceDescriptor.Singleton<INhAiPersonRightsTools, NhAssistantConsultationPersonRightsTools>());
        }

        configure(new NhAssistantBuilder(services, state));
        if (state.ConsultationsAsData is not null)
        {
            AddDataConsultations(services);
        }

        return services;
    }

    /// <summary>
    /// Consultations defined as data: their catalog, which follows every snapshot, and the tool names
    /// it may not take. Their tools act for a person like those in code
    /// (<see cref="NhAssistantConsultationPersonRightsTools"/> names them by their prefixes).
    /// </summary>
    private static void AddDataConsultations(IServiceCollection services)
    {
        services.TryAddSingleton<NhAssistantDataConsultationToolCatalog>();
        services.TryAddEnumerable(ServiceDescriptor.Singleton<INhAiToolCatalog, NhAssistantDataConsultationToolCatalog>(
            provider => provider.GetRequiredService<NhAssistantDataConsultationToolCatalog>()));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<INhAiChangingToolCatalog, NhAssistantDataConsultationToolCatalog>(
            provider => provider.GetRequiredService<NhAssistantDataConsultationToolCatalog>()));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<INhAssistantRunSnapshotListener, NhAssistantDataConsultationToolCatalog>(
            provider => provider.GetRequiredService<NhAssistantDataConsultationToolCatalog>()));
        services.TryAddSingleton<INhAssistantReservedToolNames, NhAssistantReservedToolNames>();
    }
}

/// <summary>
/// Evaluates the agent and access policies for the current user.
/// </summary>
internal sealed class NhAssistantAgentAccess(
    NhAssistantAgentCatalog catalog,
    IAuthorizationService authorizationService,
    NhAssistantRegistrationState state,
    IOptionsMonitor<NhAssistantOptions> options)
{
    public async Task<bool> CanAdministerAsync(System.Security.Claims.ClaimsPrincipal user)
    {
        var policy = NhAssistantEndpointOptions.ResolveAdminPolicy(state, options.CurrentValue);
        return (await authorizationService.AuthorizeAsync(user, policy)).Succeeded;
    }

    public async Task<IReadOnlyList<NhAssistantAgentDefinition>> GetVisibleAgentsAsync(
        System.Security.Claims.ClaimsPrincipal user,
        CancellationToken cancellationToken)
    {
        var visible = await GetVisibleAsync(user, cancellationToken);
        return visible.Select(agent => agent.Definition).ToArray();
    }

    /// <summary>
    /// The agents offered in the chat whose policy <paramref name="user"/> satisfies, as they are in
    /// effect, so their classification and profile decide what people may attach (FB24).
    /// </summary>
    public async Task<IReadOnlyList<NhAssistantAgent>> GetVisibleAsync(
        System.Security.Claims.ClaimsPrincipal user,
        CancellationToken cancellationToken)
    {
        var visible = new List<NhAssistantAgent>();
        foreach (var agent in await catalog.ListAsync(includeDisabled: false, cancellationToken))
        {
            if (agent.OfferedInChat && await CanUseAsync(user, agent.Definition))
            {
                visible.Add(agent);
            }
        }
        return visible;
    }

    public async Task<bool> CanUseAsync(
        System.Security.Claims.ClaimsPrincipal user,
        NhAssistantAgentDefinition agent)
    {
        return agent.RequiredPolicy is null
            || (await authorizationService.AuthorizeAsync(user, agent.RequiredPolicy)).Succeeded;
    }
}

/// <summary>
/// Fails host start when the assistant registration is incomplete: missing ASP.NET AI integration,
/// managers replaced after the assistant, unknown policies or profiles, a profile in use that permits
/// the execution region neither itself nor through a fallback, or invalid agents. It logs a warning for
/// an agent or skill in code whose data classification no profile of its chain permits, for one
/// whose instructions leave no room for its retrieval budget, and for a configured limit of agent work
/// that does not take effect as it reads (AO-14).
/// </summary>
internal sealed class NhAssistantStartupValidator(
    IServiceScopeFactory scopeFactory,
    NhAssistantRegistrationState state,
    NhAssistantAgentRegistry registry,
    IAuthorizationPolicyProvider policyProvider,
    INhAiModelProfileRegistry profiles,
    IOptions<NhAssistantOptions> options,
    ILogger<NhAssistantStartupValidator> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var provider = scope.ServiceProvider;
        if (provider.GetService<INhAiAuthenticatedInvocationContextResolver>() is null)
        {
            throw new InvalidOperationException(
                "The assistant requires AddNewHeapPlatformAIAspNet. Register it before AddNewHeapAssistant.");
        }
        if (provider.GetService<INhAiToolInvocationGate>() is not NhAssistantInvocationGate)
        {
            throw new InvalidOperationException(
                "The assistant must wrap the ASP.NET AI invocation gate. Call AddNewHeapAssistant after AddNewHeapPlatformAIAspNet and do not replace the gate afterwards.");
        }
        if (provider.GetService<INhAiBudgetManager>() is not NhAssistantBudgetManager
            || provider.GetService<INhAiIdempotencyManager>() is not NhAssistantIdempotencyManager
            || provider.GetService<INhAiApprovalEvidenceProvider>() is not NhAssistantApprovalEvidenceProvider)
        {
            throw new InvalidOperationException(
                "The assistant budget, idempotency or approval-evidence manager was replaced. Call AddNewHeapAssistant after the application's own AI registrations.");
        }
        if (provider.GetService<INhAiWithoutApprovalSwitches>() is not NewHeap.Platform.AI.Chat.Governance.NhAssistantWithoutApprovalSwitches)
        {
            // FB82: running a tool without approval is decided only by the assistant's switches, which
            // administrators change as audited data.
            throw new InvalidOperationException(
                "The assistant's switches for running tools without approval were replaced. Do not register another INhAiWithoutApprovalSwitches.");
        }
        if (state.ApplicationBudgetInTurns
            && !NhAssistantBudgetManager.IsApplicationManager(
                provider.GetRequiredKeyedService<INhAiBudgetManager>(NhAssistantFallbacks.ServiceKey)))
        {
            // Every call of every turn would be refused.
            throw new InvalidOperationException(
                "UseApplicationBudgetInTurns needs a budget manager of the application. Register one before AddNewHeapAssistant, "
                + "for example AddNewHeapPlatformAI(ai => ai.UseBudgetManager<TManager>()) or ai.UseInMemoryBudget(...).");
        }

        // AO-24: the application's sources of the setting of running without approval name themselves where they lowered it.
        NhAssistantWithoutApprovalLayers.Validate(provider.GetServices<INhAssistantWithoutApprovalModeSource>());
        // Invalid push keys or limits fail here instead of at the first notification.
        options.Value.Push.Validate();
        // FB87-4: a time zone for alerts the host does not know fails here instead of at the first digest.
        options.Value.Alerts.Validate();
        foreach (var channel in provider.GetServices<INhAssistantAlertChannel>())
        {
            if (!Alerts.NhAssistantAlertDispatcher.IsValidChannelId(channel.Id))
            {
                throw new InvalidOperationException(
                    $"Alert channel {channel.GetType().Name} needs a dash-case Id of at most 32 characters other than web-push and in-app.");
            }
        }
        // EC-4: deliveries to the application's channels are background operations of the assistant.
        if (provider.GetService<Runtime.NhAssistantConversationDeliverySwitch>() is not null
            && (provider.GetService<NewHeap.Platform.AspNet.Common.Services.BackgroundOperations.NhBackgroundOperationRegistry>() is not { } operationTypes
                || !operationTypes.TryGetForOperationType(NhAssistantAgentRunOperationTypes.ConversationDelivery, out _)))
        {
            throw new InvalidOperationException(
                "A conversation delivery handler (AddConversationDeliveryHandler) needs background operations. Call AddAssistantAgentRuns inside WithBackgroundOperations.");
        }
        var forwardedTokenLifetime = options.Value.Mcp.ForwardedTokenLifetime;
        if (forwardedTokenLifetime <= TimeSpan.Zero || forwardedTokenLifetime > NhAiMcpDelegatedTokenDefaults.MaxLifetime)
        {
            throw new InvalidOperationException(
                "NewHeap:AI:Assistant:Mcp:ForwardedTokenLifetime must be longer than zero and at most 5 minutes.");
        }
        // The bounds of MCP requests fail here instead of at the first request.
        options.Value.Mcp.Validate();
        // AO-6: compositions, rule script ceilings and the packages' own limits must fit ConfigureLimits.
        NhAssistantLimitChecks.Validate(state, provider.GetServices<INhAssistantLimitCheck>());
        // AO-14: a configured limit below today's value, above the ceiling of code or cut by the stored
        // arguments is no reason to stop the host, but the operator who set it is told what is in effect.
        NhAssistantLimitChecks.LogConfigurationWarnings(state.LimitOptions, options.Value.Limits, logger);
        // The consultation chain across applications names this application (FB28).
        provider.GetRequiredService<NhAssistantMcpChains>().Validate(
            provider.GetRequiredService<NhAssistantMcpContextBindings>().IncludeChain);
        // Loopback MCP servers are for development and test hosts, never for Production (LS29).
        var environment = scope.ServiceProvider.GetService<IHostEnvironment>();
        if (options.Value.Mcp.AllowLoopback && environment?.IsProduction() == true)
        {
            throw new InvalidOperationException(
                "NewHeap:AI:Assistant:Mcp:AllowLoopback is for development and test hosts; turn it off in Production.");
        }
        // AO-25: the public address of the assistant's endpoints is https, or http on a loopback host outside Production.
        NhAssistantPublicAddresses.Validate(options.Value.PublicBaseUrl, allowLoopbackHttp: environment?.IsProduction() != true);
        // Invalid OAuth URLs or limits fail here instead of at the first authorization. The redirect
        // URI and return origins may be http on loopback where MCP servers may use loopback.
        options.Value.Mcp.OAuth.Validate(
            NhAssistantMcpHostGuard.AllowsLoopbackIn(environment, options.Value.Mcp));

        var accessPolicy = NhAssistantEndpointOptions.ResolveAccessPolicy(state, options.Value);
        if (await policyProvider.GetPolicyAsync(accessPolicy) is null)
        {
            throw new InvalidOperationException(
                $"The assistant access policy '{accessPolicy}' is not registered.");
        }

        var adminPolicy = NhAssistantEndpointOptions.ResolveAdminPolicy(state, options.Value);
        if (await policyProvider.GetPolicyAsync(adminPolicy) is null)
        {
            throw new InvalidOperationException(
                $"The assistant admin policy '{adminPolicy}' is not registered. Register it or call UseAdminPolicy.");
        }

        if (state.AgentRightsPolicy is { } agentRightsPolicy && await policyProvider.GetPolicyAsync(agentRightsPolicy) is null)
        {
            throw new InvalidOperationException(
                $"The agent rights policy '{agentRightsPolicy}' (UseAgentRightsPolicy) is not registered.");
        }

        foreach (var (kind, systemPolicy) in new[] { ("read", state.SystemReadPolicy), ("approve", state.SystemApprovePolicy) })
        {
            if (systemPolicy is not null && await policyProvider.GetPolicyAsync(systemPolicy) is null)
            {
                throw new InvalidOperationException(
                    $"The {kind} policy '{systemPolicy}' of the whole application (UseSystemSubject) is not registered.");
            }
        }
        // UseSingleTenant: the AI ASP.NET integration projects that tenant or none.
        NhAssistantSingleTenantChecks.Validate(state, provider.GetService<NhAiAspNetRegistrationState>());
        // ExecuteInApplication: approved proposals of such a tool go to the application's executor.
        if (state.ApplicationExecutions.Count > 0 && provider.GetService<INhAssistantProposalExecutor>() is null)
        {
            throw new InvalidOperationException(
                $"Tool '{state.ApplicationExecutions.Keys.Order(StringComparer.Ordinal).First()}' is executed by the application (ExecuteInApplication), "
                + "but no executor is registered. Register one with UseProposalExecutor<TExecutor>().");
        }
        // UseRuleScriptsAsData: rule scripts run on the script engine of NewHeap.Platform.AI.Scripting.
        if (state.RuleScriptsAsData is not null && provider.GetService<INhAssistantRuleScriptEngine>() is null)
        {
            throw new InvalidOperationException(
                "UseRuleScriptsAsData needs the script engine of NewHeap.Platform.AI.Scripting; call AddNewHeapPlatformAIScripting().");
        }

        await registry.ValidateAsync(
            profiles,
            async policy => await policyProvider.GetPolicyAsync(policy) is not null,
            cancellationToken);

        state.ValidateAgentRuns();
        // One resolver per subject type, no type in the platform's nh- prefix, and every configured
        // subject type with its resolver.
        NewHeap.Platform.AI.Chat.Runs.NhAssistantSubjectAccessService.Validate(
            provider.GetServices<INhAiSubjectAccessResolver>().ToArray(),
            state);
        await ValidateWorksOnAsync(provider);
        // UseChannelThreads: agents that keep threads and never lend the sender's rights (EC-2).
        state.ChannelThreads?.Validate(
            state.CodeAgentRuns,
            provider.GetRequiredService<NewHeap.Platform.AI.Chat.Runs.NhAssistantSubjectAccessService>().IsKnownType);
        var sourceIds = provider.GetServices<INhAiContextSource>()
            .Select(source => source.Descriptor.Id)
            .ToHashSet(StringComparer.Ordinal);
        foreach (var context in state.AgentContexts.Values.Where(context => context.RetrievedContext is not null))
        {
            foreach (var sourceId in context.RetrievedContext!.Sources.Where(sourceId => !sourceIds.Contains(sourceId)))
            {
                throw new InvalidOperationException(
                    $"Agent '{context.AgentId}' retrieves context from source '{sourceId}', which is not registered with AddContextSource.");
            }
        }
        foreach (var (agentId, runOptions) in state.CodeAgentRuns)
        {
            // A skill's own profile does what the agent's does; triage only needs chat.
            foreach (var skill in runOptions.Skills.Values.Where(skill => skill.ProfileName is not null))
            {
                if (!profiles.TryGet(skill.ProfileName!, out var profile)
                    || (profile.Capabilities & (NhAiModelCapability.Chat | NhAiModelCapability.FunctionCalling | NhAiModelCapability.Streaming))
                        != (NhAiModelCapability.Chat | NhAiModelCapability.FunctionCalling | NhAiModelCapability.Streaming))
                {
                    throw new InvalidOperationException(
                        $"Skill '{skill.Id}' of agent '{agentId}' references chat profile '{skill.ProfileName}', which is not registered with chat, function calling and streaming.");
                }
            }
            if (runOptions.TriageProfileName is { } triage
                && (!profiles.TryGet(triage, out var triageProfile) || (triageProfile.Capabilities & NhAiModelCapability.Chat) == 0))
            {
                throw new InvalidOperationException(
                    $"The triage of agent '{agentId}' references chat profile '{triage}', which is not registered with chat.");
            }
            if (runOptions.TriageProfileName is not null && runOptions.Skills.Count == 0)
            {
                throw new InvalidOperationException($"Agent '{agentId}' has a triage but no skills.");
            }
            if (runOptions.ActWithAccountableRights && runOptions.Accountability == NhAiAgentAccountability.Agent)
            {
                throw new InvalidOperationException(
                    $"Agent '{agentId}' acts with the rights of whom it answers to but answers to itself; choose an accountable person or technical account.");
            }
            if (runOptions.AllowGatewayReads)
            {
                // Gateway reads use a person's rights: the agent must answer to one, and the host must
                // be able to issue that person's delegated read credential.
                if (runOptions.Accountability == NhAiAgentAccountability.Agent)
                {
                    throw new InvalidOperationException(
                        $"Agent '{agentId}' allows gateway reads but answers to itself; choose an accountable person or technical account.");
                }
                if (provider.GetService<INhAiDelegatedReadCredentialIssuer>() is null)
                {
                    throw new InvalidOperationException(
                        $"Agent '{agentId}' allows gateway reads, but no delegated read issuer is registered. Call AddNewHeapPlatformAIDelegatedReads.");
                }
                if (!provider.GetServices<INhAiDelegatedReadSurface>().Any())
                {
                    throw new InvalidOperationException(
                        $"Agent '{agentId}' allows gateway reads, but no API bridge gateway is registered. Call EnableGateway on AddNewHeapPlatformAIMvcBridge.");
                }
            }
        }
        // Every profile in use must run in the execution region, itself or through a fallback: without
        // one, every model call of its agent would be refused and no retry would change that.
        NhAssistantRegionChecks.Validate(state, profiles);
        // A classification that no profile of the chain permits is no reason to stop the host: the
        // profiles may change without a deploy of the agent. The model calls fail until then.
        NhAssistantClassificationChecks.LogCodeWarnings(state, profiles, logger);
        // Instructions without room for their retrieval budget are no reason to stop the host either:
        // the turns keep the passages that fit.
        NhAssistantRetrievalChecks.LogCodeWarnings(state, logger);
        // A chat-only agent never runs, so it needs no background operations (FB8).
        if (state.CodeAgentRuns.Values.Any(run => !run.ChatOnly))
        {
            var subjectTypes = provider.GetRequiredService<NewHeap.Platform.AI.Chat.Runs.NhAssistantSubjectAccessService>();
            // The platform's own whole application serves schedules without subjects; every other
            // trigger works on the application's objects.
            var applicationTypes = subjectTypes.SubjectTypes.Count(type => !NhAiSubjectRef.IsReservedType(type));
            if (NeedsBackgroundOperations(applicationTypes))
            {
                var operations = provider.GetService<NewHeap.Platform.AspNet.Common.Services.BackgroundOperations.NhBackgroundOperationRegistry>();
                if (operations is null
                    || !operations.TryGetForOperationType(NhAssistantAgentRunOperationTypes.Run, out _)
                    || !operations.TryGetForOperationType(NhAssistantAgentRunOperationTypes.ExecuteProposal, out _)
                    || !operations.TryGetForOperationType(NhAssistantAgentRunOperationTypes.ExecuteProposalOnce, out _))
                {
                    throw new InvalidOperationException(
                        "Agents configured with ConfigureAgent need background operations. Call AddAssistantAgentRuns inside WithBackgroundOperations.");
                }
            }

            foreach (var trigger in state.CodeTriggers.Values.Where(trigger => !trigger.IsSystemSchedule))
            {
                if (applicationTypes == 0)
                {
                    throw new InvalidOperationException(
                        $"Trigger '{trigger.Id}' needs a subject access resolver. Register one with AddSubjectType.");
                }
            }

            await ValidateConsultationsAsync(provider, subjectTypes);
        }
    }

    /// <summary>
    /// Whether an agent in code can run, which takes background operations: a run of the agent
    /// (<see cref="NhAssistantAgentRunOperationTypes.Run"/>) for a start by hand on an object's page, a
    /// person's message in its thread, a trigger, a schedule or a hand-off, and the execution of an
    /// approved proposal in its thread, also one a consultation left there
    /// (<see cref="NhAssistantAgentRunOperationTypes.ExecuteProposal"/>,
    /// <see cref="NhAssistantAgentRunOperationTypes.ExecuteProposalOnce"/>). Every one of them works on a
    /// subject the agent works on. An agent that works on nothing the host registers never runs: a
    /// chat-only agent, and an agent that works on all object types, as one that does not say does, on a
    /// host that registers none and without the whole application. Its chat settings, such as questions
    /// and a plan, work in people's chats, which answer, decide and continue in their own requests.
    /// </summary>
    /// <param name="applicationTypes">How many object types of the application the host registers.</param>
    private bool NeedsBackgroundOperations(int applicationTypes)
    {
        if (state.CodeTriggers.Count > 0)
        {
            return true;
        }

        return state.CodeAgentRuns.Values.Any(run => !run.ChatOnly
            && (run.WorksOn.Application
                || run.WorksOn.SubjectTypes.Count > 0
                || (run.WorksOn.AllSubjects && applicationTypes > 0)));
    }

    /// <summary>
    /// What agents in code work on names registered application types and policies, and works per
    /// division only when the application lists its divisions; triggers and trigger events that name
    /// their subject type up front name a registered one, and every policy listed for administrators
    /// is registered.
    /// </summary>
    private async Task ValidateWorksOnAsync(IServiceProvider provider)
    {
        var subjectTypes = provider.GetRequiredService<NewHeap.Platform.AI.Chat.Runs.NhAssistantSubjectAccessService>();
        var divisionsListed = provider.GetRequiredService<NhAssistantWorksOnRule>().DivisionsListed;
        foreach (var (agentId, runOptions) in state.CodeAgentRuns)
        {
            // Per division needs the divisions the application lists; without them everything runs
            // app-wide.
            if (runOptions.WorksOn.PerDivision && !divisionsListed)
            {
                throw new InvalidOperationException(
                    $"Agent '{agentId}' works per division, but the application lists no divisions. Use NewHeap Identity or register a division directory with AddNewHeapDivisionDirectory, or let the agent work app-wide.");
            }

            foreach (var subjectType in runOptions.WorksOn.SubjectTypes.Where(type => !subjectTypes.IsKnownType(type)))
            {
                throw new InvalidOperationException(
                    $"Agent '{agentId}' works on '{subjectType}', which has no subject access resolver. Register one with AddSubjectType.");
            }

            foreach (var subjectType in runOptions.ChatsAbout.Where(type => !subjectTypes.IsKnownType(type)))
            {
                throw new InvalidOperationException(
                    $"Agent '{agentId}' chats about '{subjectType}', which has no subject access resolver. Register one with AddSubjectType.");
            }

            foreach (var policy in new[] { runOptions.WorksOn.RunPolicy, runOptions.WorksOn.ViewPolicy }.OfType<string>())
            {
                if (await policyProvider.GetPolicyAsync(policy) is null)
                {
                    throw new InvalidOperationException($"Agent '{agentId}' names policy '{policy}', which is not registered.");
                }
            }
        }

        foreach (var trigger in state.CodeTriggers.Values.Where(trigger => trigger.SubjectType is not null && !subjectTypes.IsKnownType(trigger.SubjectType)))
        {
            throw new InvalidOperationException(
                $"Trigger '{trigger.Id}' names subject type '{trigger.SubjectType}', which has no subject access resolver. Register one with AddSubjectType.");
        }

        foreach (var triggerEvent in state.TriggerEvents.Values.Where(item => item.SubjectType is not null && !subjectTypes.IsKnownType(item.SubjectType)))
        {
            throw new InvalidOperationException(
                $"Trigger event '{triggerEvent.Name}' names subject type '{triggerEvent.SubjectType}', which has no subject access resolver. Register one with AddSubjectType.");
        }

        foreach (var policy in state.AgentPolicies.Keys)
        {
            if (await policyProvider.GetPolicyAsync(policy) is null)
            {
                throw new InvalidOperationException($"The agent policy '{policy}' listed with AddAgentPolicy is not registered.");
            }
        }
    }

    /// <summary>
    /// Every consultation needs a resolver for its subject type and registered policies, and its
    /// generated catalog must attest that every tool runs through the shared invoker.
    /// </summary>
    private async Task ValidateConsultationsAsync(
        IServiceProvider provider,
        NewHeap.Platform.AI.Chat.Runs.NhAssistantSubjectAccessService subjectTypes)
    {
        var catalog = provider.GetServices<INhAiToolCatalog>().OfType<NhAssistantConsultationToolCatalog>().SingleOrDefault();
        if (catalog is null)
        {
            return;
        }

        foreach (var consultation in state.CodeAgentRuns.Values.SelectMany(run => run.Consultations))
        {
            if (!subjectTypes.IsKnownType(consultation.SubjectType))
            {
                throw new InvalidOperationException(
                    $"Agent '{consultation.AgentId}' allows consultation about '{consultation.SubjectType}', which has no subject access resolver. Register one with AddSubjectType.");
            }
        }

        foreach (var policy in catalog.Descriptors.SelectMany(descriptor => descriptor.AuthorizationPolicies).Distinct(StringComparer.Ordinal))
        {
            if (await policyProvider.GetPolicyAsync(policy) is null)
            {
                throw new InvalidOperationException($"The consultation policy '{policy}' is not registered.");
            }
        }

        NhAiToolCatalogAttestation.Validate(catalog, provider);
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        return Task.CompletedTask;
    }
}

internal static class NhAssistantEndpointOptions
{
    public static string ResolveAdminPolicy(NhAssistantRegistrationState state, NhAssistantOptions options)
    {
        return state.AdminPolicy
            ?? (string.IsNullOrWhiteSpace(options.AdminPolicy)
                ? NhAssistantOptions.DefaultAdminPolicy
                : options.AdminPolicy);
    }

    public static string ResolveAccessPolicy(NhAssistantRegistrationState state, NhAssistantOptions options)
    {
        return state.AccessPolicy
            ?? (string.IsNullOrWhiteSpace(options.AccessPolicy)
                ? NhAssistantOptions.DefaultAccessPolicy
                : options.AccessPolicy);
    }
}
