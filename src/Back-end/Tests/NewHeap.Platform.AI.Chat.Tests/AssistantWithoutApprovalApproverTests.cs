using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NewHeap.Platform.AI.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentBuilder;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Runtime;
using NewHeap.Platform.AI.Chat.Tests.Infrastructure;
using NewHeap.Platform.AI.Test;
using NewHeap.Platform.Common.Models;
using Xunit;

namespace NewHeap.Platform.AI.Chat.Tests;

/// <summary>
/// AO-19: a switch that lets an agent run a tool without approval goes to shadow, stays above off or goes live
/// only for a person who could approve a proposal of that tool themselves: who passes the tool's approve policies
/// and is not shut out by an approval policy of the agent's runs, here the policy of one of its skills, whose
/// approvers are all named by an authorization policy. Switching off and lowering from live to shadow stay open to
/// everyone, application code decides for itself, and the agent builder checks the person it acts for. The
/// administration's endpoint answers the refusal as 403 with a code of its own. On both relational providers,
/// since every switch is a stored version.
/// </summary>
public sealed class AssistantWithoutApprovalApproverTests(AssistantDatabaseFixture database) : IClassFixture<AssistantDatabaseFixture>
{
    private const string AgentId = "project-assistant";
    private const string FinancePolicy = "finance.approve";

    /// <summary>Passes the tool's approve policy and the finance approvers' policy.</summary>
    private const string Approver = "approver-1";

    /// <summary>Passes the tool's approve policy but not the finance approvers' policy of the agent's skill.</summary>
    private const string Manager = "manager-1";

    /// <summary>A person the platform rebuilds who passes neither.</summary>
    private const string Clerk = "clerk-1";

    /// <summary>An actor the platform knows as no person: application code, such as a deploy.</summary>
    private const string Job = "job-1";

    private static readonly string Tool = TestTaskToolCatalog.Complete.Id;

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_switch_rises_only_for_a_person_who_could_approve_the_tool_and_lowering_stays_open_to_everyone(
        AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider);

        // Neither the tool's approve policy nor, for the manager, the finance approvers of the agent's skill.
        var clerkShadow = await SwitchAsync(host, NhAssistantWithoutApprovalModes.Shadow, 0, Clerk);
        var managerShadow = await SwitchAsync(host, NhAssistantWithoutApprovalModes.Shadow, 0, Manager);
        // An agent never approves, so it never hands out an approval either.
        var agentShadow = await SwitchAsync(host, NhAssistantWithoutApprovalModes.Shadow, 0, "assistant-agent:" + AgentId);
        Assert.Equal(NhAssistantErrorCodes.WithoutApprovalNotApprover, NhAssistantResults.CodeOf(clerkShadow));
        Assert.Equal(NhAssistantErrorCodes.WithoutApprovalNotApprover, NhAssistantResults.CodeOf(managerShadow));
        Assert.Equal(NhAssistantErrorCodes.WithoutApprovalNotApprover, NhAssistantResults.CodeOf(agentShadow));
        Assert.Empty(await VersionsAsync(host));
        Assert.DoesNotContain(host.Business.Events, evt => evt.Kind == NhAssistantAuditEventKind.AdminAgentToolWithoutApprovalChanged);

        // The approver puts it in shadow and live.
        Assert.True((await SwitchAsync(host, NhAssistantWithoutApprovalModes.Shadow, 0, Approver)).Success);
        Assert.True((await SwitchAsync(host, NhAssistantWithoutApprovalModes.Live, 1, Approver)).Success);

        // A live switch only keeps who could approve: a new maximum is a version in their name.
        var clerkMaximum = await SwitchAsync(host, NhAssistantWithoutApprovalModes.Live, 2, Clerk, maxRunsPerDay: 5);
        Assert.Equal(NhAssistantErrorCodes.WithoutApprovalNotApprover, NhAssistantResults.CodeOf(clerkMaximum));

        // Lowering stays open: live to shadow and to off; raising again is refused once more.
        var lowered = await SwitchAsync(host, NhAssistantWithoutApprovalModes.Shadow, 2, Clerk);
        Assert.True(lowered.Success);
        Assert.Equal((NhAssistantWithoutApprovalModes.Shadow, 3, Clerk), (lowered.Data!.Mode, lowered.Data.Version, lowered.Data.ChangedBy));
        Assert.Equal(NhAssistantErrorCodes.WithoutApprovalNotApprover, NhAssistantResults.CodeOf(await SwitchAsync(host, NhAssistantWithoutApprovalModes.Live, 3, Clerk)));
        Assert.True((await SwitchAsync(host, NhAssistantWithoutApprovalModes.Off, 3, Clerk)).Success);
        Assert.Equal(NhAssistantErrorCodes.WithoutApprovalNotApprover, NhAssistantResults.CodeOf(await SwitchAsync(host, NhAssistantWithoutApprovalModes.Shadow, 4, Clerk)));

