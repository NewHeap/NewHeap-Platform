using System.Security.Claims;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NewHeap.Platform.AI.AspNet;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Tests.Infrastructure;
using NewHeap.Platform.AI.Test;
using NewHeap.Platform.Common.Models;
using Xunit;

namespace NewHeap.Platform.AI.Chat.Tests;

/// <summary>
/// Agent threads the application's channels reach through <see cref="INhAssistantConversationTurns"/>
/// (<c>UseChannelThreads</c>, EC-1 to EC-7 of train A), on both relational providers: opening a thread on a
/// subject, people's turns with the thread rules, the channel on every message, authors the application does
/// not know whose turns run on the agent within its limits, decisions by approvers only, messages that wait
/// for the next run, context messages and the start-up checks.
/// </summary>
public sealed class AssistantChannelThreadTests(AssistantDatabaseFixture database) : IClassFixture<AssistantDatabaseFixture>
{
    private const string AgentId = "project-assistant";
    private const string AgentActorId = "assistant-agent:project-assistant";
    private const string ManagerAgent = "project-manager";
    private const string TeamChannel = "team-channel";
    private const string Member = "member-1";
    private const string Approver = "approver-1";
    private const string Reader = "reader-1";
    private const string Outsider = "outsider-1";

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task People_open_one_channel_thread_and_write_in_it_with_one_history_and_the_channel_on_every_message(AssistantTestProvider provider)
    {
        var model = new NhAiScriptedChatClient()
            .RespondWithText("Two projects are open.")
            .RespondWithText("Both are active.");
        await using var app = await StartAsync(provider, model);
        var subject = new NhAiSubjectRef("project", Guid.NewGuid().ToString());

        var opened = await OpenAsync(app, Person(Member), AgentId, subject);
        var again = await OpenAsync(app, Person(Approver), AgentId, subject);

        Assert.True(opened.Success, CodeOf(opened));
        Assert.True(opened.Data!.Created);
        Assert.Equal(NhAiSubjectRole.Participant, opened.Data.Role);
        Assert.False(again.Data!.Created);
        Assert.Equal(opened.Data.ConversationId, again.Data.ConversationId);
        var threadId = opened.Data.ConversationId;

        var first = await SendAsync(app, Person(Member), threadId, new NhAssistantConversationMessage("Which projects are open?") { ClientMessageId = "delivery-1" });
        var second = await SendAsync(app, Person(Approver), threadId, new NhAssistantConversationMessage("And their status?"));

        Assert.Equal(NhAssistantTurnStatuses.Completed, first.Data!.Status);
        Assert.Equal(NhAssistantTurnStatuses.Completed, second.Data!.Status);
        // One history with authors: the second turn reads the first person's message as [name] text.
        var history = string.Join("\n", model.Requests[1].Messages.Where(message => message.Role == ChatRole.User).Select(message => message.Text));
        Assert.Contains("[member-1] Which projects are open?", history);
        Assert.Contains("[approver-1] And their status?", history);
        // A delivery the channel repeats starts no second turn.
        Assert.Equal(
            NhAssistantErrorCodes.MessageDuplicate,
            CodeOf(await SendAsync(app, Person(Member), threadId, new NhAssistantConversationMessage("Which projects are open?") { ClientMessageId = "delivery-1" })));

        // The web app shows where each message came from (EC-3).
        using var client = app.CreateClient(Member);
        var thread = await ReadJsonAsync(await client.GetAsync($"/api/assistant/conversations/{threadId}"));
        var people = thread.GetProperty("messages").EnumerateArray()
            .Where(message => message.GetProperty("role").GetString() == "user")
            .ToArray();
        Assert.Equal(2, people.Length);
        Assert.All(people, message =>
        {
            Assert.Equal(TeamChannel, message.GetProperty("channel").GetString());
            Assert.Equal("Team channel", message.GetProperty("channelName").GetString());
            Assert.Equal("person", message.GetProperty("authorKind").GetString());
        });
        Assert.Equal([Member, Approver], people.Select(message => message.GetProperty("authorActorId").GetString()));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task The_subjects_resolver_decides_who_opens_and_who_types_and_other_threads_stay_out_of_reach(AssistantTestProvider provider)
    {
        await using var app = await StartAsync(provider, new NhAiScriptedChatClient().RespondWithText("Hello."));
        var subject = new NhAiSubjectRef("project", Guid.NewGuid().ToString());
        var threadId = (await OpenAsync(app, Person(Member), AgentId, subject)).Data!.ConversationId;
        var message = new NhAssistantConversationMessage("Close the project.");

        // A reader finds the thread but does not type in it; someone without a role finds neither.
        var reader = await OpenAsync(app, Person(Reader), AgentId, subject);
        Assert.Equal(NhAiSubjectRole.Reader, reader.Data!.Role);
        Assert.Equal(NhAssistantErrorCodes.SubjectAccessDenied, CodeOf(await SendAsync(app, Person(Reader), threadId, message)));
        Assert.Equal(NhAssistantErrorCodes.SubjectNotFound, CodeOf(await OpenAsync(app, Person(Outsider), AgentId, subject)));
        Assert.Equal(NhAssistantErrorCodes.ConversationNotFound, CodeOf(await SendAsync(app, Person(Outsider), threadId, message)));

        // A channel, agent or subject type UseChannelThreads does not name reaches no thread.
        Assert.Equal(NhAssistantErrorCodes.ConversationNotFound, CodeOf(await SendAsync(app, Person(Member), threadId, message, "messaging-chat")));
        Assert.Equal(NhAssistantErrorCodes.ChannelThreadUnavailable, CodeOf(await OpenAsync(app, Person(Member), AgentId, subject, "messaging-chat")));
        Assert.Equal(NhAssistantErrorCodes.ChannelThreadUnavailable, CodeOf(await OpenAsync(app, Person(Member), "other-agent", subject)));
        // Questions are asked in people's chats only, as the answer endpoint says for a thread.
        Assert.Equal(NhAssistantErrorCodes.QuestionNotFound, CodeOf(await AnswerAsync(app, Person(Member), threadId)));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task An_external_author_writes_as_a_named_author_whose_turn_runs_on_the_agent_within_the_daily_limit(AssistantTestProvider provider)
    {
        var model = new NhAiScriptedChatClient()
            .RespondWithFunctionCall("projects_search_v1", new { input = new { query = "roadmap" } }, "call-search")
            .RespondWithText("The roadmap project exists.")
            .RespondWithText("You are welcome.");
        await using var app = await StartAsync(provider, model);
        var guest = Guest();
        var subject = new NhAiSubjectRef("project", Guid.NewGuid().ToString());

        var opened = await OpenAsync(app, guest, AgentId, subject);
        Assert.True(opened.Success, CodeOf(opened));
        Assert.Null(opened.Data!.Role);
        var threadId = opened.Data.ConversationId;

        var first = await SendAsync(app, guest, threadId, new NhAssistantConversationMessage("Is there a roadmap project?"));
        var second = await SendAsync(app, guest, threadId, new NhAssistantConversationMessage("Thanks!"));
        var third = await SendAsync(app, guest, threadId, new NhAssistantConversationMessage("One more question."));

        Assert.Equal(NhAssistantTurnStatuses.Completed, first.Data!.Status);
        Assert.Equal(NhAssistantTurnStatuses.Completed, second.Data!.Status);
        // The limit per thread and day refuses the turn after the last one allowed.
        Assert.Equal(NhAssistantErrorCodes.ChannelLimitReached, CodeOf(third));
        // The model reads the author's name.
        Assert.Equal("[Pat Guest] Is there a roadmap project?", model.Requests[0].Messages.Last(message => message.Role == ChatRole.User).Text);
        // The turn has no person: the agent is its actor and its budget pays.
        var context = Assert.Single(app.Tools.Contexts);
        Assert.Equal(NhAiActorKind.Agent, context.ActorKind);
        Assert.Equal(NhAiGrantSource.Agent, context.GrantSource);
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<INhAssistantStore>();
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            Assert.Equal(1, await store.GetToolCallsAsync(AgentActorId, today, CancellationToken.None));
        }
        // The audit records the external author on the turn's events.
        var audit = app.Services.GetRequiredService<CapturedBusinessAuditSink>();
        Assert.Contains(audit.Events, evt => evt.Kind == NhAssistantAuditEventKind.ToolInvoked
            && evt.ExternalAuthorId == "guest-7"
            && evt.Channel == TeamChannel);

        // The message keeps the author: no actor, but the channel, external id and name.
        await using (var stored2 = Context(app))
        {
            var stored = await stored2.Messages
                .Where(message => message.ConversationId == threadId && message.Role == NhAssistantMessageRoles.User)
                .OrderBy(message => message.Sequence)
                .ToListAsync();
            Assert.Equal(2, stored.Count);
            Assert.All(stored, message =>
            {
                Assert.Null(message.AuthorActorId);
                Assert.Equal(("guest-7", "Pat Guest", TeamChannel), (message.ExternalAuthorId, message.ExternalAuthorName, message.Channel));
            });
        }
        using var client = app.CreateClient(Member);
        var thread = await ReadJsonAsync(await client.GetAsync($"/api/assistant/conversations/{threadId}"));
        var written = thread.GetProperty("messages")[0];
        Assert.Equal("external", written.GetProperty("authorKind").GetString());
        Assert.Equal("Pat Guest", written.GetProperty("externalAuthorName").GetString());
        Assert.False(written.TryGetProperty("authorActorId", out var actor) && actor.ValueKind != JsonValueKind.Null);

        // An agent that takes no external authors refuses them.
        Assert.Equal(
            NhAssistantErrorCodes.ExternalAuthorsNotAllowed,
            CodeOf(await OpenAsync(app, guest, ManagerAgent, subject)));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_change_an_external_author_asks_for_waits_for_an_approver_and_continues_for_the_agent(AssistantTestProvider provider)
    {
        var projectId = Guid.NewGuid();
        var model = new NhAiScriptedChatClient()
            .RespondWithFunctionCall("projects_change_status_v1", new { input = new { projectId, status = "Active" } }, "call-status")
            .RespondWithText("The project is active.");
        await using var app = await StartAsync(provider, model);
        var subject = new NhAiSubjectRef("project", projectId.ToString());
        var threadId = (await OpenAsync(app, Guest(), AgentId, subject)).Data!.ConversationId;

        var sent = await SendAsync(app, Guest(), threadId, new NhAssistantConversationMessage("Please activate the project."));

        Assert.Equal(NhAssistantTurnStatuses.WaitingForApproval, sent.Data!.Status);
        var approval = Assert.Single(sent.Data.PendingApprovals);
        Assert.Empty(app.Tools.StatusChanges);
        var decision = new NhAssistantConversationDecision(NhAssistantProposalDecision.Approve, approval.ProposalHash);

        // A participant without the approver role decides nothing; an approver decides from the channel.
        Assert.Equal(NhAssistantErrorCodes.ApprovalPolicyDenied, CodeOf(await DecideAsync(app, Person(Member), threadId, approval.ApprovalId, decision)));
        var decided = await DecideAsync(app, Person(Approver), threadId, approval.ApprovalId, decision);

        Assert.True(decided.Success, CodeOf(decided));
        Assert.Equal(NhAssistantTurnStatuses.Completed, decided.Data!.Status);
        Assert.Equal(sent.Data.TurnId, decided.Data.TurnId);
        Assert.Equal(projectId, Assert.Single(app.Tools.StatusChanges).ProjectId);
        // The continuation works for the agent, which never had a person.
        var context = app.Tools.Contexts.Single();
        Assert.Equal((NhAiActorKind.Agent, NhAiGrantSource.Agent), (context.ActorKind, context.GrantSource));
        await using var store = Context(app);
        Assert.Equal(Approver, (await store.Approvals.SingleAsync(item => item.Id == approval.ApprovalId)).DecidedByActorId);
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_message_while_a_run_works_waits_for_the_next_run_with_its_author_and_channel(AssistantTestProvider provider)
    {
        await using var app = await StartAsync(provider, new NhAiScriptedChatClient());
        var subject = new NhAiSubjectRef("project", Guid.NewGuid().ToString());
        var threadId = (await OpenAsync(app, Person(Member), AgentId, subject)).Data!.ConversationId;
        await HoldThreadAsync(app, threadId);

        var person = await SendAsync(app, Person(Member), threadId, new NhAssistantConversationMessage("Add the budget too.") { ClientMessageId = "delivery-9" });
        var external = await SendAsync(app, Guest(), threadId, new NhAssistantConversationMessage("And the deadline?"));

        Assert.Equal(NhAssistantTurnStatuses.Queued, person.Data!.Status);
        Assert.Equal(NhAssistantTriggerIds.QueuedMessage, person.Data.Queued!.TriggerId);
        Assert.Equal(NhAssistantTurnStatuses.Queued, external.Data!.Status);
        // A delivery the channel repeats waits no second time.
        Assert.Equal(
            NhAssistantErrorCodes.MessageDuplicate,
            CodeOf(await SendAsync(app, Person(Member), threadId, new NhAssistantConversationMessage("Add the budget too.") { ClientMessageId = "delivery-9" })));
        await using var context = Context(app);
        var inputs = await context.QueuedInputs.Where(input => input.ConversationId == threadId).OrderBy(input => input.CreatedAt).ToListAsync();
        Assert.Equal(2, inputs.Count);
        Assert.Equal((Member, (string?)null, TeamChannel), (inputs[0].AuthorActorId, inputs[0].ExternalAuthorId, inputs[0].Channel));
        Assert.Equal(((string?)null, "guest-7", "Pat Guest", TeamChannel), (inputs[1].AuthorActorId, inputs[1].ExternalAuthorId, inputs[1].ExternalAuthorName, inputs[1].Channel));
        // The external author's message has no initiator: it lends nobody's rights to the run.
        Assert.Null(inputs[1].InitiatorActorId);
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task Messages_that_do_not_address_the_agent_are_kept_as_context_the_next_turn_reads(AssistantTestProvider provider)
    {
        var model = new NhAiScriptedChatClient().RespondWithText("Noted.");
        await using var app = await StartAsync(provider, model);
        var subject = new NhAiSubjectRef("project", Guid.NewGuid().ToString());
        var threadId = (await OpenAsync(app, Person(Member), AgentId, subject)).Data!.ConversationId;

        var kept = await PostContextAsync(app, Person(Member), threadId, new NhAssistantConversationMessage("The launch moved to Friday.") { ClientMessageId = "context-1" });
        var guest = await PostContextAsync(app, Guest(), threadId, new NhAssistantConversationMessage("Lunch at noon?"));

        Assert.True(kept.Success, CodeOf(kept));
        Assert.True(guest.Success, CodeOf(guest));
        // Context starts no turn.
        Assert.Empty(model.Requests);
        Assert.Equal(
            NhAssistantErrorCodes.MessageDuplicate,
            CodeOf(await PostContextAsync(app, Person(Member), threadId, new NhAssistantConversationMessage("The launch moved to Friday.") { ClientMessageId = "context-1" })));
        // Context is text only, and the reader of the subject may not write it.
        Assert.Equal(NhAssistantErrorCodes.MessageInvalid, CodeOf(await PostContextAsync(app, Person(Member), threadId, new NhAssistantConversationMessage(" "))));
        Assert.Equal(NhAssistantErrorCodes.SubjectAccessDenied, CodeOf(await PostContextAsync(app, Person(Reader), threadId, new NhAssistantConversationMessage("Hello."))));
        // The third context message today is the last the agent keeps.
        Assert.True((await PostContextAsync(app, Person(Approver), threadId, new NhAssistantConversationMessage("Budget approved."))).Success);
        Assert.Equal(NhAssistantErrorCodes.ChannelLimitReached, CodeOf(await PostContextAsync(app, Person(Member), threadId, new NhAssistantConversationMessage("One more."))));

        var sent = await SendAsync(app, Person(Member), threadId, new NhAssistantConversationMessage("What changed?"));

        Assert.Equal(NhAssistantTurnStatuses.Completed, sent.Data!.Status);
        var history = model.Requests[0].Messages.Where(message => message.Role == ChatRole.User).Select(message => message.Text).ToArray();
        Assert.Contains("[member-1] The launch moved to Friday.", history);
        Assert.Contains("[Pat Guest] Lunch at noon?", history);
        Assert.Contains("[approver-1] Budget approved.", history);
        using var client = app.CreateClient(Member);
        var thread = await ReadJsonAsync(await client.GetAsync($"/api/assistant/conversations/{threadId}"));
        Assert.True(thread.GetProperty("messages")[0].GetProperty("isContext").GetBoolean());

        // An agent that keeps no context refuses it.
        var managed = (await OpenAsync(app, Person(Member, "manager"), ManagerAgent, subject)).Data!.ConversationId;
        Assert.Equal(
            NhAssistantErrorCodes.ContextMessagesNotAllowed,
            CodeOf(await PostContextAsync(app, Person(Member, "manager"), managed, new NhAssistantConversationMessage("Hello."))));
    }

    [Fact]
    public void Startup_refuses_channel_agents_that_keep_no_threads_or_lend_the_senders_rights()
    {
        var chatOnly = Assert.Throws<InvalidOperationException>(() => Validate(assistant => assistant
            .ConfigureAgent(AgentId, run => run.ChatOnly().ChatsAbout("project"))));
        Assert.Contains("ChatOnly", chatOnly.Message);

        var delegating = Assert.Throws<InvalidOperationException>(() => Validate(assistant => assistant
            .ConfigureAgent(AgentId, run => run.WorksOn("project").DelegateFromInitiator())));
        Assert.Contains("DelegateFromInitiator", delegating.Message);

        var withoutRuns = Assert.Throws<InvalidOperationException>(() => Validate(_ => { }));
        Assert.Contains("ConfigureAgent", withoutRuns.Message);

        var elsewhere = Assert.Throws<InvalidOperationException>(() => Validate(assistant => assistant
            .ConfigureAgent(AgentId, run => run.WorksOn("task"))));
        Assert.Contains("works on none of its subject types", elsewhere.Message);

        // An agent with its own rights on the channel's subject type passes.
        Validate(assistant => assistant.ConfigureAgent(AgentId, run => run.WorksOn("project")));
    }

    private static void Validate(Action<NhAssistantBuilder> configure)
    {
        var services = new ServiceCollection();
        services.AddNewHeapAssistant(assistant =>
        {
            assistant
                .UsePostgreSql("Host=localhost;Database=nh_assistant_channel_threads", options => options.Schema = "nhai")
                .UseChatProfile("project-chat")
                .AddAgent(AssistantTestData.Agent(AgentId) with { ProfileName = "project-chat" })
                .UseChannelThreads(channels => channels
                    .ForAgent(AgentId)
                    .ForSubjectTypes("project")
                    .Channel(TeamChannel, "Team channel"));
            configure(assistant);
        });
        var state = services.BuildServiceProvider().GetRequiredService<NhAssistantRegistrationState>();
        state.ChannelThreads!.Validate(state.CodeAgentRuns, type => type is "project" or "task");
    }

    private Task<AssistantWebApplication> StartAsync(AssistantTestProvider provider, IChatClient model)
    {
        return AssistantWebApplication.StartAsync(
            database,
            model,
            provider: provider,
            configure: services =>
            {
                var subjects = new TestSubjects();
                subjects.Roles[Reader] = NhAiSubjectRole.Reader;
                services.AddSingleton(subjects);
                services.AddSingleton<RecordingOperations>();
                services.AddSingleton(serviceProvider => serviceProvider.GetRequiredService<RecordingOperations>().Service);
                services.Replace(ServiceDescriptor.Singleton<INhAiPrincipalFactory, TestPrincipalFactory>());
                services.AddSingleton<CapturedBusinessAuditSink>();
                services.AddScoped<INhAssistantBusinessAuditSink, CapturedBusinessAuditSinkAdapter>();
                // Runs are recorded, not executed: the startup check would require their background operations.
                services.Remove(services.Single(descriptor => descriptor.ImplementationType == typeof(NhAssistantStartupValidator)));
            },
            assistantBuilder: assistant => assistant
                .AddSubjectType<TestSubjectResolver>()
                .AddApprovalPolicy("project-review", policy => policy
                    .Lifetime(TimeSpan.FromDays(3))
                    .Approvers(NhAiApprovers.SubjectRole(NhAiSubjectRole.Approver))
                    .BindTo(NhAiApprovalBinding.ToolContract))
                .ConfigureAgent(AgentId, run => run
                    .WorksOn("project")
                    .Grant("projects.*")
                    .UseApprovalPolicy("project-review"))
                .ConfigureAgent(ManagerAgent, run => run.WorksOn("project"))
                .UseChannelThreads(channels => channels
                    .ForAgent(AgentId, agent => agent
                        .AllowExternalAuthors(new NhAssistantChannelLimits(PerThreadPerDay: 2, MaxMessageChars: 500))
                        .AllowContextMessages(new NhAssistantChannelLimits(PerThreadPerDay: 3, MaxMessageChars: 500)))
                    .ForAgent(ManagerAgent)
                    .ForSubjectTypes("project")
                    .Channel(TeamChannel, "Team channel")
                    .Channel("other-channel", "Other channel")));
    }

    private static async Task<TaskResult<NhAssistantChannelThread>> OpenAsync(
        AssistantWebApplication app,
        NhAssistantDecidingPerson person,
        string agentId,
        NhAiSubjectRef subject,
        string channel = TeamChannel)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INhAssistantConversationTurns>()
            .OpenThreadAsync(person, agentId, subject, new NhAssistantConversationTurnOptions(channel));
    }

    private static async Task<TaskResult<NhAssistantChannelThread>> OpenAsync(
        AssistantWebApplication app,
        NhAssistantExternalAuthor author,
        string agentId,
        NhAiSubjectRef subject)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INhAssistantConversationTurns>()
            .OpenThreadAsync(author, agentId, subject, new NhAssistantConversationTurnOptions(author.Channel));
    }

    private static async Task<TaskResult<NhAssistantConversationTurnResult>> SendAsync(
        AssistantWebApplication app,
        NhAssistantDecidingPerson person,
        Guid threadId,
        NhAssistantConversationMessage message,
        string channel = TeamChannel)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INhAssistantConversationTurns>()
            .SendAsync(person, threadId, message, new NhAssistantConversationTurnOptions(channel));
    }

    private static async Task<TaskResult<NhAssistantConversationTurnResult>> SendAsync(
        AssistantWebApplication app,
        NhAssistantExternalAuthor author,
        Guid threadId,
        NhAssistantConversationMessage message)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INhAssistantConversationTurns>()
            .SendAsync(author, threadId, message, new NhAssistantConversationTurnOptions(author.Channel));
    }

