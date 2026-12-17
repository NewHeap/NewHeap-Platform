using System.Net;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using NewHeap.Platform.AI.Chat;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Test;
using NewHeap.Platform.AspNet.Common.DAL.Entities;
using SampleProjectManagement.Api.Composition;
using SampleProjectManagement.Api.Controllers;
using SampleProjectManagement.Api.Models;
using SampleProjectManagement.Api.Services;
using SampleProjectManagement.Core.Services;
using SampleProjectManagement.DAL.Entities;
using Xunit;

namespace SampleProjectManagement.Core.Tests;

/// <summary>
/// SPM-332: a person continues a chat with the project assistant in a messaging app. The person links
/// the chat in the portal; the messaging provider delivers their messages and their answer to an
/// approval card, and the sample's channel runs each turn as that person through
/// <c>INhAssistantConversationTurns</c>: in their active division, with their own rights for every tool,
/// without a request of the person, and with the channel in the audit. SPM-341: the person also starts,
/// reads and stops a chat and answers its question card through <c>INhAssistantConversations</c> and
/// <c>AnswerAsync</c>. SPM-342: the turn's situation names the person and the channel, and the status
/// change names the conversation and the channel of the turn that made it. SPM-349: a proposal guard
/// reads the channel of the call that proposes and keeps the messaging app from proposing to archive a
/// project before any card. SPM-380: the provider's web widget sends the page the person has open, which
/// the turn shows as the person's screen. SPM-383: a turn reports the tools it uses and how long it took,
/// and a turn the provider's webhook gave up on is waited for without polling. SPM-425: the channel receives
/// what the chat gets after every turn and posts it to the messaging app once and in order, also after the app
/// was down.
/// </summary>
public sealed class AssistantMessagingChannelSamplesTests(AssistantMessagingChannelSampleHost host)
    : IClassFixture<AssistantMessagingChannelSampleHost>
{
    private const string LaunchQuestion = "Which status should the launch project get?";

    private static readonly string[] LaunchChoices = ["Active", "On hold", "Closed"];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [Fact]
    public async Task SPM_332_a_person_chats_and_approves_a_status_change_from_the_messaging_app()
    {
        var projectId = Guid.NewGuid();
        host.Model.Use(new NhAiScriptedChatClient()
            .RespondWithFunctionCall("projects_search_v1", new { input = new { query = "roadmap", limit = 5 } })
            .RespondWithText("One roadmap project is visible in your division.")
            .RespondWithFunctionCall("projects_change_status_v1", new { input = new { projectId, status = (int)ProjectStatus.Active } })
            .RespondWithText("The project is active now."));
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var messaging = host.CreateAnonymousClient();
        var conversationId = await host.CreateConversationAsync(owner);
        var token = await LinkAsync(owner, conversationId);

        // The person asks in the messaging app; the tool searches their active division.
        var answer = await AnswerOfAsync(await SendAsync(messaging, "delivery-1", token, "Which roadmap projects exist?"));
        Assert.Equal(("completed", "One roadmap project is visible in your division.", null), (answer.Status, answer.Text, answer.Approval));
        Assert.Contains(host.DivisionId, host.Projects.SearchedDivisions);

        // A delivery the provider repeats starts no second turn, and a forged token none at all.
        using (var repeated = await SendAsync(messaging, "delivery-1", token, "Which roadmap projects exist?"))
        {
            Assert.Equal(HttpStatusCode.Conflict, repeated.StatusCode);
            Assert.Equal(NhAssistantErrorCodes.MessageDuplicate, (await ErrorOfAsync(repeated)).Code);
        }
        using (var forged = await SendAsync(messaging, "delivery-forged", "not-a-token", "Archive everything."))
        {
            Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
            Assert.Equal(SampleAssistantMessagingChannel.DeliveryInvalidCode, (await ErrorOfAsync(forged)).Code);
        }

        // The status change waits for the person's own approval card.
        var waiting = await AnswerOfAsync(await SendAsync(messaging, "delivery-2", token, "Activate the roadmap project."));
        Assert.Equal("waiting-for-approval", waiting.Status);
        var card = waiting.Approval!;
        Assert.DoesNotContain(host.Projects.StatusChanges, change => change.ProjectId == projectId);
        using (var unclear = await DecideAsync(messaging, token, card, "maybe"))
        {
            Assert.Equal(HttpStatusCode.BadRequest, unclear.StatusCode);
        }

        var approved = await AnswerOfAsync(await DecideAsync(messaging, token, card, "yes"));

        Assert.Equal(("completed", "The project is active now."), (approved.Status, approved.Text));
        Assert.Contains(host.Projects.StatusChanges, change => change.ProjectId == projectId && change.Status == ProjectStatus.Active);
        Assert.Contains(
            host.Services.GetRequiredService<SampleAssistantAuditLog>().Events,
            evt => evt.Kind == NhAssistantAuditEventKind.ApprovalApproved
                && evt.ApprovalId == card.ApprovalId
                && evt.Channel == SampleAssistantMessagingChannel.Channel);

        // The portal shows the same chat.
        var conversation = await host.GetJsonAsync(owner, $"/api/assistant/conversations/{conversationId}");
        Assert.Equal("idle", conversation.GetProperty("status").GetString());
        Assert.Contains("The project is active now.", conversation.GetProperty("messages").ToString());
    }

    [Fact]
    public async Task SPM_425_the_messaging_app_receives_every_answer_once_and_in_order_also_after_the_provider_was_down()
    {
        var projectId = Guid.NewGuid();
        host.Model.Use(new NhAiScriptedChatClient()
            .RespondWithText("One roadmap project is visible in your division.")
            .RespondWithText("The launch project is on hold.")
            .RespondWithFunctionCall("projects_change_status_v1", new { input = new { projectId, status = (int)ProjectStatus.Active } })
            .RespondWithText("The project is active now."));
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var messaging = host.CreateAnonymousClient();
        var conversationId = await host.CreateConversationAsync(owner);
        var token = await LinkAsync(owner, conversationId);
        var provider = host.Services.GetRequiredService<SampleMessagingProvider>();

        // The answer reaches the messaging app after the turn, without the webhook or a wait holding it.
        Assert.Equal("completed", (await AnswerOfAsync(await SendAsync(messaging, "delivery-425-1", token, "Which roadmap projects exist?"))).Status);
        var first = Assert.Single(await PostsAsync(provider, conversationId, 1));
        Assert.Equal((1L, NhAssistantConversationDeliveryKinds.Message, "One roadmap project is visible in your division."), (first.Sequence, first.Kind, first.Text));

        // The messaging app is down when the next answer is ready: the turn is not affected, and the platform
        // delivers the answer again once the app is back.
        provider.FailNextPosts(conversationId, 1);
        var second = await AnswerOfAsync(await SendAsync(messaging, "delivery-425-2", token, "And the launch project?"));
        Assert.Equal(("completed", "The launch project is on hold."), (second.Status, second.Text));
        await WaitForAsync(() => provider.FailuresLeft(conversationId) == 0);
        var retried = await PostsAsync(provider, conversationId, 2, retry: true);
        Assert.Equal(
            ["One roadmap project is visible in your division.", "The launch project is on hold."],
            retried.Select(post => post.Text));

        // The approval card the turn waits for reaches the app with the hash the person's reply decides.
        var waiting = await AnswerOfAsync(await SendAsync(messaging, "delivery-425-3", token, "Activate the roadmap project."));
        Assert.Equal("waiting-for-approval", waiting.Status);
        var card = (await PostsAsync(provider, conversationId, 3)).Single(post => post.Kind == NhAssistantConversationDeliveryKinds.Approval);
        Assert.Equal((waiting.Approval!.ApprovalId, waiting.Approval.ProposalHash), (card.ApprovalId!.Value, card.ProposalHash));
        Assert.Equal("completed", (await AnswerOfAsync(await DecideAsync(messaging, token, waiting.Approval, "yes"))).Status);
        var posts = await PostsAsync(provider, conversationId, 4);

        // Every answer once, in the order of its number.
        Assert.Equal("The project is active now.", posts[^1].Text);
        Assert.Equal(posts.Select(post => post.Sequence).Order(), posts.Select(post => post.Sequence));
        Assert.Equal(posts.Count, posts.Select(post => post.Sequence).Distinct().Count());
        Assert.Single(posts.Select(post => post.ActorId).Distinct());
        Assert.Equal(posts[^1].Sequence + 1, (await WaitForChatAsync(conversationId, posts[^1].ActorId, posts[^1].Sequence + 1)).Posted);

        // A repeat is dropped, and a delivery ahead of the one before it waits until that one came.
        var deliveries = new SampleAssistantChannelDeliveries(host.Services.GetRequiredService<SampleMessagingChats>(), provider);
        var chat = Guid.NewGuid();
        await deliveries.HandleAsync(Delivery(chat, 2, "Second."), TestContext.Current.CancellationToken);
        Assert.Empty(provider.Posts.Where(post => post.ConversationId == chat));
        await deliveries.HandleAsync(Delivery(chat, 1, "First."), TestContext.Current.CancellationToken);
        await deliveries.HandleAsync(Delivery(chat, 1, "First."), TestContext.Current.CancellationToken);
        Assert.Equal(["First.", "Second."], provider.Posts.Where(post => post.ConversationId == chat).Select(post => post.Text));
        Assert.Equal(1, host.Services.GetRequiredService<SampleMessagingChats>().Of(chat, "person").Repeats);
    }

    [Fact]
    public async Task SPM_383_a_channel_shows_the_tools_of_a_turn_and_waits_for_one_its_webhook_gave_up_on()
    {
        var model = new HeldChatClient(new NhAiScriptedChatClient()
            .RespondWithFunctionCall("projects_search_v1", new { input = new { query = "roadmap", limit = 5 } })
            .RespondWithText("One roadmap project is visible in your division."));
        host.Model.Use(model);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var messaging = host.CreateAnonymousClient();
        var conversationId = await host.CreateConversationAsync(owner);
        var token = await LinkAsync(owner, conversationId);

        // The provider's webhook gives up while the model is still thinking; the turn goes on.
        using var gaveUp = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        var delivery = messaging.PostAsync(
            "/assistant-channel/messages",
            AssistantSampleHost.Json(new { deliveryId = "delivery-wait", token, text = "Which roadmap projects exist?" }),
            gaveUp.Token);
        await model.WaitForCallAsync();
        await gaveUp.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => delivery);

        var running = await AnswerOfAsync(await WaitAsync(messaging, token, seconds: 0));
        Assert.Equal(("running", null), (running.Status, running.Text));

        // A later delivery waits for the same turn, without the channel reading the chat over and over.
        var waiting = WaitAsync(messaging, token, seconds: SampleAssistantMessagingChannel.MaxWaitSeconds);
        model.Release();
        var answer = await AnswerOfAsync(await waiting);

        Assert.Equal(("completed", "One roadmap project is visible in your division."), (answer.Status, answer.Text));

        // The next turn runs while the channel holds it, so it reports its tools and its time.
        host.Model.Use(new NhAiScriptedChatClient()
            .RespondWithFunctionCall("projects_search_v1", new { input = new { query = "launch", limit = 5 } })
            .RespondWithText("No launch project is visible."));
        var followed = await AnswerOfAsync(await SendAsync(messaging, "delivery-followed", token, "And the launch?"));
        Assert.Equal("completed", followed.Status);
        Assert.Single(followed.Tools);
        Assert.True(followed.Milliseconds > 0);

        // A link of nobody and a wait outside its bound are refused.
        using var forged = await WaitAsync(messaging, "not-a-token", seconds: 0);
        Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
        using var tooLong = await WaitAsync(messaging, token, seconds: SampleAssistantMessagingChannel.MaxWaitSeconds + 1);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
    }

    [Fact]
    public async Task SPM_382_the_chat_profile_sets_how_hard_its_model_thinks()
    {
        var model = new NhAiScriptedChatClient().RespondWithText("Done.");
        host.Model.Use(model);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var messaging = host.CreateAnonymousClient();
        var conversationId = await host.CreateConversationAsync(owner);
        var token = await LinkAsync(owner, conversationId);

        await AnswerOfAsync(await SendAsync(messaging, "delivery-reasoning", token, "Say done."));

        Assert.Equal(Microsoft.Extensions.AI.ReasoningEffort.Low, model.Requests.Single().Options!.Reasoning!.Effort);
    }

    [Fact]
    public async Task SPM_332_a_link_to_someone_elses_chat_finds_nothing()
    {
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var outsider = host.CreateClient(host.OutsiderId.ToString());
        using var messaging = host.CreateAnonymousClient();
        var conversationId = await host.CreateConversationAsync(owner);

        // The outsider links the owner's chat to their own messaging app: the turn would run as the
        // outsider, who does not take part in it.
        var token = await LinkAsync(outsider, conversationId);
        using var sent = await SendAsync(messaging, "delivery-outsider", token, "What is in this chat?");

        Assert.Equal(HttpStatusCode.NotFound, sent.StatusCode);
        Assert.Equal(NhAssistantErrorCodes.ConversationNotFound, (await ErrorOfAsync(sent)).Code);
        var conversation = await host.GetJsonAsync(owner, $"/api/assistant/conversations/{conversationId}");
        Assert.Empty(conversation.GetProperty("messages").EnumerateArray());
    }

    [Fact]
    public async Task SPM_341_a_person_starts_reads_answers_and_stops_a_chat_from_the_messaging_app()
    {
        host.Model.Use(new NhAiScriptedChatClient()
            .RespondWithFunctionCall("ask_question", new { question = LaunchQuestion, choices = LaunchChoices }, "call-ask")
            .RespondWithText("I will put the launch project on hold.")
            .RespondWithFunctionCall("ask_question", new { question = LaunchQuestion, choices = LaunchChoices }, "call-ask-again"));
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var outsider = host.CreateClient(host.OutsiderId.ToString());
        using var messaging = host.CreateAnonymousClient();
        var linked = await LinkAsync(owner, await host.CreateConversationAsync(owner));

        // The person starts a chat with the status advisor from the messaging app, which continues there.
        using (var unknown = await PostAsync(messaging, "chats", new { token = linked, agentId = "no-such-agent" }))
        {
            Assert.Equal(HttpStatusCode.NotFound, unknown.StatusCode);
            Assert.Equal(NhAssistantErrorCodes.AgentNotFound, (await ErrorOfAsync(unknown)).Code);
        }
        var started = await ReadAsync<AssistantChannelChatViewModel>(await PostAsync(
            messaging,
            "chats",
            new { token = linked, agentId = SampleStatusAdvisorComposition.AgentId, title = "Launch project" }));
        Assert.Equal(("idle", "Launch project", null), (started.Chat.Status, started.Chat.Title, started.Chat.LastAnswer));
        var token = started.Token;

        // The advisor asks; the messaging app shows the question card, also when it reads the chat later.
        var asked = await AnswerOfAsync(await SendAsync(messaging, "delivery-341-1", token, "Change the status of the launch project."));
        Assert.Equal("waiting-for-approval", asked.Status);
        var card = asked.Question!;
        Assert.Equal(LaunchQuestion, card.Question);
        Assert.Equal(LaunchChoices, card.Choices);
        var waiting = await ReadAsync<AssistantChannelChatStateViewModel>(await PostAsync(messaging, "chat", new { token }));
        Assert.Equal(("waiting-for-approval", card.QuestionId), (waiting.Status, waiting.Question!.QuestionId));

        // A reply that names no choice answers nothing; the card's number answers.
        using (var unclear = await PostAsync(messaging, "answers", new { token, questionId = card.QuestionId, text = "perhaps" }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, unclear.StatusCode);
            Assert.Equal(SampleAssistantMessagingChannel.DeliveryInvalidCode, (await ErrorOfAsync(unclear)).Code);
        }
        var answered = await AnswerOfAsync(await PostAsync(messaging, "answers", new { token, questionId = card.QuestionId, text = "2" }));
        Assert.Equal(("completed", "I will put the launch project on hold.", null), (answered.Status, answered.Text, answered.Question));
        // A repeated delivery of the same reply finds the question answered.
        using (var again = await PostAsync(messaging, "answers", new { token, questionId = card.QuestionId, text = "2" }))
        {
            Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
            Assert.Equal(NhAssistantErrorCodes.QuestionNotPending, (await ErrorOfAsync(again)).Code);
        }
        var audit = host.Services.GetRequiredService<SampleAssistantAuditLog>().Events;
        Assert.Contains(audit, evt => evt.Kind == NhAssistantAuditEventKind.QuestionAnswered
            && evt.InvocationId == card.QuestionId
            && evt.Channel == SampleAssistantMessagingChannel.Channel);

        // The person stops the next question from the messaging app; someone else's link finds nothing.
        var second = await AnswerOfAsync(await SendAsync(messaging, "delivery-341-2", token, "Ask me again."));
        Assert.NotNull(second.Question);
        var chatId = (await host.GetJsonAsync(owner, "/api/assistant/conversations")).GetProperty("items").EnumerateArray()
            .Single(item => item.GetProperty("title").GetString() == "Launch project")
            .GetProperty("id")
            .GetGuid();
        var outsiderToken = await LinkAsync(outsider, chatId);
        using (var foreign = await PostAsync(messaging, "stops", new { token = outsiderToken }))
        {
            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
            Assert.Equal(NhAssistantErrorCodes.ConversationNotFound, (await ErrorOfAsync(foreign)).Code);
        }
        using (var stopped = await PostAsync(messaging, "stops", new { token }))
        {
            Assert.Equal(HttpStatusCode.NoContent, stopped.StatusCode);
        }
        var idle = await ReadAsync<AssistantChannelChatStateViewModel>(await PostAsync(messaging, "chat", new { token }));
        Assert.Equal(("idle", null), (idle.Status, idle.Question));
        // The portal shows the same chat with the stopped question.
        var portal = await host.GetJsonAsync(owner, $"/api/assistant/conversations/{chatId}");
        Assert.Contains("\"status\":\"cancelled\"", portal.GetProperty("messages").GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SPM_342_the_turn_of_the_messaging_app_names_its_person_conversation_and_channel()
    {
        var projectId = Guid.NewGuid();
        var model = new NhAiScriptedChatClient()
            .RespondWithFunctionCall("projects_change_status_v1", new { input = new { projectId, status = (int)ProjectStatus.OnHold } })
            .RespondWithText("The project is on hold now.");
        host.Model.Use(model);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var messaging = host.CreateAnonymousClient();
        var conversationId = await host.CreateConversationAsync(owner);
        var token = await LinkAsync(owner, conversationId);

        var waiting = await AnswerOfAsync(await SendAsync(messaging, "delivery-342", token, "Put the launch project on hold."));
        var approved = await AnswerOfAsync(await DecideAsync(messaging, token, waiting.Approval!, "yes"));

        Assert.Equal("completed", approved.Status);
        // The situation names the person from the user store and the channel, without their request.
        var instructions = model.Requests[0].Options!.Instructions!;
        Assert.Contains("- User: owner@sample.localhost", instructions, StringComparison.Ordinal);
        Assert.Contains("- Channel: messaging app; answer in a few short sentences of plain text", instructions, StringComparison.Ordinal);
        // The status change names the chat and the channel of the turn that made it.
        var cause = host.Projects.ChangeCauses.Single(change => change.ProjectId == projectId).Cause!;
        Assert.Equal((conversationId, SampleAssistantMessagingChannel.Channel), (cause.ConversationId, cause.Channel));
    }

    [Fact]
    public async Task SPM_380_the_web_widget_shows_the_assistant_the_page_the_person_has_open()
    {
        var projectId = Guid.NewGuid();
        var model = new NhAiScriptedChatClient()
            .RespondWithText("You are looking at the roadmap project.")
            .RespondWithText("Nothing else is open.");
        host.Model.Use(model);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var messaging = host.CreateAnonymousClient();
        var conversationId = await host.CreateConversationAsync(owner);
        var token = await LinkAsync(owner, conversationId);
        var page = new
        {
            route = $"/projects/{projectId}",
            title = "Roadmap <draft>",
            entities = new[] { new { type = "project", id = projectId.ToString(), label = "Roadmap" } }
        };

        var answer = await AnswerOfAsync(await SendAsync(messaging, "delivery-380", token, "What am I looking at?", page));

        Assert.Equal(("completed", "You are looking at the roadmap project."), (answer.Status, answer.Text));
        // The turn shows the page as the person's screen, cleaned as the portal's own messages are.
        Assert.Contains(
            $"<page-data>\n- Route: /projects/{projectId}\n- Title: Roadmap ‹draft›\n- Entity: project {projectId} (Roadmap)\n</page-data>",
            model.Requests[0].Options!.Instructions,
            StringComparison.Ordinal);

        // A page the platform would not keep whole, here more records than the five it shows, is refused
        // with the portal endpoint's code and status, and starts no turn.
        var crowded = new
        {
            route = "/projects",
            title = (string?)null,
            entities = Enumerable.Range(1, 6).Select(index => new { type = "project", id = index.ToString(), label = (string?)null }).ToArray()
        };
        using (var refused = await SendAsync(messaging, "delivery-380-crowded", token, "And these?", crowded))
        {
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            Assert.Equal(NhAssistantErrorCodes.MessageInvalid, (await ErrorOfAsync(refused)).Code);
        }
        Assert.Single(model.Requests);

        // A message from the messaging app itself carries no page.
        await AnswerOfAsync(await SendAsync(messaging, "delivery-380-app", token, "Anything else?"));
        Assert.DoesNotContain("<page-data>", model.Requests[1].Options!.Instructions, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SPM_349_the_messaging_app_does_not_propose_to_archive_a_project_and_reads_why_before_any_card()
    {
        var projectId = Guid.NewGuid();
        var model = new NhAiScriptedChatClient()
            .RespondWithFunctionCall("projects_change_status_v1", new { input = new { projectId, status = (int)ProjectStatus.Archived } })
            .RespondWithText("Archive the project in the portal, where you choose what to keep.")
            .RespondWithFunctionCall("projects_change_status_v1", new { input = new { projectId, status = (int)ProjectStatus.Archived } })
            .RespondWithText("Approve the archiving first.");
        host.Model.Use(model);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var messaging = host.CreateAnonymousClient();
        var conversationId = await host.CreateConversationAsync(owner);
        var token = await LinkAsync(owner, conversationId);

        // The proposal guard knows the call came from the messaging app: nothing is proposed, so no card.
        var answer = await AnswerOfAsync(await SendAsync(messaging, "delivery-349", token, "Archive the launch project."));

        Assert.Equal(("completed", null), (answer.Status, answer.Approval));
        var result = JsonSerializer.Serialize(Assert.Single(model.FunctionResults).Result);
        Assert.Contains(NhAssistantErrorCodes.ProposalNotNeeded, result, StringComparison.Ordinal);
        Assert.Contains(ProjectArchiveChannelProposalGuard.ArchiveInPortalCode, result, StringComparison.Ordinal);
        Assert.Contains("Archive the project in the portal, where you choose what to keep.", result, StringComparison.Ordinal);
        Assert.DoesNotContain(host.Projects.StatusChanges, change => change.ProjectId == projectId);

        // The same chat in the portal proposes it, and the card waits for the person.
        var events = await host.SendAsync(owner, conversationId, "Archive the launch project.");

        var card = Assert.Single(events, evt => evt.Name == "approval.required").Data;
        Assert.Equal(ProjectAiTools.ChangeStatusToolId, card.GetProperty("toolId").GetString());
        Assert.Equal("waiting-for-approval", events[^1].Data.GetProperty("status").GetString());
        Assert.DoesNotContain(host.Projects.StatusChanges, change => change.ProjectId == projectId);
    }

    [Fact]
    public async Task SPM_332_only_the_persons_own_session_links_a_chat_and_a_password_change_or_revocation_ends_its_links()
    {
        var personId = await host.CreatePersonAsync();
        using var person = host.CreateClient(personId.ToString());
        using var impersonated = host.CreateImpersonationClient(personId.ToString(), host.OwnerId.ToString());
        using var messaging = host.CreateAnonymousClient();
        var conversationId = await host.CreateConversationAsync(person);

        // An administrator who impersonates the person gets no link: it would act as the person after
        // the impersonation ended.
        using (var refused = await impersonated.PostAsync(
            "/assistant-channel/links",
            AssistantSampleHost.Json(new { conversationId }),
            TestContext.Current.CancellationToken))
        {
            Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
            Assert.Equal(NhAssistantErrorCodes.NotAllowedWhileImpersonating, (await ErrorOfAsync(refused)).Code);
        }

        // The person's own link works, and a chat started through it, or through that chat's link,
        // expires with it instead of getting a fresh lifetime.
        var link = await LinkWithExpiryAsync(person, conversationId);
        Assert.Equal("idle", (await ReadAsync<AssistantChannelChatStateViewModel>(await PostAsync(messaging, "chat", new { token = link.Token }))).Status);
        var started = await ReadAsync<AssistantChannelChatViewModel>(await PostAsync(
            messaging,
            "chats",
            new { token = link.Token, agentId = SampleStatusAdvisorComposition.AgentId }));
        var startedAgain = await ReadAsync<AssistantChannelChatViewModel>(await PostAsync(
            messaging,
            "chats",
            new { token = started.Token, agentId = SampleStatusAdvisorComposition.AgentId }));
        Assert.Equal(link.ExpiresAt, started.ExpiresAt);
        Assert.Equal(link.ExpiresAt, startedAgain.ExpiresAt);

        // A password change or a revocation of the person's sessions replaces the security stamp, and
        // every link of the person ends with it.
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<NhUser>>();
            Assert.True((await users.UpdateSecurityStampAsync((await users.FindByIdAsync(personId.ToString()))!)).Succeeded);
        }
        foreach (var token in new[] { link.Token, started.Token, startedAgain.Token })
        {
            using var ended = await PostAsync(messaging, "chat", new { token });
            Assert.Equal(HttpStatusCode.BadRequest, ended.StatusCode);
            Assert.Equal(SampleAssistantMessagingChannel.DeliveryInvalidCode, (await ErrorOfAsync(ended)).Code);
        }
        using (var renewal = await PostAsync(messaging, "chats", new { token = started.Token, agentId = SampleStatusAdvisorComposition.AgentId }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, renewal.StatusCode);
        }

        // Linking again in the person's own session works with the new stamp.
        var relinked = await LinkAsync(person, conversationId);
        Assert.Equal("idle", (await ReadAsync<AssistantChannelChatStateViewModel>(await PostAsync(messaging, "chat", new { token = relinked }))).Status);
    }

    private static async Task<string> LinkAsync(HttpClient client, Guid conversationId)
    {
        return (await LinkWithExpiryAsync(client, conversationId)).Token;
    }

    private static async Task<AssistantChannelLinkViewModel> LinkWithExpiryAsync(HttpClient client, Guid conversationId)
    {
        using var response = await client.PostAsync(
            "/assistant-channel/links",
            AssistantSampleHost.Json(new { conversationId }),
            TestContext.Current.CancellationToken);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<AssistantChannelLinkViewModel>(Json, TestContext.Current.CancellationToken))!;
    }

    /// <summary>
    /// SPM-425: the posts of the chat in the messaging app once there are <paramref name="count"/>, in order. With
    /// <paramref name="retry"/> the clock moves on while it waits, so a delivery the provider refused is tried again.
    /// </summary>
    private async Task<IReadOnlyList<SampleMessagingPost>> PostsAsync(
        SampleMessagingProvider provider,
        Guid conversationId,
        int count,
        bool retry = false)
    {
        IReadOnlyList<SampleMessagingPost> posts = [];
        await WaitForAsync(() =>
        {
            posts = provider.Posts.Where(post => post.ConversationId == conversationId).ToArray();
            if (posts.Count < count && retry)
            {
                // The platform tries a delivery again a few seconds later on the application's clock.
                host.Clock.Advance(TimeSpan.FromSeconds(5));
            }

            return posts.Count >= count;
        });
        return posts;
    }

    /// <summary>
    /// SPM-425: the chat in the messaging app once the channel passed over <paramref name="sequence"/>, such as
    /// the end of a turn that completed, which it does not post.
    /// </summary>
    private async Task<SampleMessagingChat> WaitForChatAsync(Guid conversationId, string actorId, long sequence)
    {
        var chat = host.Services.GetRequiredService<SampleMessagingChats>().Of(conversationId, actorId);
        await WaitForAsync(() => chat.Posted >= sequence);
        return chat;
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        // Generous: the bound only matters when the delivery never comes.
        var deadline = DateTime.UtcNow.AddSeconds(60);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < deadline, "The messaging app did not receive the delivery.");
            await Task.Delay(AssistantAgentRunSampleHost.PollInterval, TestContext.Current.CancellationToken);
        }
    }

    private static NhAssistantConversationDelivery Delivery(Guid conversationId, long sequence, string text)
    {
        return new NhAssistantConversationDelivery(
            Guid.NewGuid(),
            conversationId,
            SampleAssistantMessagingChannel.Channel,
            "person",
            sequence,
            NhAssistantConversationDeliveryKinds.Message,
            Guid.NewGuid())
        {
            Message = new NhAssistantMessageDto(Guid.NewGuid(), NhAssistantMessageRoles.Assistant, DateTimeOffset.UtcNow, [new NhAssistantTextPartDto(text)])
        };
    }

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string deliveryId, string token, string text)
    {
        return client.PostAsync(
            "/assistant-channel/messages",
            AssistantSampleHost.Json(new { deliveryId, token, text }),
            TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// SPM-380: a message the provider's web widget delivers with the page the person has open.
    /// </summary>
    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string deliveryId, string token, string text, object page)
    {
        return client.PostAsync(
            "/assistant-channel/messages",
            AssistantSampleHost.Json(new { deliveryId, token, text, page }),
            TestContext.Current.CancellationToken);
    }

    private static Task<HttpResponseMessage> DecideAsync(HttpClient client, string token, AssistantChannelApprovalViewModel card, string text)
    {
        return client.PostAsync(
            "/assistant-channel/decisions",
            AssistantSampleHost.Json(new { token, approvalId = card.ApprovalId, proposalHash = card.ProposalHash, text }),
            TestContext.Current.CancellationToken);
    }

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string path, object body)
    {
        return client.PostAsync(
            "/assistant-channel/" + path,
            AssistantSampleHost.Json(body),
            TestContext.Current.CancellationToken);
    }

    private static async Task<T> ReadAsync<T>(HttpResponseMessage response)
    {
        using (response)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<T>(Json, TestContext.Current.CancellationToken))!;
        }
    }

    private static Task<HttpResponseMessage> WaitAsync(HttpClient client, string token, int seconds)
    {
        return client.PostAsync(
            "/assistant-channel/waits",
            AssistantSampleHost.Json(new { token, seconds }),
            TestContext.Current.CancellationToken);
    }

    private static async Task<AssistantChannelAnswerViewModel> AnswerOfAsync(HttpResponseMessage response)
    {
        using (response)
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return (await response.Content.ReadFromJsonAsync<AssistantChannelAnswerViewModel>(Json, TestContext.Current.CancellationToken))!;
        }
    }

    private static async Task<AssistantChannelErrorViewModel> ErrorOfAsync(HttpResponseMessage response)
    {
        return (await response.Content.ReadFromJsonAsync<AssistantChannelErrorViewModel>(Json, TestContext.Current.CancellationToken))!;
    }
}

