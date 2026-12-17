using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using NewHeap.Platform.AI.Chat;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Test;
using SampleProjectManagement.Api.Composition;
using SampleProjectManagement.Api.Controllers;
using SampleProjectManagement.Api.Models;
using SampleProjectManagement.Api.Services;
using SampleProjectManagement.DAL.Entities;
using Xunit;

namespace SampleProjectManagement.Core.Tests;

/// <summary>
/// SPM-421: people reach the team channel assistant from a project's team channel, a fake chat tool many
/// people read. The channel's conversation is the assistant's thread on the project, which the platform's
/// <c>INhAssistantConversationTurns</c> serves (<c>UseChannelThreads</c>): two people write in one history with
/// authors, the project's resolver decides who types, the binding decides whether guests write, the assistant
/// reads only what it may itself, a guest writes as an external author whose turn runs on the assistant within
/// its daily limit, a change waits for a project approver who decides from the channel, and a message while a
/// run works waits for the next run. Every message keeps the channel, which the portal shows. SPM-422: with
/// joining in on, messages without a mention are kept as context, and the assistant's rules answer a question
/// about the project and stay out of small talk. The library tests prove the same on SQL Server and
/// PostgreSQL (<c>AssistantChannelThreadTests</c>). SPM-425: everyone in the channel gets every answer of the
/// thread once, whoever wrote, also the assistant's answer when it joins in.
/// </summary>
public sealed class AssistantTeamChannelSamplesTests(AssistantTeamChannelSampleHost host)
    : IClassFixture<AssistantTeamChannelSampleHost>, IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async ValueTask InitializeAsync()
    {
        await host.BeginTestAsync();
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task SPM_421_two_people_write_in_one_channel_thread_with_authors_and_the_channel_on_every_message()
    {
        var model = new NhAiScriptedChatClient()
            .RespondWithText("The launch project is a draft.")
            .RespondWithText("Its owner decides about the status.");
        host.Model.Use(model);
        var member = await host.CreatePersonAsync();
        var reader = await host.CreatePersonAsync();
        var projectId = await host.CreateProjectAsync("TEAM", host.OwnerId);
        await host.AddMemberAsync(projectId, member, ProjectMemberRole.Participant);
        await host.AddMemberAsync(projectId, reader, ProjectMemberRole.Reader);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var provider = host.CreateAnonymousClient();
        var binding = await BindAsync(owner, projectId, allowGuests: false, joinIn: false);

        var first = await ReplyOfAsync(await DeliverAsync(provider, binding.Token, "delivery-1", Sender(member), "@assistant What is the launch project's status?"));
        var second = await ReplyOfAsync(await DeliverAsync(provider, binding.Token, "delivery-2", Sender(host.OwnerId), "@assistant Who decides about it?"));

        Assert.Equal(("completed", "The launch project is a draft."), (first.Status, first.Text));
        Assert.Equal(("completed", "Its owner decides about the status."), (second.Status, second.Text));
        // One history with authors: the second turn reads the first person's message after a name.
        Assert.Contains(
            model.Requests[1].Messages.Where(message => message.Role == ChatRole.User).Select(message => message.Text),
            text => text.StartsWith('[') && text.EndsWith("] @assistant What is the launch project's status?", StringComparison.Ordinal));
        // The assistant reads with its own rights only: the search of a person's division is not offered,
        // whoever asks, so the channel never sees what only the sender may read.
        Assert.All(model.Requests, request =>
        {
            var tools = request.Options?.Tools?.Select(tool => tool.Name).ToArray() ?? [];
            Assert.DoesNotContain("projects_search_v1", tools);
            Assert.Contains("projects_change_status_v1", tools);
        });

        // A delivery the provider repeats starts nothing; a reader of the project does not type in its thread,
        // and the binding lets no guests write.
        await AssertRefusedAsync(
            await DeliverAsync(provider, binding.Token, "delivery-1", Sender(member), "@assistant What is the launch project's status?"),
            HttpStatusCode.Conflict,
            NhAssistantErrorCodes.MessageDuplicate);
        await AssertRefusedAsync(
            await DeliverAsync(provider, binding.Token, "delivery-3", Sender(reader), "@assistant Close the project."),
            HttpStatusCode.Forbidden,
            NhAssistantErrorCodes.SubjectAccessDenied);
        await AssertRefusedAsync(
            await DeliverAsync(provider, binding.Token, "delivery-4", "guest-7", "@assistant Hello?", "Pat Guest"),
            HttpStatusCode.Forbidden,
            SampleTeamChannel.GuestsNotAllowedCode);

        // The portal shows the same thread, with the channel on every message; there a reader cannot type either.
        var thread = await host.GetJsonAsync(owner, $"/api/assistant/conversations/{binding.ThreadId}");
        var written = thread.GetProperty("messages").EnumerateArray()
            .Where(message => message.GetProperty("role").GetString() == "user")
            .ToArray();
        Assert.Equal(new string?[] { member.ToString("D"), host.OwnerId.ToString("D") }, written.Select(message => message.GetProperty("authorActorId").GetString()).ToArray());
        Assert.All(written, message =>
        {
            Assert.Equal(SampleTeamChannelComposition.Channel, message.GetProperty("channel").GetString());
            Assert.Equal(SampleTeamChannelComposition.ChannelName, message.GetProperty("channelName").GetString());
        });
        using var readerClient = host.CreateClient(reader.ToString());
        await AssertRefusedAsync(
            await readerClient.PostAsync($"/api/assistant/conversations/{binding.ThreadId}/messages", AssistantSampleHost.Json(new { text = "Close the project." })),
            HttpStatusCode.Forbidden,
            NhAssistantErrorCodes.SubjectAccessDenied);
    }

    [Fact]
    public async Task SPM_421_a_guest_asks_for_a_change_that_only_a_project_approver_decides_within_the_assistants_daily_limit()
    {
        var projectId = await host.CreateProjectAsync("GUEST", host.OwnerId);
        var model = new NhAiScriptedChatClient()
            .RespondWithFunctionCall("projects_change_status_v1", new { input = new { projectId, status = (int)ProjectStatus.Active } })
            .RespondWithText("The project is active now.")
            .RespondWithText("You are welcome.")
            .RespondWithText("Anything else?");
        host.Model.Use(model);
        var member = await host.CreatePersonAsync();
        await host.AddMemberAsync(projectId, member, ProjectMemberRole.Participant);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var provider = host.CreateAnonymousClient();
        var binding = await BindAsync(owner, projectId, allowGuests: true, joinIn: false);
        const string guest = "guest-17";

        var asked = await ReplyOfAsync(await DeliverAsync(provider, binding.Token, "guest-1", guest, "@assistant Please activate the project.", "Robin Guest"));

        // The assistant reads the guest's name; the change waits for a project approver.
        Assert.Equal("[Robin Guest] @assistant Please activate the project.", model.Requests[0].Messages.Last(message => message.Role == ChatRole.User).Text);
        Assert.Equal("waiting-for-approval", asked.Status);
        var card = asked.Approval!;
        Assert.DoesNotContain(host.Projects.StatusChanges, change => change.ProjectId == projectId);
        // The guest's turn has no person: the assistant is its actor, and the audit names the guest.
        Assert.Contains(
            host.Services.GetRequiredService<SampleAssistantAuditLog>().Events,
            evt => evt.Kind == NhAssistantAuditEventKind.ApprovalRequested
                && evt.ApprovalId == card.ApprovalId
                && evt.ExternalAuthorId == guest
                && evt.ActorId == "assistant-agent:" + SampleTeamChannelComposition.AgentId
                && evt.Channel == SampleTeamChannelComposition.Channel);

        // The guest decides nothing, a participant neither; the project's owner decides from the channel.
        await AssertRefusedAsync(await DecideAsync(provider, binding.Token, guest, card), HttpStatusCode.Forbidden, SampleTeamChannel.GuestCannotDecideCode);
        await AssertRefusedAsync(await DecideAsync(provider, binding.Token, Sender(member), card), HttpStatusCode.Forbidden, NhAssistantErrorCodes.ApprovalPolicyDenied);
        var decided = await ReplyOfAsync(await DecideAsync(provider, binding.Token, Sender(host.OwnerId), card));

        Assert.Equal(("completed", "The project is active now."), (decided.Status, decided.Text));
        Assert.Equal(ProjectStatus.Active, host.Projects.StatusChanges.Single(change => change.ProjectId == projectId).Status);

        // The assistant takes three turns of guests per thread and day; the next one is refused.
        Assert.Equal("completed", (await ReplyOfAsync(await DeliverAsync(provider, binding.Token, "guest-2", guest, "@assistant Thanks!", "Robin Guest"))).Status);
        Assert.Equal("completed", (await ReplyOfAsync(await DeliverAsync(provider, binding.Token, "guest-3", guest, "@assistant One more thing.", "Robin Guest"))).Status);
        await AssertRefusedAsync(
            await DeliverAsync(provider, binding.Token, "guest-4", guest, "@assistant And another.", "Robin Guest"),
            HttpStatusCode.TooManyRequests,
            NhAssistantErrorCodes.ChannelLimitReached);

        // The portal shows the guest as an external author, without an actor.
        var thread = await host.GetJsonAsync(owner, $"/api/assistant/conversations/{binding.ThreadId}");
        var first = thread.GetProperty("messages")[0];
        Assert.Equal("external", first.GetProperty("authorKind").GetString());
        Assert.Equal("Robin Guest", first.GetProperty("externalAuthorName").GetString());
    }

    [Fact]
    public async Task SPM_421_a_message_while_the_assistant_works_waits_for_its_next_run()
    {
        var model = new HeldChatClient(new NhAiScriptedChatClient()
            .RespondWithText("The first answer.")
            .RespondWithText("The answer to the waiting message."));
        host.Model.Use(model);
        var member = await host.CreatePersonAsync();
        var projectId = await host.CreateProjectAsync("BUSY", host.OwnerId);
        await host.AddMemberAsync(projectId, member, ProjectMemberRole.Participant);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var provider = host.CreateAnonymousClient();
        var binding = await BindAsync(owner, projectId, allowGuests: false, joinIn: false);

        var working = DeliverAsync(provider, binding.Token, "busy-1", Sender(member), "@assistant Summarize the project.");
        await model.WaitForCallAsync();
        var waiting = await ReplyOfAsync(await DeliverAsync(provider, binding.Token, "busy-2", Sender(member), "@assistant Also list its deadline."));
        model.Release();
        var first = await ReplyOfAsync(await working);

        Assert.Equal("queued", waiting.Status);
        Assert.Equal(("completed", "The first answer."), (first.Status, first.Text));
        var run = await WaitForRunAsync(owner, binding.ThreadId, NhAssistantTriggerIds.QueuedMessage);
        Assert.Equal(NhAssistantRunStatuses.Completed, run.Status);
        var thread = await host.GetJsonAsync(owner, $"/api/assistant/conversations/{binding.ThreadId}");
        var messages = thread.GetProperty("messages").EnumerateArray().ToArray();
        // The waiting message keeps its author and channel; the next run answers it.
        Assert.Contains(messages, message => message.GetProperty("role").GetString() == "user"
            && message.GetProperty("authorActorId").GetString() == member.ToString("D")
            && message.GetProperty("channel").GetString() == SampleTeamChannelComposition.Channel
            && message.ToString().Contains("Also list its deadline.", StringComparison.Ordinal));
        Assert.Contains("The answer to the waiting message.", messages[^1].ToString());
    }

    [Fact]
    public async Task SPM_422_the_assistant_keeps_unaddressed_messages_and_joins_in_on_a_question_about_the_project_only()
    {
        var model = new NhAiScriptedChatClient().RespondWithText("The project is still a draft.");
        host.Model.Use(model);
        var member = await host.CreatePersonAsync();
        var projectId = await host.CreateProjectAsync("JOIN", host.OwnerId);
        await host.AddMemberAsync(projectId, member, ProjectMemberRole.Participant);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var provider = host.CreateAnonymousClient();
        var binding = await BindAsync(owner, projectId, allowGuests: true, joinIn: true);

        // Small talk is kept, and the rules stay out without a model.
        var smallTalk = await ReplyOfAsync(await DeliverAsync(provider, binding.Token, "join-1", Sender(member), "Lunch at noon?"));
        Assert.Equal(SampleTeamChannelReplyStatuses.Kept, smallTalk.Status);
        var stayedOut = await WaitForRunAsync(owner, binding.ThreadId, SampleTeamChannelComposition.TriggerId);
        Assert.Equal(NhAssistantRunStatuses.Completed, stayedOut.Status);
        Assert.Empty(model.Requests);

        // A guest's question about the project is kept too, and the rules hand it to the model.
        var question = await ReplyOfAsync(await DeliverAsync(provider, binding.Token, "join-2", "guest-9", "What is the status of the project?", "Sam Guest"));
        Assert.Equal(SampleTeamChannelReplyStatuses.Kept, question.Status);
        await WaitForRunCountAsync(owner, binding.ThreadId, SampleTeamChannelComposition.TriggerId, 2);

        var request = Assert.Single(model.Requests);
        var history = request.Messages.Where(message => message.Role == ChatRole.User).Select(message => message.Text).ToArray();
        Assert.Contains("[Sam Guest] What is the status of the project?", history);
        Assert.Contains(history, text => text.EndsWith("] Lunch at noon?", StringComparison.Ordinal));
        var thread = await host.GetJsonAsync(owner, $"/api/assistant/conversations/{binding.ThreadId}");
        var messages = thread.GetProperty("messages").EnumerateArray().ToArray();
        Assert.Equal(2, messages.Count(message => message.TryGetProperty("isContext", out var context) && context.GetBoolean()));
        Assert.Contains("The project is still a draft.", messages[^1].ToString());

        // Where the binding does not let the assistant join in, it neither reads nor keeps the message.
        var quiet = await BindAsync(owner, projectId, allowGuests: false, joinIn: false);
        var ignored = await ReplyOfAsync(await DeliverAsync(provider, quiet.Token, "join-3", Sender(member), "What is the deadline of the project?"));
        Assert.Equal(SampleTeamChannelReplyStatuses.Ignored, ignored.Status);
        var after = await host.GetJsonAsync(owner, $"/api/assistant/conversations/{binding.ThreadId}");
        Assert.Equal(messages.Length, after.GetProperty("messages").GetArrayLength());
    }

    [Fact]
    public async Task SPM_425_the_team_channel_gets_every_answer_of_its_thread_once_whoever_wrote_and_a_join_in_too()
    {
        var model = new NhAiScriptedChatClient()
            .RespondWithText("The project is still a draft.")
            .RespondWithText("Its owner decides about the status.")
            .RespondWithText("The deadline is set in the project's plan.");
        host.Model.Use(model);
        var member = await host.CreatePersonAsync();
        var projectId = await host.CreateProjectAsync("POST", host.OwnerId);
        await host.AddMemberAsync(projectId, member, ProjectMemberRole.Participant);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var provider = host.CreateAnonymousClient();
        var binding = await BindAsync(owner, projectId, allowGuests: true, joinIn: true);
        var app = host.Services.GetRequiredService<SampleMessagingProvider>();

        // A guest, whom the application does not know, asks; then a project member. Everyone in the channel gets
        // both answers, in one chat with one sequence.
        Assert.Equal("completed", (await ReplyOfAsync(await DeliverAsync(provider, binding.Token, "post-1", "guest-5", "@assistant What is the status of the project?", "Kim Guest"))).Status);
        Assert.Equal("completed", (await ReplyOfAsync(await DeliverAsync(provider, binding.Token, "post-2", Sender(member), "@assistant Who decides about it?"))).Status);
        var posts = await ChannelPostsAsync(app, binding.ThreadId, 2);
        Assert.Equal(["The project is still a draft.", "Its owner decides about the status."], posts.Select(post => post.Text));
        Assert.All(posts, post => Assert.Null(post.ActorId));

        // Small talk is kept and posts nothing: the rules' note that the assistant stays out stays in the thread.
        Assert.Equal(SampleTeamChannelReplyStatuses.Kept, (await ReplyOfAsync(await DeliverAsync(provider, binding.Token, "post-3", Sender(member), "Lunch at noon?"))).Status);
        await WaitForRunCountAsync(owner, binding.ThreadId, SampleTeamChannelComposition.TriggerId, 1);

        // A question about the project that addresses nobody is kept too; the assistant joins in, and its answer
        // reaches the channel after the others.
        Assert.Equal(SampleTeamChannelReplyStatuses.Kept, (await ReplyOfAsync(await DeliverAsync(provider, binding.Token, "post-4", "guest-5", "What is the deadline of the project?", "Kim Guest"))).Status);
        posts = await ChannelPostsAsync(app, binding.ThreadId, 3);
        Assert.Equal("The deadline is set in the project's plan.", posts[^1].Text);
        Assert.Equal(posts.Select(post => post.Sequence).Order(), posts.Select(post => post.Sequence));
        Assert.Equal(3, posts.Count);
    }

    /// <summary>
    /// SPM-425: the posts in the team channel's chat of the thread once there are <paramref name="count"/>, in order.
    /// </summary>
    private static async Task<IReadOnlyList<SampleMessagingPost>> ChannelPostsAsync(SampleMessagingProvider app, Guid threadId, int count)
    {
        // Generous: the bound only matters when the delivery never comes.
        var deadline = DateTimeOffset.UtcNow.AddSeconds(90);
        while (true)
        {
            var posts = app.Posts.Where(post => post.ConversationId == threadId).ToArray();
            if (posts.Length >= count)
            {
                return posts;
            }

            Assert.True(DateTimeOffset.UtcNow < deadline, $"The team channel got {posts.Length} posts of the thread, not {count}.");
            await Task.Delay(AssistantAgentRunSampleHost.PollInterval, TestContext.Current.CancellationToken);
        }
    }

    private static string Sender(Guid userId)
    {
        return SampleTeamChannel.UserSenderPrefix + userId.ToString("D");
    }

    private static async Task<AssistantTeamChannelBindingViewModel> BindAsync(HttpClient owner, Guid projectId, bool allowGuests, bool joinIn)
    {
        using var response = await owner.PostAsync(
            "/assistant-team-channel/bindings",
            AssistantSampleHost.Json(new { projectId, allowGuests, joinIn }));
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(response.StatusCode == HttpStatusCode.OK, $"The binding answered {response.StatusCode}: {body}");
        return JsonSerializer.Deserialize<AssistantTeamChannelBindingViewModel>(body, Json)!;
    }

    private static Task<HttpResponseMessage> DeliverAsync(
        HttpClient provider,
        string token,
        string deliveryId,
        string senderId,
        string text,
        string? senderName = null)
    {
        return provider.PostAsync(
            "/assistant-team-channel/deliveries",
            AssistantSampleHost.Json(new
            {
                deliveryId,
                token,
                senderId,
                senderName,
                text,
                mentionsAssistant = text.StartsWith("@assistant", StringComparison.Ordinal)
            }));
    }

    private static Task<HttpResponseMessage> DecideAsync(HttpClient provider, string token, string senderId, AssistantChannelApprovalViewModel card)
    {
        return provider.PostAsync(
            "/assistant-team-channel/decisions",
            AssistantSampleHost.Json(new { token, senderId, approvalId = card.ApprovalId, proposalHash = card.ProposalHash, approve = true }));
    }

    private static async Task<AssistantTeamChannelReplyViewModel> ReplyOfAsync(HttpResponseMessage response)
    {
        using (response)
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == HttpStatusCode.OK, $"The channel answered {response.StatusCode}: {body}");
            return JsonSerializer.Deserialize<AssistantTeamChannelReplyViewModel>(body, Json)!;
        }
    }

    private static async Task AssertRefusedAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        using (response)
        {
            var body = await response.Content.ReadAsStringAsync();
            Assert.True(response.StatusCode == status, $"Expected {status} {code}, got {response.StatusCode}: {body}");
            Assert.Equal(code, JsonDocument.Parse(body).RootElement.GetProperty("code").GetString());
        }
    }

    /// <summary>
    /// Waits until the thread has an ended run of <paramref name="triggerId"/>.
    /// </summary>
    private static async Task<NhAssistantRunDto> WaitForRunAsync(HttpClient client, Guid threadId, string triggerId)
    {
        return (await WaitForRunCountAsync(client, threadId, triggerId, 1))[0];
    }

    /// <summary>
    /// Waits until the thread has <paramref name="count"/> ended runs of <paramref name="triggerId"/>, oldest first.
    /// </summary>
    private static async Task<NhAssistantRunDto[]> WaitForRunCountAsync(HttpClient client, Guid threadId, string triggerId, int count)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(90);
        NhAssistantRunDto[] runs = [];
        while (DateTimeOffset.UtcNow < deadline)
        {
            runs = (await client.GetFromJsonAsync<NhAssistantRunListDto>($"/api/assistant/threads/{threadId}/runs", Json, TestContext.Current.CancellationToken))?.Items
                .Where(run => run.TriggerId == triggerId && NhAssistantRunStatuses.IsTerminal(run.Status))
                .OrderBy(run => run.CreatedAt)
                .ToArray() ?? [];
            if (runs.Length >= count)
            {
                return runs;
            }

            await Task.Delay(AssistantAgentRunSampleHost.PollInterval, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException($"The thread {threadId} has {runs.Length} ended runs of trigger {triggerId}, not {count}, within 90 seconds.");
    }
}

/// <summary>
/// SPM-421: the agent run host with the team channel assistant and the team channel's endpoints.
/// </summary>
public sealed class AssistantTeamChannelSampleHost(SamplePostgreSqlServer postgreSql) : AssistantAgentRunSampleHost(postgreSql)
{
    protected override void ConfigureServices(IServiceCollection services)
    {
        base.ConfigureServices(services);
        services.AddControllers().ConfigureApplicationPartManager(manager =>
            manager.FeatureProviders.Add(new TeamChannelController()));
    }

    protected override void ConfigureAssistant(IServiceCollection services)
    {
        base.ConfigureAssistant(services);
        services.AddSampleTeamChannel();
        // SPM-425: the channels' delivery handler, as in Program.cs.
        services.AddSampleAssistantChannelDeliveries();
    }

    private sealed class TeamChannelController : ControllerFeatureProvider
    {
        protected override bool IsController(System.Reflection.TypeInfo typeInfo)
        {
            return typeInfo.AsType() == typeof(AssistantTeamChannelController);
        }
    }
}