        // Application code decides for itself, as for the agent rights policy.
        Assert.True((await SwitchAsync(host, NhAssistantWithoutApprovalModes.Shadow, 4, Job)).Success);

        Assert.Equal(
            [(5, Job), (4, Clerk), (3, Clerk), (2, Approver), (1, Approver)],
            (await VersionsAsync(host)).Select(version => (version.Version, version.ChangedBy)));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task The_agent_builder_checks_the_person_it_acts_for_also_one_the_platform_cannot_rebuild(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider);

        var clerk = await BuilderSwitchAsync(host, Clerk, NhAssistantWithoutApprovalModes.Shadow, 0);
        // The person of a builder chat is a person: one the platform cannot rebuild is no application code.
        var unknown = await BuilderSwitchAsync(host, Job, NhAssistantWithoutApprovalModes.Shadow, 0);
        var approver = await BuilderSwitchAsync(host, Approver, NhAssistantWithoutApprovalModes.Shadow, 0);

        Assert.Equal(NhAssistantErrorCodes.WithoutApprovalNotApprover, CodeOf(clerk));
        Assert.Equal(NhAssistantErrorCodes.WithoutApprovalNotApprover, CodeOf(unknown));
        Assert.True(approver.Success);
        var version = Assert.Single(await VersionsAsync(host));
        Assert.Equal((NhAssistantWithoutApprovalModes.Shadow, Approver), (version.Mode, version.ChangedBy));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task The_administration_answers_403_with_its_own_code_to_an_administrator_who_could_not_approve_the_tool(
        AssistantTestProvider provider)
    {
        await using var app = await AssistantWebApplication.StartAsync(
            database,
            new NhAiScriptedChatClient(),
            configure: services =>
            {
                services.AddSingleton<TestTaskToolRecorder>();
                services.AddNewHeapPlatformAI(ai => ai.AddGeneratedToolCatalog<TestTaskToolCatalog>());
                services.AddAuthorizationBuilder().AddPolicy(TestProjectToolCatalog.ManagePolicy, IsOneOf(Approver));
            },
            assistantBuilder: assistant => assistant
                .ConfigureAgent(AgentId, agent => agent
                    .ServiceAccount("service-1")
                    .ActWithAccountableRights()),
            provider: provider);
        var route = $"/api/assistant/admin/agents/{AgentId}/tools/{Tool}/without-approval";
        using var clerk = app.CreateClient(Clerk, admin: true);
        using var approver = app.CreateClient(Approver, admin: true);

        // The request's own user is checked: the administration policy alone is not enough.
        using var refused = await clerk.PutAsync(route, ServerSentEventReader.Json(new { mode = "shadow", expectedVersion = 0 }));
        Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        Assert.Equal(NhAssistantErrorCodes.WithoutApprovalNotApprover, (await ReadJsonAsync(refused)).GetProperty("code").GetString());

        using var shadow = await approver.PutAsync(route, ServerSentEventReader.Json(new { mode = "shadow", expectedVersion = 0 }));
        using var live = await approver.PutAsync(route, ServerSentEventReader.Json(new { mode = "live", expectedVersion = 1 }));
        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (shadow.StatusCode, live.StatusCode));