    private static async Task<TaskResult<NhAssistantConversationTurnResult>> DecideAsync(
        AssistantWebApplication app,
        NhAssistantDecidingPerson person,
        Guid threadId,
        Guid approvalId,
        NhAssistantConversationDecision decision)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INhAssistantConversationTurns>()
            .DecideAsync(person, threadId, approvalId, decision, new NhAssistantConversationTurnOptions(TeamChannel));
    }

    private static async Task<TaskResult<NhAssistantConversationTurnResult>> AnswerAsync(
        AssistantWebApplication app,
        NhAssistantDecidingPerson person,
        Guid threadId)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INhAssistantConversationTurns>()
            .AnswerAsync(person, threadId, Guid.NewGuid(), new NhAssistantConversationAnswer(0), new NhAssistantConversationTurnOptions(TeamChannel));
    }

    private static async Task<TaskResult<NhAssistantContextMessageReceipt>> PostContextAsync(
        AssistantWebApplication app,
        NhAssistantDecidingPerson person,
        Guid threadId,
        NhAssistantConversationMessage message)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INhAssistantConversationTurns>()
            .PostContextAsync(person, threadId, message, new NhAssistantConversationTurnOptions(TeamChannel));
    }

    private static async Task<TaskResult<NhAssistantContextMessageReceipt>> PostContextAsync(
        AssistantWebApplication app,
        NhAssistantExternalAuthor author,
        Guid threadId,
        NhAssistantConversationMessage message)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INhAssistantConversationTurns>()
            .PostContextAsync(author, threadId, message, new NhAssistantConversationTurnOptions(author.Channel));
    }

    /// <summary>
    /// Leaves the thread as a working run's turn does: running, held by the agent.
    /// </summary>
    private static async Task HoldThreadAsync(AssistantWebApplication app, Guid conversationId)
    {
        await using var scope = app.Services.CreateAsyncScope();
        Assert.True(await scope.ServiceProvider.GetRequiredService<INhAssistantStore>().TryBeginTurnAsync(
            conversationId,
            AgentActorId,
            [NhAssistantConversationStatuses.Idle, NhAssistantConversationStatuses.Failed],
            Guid.NewGuid(),
            DateTimeOffset.UtcNow.AddHours(-1),
            CancellationToken.None));
    }

    private static NhAssistantDecidingPerson Person(string user, params string[] permissions)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, user), new("permission", "assistant") };
        claims.AddRange(permissions.Select(permission => new Claim("permission", permission)));
        return new NhAssistantDecidingPerson(new ClaimsPrincipal(new ClaimsIdentity(claims, TeamChannel)), user, null);
    }

    private static NhAssistantExternalAuthor Guest()
    {
        return new NhAssistantExternalAuthor(TeamChannel, "guest-7", "Pat Guest");
    }

    private static NhAssistantDbContext Context(AssistantWebApplication app)
    {
        return app.Services.GetRequiredService<NhAssistantDbContextFactory>().CreateDbContext();
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        using (response)
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.True(response.IsSuccessStatusCode, $"{response.RequestMessage?.RequestUri} answered {response.StatusCode}: {body}");
            using var document = JsonDocument.Parse(body);
            return document.RootElement.Clone();
        }
    }

    private static string? CodeOf(TaskResult result)
    {
        return result.GetResultItems().Select(item => item.Name).FirstOrDefault(name => !string.IsNullOrWhiteSpace(name));
    }
}