/// <summary>
/// SPM-383: holds the first model call until the test releases it, as a model that takes its time.
/// </summary>
internal sealed class HeldChatClient(IChatClient inner) : IChatClient
{
    private readonly SemaphoreSlim _called = new(0);
    private readonly SemaphoreSlim _released = new(0);
    private int _calls;

    public Task WaitForCallAsync()
    {
        return _called.WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
    }

    public void Release()
    {
        _released.Release();
    }

    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        return inner.GetResponseAsync(messages, options, cancellationToken);
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        if (Interlocked.Increment(ref _calls) == 1)
        {
            _called.Release();
            await _released.WaitAsync(cancellationToken);
        }

        await foreach (var update in inner.GetStreamingResponseAsync(messages, options, cancellationToken))
        {
            yield return update;
        }
    }

    public object? GetService(Type serviceType, object? serviceKey = null)
    {
        return inner.GetService(serviceType, serviceKey);
    }

    public void Dispose()
    {
        _called.Dispose();
        _released.Dispose();
    }
}

/// <summary>
/// SPM-332: the agent run host with the messaging channel and its controller, as in Program.cs.
/// </summary>
public sealed class AssistantMessagingChannelSampleHost(SamplePostgreSqlServer postgreSql) : AssistantAgentRunSampleHost(postgreSql)
{
    protected override void ConfigureServices(IServiceCollection services)
    {
        base.ConfigureServices(services);
        services.AddControllers().ConfigureApplicationPartManager(manager =>
            manager.FeatureProviders.Add(new ChannelController()));
    }

    protected override void ConfigureAssistant(IServiceCollection services)
    {
        base.ConfigureAssistant(services);
        services.AddScoped<SampleAssistantMessagingChannel>();
        // SPM-425: the channel's delivery handler, as in Program.cs.
        services.AddSampleAssistantChannelDeliveries();
    }

    private sealed class ChannelController : ControllerFeatureProvider
    {
        protected override bool IsController(System.Reflection.TypeInfo typeInfo)
        {
            return typeInfo.AsType() == typeof(AssistantChannelController);
        }
    }
}