        // Lowering is open to every administrator.
        using var lowered = await clerk.PutAsync(route, ServerSentEventReader.Json(new { mode = "off", expectedVersion = 2 }));
        Assert.Equal(HttpStatusCode.OK, lowered.StatusCode);
        Assert.Equal("off", (await ReadJsonAsync(lowered)).GetProperty("mode").GetString());
    }

    private static async Task<TaskResult<NhAssistantWithoutApprovalSwitchDto>> SwitchAsync(
        AssistantTestHost host,
        string mode,
        int expectedVersion,
        string actorId,
        int? maxRunsPerDay = null)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INhAssistantWithoutApprovalSwitches>().SetAsync(
            AgentId,
            Tool,
            new NhAssistantWithoutApprovalRequest(mode, expectedVersion) { MaxRunsPerDay = maxRunsPerDay },
            actorId);
    }

    /// <summary>
    /// The builder's <c>builder_set_switch</c> in a person's own chat with the agent builder.
    /// </summary>
    private static async Task<TaskResult<System.Text.Json.Nodes.JsonNode>> BuilderSwitchAsync(
        AssistantTestHost host,
        string person,
        string mode,
        int expectedVersion)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var handler = new NhAssistantAgentBuilderToolHandler(
            scope.ServiceProvider,
            scope.ServiceProvider.GetRequiredService<NhAssistantRegistrationState>(),
            Microsoft.Extensions.Logging.Abstractions.NullLogger<NhAssistantAgentBuilderToolHandler>.Instance);
        var tool = NhAssistantAgentBuilderTools.All.Single(item => item.Id == NhAssistantAgentBuilderTools.SetSwitch);
        using var turn = NhAssistantExecutionScope.EnterTurn(BuilderTurn(person));
        return await handler.HandleAsync(
            tool,
            JsonSerializer.SerializeToElement(new
            {
                agentId = AgentId,
                part = NhAssistantAgentBuilderTools.SwitchParts.ToolWithoutApproval,
                toolId = Tool,
                mode,
                expectedVersion
            }),
            new NhAiInvocationContext(person, "assistant", new Dictionary<string, string>()),
            CancellationToken.None);
    }

    private static NhAssistantTurnScope BuilderTurn(string person)
    {
        return new NhAssistantTurnScope
        {
            ConversationId = Guid.NewGuid(),
            TurnId = Guid.NewGuid(),
            Agent = AssistantTestData.Agent() with { Id = NhAssistantAgentBuilderIds.AgentId },
            OwnerActorId = person,
            AccountableOwnerId = person,
            ModelProfileName = "project-chat",
            PromptVersion = "1",
            PromptHash = new string('a', 64),
            Deadline = DateTimeOffset.UtcNow.AddMinutes(5),
            Limits = new NhAssistantLimits()
        };
    }

    private static async Task<IReadOnlyList<NhAssistantWithoutApprovalVersionDto>> VersionsAsync(AssistantTestHost host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INhAssistantWithoutApprovalSwitches>().GetVersionsAsync(AgentId, Tool);
    }

    private static string? CodeOf(TaskResult result)
    {
        return result.GetResultItems().Select(item => item.Name).FirstOrDefault(name => name?.StartsWith("assistant-", StringComparison.Ordinal) == true);
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    private static Action<AuthorizationPolicyBuilder> IsOneOf(params string[] people)
    {
        return policy => policy.RequireAssertion(context =>
            people.Contains(context.User.FindFirstValue(ClaimTypes.NameIdentifier), StringComparer.Ordinal));
    }

    private Task<AssistantTestHost> CreateHostAsync(AssistantTestProvider provider)
    {
        return AssistantTestHost.CreateAsync(
            database,
            provider,
            new NhAiScriptedChatClient(),
            configure: services =>
            {
                services.AddSingleton(new TestSubjects());
                services.AddSingleton<TestTaskToolRecorder>();
                services.AddSingleton<RecordingOperations>();
                services.AddSingleton(provider => provider.GetRequiredService<RecordingOperations>().Service);
                services.Replace(ServiceDescriptor.Singleton<INhAiPrincipalFactory, PeoplePrincipalFactory>());
                services.AddNewHeapPlatformAI(ai => ai.AddGeneratedToolCatalog<TestTaskToolCatalog>());
                // The tool's approve policy (its authorization policy) and the policy of the finance approvers.
                services.AddAuthorizationBuilder()
                    .AddPolicy(TestProjectToolCatalog.ManagePolicy, IsOneOf(Approver, Manager))
                    .AddPolicy(FinancePolicy, IsOneOf(Approver));
            },
            assistantBuilder: assistant => assistant
                .AddSubjectType<TestSubjectResolver>()
                // The agent's own policy names a subject role, which can be met at some proposal and never refuses.
                .AddApprovalPolicy("task-review", policy => policy
                    .Mode(NhAiApprovalMode.Deferred)
                    .Lifetime(TimeSpan.FromDays(3))
                    .Approvers(NhAiApprovers.SubjectRole(NhAiSubjectRole.Approver)))
                // Its skill's policy names its approvers by an authorization policy only.
                .AddApprovalPolicy("finance-review", policy => policy
                    .Mode(NhAiApprovalMode.Deferred)
                    .Lifetime(TimeSpan.FromDays(3))
                    .Approvers(NhAiApprovers.Policy(FinancePolicy)))
                .ConfigureAgent(AgentId, agent => agent
                    .ServiceAccount(Approver)
                    .ActWithAccountableRights()
                    .UseApprovalPolicy("task-review")
                    .Skill("finance", skill => skill
                        .Description("Completes the tasks of the finance round.")
                        .UseApprovalPolicy("finance-review"))));
    }

    /// <summary>Rebuilds the people of these tests; anyone else is no person.</summary>
    private sealed class PeoplePrincipalFactory : INhAiPrincipalFactory
    {
        public ValueTask<ClaimsPrincipal?> CreateAsync(string actorId, NhAiSubjectInfo subject, CancellationToken cancellationToken = default)
        {
            return ValueTask.FromResult<ClaimsPrincipal?>(actorId is Approver or Manager or Clerk
                ? new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actorId)], "test"))
                : null);
        }
    }
}
