using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Resources;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.SignalR.Client;
using System.Security.Claims;
using Hangfire;
using Hangfire.InMemory;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NewHeap.Platform.AI.Chat;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.AspNet.Live;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AspNet.Common;
using NewHeap.Platform.AspNet.Common.DAL.Entities;
using NewHeap.Platform.AspNet.Common.Extensions;
using NewHeap.Platform.AspNet.Common.Models.Mutate;
using NewHeap.Platform.AspNet.Common.Models.Options;
using NewHeap.Platform.AspNet.Common.Models.View;
using NewHeap.Platform.AspNet.Common.PostgreSql;
using NewHeap.Platform.AspNet.Common.Services;
using NewHeap.Platform.AI;
using SampleProjectManagement.Api.Controllers;
using NewHeap.Platform.Common;
using NewHeap.Platform.Common.Actors;
using NewHeap.Platform.Common.Identity.Claims;
using NewHeap.Platform.AI.AspNet.Mvc;
using NewHeap.Platform.AI.AspNet;
using NewHeap.Platform.AI.Test;
using NewHeap.Platform.Common.Events;
using NewHeap.Platform.Common.Models;
using SampleProjectManagement.Api.Composition;
using SampleProjectManagement.Api.Events;
using SampleProjectManagement.Api.Models;
using SampleProjectManagement.Api.Services;
using SampleProjectManagement.Core;
using SampleProjectManagement.Core.Events;
using SampleProjectManagement.Core.Models.Mutate;
using SampleProjectManagement.Core.Services;
using SampleProjectManagement.Core.Utilities;
using SampleProjectManagement.DAL;
using SampleProjectManagement.DAL.Entities;
using NSubstitute;
using Xunit;

namespace SampleProjectManagement.Core.Tests;

/// <summary>
/// SPM-268 to SPM-271: the intake reviewer starts on its own when a project is created, answers
/// for its runs itself and records proposals that people on the project decide. Runs and approved
/// proposals execute as background operations through Hangfire, as in Program.cs.
/// </summary>
public sealed class AssistantAgentRunSamplesTests(AssistantAgentRunSampleHost host)
    : IClassFixture<AssistantAgentRunSampleHost>, IAsyncLifetime
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>
    /// How the planner's shadow variant describes its deadline skill to triage (SPM-288).
    /// </summary>
    private const string VariantDeadlineSkill = "only when less than a third";

    /// <summary>
    /// The tests share one host, so each starts when the host has settled
    /// (<see cref="AssistantAgentRunSampleHost.BeginTestAsync"/>): the runs and turns of the tests before it
    /// have ended, and what they still start later never takes a model this test installs.
    /// </summary>
    public async ValueTask InitializeAsync()
    {
        await host.BeginTestAsync();
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task A_created_project_starts_the_intake_reviewer_whose_proposal_a_second_approver_executes()
    {
        // SPM-268
        var project = await host.CreateProjectAsync("INTAKE", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);

        var receipts = await host.PublishProjectCreatedAsync(project, createdBy: host.OwnerId);

        var receipt = Assert.Single(receipts);
        Assert.Equal(SampleIntakeReviewerComposition.TriggerId, receipt.TriggerId);
        Assert.Equal(NhAssistantTriggerOutcomes.Started, receipt.Outcome);
        var conversationId = receipt.ConversationId!.Value;
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        using var outsider = host.CreateClient(host.OutsiderId.ToString());

        var proposal = await WaitForProposalAsync(owner, conversationId, NhAssistantApprovalStatuses.Pending);
        Assert.Equal(ProjectAiTools.ChangeStatusToolId, proposal.ToolId);
        Assert.Equal(NhAssistantApprovalModes.Deferred, proposal.Mode);
        Assert.Equal(SampleIntakeReviewerComposition.ApprovalPolicyId, proposal.PolicyId);
        Assert.Equal("agent", proposal.GrantSource);
        Assert.Equal(receipt.RunId, proposal.RunId);
        // Approvers read the application's localized explanation instead of the tool input.
        var resources = new ResourceManager(typeof(SampleAssistantToolPresenter));
        var presentation = Assert.IsType<NhAssistantApprovalPresentationDto>(proposal.Presentation);
        Assert.Contains(
            presentation.ToolDisplayName,
            new[] { "en-US", "nl-NL" }.Select(culture =>
                resources.GetString("ToolProjectStatusChange", CultureInfo.GetCultureInfo(culture))));
        Assert.DoesNotContain("ApprovalProjectStatusSummary", presentation.Summary);
        // The project, and its status from the current to the proposed value.
        Assert.Equal(2, presentation.Fields.Count);
        Assert.NotNull(presentation.Fields[1].CurrentValue);
        Assert.NotNull(presentation.Fields[1].Change);
        // The proposal is recorded during the run's turn; the run ends after the model's answer.
        var run = Assert.Single(await WaitForRunCountAsync(owner, conversationId, 1));
        Assert.Equal(NhAssistantRunStatuses.Completed, run.Status);
        Assert.Equal(1, run.ProposalCount);
        Assert.Equal(SampleIntakeReviewerComposition.AgentId, proposal.AgentId);

        // The run's background operation belongs to the agent, not to the person who created the
        // project, and nothing changed before an approver decided.
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<SampleProjectManagementDbContext>();
            var operation = await dbContext.Set<NhBackgroundOperation>()
                .AsNoTracking()
                .SingleAsync(item => item.Id == run.BackgroundOperationId);
            Assert.Equal(NhAssistantAgentRunOperationTypes.Run, operation.OperationType);
            Assert.Equal(NhBackgroundOperationOwnerKind.Agent, operation.OwnerKind);
            Assert.Null(operation.OwnerUserId);
            Assert.Equal(ProjectSubjects.Type, operation.DomainObjectType);
            Assert.Equal(project.ToString("D"), operation.DomainObjectId);
        }
        Assert.DoesNotContain(host.Projects.StatusChanges, change => change.ProjectId == project);

        // People outside the project do not see the thread; the creator may not approve.
        var hidden = await outsider.GetAsync($"/api/assistant/threads/{conversationId}/proposals");
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        var ownDecision = await DecideAsync(owner, proposal, "approve");
        Assert.Equal(HttpStatusCode.Forbidden, ownDecision.StatusCode);
        Assert.Contains(NhAssistantErrorCodes.FourEyesRequired, await ownDecision.Content.ReadAsStringAsync());

        // SPM-277: the assistant panel reads from the thread itself who decides each proposal: the
        // second approver may, the creator is kept out by four-eyes, and the trigger's message
        // reads as an event instead of a person.
        var colleagueThread = await ReadConversationAsync(colleague, conversationId);
        Assert.Equal(NhAssistantConversationKinds.Thread, colleagueThread.Kind);
        Assert.Equal("approver", colleagueThread.Thread!.Role);
        var colleagueRight = Assert.Single(colleagueThread.Thread.Decisions);
        Assert.Equal(proposal.ApprovalId, colleagueRight.ApprovalId);
        Assert.Equal(proposal.RunId, colleagueRight.RunId);
        Assert.True(colleagueRight.CanDecide);
        var ownerRight = Assert.Single((await ReadConversationAsync(owner, conversationId)).Thread!.Decisions);
        Assert.False(ownerRight.CanDecide);
        Assert.Equal(NhAssistantErrorCodes.FourEyesRequired, ownerRight.ReasonCode);
        var trigger = colleagueThread.Messages.First(message => message.Role == NhAssistantMessageRoles.User);
        Assert.Equal(NhAssistantMessageAuthorKinds.Trigger, trigger.AuthorKind);

        var inbox = await colleague.GetFromJsonAsync<NhAssistantInboxDto>("/api/assistant/approvals/inbox", Json);
        var waiting = Assert.Single(inbox!.Items, item => item.ApprovalId == proposal.ApprovalId);
        // SPM-301: the inbox and the conversation name the project type and link to the project.
        Assert.Equal("Project", waiting.SubjectTypeName);
        Assert.Equal($"/management/intake-reviews?project={project:D}", waiting.SubjectLink);
        Assert.Equal(waiting.SubjectLink, colleagueThread.Thread.SubjectLink);
        var decision = await DecideAsync(colleague, proposal, "approve");
        Assert.Equal(HttpStatusCode.OK, decision.StatusCode);

        var executed = await WaitForProposalAsync(owner, conversationId, NhAssistantApprovalStatuses.Executed);
        Assert.Equal(host.ColleagueId.ToString(), executed.DecidedByActorId);
        Assert.Contains(host.Projects.StatusChanges, change => change.ProjectId == project && change.Status == ProjectStatus.Active);
        Assert.Empty((await ReadConversationAsync(colleague, conversationId)).Thread!.Decisions);
    }

    [Fact]
    public async Task An_approver_answers_the_intake_reviewers_proposal_with_a_messaging_reply_that_decides_as_that_approver()
    {
        // SPM-268: a channel of the application decides through INhAssistantProposalDecisionService.
        var project = await host.CreateProjectAsync("REPLY", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        var receipt = Assert.Single(await host.PublishProjectCreatedAsync(project, createdBy: host.OwnerId));
        var conversationId = receipt.ConversationId!.Value;
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var messaging = host.CreateAnonymousClient();
        var proposal = await WaitForProposalAsync(owner, conversationId, NhAssistantApprovalStatuses.Pending);

        // The application asks only people who may decide: four eyes keep the project's creator out,
        // and someone outside the project is no approver.
        TaskResult<SampleApprovalReplyOffer> ownerOffer;
        TaskResult<SampleApprovalReplyOffer> outsiderOffer;
        TaskResult<SampleApprovalReplyOffer> offer;
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var channel = scope.ServiceProvider.GetRequiredService<SampleApprovalReplyChannel>();
            ownerOffer = await channel.OfferAsync(proposal.ApprovalId, host.OwnerId, CancellationToken.None);
            outsiderOffer = await channel.OfferAsync(proposal.ApprovalId, host.OutsiderId, CancellationToken.None);
            offer = await channel.OfferAsync(proposal.ApprovalId, host.ColleagueId, CancellationToken.None);
        }
        Assert.Equal(NhAssistantErrorCodes.FourEyesRequired, FirstCode(ownerOffer));
        Assert.Equal(NhAssistantErrorCodes.ApprovalPolicyDenied, FirstCode(outsiderOffer));
        Assert.True(offer.Success);
        Assert.Equal(proposal.ExpiresAt, offer.Data!.ExpiresAt);
        // SPM-271: the project is as the reviewer saw it.
        Assert.False(offer.Data.SubjectChanged);

        // A token the application did not issue, or an answer that is neither yes nor no, decides
        // nothing.
        using (var forged = await ReplyAsync(messaging, "delivery-forged", "not-a-token", "yes"))
        {
            Assert.Equal(HttpStatusCode.BadRequest, forged.StatusCode);
            Assert.Equal(SampleApprovalReplyChannel.ReplyInvalidCode, (await forged.Content.ReadFromJsonAsync<ApprovalReplyErrorViewModel>(Json))!.Code);
        }
        using (var unclear = await ReplyAsync(messaging, "delivery-unclear", offer.Data.Token, "maybe"))
        {
            Assert.Equal(HttpStatusCode.BadRequest, unclear.StatusCode);
        }

        // The reply approves as the colleague, and the provider's second delivery of it returns that
        // decision; another answer afterwards is refused as for any decided proposal.
        using (var approved = await ReplyAsync(messaging, "delivery-1", offer.Data.Token, "yes"))
        {
            Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
            var decided = (await approved.Content.ReadFromJsonAsync<ApprovalReplyViewModel>(Json))!;
            Assert.Equal((proposal.ApprovalId, "approve", false), (decided.ApprovalId, decided.Decision, decided.Duplicate));
        }
        using (var redelivered = await ReplyAsync(messaging, "delivery-1", offer.Data.Token, "yes"))
        {
            Assert.Equal(HttpStatusCode.OK, redelivered.StatusCode);
            Assert.True((await redelivered.Content.ReadFromJsonAsync<ApprovalReplyViewModel>(Json))!.Duplicate);
        }
        using (var changedMind = await ReplyAsync(messaging, "delivery-2", offer.Data.Token, "no"))
        {
            Assert.Equal(HttpStatusCode.Conflict, changedMind.StatusCode);
            Assert.Equal(NhAssistantErrorCodes.ApprovalNotPending, (await changedMind.Content.ReadFromJsonAsync<ApprovalReplyErrorViewModel>(Json))!.Code);
        }

        // The approved proposal executes once, decided by the colleague, and the audit names the
        // channel and the delivery without the proposal's content.
        var executed = await WaitForProposalAsync(owner, conversationId, NhAssistantApprovalStatuses.Executed);
        Assert.Equal(host.ColleagueId.ToString(), executed.DecidedByActorId);
        Assert.Contains(host.Projects.StatusChanges, change => change.ProjectId == project && change.Status == ProjectStatus.Active);
        var audited = Assert.Single(
            host.Services.GetRequiredService<SampleAssistantAuditLog>().Events,
            evt => evt.Kind is NhAssistantAuditEventKind.ApprovalApproved or NhAssistantAuditEventKind.ApprovalRejected
                && evt.ApprovalId == proposal.ApprovalId);
        Assert.Equal(
            (NhAssistantAuditEventKind.ApprovalApproved, SampleApprovalReplyChannel.Channel, "delivery-1"),
            (audited.Kind, audited.Channel, audited.IdempotencyKey));
    }

    [Fact]
    public async Task A_redelivered_project_event_starts_one_run()
    {
        // SPM-269
        var project = await host.CreateProjectAsync("REDELIVER", ownerId: host.OwnerId);
        var evt = new ProjectCreatedEvent { ProjectId = project, ProjectKey = "REDELIVER", CreatedByUserId = host.OwnerId };

        // The outbox delivers at least once: the sample's CAP consumer receives the event twice.
        await host.DeliverAsync(evt);
        await host.DeliverAsync(evt);
        var third = Assert.Single(await host.PublishAsync(evt));

        Assert.Equal(NhAssistantTriggerOutcomes.Deduplicated, third.Outcome);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        var lookup = await owner.GetFromJsonAsync<NhAssistantThreadLookupDto>(
            $"/api/assistant/threads?agentId={SampleIntakeReviewerComposition.AgentId}&subjectType={ProjectSubjects.Type}&subjectId={project:D}",
            Json);
        Assert.Equal("approver", lookup!.Role);
        var run = Assert.Single(await WaitForRunCountAsync(owner, lookup.Thread!.ConversationId, 1));
        Assert.Equal(third.RunId, run.Id);
        Assert.Contains(host.Services.GetRequiredService<SampleEventLog>().Events, item => item.EventId == evt.EventId);
    }

    [Fact]
    public async Task The_intake_review_runs_on_the_agent_queue_and_the_application_finds_it_by_the_event()
    {
        // SPM-326
        var project = await host.CreateProjectAsync("LOOKUP", ownerId: host.OwnerId);
        var evt = new ProjectCreatedEvent { ProjectId = project, ProjectKey = "LOOKUP", CreatedByUserId = host.OwnerId };
        var receipt = Assert.Single(await host.PublishAsync(evt));
        Assert.Equal(NhAssistantTriggerOutcomes.Started, receipt.Outcome);
        Assert.NotNull(receipt.InputId);

        // The maintenance page finds the review by the event's id: the input that holds the event and
        // the run it started, in the reviewer's thread of the project.
        var review = await FindIntakeReviewAsync(evt.EventId);
        Assert.Equal((receipt.InputId, receipt.RunId, receipt.ConversationId), (review!.InputId, review.RunId, (Guid?)review.ConversationId));
        Assert.Equal((SampleIntakeReviewerComposition.AgentId, SampleIntakeReviewerComposition.TriggerId, ProjectSubjects.For(project)), (review.AgentId, review.TriggerId, review.Subject));
        Assert.Null(await FindIntakeReviewAsync(Guid.NewGuid()));

        // The run works on the agent runs' own queue, which keeps two of the eight slots for itself and
        // runs at most four of the assistant's operations at the same time.
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<SampleProjectManagementDbContext>();
            var runId = receipt.RunId!.Value.ToString("N");
            var queue = await dbContext.Set<NhBackgroundOperation>()
                .AsNoTracking()
                .Where(operation => operation.OperationType == NhAssistantAgentRunOperationTypes.Run && operation.CorrelationId == runId)
                .Select(operation => operation.Queue)
                .SingleAsync();
            Assert.Equal(SampleAgentRunCapacityComposition.Queue, queue);
        }
        var options = host.Services.GetRequiredService<NewHeap.Platform.AspNet.Common.Services.BackgroundOperations.NhBackgroundOperationsOptions>();
        Assert.Equal(
            (8, SampleAgentRunCapacityComposition.ReservedSlots, SampleAgentRunCapacityComposition.MaxConcurrency),
            (options.MaxConcurrentOperations,
                options.ReservedQueueConcurrency[SampleAgentRunCapacityComposition.Queue],
                options.QueueConcurrencyLimits[SampleAgentRunCapacityComposition.Queue]));

        // The run claims the event when it starts; the review then names the input as consumed by it.
        using var owner = host.CreateClient(host.OwnerId.ToString());
        var run = Assert.Single(await WaitForRunCountAsync(owner, review.ConversationId, 1));
        Assert.Equal(receipt.RunId, run.Id);
        var claimed = await FindIntakeReviewAsync(evt.EventId);
        Assert.Equal((false, receipt.RunId), (claimed!.Waiting, claimed.RunId));
        Assert.True(NhAssistantRunStatuses.IsTerminal(claimed.RunStatus!));

        // The page reads the review run's facts by its id, as the owner's runs view shows them, without
        // reading the assistant's tables.
        var facts = await FindIntakeReviewRunAsync(evt.EventId);
        Assert.Equal(
            (receipt.RunId!.Value, SampleIntakeReviewerComposition.AgentId, ProjectSubjects.For(project), review.ConversationId, false),
            (facts!.RunId, facts.AgentId, facts.Subject, facts.ConversationId, facts.Shadow));
        Assert.Equal(
            (SampleIntakeReviewerComposition.TriggerId, run.Status, run.FailureCode, run.Attempt, run.ProposalCount, run.Summary),
            (facts.TriggerId, facts.Status, facts.FailureCode, facts.Attempt, facts.ProposalCount, facts.Summary));
        Assert.Equal((string?)NhAssistantTriggerKinds.Event, facts.TriggerKind);
        Assert.NotNull(facts.EndedAt);
        Assert.Null(await FindIntakeReviewRunAsync(Guid.NewGuid()));

        // A redelivered event writes no input; the page still finds the review of its first delivery.
        var redelivered = Assert.Single(await host.PublishAsync(evt));
        Assert.Equal((NhAssistantTriggerOutcomes.Deduplicated, (Guid?)null), (redelivered.Outcome, redelivered.InputId));
        Assert.Equal(receipt.InputId, (await FindIntakeReviewAsync(evt.EventId))!.InputId);
    }

    private async Task<NhAssistantTriggerEventRun?> FindIntakeReviewAsync(Guid eventId)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<SampleIntakeReviewLookup>().FindAsync(eventId, CancellationToken.None);
    }

    private async Task<NhAssistantAgentRunFacts?> FindIntakeReviewRunAsync(Guid eventId)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<SampleIntakeReviewLookup>().FindRunAsync(eventId, CancellationToken.None);
    }

    [Fact]
    public async Task The_grouped_inbox_shows_proposals_per_division_with_their_totals_and_marks_what_is_new()
    {
        // SPM-310: the project resolver names each project's division as its parent; every proposal
        // records it when it is made, so the grouped inbox shows the proposals per division.
        var approver = await host.CreatePersonAsync();
        await using (var scope = host.Services.CreateAsyncScope())
        {
            // The approver also works in the other division, where a project member must belong.
            var dbContext = scope.ServiceProvider.GetRequiredService<SampleProjectManagementDbContext>();
            dbContext.Set<NhDivisionUser>().Add(new NhDivisionUser { Id = Guid.NewGuid(), UserId = approver, DivisionId = host.OtherDivisionId });
            await dbContext.SaveChangesAsync();
        }
        using var client = host.CreateClient(approver.ToString());
        using var owner = host.CreateClient(host.OwnerId.ToString());
        var empty = (await client.GetFromJsonAsync<NhAssistantInboxDto>("/api/assistant/approvals/inbox?grouped=true", Json))!;
        Assert.Equal(("global", null, 0), (empty.ScopeKey, empty.LastVisitedAt, empty.Total));
        Assert.Empty(empty.Groups!);

        // In the order of their proposals' expiry: three projects in the sample division, one in the other.
        var first = await ProposeIntakeAsync(owner, "GROUP-A", approver, host.DivisionId);
        var second = await ProposeIntakeAsync(owner, "GROUP-B", approver, host.DivisionId);
        var other = await ProposeIntakeAsync(owner, "GROUP-C", approver, host.OtherDivisionId);
        var third = await ProposeIntakeAsync(owner, "GROUP-D", approver, host.DivisionId);

        // The flat inbox keeps the expiry order and has no groups.
        var flat = (await client.GetFromJsonAsync<NhAssistantInboxDto>("/api/assistant/approvals/inbox?itemsPerPage=10", Json))!;
        Assert.Equal([first, second, other, third], flat.Items.Select(item => item.ApprovalId));
        Assert.Null(flat.Groups);
        var parent = Assert.IsType<NhAssistantProposalParentDto>(flat.Items[0].Parent);
        Assert.Equal((ProjectSubjects.DivisionParentType, host.DivisionId.ToString("D"), "Assistant sample division"), (parent.SubjectType, parent.SubjectId, parent.DisplayName));

        // Grouped and paged by two: the sample division's group goes on on the next page, with its total.
        var page1 = (await client.GetFromJsonAsync<NhAssistantInboxDto>("/api/assistant/approvals/inbox?grouped=true&itemsPerPage=2", Json))!;
        Assert.Equal([first, second], page1.Items.Select(item => item.ApprovalId));
        var division = Assert.Single(page1.Groups!);
        Assert.Equal(
            (ProjectSubjects.DivisionParentType, host.DivisionId.ToString("D"), "Assistant sample division", 2, 3, false, true),
            (division.SubjectType, division.SubjectId, division.DisplayName, division.Count, division.Total, division.ContinuesFromPreviousPage, division.ContinuesOnNextPage));
        Assert.Equal([ProjectSubjects.Type, ProjectSubjects.Type], division.Subjects.Select(subject => subject.SubjectType));
        var page2 = (await client.GetFromJsonAsync<NhAssistantInboxDto>("/api/assistant/approvals/inbox?grouped=true&itemsPerPage=2&page=2", Json))!;
        Assert.Equal([third, other], page2.Items.Select(item => item.ApprovalId));
        Assert.Equal(
            [(host.DivisionId.ToString("D"), 1, 3, true, false), (host.OtherDivisionId.ToString("D"), 1, 1, false, false)],
            page2.Groups!.Select(group => (group.SubjectId, group.Count, group.Total, group.ContinuesFromPreviousPage, group.ContinuesOnNextPage)));

        // The division filter keeps that division's group, with the totals of what it shows.
        var filtered = (await client.GetFromJsonAsync<NhAssistantInboxDto>($"/api/assistant/approvals/inbox?grouped=true&divisionId={host.OtherDivisionId}", Json))!;
        Assert.Equal([other], filtered.Items.Select(item => item.ApprovalId));
        Assert.Equal((host.OtherDivisionId.ToString("D"), 1), (Assert.Single(filtered.Groups!).SubjectId, filtered.Groups![0].Total));
        Assert.Equal($"division:{host.OtherDivisionId:N}", filtered.ScopeKey);

        // Before the first visit everything is new; a visit marks it as seen, and what comes later is new.
        Assert.Equal(4, flat.NewApprovalIds.Count);
        using (var visit = await client.PostAsync("/api/assistant/approvals/inbox/visit", null))
        {
            Assert.Equal(HttpStatusCode.OK, visit.StatusCode);
        }
        var seen = (await client.GetFromJsonAsync<NhAssistantInboxDto>("/api/assistant/approvals/inbox", Json))!;
        Assert.NotNull(seen.LastVisitedAt);
        Assert.Empty(seen.NewApprovalIds);
        var later = await ProposeIntakeAsync(owner, "GROUP-E", approver, host.DivisionId);
        Assert.Equal([later], (await client.GetFromJsonAsync<NhAssistantInboxDto>("/api/assistant/approvals/inbox", Json))!.NewApprovalIds);

        // The inbox of a division keeps its own visits, for a division the person works in only.
        using (var own = await client.PostAsync($"/api/assistant/approvals/inbox/visit?divisionId={host.DivisionId}", null))
        {
            Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        }
        using (var refused = await client.PostAsync($"/api/assistant/approvals/inbox/visit?divisionId={Guid.NewGuid()}", null))
        {
            Assert.Equal(HttpStatusCode.NotFound, refused.StatusCode);
        }
        Assert.Empty((await client.GetFromJsonAsync<NhAssistantInboxDto>($"/api/assistant/approvals/inbox?divisionId={host.DivisionId}", Json))!.NewApprovalIds);
    }

    [Fact]
    public async Task The_inbox_counts_what_it_lists_per_kind_of_action_and_lists_one_kind_on_request()
    {
        // SPM-310, FB78: the intake reviews page offers the kinds of action the inbox lists, counted with the
        // inbox's own filter and visibility, and shows one kind, what expires soon or the oldest first.
        var approver = await host.CreatePersonAsync();
        using var client = host.CreateClient(approver.ToString());
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var participant = host.CreateClient(host.ParticipantId.ToString());
        using var outsider = host.CreateClient(host.OutsiderId.ToString());
        var first = await ProposeIntakeAsync(owner, "KIND-A", approver, host.DivisionId);
        var second = await ProposeIntakeAsync(owner, "KIND-B", approver, host.DivisionId);
        var project = await host.CreateProjectAsync("KIND-C", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ParticipantId, ProjectMemberRole.Participant);
        await host.AddMemberAsync(project, approver, ProjectMemberRole.Approver);
        var conversation = await StartIntakeReviewerAsync(participant, project, $"Please order 3 laptops for project {project:D}.");
        var order = await WaitForProposalAsync(client, conversation, NhAssistantApprovalStatuses.Pending, ProjectAiEquipmentTools.OrderEquipmentToolId);

        var path = $"/api/assistant/approvals/inbox/summary?agentId={SampleIntakeReviewerComposition.AgentId}&subjectType={ProjectSubjects.Type}";
        var summary = (await client.GetFromJsonAsync<NhAssistantInboxSummaryDto>(path, Json))!;
        Assert.Equal((3, NhAssistantInboxStatuses.Pending), (summary.Total, summary.Status));
        Assert.Equal([(SampleIntakeReviewerComposition.AgentId, 3)], summary.Agents.Select(agent => (agent.AgentId, agent.Count)));
        // The status change is named as its cards name it; the order, which no presenter names, by its tool id.
        Assert.Equal(
            [(ProjectAiTools.ChangeStatusToolId, 2), (ProjectAiEquipmentTools.OrderEquipmentToolId, 1)],
            summary.Tools.Select(tool => (tool.ToolId, tool.Count)));
        var resources = new ResourceManager(typeof(SampleAssistantToolPresenter));
        Assert.Contains(
            summary.Tools[0].DisplayName,
            new[] { "en-US", "nl-NL" }.Select(culture => resources.GetString("ToolProjectStatusChange", CultureInfo.GetCultureInfo(culture))));
        Assert.Equal(ProjectAiEquipmentTools.OrderEquipmentToolId, summary.Tools[1].DisplayName);
        var type = Assert.Single(summary.SubjectTypes);
        Assert.Equal((ProjectSubjects.Type, 3, 3), (type.SubjectType, type.Count, type.Subjects));

        // The inbox lists one kind, what expires before a time, and the oldest proposal first.
        var orders = (await client.GetFromJsonAsync<NhAssistantInboxDto>(
            $"/api/assistant/approvals/inbox?toolId={ProjectAiEquipmentTools.OrderEquipmentToolId}", Json))!;
        Assert.Equal([order.ApprovalId], orders.Items.Select(item => item.ApprovalId));
        var soon = Uri.EscapeDataString(summary.ExpiringBefore.ToString("O", CultureInfo.InvariantCulture));
        Assert.Equal(
            summary.ExpiringSoon,
            (await client.GetFromJsonAsync<NhAssistantInboxDto>($"/api/assistant/approvals/inbox?expiresBefore={soon}", Json))!.Total);
        var oldest = (await client.GetFromJsonAsync<NhAssistantInboxDto>("/api/assistant/approvals/inbox?sort=createdAt", Json))!;
        Assert.Equal([first, second, order.ApprovalId], oldest.Items.Select(item => item.ApprovalId));

        // Somebody without a role on the projects has nothing listed and nothing counted.
        var none = (await outsider.GetFromJsonAsync<NhAssistantInboxSummaryDto>(path, Json))!;
        Assert.Equal(0, none.Total);
        Assert.Empty(none.Tools);
    }

    [Fact]
    public async Task The_inbox_decides_a_whole_kind_of_action_after_an_overview_and_leaves_the_equipment_orders()
    {
        // SPM-310, FB80: "Decide all" shows what it decides, decides exactly that set with each proposal's
        // own rules, reports a repeat, and leaves the equipment orders, which are decided one by one.
        var approver = await host.CreatePersonAsync();
        await host.GrantProjectManagementAsync(approver);
        using var client = host.CreateClient(approver.ToString());
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var participant = host.CreateClient(host.ParticipantId.ToString());
        var first = await ProposeIntakeAsync(owner, "BULK-A", approver, host.DivisionId);
        var second = await ProposeIntakeAsync(owner, "BULK-B", approver, host.DivisionId);
        var project = await host.CreateProjectAsync("BULK-C", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ParticipantId, ProjectMemberRole.Participant);
        await host.AddMemberAsync(project, approver, ProjectMemberRole.Approver);
        var conversation = await StartIntakeReviewerAsync(participant, project, $"Please order 2 monitors for project {project:D}.");
        var order = await WaitForProposalAsync(client, conversation, NhAssistantApprovalStatuses.Pending, ProjectAiEquipmentTools.OrderEquipmentToolId);

        using var overviewResponse = await client.PostAsJsonAsync(
            "/api/assistant/approvals/bulk-decisions/overview",
            new NhAssistantBulkDecisionOverviewRequest(ProjectSubjects.Type, SampleIntakeReviewerComposition.AgentId, null, null, null, null, null),
            Json);
        var overview = (await overviewResponse.Content.ReadFromJsonAsync<NhAssistantBulkDecisionOverviewDto>(Json))!;
        Assert.Equal((2, 2, 3, 0), (overview.Count, overview.Subjects, overview.Listed, overview.Remaining));
        var kind = Assert.Single(overview.Kinds);
        Assert.Equal((ProjectAiTools.ChangeStatusToolId, ProjectSubjects.Type, 2, 2), (kind.ToolId, kind.SubjectType, kind.Count, kind.Subjects));
        Assert.Equal(1, overview.Individual.Count);
        Assert.Equal(ProjectAiEquipmentTools.OrderEquipmentToolId, Assert.Single(overview.Individual.Tools).ToolId);

        var decided = await client.PostAsJsonAsync(
            "/api/assistant/approvals/bulk-decisions",
            new NhAssistantBulkDecisionSetRequest(overview.Token, "approve", "Routine intake."),
            Json);
        var result = (await decided.Content.ReadFromJsonAsync<NhAssistantBulkDecisionResultDto>(Json))!;
        Assert.Equal((2, 0, 0, false), (result.Succeeded, result.Refused, result.Stale, result.Repeated));
        Assert.Equal([first, second], result.Items.Select(item => item.ApprovalId));
        foreach (var approvalId in new[] { first, second })
        {
            var read = (await client.GetFromJsonAsync<NhAssistantSubjectProposalDto>($"/api/assistant/approvals/{approvalId}", Json))!;
            Assert.NotEqual(NhAssistantApprovalStatuses.Pending, read.Proposal.Status);
        }
        var repeated = (await (await client.PostAsJsonAsync(
            "/api/assistant/approvals/bulk-decisions",
            new NhAssistantBulkDecisionSetRequest(overview.Token, "approve", null),
            Json)).Content.ReadFromJsonAsync<NhAssistantBulkDecisionResultDto>(Json))!;
        Assert.Equal((2, true), (repeated.Succeeded, repeated.Repeated));

        // The order waits for a decision of its own; deciding it with others is refused.
        var many = (await (await client.PostAsJsonAsync(
            "/api/assistant/approvals/decisions",
            new NhAssistantBulkDecisionRequest([order.ApprovalId], "approve", null)
            {
                ExpectedProposalHashes = new Dictionary<Guid, string> { [order.ApprovalId] = order.ProposalHash }
            },
            Json)).Content.ReadFromJsonAsync<NhAssistantBulkDecisionDto>(Json))!;
        Assert.Equal(NhAssistantErrorCodes.IndividualDecisionRequired, Assert.Single(many.Results).Code);
        Assert.Equal(
            NhAssistantApprovalStatuses.Pending,
            (await client.GetFromJsonAsync<NhAssistantSubjectProposalDto>($"/api/assistant/approvals/{order.ApprovalId}", Json))!.Proposal.Status);

        // The token decides for nobody else.
        using var outsider = host.CreateClient(host.OutsiderId.ToString());
        using var refused = await outsider.PostAsJsonAsync(
            "/api/assistant/approvals/bulk-decisions",
            new NhAssistantBulkDecisionSetRequest(overview.Token, "approve", null),
            Json);
        Assert.Equal(HttpStatusCode.NotFound, refused.StatusCode);
    }

    /// <summary>
    /// SPM-310: creates a project in the division with <paramref name="approver"/> as its approver, lets the
    /// intake reviewer propose to start it and returns that proposal.
    /// </summary>
    private async Task<Guid> ProposeIntakeAsync(HttpClient owner, string key, Guid approver, Guid divisionId)
    {
        var project = await host.CreateProjectAsync(key, ownerId: host.OwnerId, divisionId: divisionId);
        await host.AddMemberAsync(project, approver, ProjectMemberRole.Approver);
        var receipt = Assert.Single(await host.PublishProjectCreatedAsync(project, createdBy: host.OwnerId));
        return (await WaitForProposalAsync(owner, receipt.ConversationId!.Value, NhAssistantApprovalStatuses.Pending)).ApprovalId;
    }

    [Fact]
    public async Task Project_roles_decide_what_members_may_do_and_a_removed_member_loses_access_at_once()
    {
        // SPM-270
        var project = await host.CreateProjectAsync("ROLES", ownerId: host.OwnerId);
        var readerMembership = await host.AddMemberAsync(project, host.ReaderId, ProjectMemberRole.Reader);
        await host.AddMemberAsync(project, host.ParticipantId, ProjectMemberRole.Participant);
        var receipt = Assert.Single(await host.PublishProjectCreatedAsync(project, createdBy: null));
        var conversationId = receipt.ConversationId!.Value;
        using var reader = host.CreateClient(host.ReaderId.ToString());
        using var participant = host.CreateClient(host.ParticipantId.ToString());

        var proposal = await WaitForProposalAsync(reader, conversationId, NhAssistantApprovalStatuses.Pending);
        var lookup = await reader.GetFromJsonAsync<NhAssistantThreadLookupDto>(
            $"/api/assistant/threads?agentId={SampleIntakeReviewerComposition.AgentId}&subjectType={ProjectSubjects.Type}&subjectId={project:D}",
            Json);
        Assert.Equal("reader", lookup!.Role);
        Assert.Equal(conversationId, lookup.Thread!.ConversationId);
        Assert.Equal(HttpStatusCode.Forbidden, (await DecideAsync(reader, proposal, "approve")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await DecideAsync(participant, proposal, "approve")).StatusCode);

        // Duplicate members and people from another division are refused.
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var members = scope.ServiceProvider.GetRequiredService<ProjectMemberService>();
            var duplicate = await members.CreateAsync(new ProjectMemberMutateModel
            {
                ProjectId = project,
                UserId = host.ReaderId,
                Role = ProjectMemberRole.Approver
            });
            var outsider = await members.CreateAsync(new ProjectMemberMutateModel
            {
                ProjectId = project,
                UserId = host.OutsiderId,
                Role = ProjectMemberRole.Reader
            });
            Assert.False(duplicate.Success);
            Assert.False(outsider.Success);
        }

        // Reading the thread made the reader one of its people.
        using var owner = host.CreateClient(host.OwnerId.ToString());
        Assert.Contains((await ReadConversationAsync(owner, conversationId)).Members!, member => member.ActorId == host.ReaderId.ToString());

        await host.RemoveMemberAsync(readerMembership);

        // The membership change refreshed the thread's people: the reader's row is gone before the
        // reader asks again, so no notification or live update names the former member.
        Assert.DoesNotContain((await ReadConversationAsync(owner, conversationId)).Members!, member => member.ActorId == host.ReaderId.ToString());
        var afterRemoval = await reader.GetAsync($"/api/assistant/threads/{conversationId}/proposals");
        Assert.Equal(HttpStatusCode.NotFound, afterRemoval.StatusCode);
    }

    [Fact]
    public async Task Deleting_a_person_forgets_their_browsers_notification_choice_and_shared_conversations()
    {
        // SPM-264, SPM-263
        var cancellationToken = TestContext.Current.CancellationToken;
        var leaverId = await host.CreatePersonAsync();
        var leaver = leaverId.ToString();
        using var leaverClient = host.CreateClient(leaver);
        using var owner = host.CreateClient(host.OwnerId.ToString());

        // The person subscribed a browser, turned notifications off and joined a shared conversation.
        var (browserKey, _) = NhAssistantWebPushKeys.Generate();
        var authSecret = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(16))
            .TrimEnd('=').Replace('+', '-').Replace('/', '_');
        using (var subscribed = await leaverClient.PutAsJsonAsync(
                   "/api/assistant/notifications/push-subscription",
                   new { endpoint = "https://fcm.googleapis.com/fcm/send/spm-264-leaver", keys = new { p256dh = browserKey, auth = authSecret } },
                   cancellationToken))
        {
            Assert.Equal(HttpStatusCode.NoContent, subscribed.StatusCode);
        }
        using (var optOut = await leaverClient.PutAsJsonAsync("/api/assistant/notifications", new { pushEnabled = false }, cancellationToken))
        {
            Assert.Equal(HttpStatusCode.OK, optOut.StatusCode);
        }
        var conversationId = await host.CreateConversationAsync(owner);
        using (var link = await owner.PostAsync($"/api/assistant/conversations/{conversationId}/share-link", null, cancellationToken))
        {
            var token = (await link.Content.ReadFromJsonAsync<JsonElement>(cancellationToken)).GetProperty("token").GetString();
            using var joined = await leaverClient.PostAsJsonAsync($"/api/assistant/conversations/{conversationId}/join", new { token }, cancellationToken);
            Assert.Equal(HttpStatusCode.OK, joined.StatusCode);
        }
        Assert.Equal((1, 1, 1), await AssistantRowsOfAsync(leaver));

        // NewHeap Identity deletes the person; every module, the assistant included, forgets them.
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<NhUser>>();
            var deleted = await users.DeleteAsync((await users.FindByIdAsync(leaver))!);
            Assert.True(deleted.Succeeded, string.Join("; ", deleted.Errors.Select(error => error.Code)));
        }

        Assert.Equal((0, 0, 0), await AssistantRowsOfAsync(leaver));
        Assert.DoesNotContain((await ReadConversationAsync(owner, conversationId)).Members!, member => member.ActorId == leaver);
    }

    /// <summary>
    /// The person's push subscriptions, notification choices and participant rows in the assistant's
    /// storage, which no endpoint lists for another person.
    /// </summary>
    private async Task<(long Subscriptions, long Settings, long Participants)> AssistantRowsOfAsync(string actorId)
    {
        await using var connection = new Npgsql.NpgsqlConnection(host.ConnectionString);
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        async Task<long> CountAsync(string table)
        {
            await using var command = new Npgsql.NpgsqlCommand($"""SELECT count(*) FROM nhai."{table}" WHERE "ActorId" = @actor""", connection);
            command.Parameters.AddWithValue("actor", actorId);
            return (long)(await command.ExecuteScalarAsync(TestContext.Current.CancellationToken))!;
        }

        return (
            await CountAsync("AssistantPushSubscription"),
            await CountAsync("AssistantNotificationSetting"),
            await CountAsync("AssistantConversationParticipant"));
    }

    [Fact]
    public async Task SPM_312_an_analysis_that_names_a_projects_agent_thread_tells_only_a_person_who_may_read_it_now()
    {
        // The client names the conversation of the analysis notice, so the notice is readable by the
        // person who started the analysis. For an agent thread that means the live read rule.
        var cancellationToken = TestContext.Current.CancellationToken;
        var project = await host.CreateProjectAsync("NOTICE", ownerId: host.OwnerId);
        var readerMembership = await host.AddMemberAsync(project, host.ReaderId, ProjectMemberRole.Reader);
        var receipt = Assert.Single(await host.PublishProjectCreatedAsync(project, createdBy: null));
        var conversationId = receipt.ConversationId!.Value;
        using var reader = host.CreateClient(host.ReaderId.ToString());
        // The reader opens the intake reviewer's thread while a member of the project and keeps its id.
        Assert.Equal(HttpStatusCode.OK, (await reader.GetAsync($"/api/assistant/conversations/{conversationId}", cancellationToken)).StatusCode);
        await host.RemoveMemberAsync(readerMembership);

        await using var scope = host.Services.CreateAsyncScope();
        var notices = scope.ServiceProvider.GetRequiredService<ProjectAnalysisAssistantNotices>();
        // The reader's role ended, so the analysis they start with the thread's id tells them nothing
        // there; the participant row of their earlier visit gives no access.
        var former = await notices.AnalysisFinishedAsync(conversationId, host.ReaderId, Guid.NewGuid(), host.DivisionId, 3, cancellationToken);
        // The project's owner may read the thread now, without having opened it.
        var owner = await notices.AnalysisFinishedAsync(conversationId, host.OwnerId, Guid.NewGuid(), host.DivisionId, 3, cancellationToken);

        Assert.False(former.Success);
        Assert.Equal(NhAssistantErrorCodes.ConversationNotFound, former.GetResultItems().First().Name);
        Assert.True(owner.Success);
        var audit = host.Services.GetRequiredService<SampleAssistantAuditLog>().Events
            .Where(evt => evt.Kind == NhAssistantAuditEventKind.ApplicationMessagePosted && evt.ConversationId == conversationId)
            .ToArray();
        Assert.Equal(2, audit.Length);
    }

    [Fact]
    public async Task An_approved_proposal_for_a_project_edited_since_closes_as_stale()
    {
        // SPM-271
        var project = await host.CreateProjectAsync("STALE", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        var receipt = Assert.Single(await host.PublishProjectCreatedAsync(project, createdBy: host.OwnerId));
        var conversationId = receipt.ConversationId!.Value;
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        var proposal = await WaitForProposalAsync(colleague, conversationId, NhAssistantApprovalStatuses.Pending);

        await host.TouchProjectAsync(project);
        // The decision facts tell a channel that the project changed since the proposal.
        TaskResult<SampleApprovalReplyOffer> offer;
        await using (var scope = host.Services.CreateAsyncScope())
        {
            offer = await scope.ServiceProvider.GetRequiredService<SampleApprovalReplyChannel>()
                .OfferAsync(proposal.ApprovalId, host.ColleagueId, CancellationToken.None);
        }
        Assert.True(offer.Data!.SubjectChanged);
        // The policy requires an unchanged project: the approval is refused at once and closes the
        // proposal as stale, as the execution would, instead of succeeding first.
        var decision = await DecideAsync(colleague, proposal, "approve");
        Assert.Equal(HttpStatusCode.Conflict, decision.StatusCode);
        Assert.Contains(NhAssistantErrorCodes.ProposalStale, await decision.Content.ReadAsStringAsync());

        var stale = await WaitForProposalAsync(colleague, conversationId, NhAssistantApprovalStatuses.Stale);
        Assert.Equal(proposal.ApprovalId, stale.ApprovalId);
        Assert.Null(stale.DecidedByActorId);
        Assert.DoesNotContain(host.Projects.StatusChanges, change => change.ProjectId == project);
    }

    [Fact]
    public async Task Proposals_that_people_overtake_by_hand_close_on_their_own_with_the_reason()
    {
        // SPM-282
        var project = await host.CreateProjectAsync("OVERTAKEN", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        var taskId = await host.CreateTaskAsync(project, "Collect the signed charter");
        var receipt = Assert.Single(await host.PublishProjectCreatedAsync(project, createdBy: host.OwnerId));
        var conversationId = receipt.ConversationId!.Value;
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        colleague.DefaultRequestHeaders.AcceptLanguage.Clear();
        colleague.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en");
        var statusProposal = await WaitForProposalAsync(colleague, conversationId, NhAssistantApprovalStatuses.Pending, ProjectAiTools.ChangeStatusToolId);

        // The owner asks the reviewer to tick off the task; the proposal waits for the colleague.
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var started = await scope.ServiceProvider.GetRequiredService<INhAssistantAgentTriggers>().StartAsync(
                SampleIntakeReviewerComposition.AgentId,
                ProjectSubjects.For(project),
                host.OwnerId.ToString("D"),
                $"Complete task {taskId:D} of project {project:D}.");
            Assert.NotEqual(NhAssistantTriggerOutcomes.Rejected, started.Outcome);
        }
        var taskProposal = await WaitForProposalAsync(colleague, conversationId, NhAssistantApprovalStatuses.Pending, ProjectTaskAiTools.CompleteToolId);
        Assert.Contains("Collect the signed charter", taskProposal.Presentation!.Summary);

        // The colleague ticks the task off by hand. CAP delivers the update once the task's
        // transaction committed; the declared revalidation finds the proposal by its task and
        // closes it, with who did the work, in each reader's language.
        var completed = await host.CompleteTaskByHandAsync(taskId, host.ColleagueId);
        Assert.Equal(host.DivisionId, completed.DivisionId);
        await host.DeliverAsync(completed);
        var closed = await WaitForProposalAsync(colleague, conversationId, NhAssistantApprovalStatuses.Stale, ProjectTaskAiTools.CompleteToolId);
        Assert.Equal(taskProposal.ApprovalId, closed.ApprovalId);
        Assert.Equal(NhAssistantStaleKinds.AlreadyDone, closed.StaleKind);
        Assert.Equal(ProjectTaskProposalGuard.CompletedCode, closed.ExecutionResultCode);
        Assert.StartsWith("Already completed by colleague@sample.localhost", closed.StaleExplanation);
        using (var dutchColleague = host.CreateClient(host.ColleagueId.ToString()))
        {
            dutchColleague.DefaultRequestHeaders.AcceptLanguage.Clear();
            dutchColleague.DefaultRequestHeaders.AcceptLanguage.ParseAdd("nl-NL");
            var dutch = Assert.Single(
                (await dutchColleague.GetFromJsonAsync<NhAssistantProposalDto[]>($"/api/assistant/threads/{conversationId}/proposals", Json))!,
                item => item.ApprovalId == taskProposal.ApprovalId);
            Assert.StartsWith("Al afgevinkt door colleague@sample.localhost", dutch.StaleExplanation);
        }

        // A client that hears about the change reads the proposal by its id, not through the
        // thread, and a list refreshes several proposals with one lookup, each with the reader's
        // own right to decide it. People outside the project learn nothing about them.
        var single = await colleague.GetFromJsonAsync<NhAssistantSubjectProposalDto>($"/api/assistant/approvals/{taskProposal.ApprovalId}", Json);
        Assert.Equal(NhAssistantApprovalStatuses.Stale, single!.Proposal.Status);
        Assert.StartsWith("Already completed by colleague@sample.localhost", single.Proposal.StaleExplanation);
        Assert.Equal(host.ColleagueId.ToString(), single.Proposal.StaleByActorId);
        Assert.False(single.CanDecide);
        var looked = await colleague.PostAsJsonAsync(
            "/api/assistant/approvals/lookup",
            new NhAssistantProposalLookupRequest([statusProposal.ApprovalId, taskProposal.ApprovalId]),
            Json);
        var lookup = (await looked.Content.ReadFromJsonAsync<NhAssistantProposalLookupDto>(Json))!;
        Assert.Equal([statusProposal.ApprovalId, taskProposal.ApprovalId], lookup.Items.Select(item => item.Proposal.ApprovalId));
        Assert.True(lookup.Items[0].CanDecide);
        using (var owner = host.CreateClient(host.OwnerId.ToString()))
        {
            var ownRight = Assert.Single(
                (await (await owner.PostAsJsonAsync("/api/assistant/approvals/lookup", new NhAssistantProposalLookupRequest([statusProposal.ApprovalId]), Json))
                    .Content.ReadFromJsonAsync<NhAssistantProposalLookupDto>(Json))!.Items);
            Assert.False(ownRight.CanDecide);
            Assert.Equal(NhAssistantErrorCodes.FourEyesRequired, ownRight.ReasonCode);
        }
        using (var outsider = host.CreateClient(host.OutsiderId.ToString()))
        {
            Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"/api/assistant/approvals/{taskProposal.ApprovalId}")).StatusCode);
            var nothing = await outsider.PostAsJsonAsync(
                "/api/assistant/approvals/lookup",
                new NhAssistantProposalLookupRequest([statusProposal.ApprovalId, taskProposal.ApprovalId]),
                Json);
            Assert.Empty((await nothing.Content.ReadFromJsonAsync<NhAssistantProposalLookupDto>(Json))!.Items);
        }

        // Approving it afterwards is refused, and nothing ran.
        var refused = await DecideAsync(colleague, taskProposal, "approve");
        Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var task = await scope.ServiceProvider.GetRequiredService<SampleProjectManagementDbContext>().ProjectTasks
                .AsNoTracking()
                .SingleAsync(item => item.Id == taskId);
            Assert.Equal(host.ColleagueId, task.CompletedByUserId);
        }

        // Setting the status by hand closes the status proposal through subject revalidation.
        var statusChanged = await host.SetStatusByHandAsync(project, ProjectStatus.Active, host.ColleagueId);
        await host.DeliverAsync(statusChanged);
        var statusClosed = await WaitForProposalAsync(colleague, conversationId, NhAssistantApprovalStatuses.Stale, ProjectAiTools.ChangeStatusToolId);
        Assert.Equal(statusProposal.ApprovalId, statusClosed.ApprovalId);
        Assert.Equal(ProjectStatusProposalGuard.StatusSetCode, statusClosed.ExecutionResultCode);
        Assert.Equal("The project is already Active.", statusClosed.StaleExplanation);
        Assert.DoesNotContain(host.Projects.StatusChanges, change => change.ProjectId == project);
        Assert.Contains(host.Services.GetRequiredService<SampleAssistantAuditLog>().Events, evt => evt.Kind == NhAssistantAuditEventKind.AgentProposalInvalidated
            && evt.ApprovalId == taskProposal.ApprovalId
            && evt.ObjectId == NhAssistantInvalidationStages.Revalidation);
    }

    [Fact]
    public async Task The_reviewer_proposes_nothing_for_a_task_that_is_already_ticked_off()
    {
        // SPM-282: the task guard also checks when the reviewer proposes.
        var project = await host.CreateProjectAsync("ALREADY-TICKED", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        var taskId = await host.CreateTaskAsync(project, "Sign the charter");
        await host.CompleteTaskByHandAsync(taskId, host.ColleagueId);
        NhAssistantTriggerReceipt started;
        await using (var scope = host.Services.CreateAsyncScope())
        {
            started = await scope.ServiceProvider.GetRequiredService<INhAssistantAgentTriggers>().StartAsync(
                SampleIntakeReviewerComposition.AgentId,
                ProjectSubjects.For(project),
                host.OwnerId.ToString("D"),
                $"Complete task {taskId:D} of project {project:D}.");
        }
        using var colleague = host.CreateClient(host.ColleagueId.ToString());

        // The reviewer reads why instead of proposing, and nothing waits for the approver.
        var run = await WaitForRunWithTriggerAsync(colleague, started.ConversationId!.Value, started.TriggerId);
        Assert.Equal(NhAssistantRunStatuses.Completed, run.Status);
        Assert.Contains("Nothing to propose", run.Summary);
        Assert.Contains("colleague@sample.localhost", run.Summary);
        var proposals = await colleague.GetFromJsonAsync<NhAssistantProposalDto[]>($"/api/assistant/threads/{started.ConversationId}/proposals", Json);
        Assert.DoesNotContain(proposals!, proposal => proposal.ToolId == ProjectTaskAiTools.CompleteToolId);
    }

    [Fact]
    public async Task Proposals_on_projects_removed_without_the_application_close_when_decided_or_imported()
    {
        // SPM-282: a project that no longer exists gives nobody a role, so its proposals close instead of
        // waiting for their expiry.
        var decided = await host.CreateProjectAsync("GONE-DECIDED", ownerId: host.OwnerId);
        var imported = await host.CreateProjectAsync("GONE-IMPORTED", ownerId: host.OwnerId);
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        var proposals = new List<NhAssistantProposalDto>();
        foreach (var project in new[] { decided, imported })
        {
            await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
            var receipt = Assert.Single(await host.PublishProjectCreatedAsync(project, createdBy: host.OwnerId));
            proposals.Add(await WaitForProposalAsync(colleague, receipt.ConversationId!.Value, NhAssistantApprovalStatuses.Pending, ProjectAiTools.ChangeStatusToolId));
        }

        // Something removes the first project straight in the database, without the application's
        // deletion that forgets its agent threads. The colleague rejects its proposal: the platform
        // closes it as not applicable instead of refusing the colleague, who no longer has a role.
        await using (var scope = host.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<SampleProjectManagementDbContext>().Projects
                .Where(project => project.Id == decided)
                .ExecuteDeleteAsync();
        }
        var rejected = await DecideAsync(colleague, proposals[0], "reject");
        Assert.Equal(HttpStatusCode.Conflict, rejected.StatusCode);
        Assert.Contains(NhAssistantErrorCodes.ProposalStale, await rejected.Content.ReadAsStringAsync());
        var closedAtDecision = Assert.Single(
            host.Services.GetRequiredService<SampleAssistantAuditLog>().Events,
            evt => evt.Kind == NhAssistantAuditEventKind.AgentProposalInvalidated && evt.ApprovalId == proposals[0].ApprovalId);
        Assert.Equal(NhAssistantInvalidationStages.Decision, closedAtDecision.ObjectId);
        Assert.Equal($"{NhAssistantStaleKinds.NotApplicable}:{NhAssistantErrorCodes.ProposalSubjectGone}", closedAtDecision.ResultCode);
        Assert.DoesNotContain(await ListOpenProposalsAsync(decided), item => item.ApprovalId == proposals[0].ApprovalId);

        // The import removes the second project and closes what waited on it at once, through the
        // platform's list of open proposals and its revalidation, without reading the assistant's tables.
        int closedByImport;
        await using (var scope = host.Services.CreateAsyncScope())
        {
            closedByImport = await scope.ServiceProvider.GetRequiredService<SampleProjectImport>()
                .RemoveAsync([imported], CancellationToken.None);
        }
        Assert.True(closedByImport >= 1);
        var closedAtImport = Assert.Single(
            host.Services.GetRequiredService<SampleAssistantAuditLog>().Events,
            evt => evt.Kind == NhAssistantAuditEventKind.AgentProposalInvalidated && evt.ApprovalId == proposals[1].ApprovalId);
        Assert.Equal(NhAssistantInvalidationStages.Revalidation, closedAtImport.ObjectId);
        Assert.Equal($"{NhAssistantStaleKinds.NotApplicable}:{NhAssistantErrorCodes.ProposalSubjectGone}", closedAtImport.ResultCode);
        Assert.Empty(await ListOpenProposalsAsync(imported));
        Assert.DoesNotContain(host.Projects.StatusChanges, change => change.ProjectId == decided || change.ProjectId == imported);
    }

    [Fact]
    public async Task An_administrator_withdraws_a_proposal_that_nobody_can_decide()
    {
        // SPM-282: the last resort when no person may decide a proposal, here after its only approver
        // left the project.
        var project = await host.CreateProjectAsync("NO-APPROVER", ownerId: host.OwnerId);
        var membership = await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        var receipt = Assert.Single(await host.PublishProjectCreatedAsync(project, createdBy: host.OwnerId));
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        var proposal = await WaitForProposalAsync(colleague, receipt.ConversationId!.Value, NhAssistantApprovalStatuses.Pending, ProjectAiTools.ChangeStatusToolId);
        await host.RemoveMemberAsync(membership);

        // Only an administrator of the assistant withdraws, with a reason.
        var request = new NhAssistantProposalWithdrawalRequest("The project has no approver until the team is complete.");
        using (var owner = host.CreateClient(host.OwnerId.ToString()))
        {
            var refused = await owner.PostAsJsonAsync($"/api/assistant/admin/approvals/{proposal.ApprovalId}/withdrawal", request, Json);
            Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        }
        using var administrator = host.CreateClient("spm-282-admin", admin: true);
        var withoutReason = await administrator.PostAsJsonAsync(
            $"/api/assistant/admin/approvals/{proposal.ApprovalId}/withdrawal",
            new NhAssistantProposalWithdrawalRequest(null),
            Json);
        Assert.Equal(HttpStatusCode.BadRequest, withoutReason.StatusCode);

        var withdrawn = await administrator.PostAsJsonAsync($"/api/assistant/admin/approvals/{proposal.ApprovalId}/withdrawal", request, Json);

        Assert.Equal(HttpStatusCode.OK, withdrawn.StatusCode);
        var dto = (await withdrawn.Content.ReadFromJsonAsync<NhAssistantProposalDto>(Json))!;
        Assert.Equal(NhAssistantApprovalStatuses.Withdrawn, dto.Status);
        Assert.Equal(NhAssistantErrorCodes.ProposalWithdrawnByAdministrator, dto.ExecutionResultCode);
        Assert.Equal("spm-282-admin", dto.DecidedByActorId);
        Assert.DoesNotContain(await ListOpenProposalsAsync(project), item => item.ApprovalId == proposal.ApprovalId);
        var audit = Assert.Single(
            host.Services.GetRequiredService<SampleAssistantAuditLog>().Events,
            evt => evt.Kind == NhAssistantAuditEventKind.AdminProposalWithdrawn && evt.ApprovalId == proposal.ApprovalId);
        Assert.Equal("spm-282-admin", audit.ActorId);
        Assert.DoesNotContain(host.Projects.StatusChanges, change => change.ProjectId == project);

        // A withdrawn proposal is not withdrawn again.
        var again = await administrator.PostAsJsonAsync($"/api/assistant/admin/approvals/{proposal.ApprovalId}/withdrawal", request, Json);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    /// <summary>
    /// The proposals that still wait on a project, as the application's code reads them without their
    /// content through <see cref="INhAssistantOpenProposals"/>.
    /// </summary>
    private async Task<IReadOnlyList<NhAssistantOpenProposal>> ListOpenProposalsAsync(Guid projectId)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var page = await scope.ServiceProvider.GetRequiredService<INhAssistantOpenProposals>().ListAsync(
            new NhAssistantOpenProposalQuery { Subject = ProjectSubjects.For(projectId), Limit = NhAssistantOpenProposalQuery.MaxLimit });
        return page.Items;
    }

    [Fact]
    public async Task SPM_391_the_intake_reviewer_tries_completing_tasks_in_shadow_and_runs_them_without_approval_once_live()
    {
        // SPM-391: completing a task allows running without approval in code; an administrator switches it
        // for the intake reviewer, first in shadow as the development data does, then live.
        const string route = $"/api/assistant/admin/agents/{SampleIntakeReviewerComposition.AgentId}/tools/{ProjectTaskAiTools.CompleteToolId}/without-approval";
        using var administrator = host.CreateClient("spm-391-admin", admin: true);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        var audit = host.Services.GetRequiredService<SampleAssistantAuditLog>();
        try
        {
            // Only the administration switches: the project's owner may not.
            using (var forbidden = await owner.PutAsync(route, AssistantSampleHost.Json(new { mode = "shadow", expectedVersion = 0 })))
            {
                Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
            }
            await using (var scope = host.Services.CreateAsyncScope())
            {
                Assert.True((await SampleRuntimeAgentSeeder.SeedWithoutApprovalShadowAsync(scope.ServiceProvider, host.OwnerId, CancellationToken.None)).Success);
            }
            var listed = await administrator.GetFromJsonAsync<NhAssistantWithoutApprovalListDto>(
                $"/api/assistant/admin/agents/{SampleIntakeReviewerComposition.AgentId}/without-approval",
                Json);
            var tool = Assert.Single(listed!.Tools);
            Assert.Equal((ProjectTaskAiTools.CompleteToolId, NewHeap.Platform.AI.Chat.Entities.NhAssistantWithoutApprovalModes.Shadow, 1), (tool.ToolId, tool.Mode, tool.Version));
            Assert.Equal(SampleRuntimeAgentSeeder.WithoutApprovalReason, tool.Reason);

            // In shadow the reviewer's proposal waits for the approver, and the record says it would have run.
            var shadowProject = await host.CreateProjectAsync("SHADOW-TASK", ownerId: host.OwnerId);
            await host.AddMemberAsync(shadowProject, host.ColleagueId, ProjectMemberRole.Approver);
            var shadowTask = await host.CreateTaskAsync(shadowProject, "Book the kickoff room");
            var shadowRun = await StartReviewerAsync(shadowProject, shadowTask);
            var proposal = await WaitForProposalAsync(colleague, shadowRun.ConversationId!.Value, NhAssistantApprovalStatuses.Pending, ProjectTaskAiTools.CompleteToolId);
            Assert.Contains(audit.Events, evt => evt.Kind == NhAssistantAuditEventKind.AgentProposalWouldRunWithoutApproval
                && evt.ApprovalId == proposal.ApprovalId
                && evt.WithoutApprovalVersion == 1);
            Assert.False(await IsCompletedAsync(shadowTask));

            // Live only from shadow: the reviewer now completes a task without a proposal, audited with the version.
            using (var live = await administrator.PutAsync(route, AssistantSampleHost.Json(new { mode = "live", expectedVersion = 1, reason = "Approvers approved every completion" })))
            {
                Assert.Equal(HttpStatusCode.OK, live.StatusCode);
            }
            var liveProject = await host.CreateProjectAsync("LIVE-TASK", ownerId: host.OwnerId);
            await host.AddMemberAsync(liveProject, host.ColleagueId, ProjectMemberRole.Approver);
            var liveTask = await host.CreateTaskAsync(liveProject, "Send the kickoff invitation");
            var liveRun = await StartReviewerAsync(liveProject, liveTask);
            var ended = await WaitForRunWithTriggerAsync(colleague, liveRun.ConversationId!.Value, liveRun.TriggerId);
            Assert.Equal(NhAssistantRunStatuses.Completed, ended.Status);
            Assert.True(await IsCompletedAsync(liveTask));
            var proposals = await colleague.GetFromJsonAsync<NhAssistantProposalDto[]>($"/api/assistant/threads/{liveRun.ConversationId}/proposals", Json);
            Assert.DoesNotContain(proposals!, item => item.ToolId == ProjectTaskAiTools.CompleteToolId);
            Assert.Contains(audit.Events, evt => evt.Kind == NhAssistantAuditEventKind.AgentToolRanWithoutApproval
                && evt.ToolId == ProjectTaskAiTools.CompleteToolId
                && evt.WithoutApprovalVersion == 2
                && evt.ResultCode == "succeeded");
            Assert.Contains(audit.Events, evt => evt.Kind == NhAssistantAuditEventKind.AdminAgentToolWithoutApprovalChanged
                && evt.ActorId == "spm-391-admin"
                && evt.ResultCode == NewHeap.Platform.AI.Chat.Entities.NhAssistantWithoutApprovalModes.Live);
        }
        finally
        {
            // The other tests of the reviewer expect its proposals.
            var current = await administrator.GetFromJsonAsync<NhAssistantWithoutApprovalListDto>(
                $"/api/assistant/admin/agents/{SampleIntakeReviewerComposition.AgentId}/without-approval",
                Json);
            var version = current!.Tools.Single().Version;
            using var off = await administrator.PutAsync(route, AssistantSampleHost.Json(new { mode = "off", expectedVersion = version }));
        }
    }

    private async Task<NhAssistantTriggerReceipt> StartReviewerAsync(Guid project, Guid taskId)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var started = await scope.ServiceProvider.GetRequiredService<INhAssistantAgentTriggers>().StartAsync(
            SampleIntakeReviewerComposition.AgentId,
            ProjectSubjects.For(project),
            host.OwnerId.ToString("D"),
            $"Complete task {taskId:D} of project {project:D}.");
        Assert.NotEqual(NhAssistantTriggerOutcomes.Rejected, started.Outcome);
        return started;
    }

    private async Task<bool> IsCompletedAsync(Guid taskId)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<SampleProjectManagementDbContext>().ProjectTasks
            .AsNoTracking()
            .Where(item => item.Id == taskId)
            .Select(item => item.IsCompleted)
            .SingleAsync();
    }

    [Fact]
    public async Task A_run_waiting_for_a_proposal_that_a_person_overtook_continues_without_it()
    {
        // SPM-282: the status advisor's run waits for the participant's inline approval. Nobody
        // decides; the owner sets the status by hand, and the platform closes the proposal and
        // wakes the waiting run itself.
        var project = await host.CreateProjectAsync("WAITING", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ParticipantId, ProjectMemberRole.Participant);
        using var participant = host.CreateClient(host.ParticipantId.ToString());
        var started = await participant.PostAsJsonAsync(
            "/api/assistant/threads/start",
            new NhAssistantStartAgentRequest(
                SampleStatusAdvisorComposition.AgentId,
                ProjectSubjects.Type,
                project.ToString("D"),
                $"Set project {project:D} to onhold."),
            Json);
        Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
        var conversationId = (await started.Content.ReadFromJsonAsync<NhAssistantTriggerReceiptDto>(Json))!.ConversationId!.Value;
        var proposal = await WaitForProposalAsync(participant, conversationId, NhAssistantApprovalStatuses.Pending);
        Assert.Equal(NhAssistantApprovalModes.Inline, proposal.Mode);
        var waiting = await WaitForRunAsync(participant, conversationId, NhAssistantRunStatuses.WaitingForApproval);
        await host.WaitForOperationAsync(waiting.BackgroundOperationId!.Value, NhBackgroundOperationStatus.WaitingForSignal);

        var changed = await host.SetStatusByHandAsync(project, ProjectStatus.OnHold, host.OwnerId);
        await host.DeliverAsync(changed);

        var closed = await WaitForProposalAsync(participant, conversationId, NhAssistantApprovalStatuses.Stale);
        Assert.Equal(proposal.ApprovalId, closed.ApprovalId);
        Assert.Equal(NhAssistantStaleKinds.AlreadyDone, closed.StaleKind);
        var completed = await WaitForRunAsync(participant, conversationId, NhAssistantRunStatuses.Completed);
        Assert.Equal(waiting.Id, completed.Id);
        Assert.DoesNotContain(host.Projects.StatusChanges, change => change.ProjectId == project);
    }

    [Fact]
    public async Task SPM_251_a_background_run_uses_an_mcp_server_only_when_an_administrator_allows_its_own_credential()
    {
        // SPM-251: the status advisor works in the background for the participant who started it.
        // An MCP server assigned to it is offered there only after an administrator allows the
        // server's own credential in background runs; the participant's rights authorize the call.
        await using var milestones = await SampleMcpServer.StartAsync("sample-milestones-key");
        using var administrator = host.CreateClient("spm-251-headless-admin", admin: true);
        var project = await host.CreateProjectAsync("MILESTONE", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ParticipantId, ProjectMemberRole.Participant);
        using var participant = host.CreateClient(host.ParticipantId.ToString());
        var server = new
        {
            id = "milestones",
            displayName = "Milestones",
            url = milestones.Url,
            authMode = "api-key",
            headerName = (string?)null,
            secret = (string?)"sample-milestones-key",
            requiredPolicy = (string?)null,
            isEnabled = true
        };
        using var created = await administrator.PostAsync("/api/assistant/admin/mcp-servers", AssistantSampleHost.Json(server));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(NhAssistantMcpHeadlessUses.Never, (await AssistantSampleHost.ReadJsonAsync(created)).GetProperty("headlessUse").GetString());
        using var synced = await administrator.PostAsync("/api/assistant/admin/mcp-servers/milestones/sync", null);
        Assert.Equal(HttpStatusCode.OK, synced.StatusCode);
        using var enabled = await administrator.PutAsync(
            "/api/assistant/admin/mcp-servers/milestones/tools/next_milestone",
            AssistantSampleHost.Json(new { isEnabled = true, effect = "read-only", descriptionOverride = (string?)null }));
        Assert.Equal(HttpStatusCode.OK, enabled.StatusCode);
        await AssignMcpServerAsync(administrator, SampleStatusAdvisorComposition.AgentId, ["milestones"]);

        try
        {
            var model = new NhAiScriptedChatClient()
                .RespondWithText("I have no milestone information here.")
                .RespondWithFunctionCall("mcp_milestones_next_milestone", new { project = "MILESTONE" }, "call-milestone")
                .RespondWithText("The next milestone of MILESTONE is on Friday.");
            host.Model.UseFor(SampleStatusAdvisorComposition.AgentId, model);
            var start = new NhAssistantStartAgentRequest(
                SampleStatusAdvisorComposition.AgentId,
                ProjectSubjects.Type,
                project.ToString("D"),
                "When is the next milestone of this project?");

            // The server's credential is not allowed in background runs: its tools are not offered.
            var first = await participant.PostAsJsonAsync("/api/assistant/threads/start", start, Json);
            Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
            var conversationId = (await first.Content.ReadFromJsonAsync<NhAssistantTriggerReceiptDto>(Json))!.ConversationId!.Value;
            await WaitForRunCountAsync(participant, conversationId, 1);
            Assert.DoesNotContain(model.Requests[0].Options!.Tools!, tool => tool.Name == "mcp_milestones_next_milestone");
            Assert.Empty(milestones.Calls);

            // The administrator allows the server's own credential in background runs.
            using var allowed = await administrator.PutAsync(
                "/api/assistant/admin/mcp-servers/milestones",
                AssistantSampleHost.Json(new
                {
                    server.id,
                    server.displayName,
                    server.url,
                    server.authMode,
                    server.headerName,
                    server.requiredPolicy,
                    server.isEnabled,
                    // The stored key is kept because the body omits it; only the background use changes.
                    headlessUse = NhAssistantMcpHeadlessUses.Organization
                }));
            Assert.Equal(HttpStatusCode.OK, allowed.StatusCode);
            var second = await participant.PostAsJsonAsync("/api/assistant/threads/start", start, Json);
            Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);
            var runs = await WaitForRunCountAsync(participant, conversationId, 2);

            Assert.All(runs, run => Assert.Equal(NhAssistantRunStatuses.Completed, run.Status));
            Assert.Contains(model.Requests[1].Options!.Tools!, tool => tool.Name == "mcp_milestones_next_milestone");
            Assert.Equal(["MILESTONE"], milestones.Calls);
            Assert.All(milestones.ApiKeys, key => Assert.Equal("sample-milestones-key", key));
            var listed = await host.GetJsonAsync(administrator, "/api/assistant/admin/mcp-servers");
            var state = listed.EnumerateArray().Single(item => item.GetProperty("id").GetString() == "milestones");
            Assert.Equal(JsonValueKind.String, state.GetProperty("lastConnectAt").ValueKind);
            Assert.Equal(JsonValueKind.Null, state.GetProperty("lastConnectCode").ValueKind);
        }
        finally
        {
            // Deleting the server removes its assignment; the advisor keeps its definition in code.
            using var deleted = await administrator.DeleteAsync("/api/assistant/admin/mcp-servers/milestones");
            using var reset = await administrator.PostAsync($"/api/assistant/admin/agents/{SampleStatusAdvisorComposition.AgentId}/reset", null);
            host.Model.Use(new SampleAssistantChatClient());
        }
    }

    [Fact]
    public async Task SPM_251_a_background_run_reaches_a_first_party_server_with_a_delegated_token_once_the_participant_consents()
    {
        // SPM-251: a first-party MCP server accepts the person's own NewHeap token. In the chat the
        // assistant forwards it; in a background run nobody's token is present, so the server's
        // headlessUse personal lets the run send a short-lived delegated token of the person it acts
        // for, but only after that person allowed background use of the server.
        // The server validates the host's tokens with the public key the host publishes; it holds no
        // key that could mint one.
        await using var calendar = await SampleFirstPartyMcpServer.StartAsync(
            AssistantAgentRunSampleHost.JwtIssuer,
            new Uri(host.BaseAddress, NhJwtSigningKeys.DefaultJwksPath));
        await using (var scope = host.Services.CreateAsyncScope())
        {
            // A person who may sign in: the identity issues delegated tokens for such people only.
            var users = scope.ServiceProvider.GetRequiredService<UserManager<NhUser>>();
            await users.UpdateSecurityStampAsync((await users.FindByIdAsync(host.ParticipantId.ToString()))!);
        }
        using var administrator = host.CreateClient("spm-251-first-party-admin", admin: true);
        // The administrator's own token reaches the server when the tools are synchronized.
        administrator.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue(
            "Bearer",
            SampleFirstPartyMcpServer.CreateAccessToken(
                AssistantAgentRunSampleHost.JwtIssuer,
                NhJwtSigningKeys.Read(host.Services.GetRequiredService<IConfiguration>()).SigningCredentials,
                Guid.NewGuid().ToString()));
        var project = await host.CreateProjectAsync("CALENDAR", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ParticipantId, ProjectMemberRole.Participant);
        using var participant = host.CreateClient(host.ParticipantId.ToString());
        using var created = await administrator.PostAsync("/api/assistant/admin/mcp-servers", AssistantSampleHost.Json(new
        {
            id = "team-calendar",
            displayName = "Team calendar",
            url = calendar.Url,
            authMode = "forward-user-token",
            headerName = (string?)null,
            requiredPolicy = (string?)null,
            isEnabled = true,
            headlessUse = NhAssistantMcpHeadlessUses.Personal
        }));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        using var synced = await administrator.PostAsync("/api/assistant/admin/mcp-servers/team-calendar/sync", null);
        Assert.Equal(HttpStatusCode.OK, synced.StatusCode);
        using var enabled = await administrator.PutAsync(
            "/api/assistant/admin/mcp-servers/team-calendar/tools/next_milestone",
            AssistantSampleHost.Json(new { isEnabled = true, effect = "read-only", descriptionOverride = (string?)null }));
        Assert.Equal(HttpStatusCode.OK, enabled.StatusCode);
        await AssignMcpServerAsync(administrator, SampleStatusAdvisorComposition.AgentId, ["team-calendar"]);

        try
        {
            var model = new NhAiScriptedChatClient()
                .RespondWithText("I have no calendar information here.")
                .RespondWithFunctionCall("mcp_team-calendar_next_milestone", new { project = "CALENDAR" }, "call-calendar")
                .RespondWithText("The next milestone of CALENDAR is on Friday.");
            host.Model.UseFor(SampleStatusAdvisorComposition.AgentId, model);
            var start = new NhAssistantStartAgentRequest(
                SampleStatusAdvisorComposition.AgentId,
                ProjectSubjects.Type,
                project.ToString("D"),
                "When is the next milestone of this project?");
            var beforeRuns = calendar.Requests.Count;

            // Without the participant's consent the run is not offered the server's tools.
            var first = await participant.PostAsJsonAsync("/api/assistant/threads/start", start, Json);
            Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
            var conversationId = (await first.Content.ReadFromJsonAsync<NhAssistantTriggerReceiptDto>(Json))!.ConversationId!.Value;
            var withoutConsent = Assert.Single(await WaitForRunCountAsync(participant, conversationId, 1));
            Assert.DoesNotContain(model.Requests[0].Options!.Tools!, tool => tool.Name == "mcp_team-calendar_next_milestone");
            Assert.Equal(beforeRuns, calendar.Requests.Count);
            // The run records the server it left out and why, and the participant finds the reason
            // in the application's inbox, in the language of the run.
            var recorded = (await host.GetJsonAsync(participant, $"/api/assistant/runs/{withoutConsent.Id}")).GetProperty("run");
            var skip = Assert.Single(recorded.GetProperty("mcpConnectionSkips").EnumerateArray());
            Assert.Equal("team-calendar", skip.GetProperty("serverId").GetString());
            Assert.Equal("Team calendar", skip.GetProperty("serverDisplayName").GetString());
            Assert.Equal(NhAssistantAdminErrorCodes.McpConsentRequired, skip.GetProperty("code").GetString());
            var notice = Assert.Single(host.Inbox.Requests, request => request.UserId == host.ParticipantId
                && request.Message.Contains("Team calendar", StringComparison.Ordinal));
            Assert.True(notice.Message.Contains("Allow background use", StringComparison.Ordinal)
                || notice.Message.Contains("Sta achtergrondgebruik toe", StringComparison.Ordinal));
            Assert.Equal(NhUserNotificationLevel.Warning, notice.Level);

            // The participant allows background use in the assistant's preferences.
            var connections = await host.GetJsonAsync(participant, "/api/assistant/mcp-connections");
            var listed = Assert.Single(connections.EnumerateArray());
            Assert.Equal("team-calendar", listed.GetProperty("serverId").GetString());
            Assert.False(listed.GetProperty("allowBackgroundUse").GetBoolean());
            using var consent = await participant.PutAsync(
                "/api/assistant/mcp-connections/team-calendar",
                AssistantSampleHost.Json(new { allowBackgroundUse = true }));
            Assert.Equal(HttpStatusCode.OK, consent.StatusCode);

            var second = await participant.PostAsJsonAsync("/api/assistant/threads/start", start, Json);
            Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);
            var runs = await WaitForRunCountAsync(participant, conversationId, 2);

            Assert.All(runs, run => Assert.Equal(NhAssistantRunStatuses.Completed, run.Status));
            Assert.Contains(model.Requests[1].Options!.Tools!, tool => tool.Name == "mcp_team-calendar_next_milestone");
            Assert.Equal(["CALENDAR"], calendar.Calls);
            // Every request of the run authenticated the participant with a delegated token for this
            // server's origin, a fresh one per request. The host signs asymmetrically, so the token's
            // aud is the server itself: the host, which expects its issuer as audience, refuses it.
            var delegated = calendar.Requests.Skip(beforeRuns).ToArray();
            Assert.NotEmpty(delegated);
            Assert.All(delegated, request =>
            {
                Assert.Equal(host.ParticipantId.ToString(), request.PersonId);
                Assert.Equal(calendar.Origin, request.Audience);
                Assert.Equal(calendar.Origin, request.TokenAudience);
                Assert.Equal(AssistantAgentRunSampleHost.JwtSigningKeyId, request.KeyId);
                Assert.False(string.IsNullOrEmpty(request.Marker));
            });
            var audit = host.Services.GetRequiredService<SampleAssistantAuditLog>().Events;
            Assert.Contains(audit, evt => evt.Kind == NhAssistantAuditEventKind.McpBackgroundUseChanged && evt.ObjectId == "team-calendar");
            Assert.Contains(audit, evt => evt.Kind == NhAssistantAuditEventKind.McpDelegatedTokenIssued
                && evt.ObjectId == "team-calendar"
                && evt.ResultCode == "issued"
                && evt.TokenCount == delegated.Length);
        }
        finally
        {
            using var deleted = await administrator.DeleteAsync("/api/assistant/admin/mcp-servers/team-calendar");
            using var reset = await administrator.PostAsync($"/api/assistant/admin/agents/{SampleStatusAdvisorComposition.AgentId}/reset", null);
            host.Model.Use(new SampleAssistantChatClient());
        }
    }

    [Fact]
    public async Task SPM_300_a_background_run_uses_the_participants_own_oauth_connection_only_after_consent()
    {
        // SPM-300: a server each person connects to with their own account. In a background run the
        // status advisor acts for the participant who started it, so it may use the participant's
        // connection, but only when the administrator offers the server in background runs and the
        // participant consented when connecting.
        await using var authorization = await NhAiTestAuthorizationServer.StartAsync(options => options.Subject = "remote-admin");
        authorization.RegisterClient("sample-assistant-people", "sample-spm-300-run-secret", AssistantSampleHost.OAuthRedirectUri);
        await using var calendar = await SampleMcpServer.StartProtectedAsync(authorization);
        using var administrator = host.CreateClient("spm-300-run-admin", admin: true);
        using var browser = SampleMcpOAuthBrowser.Create(administrator);
        var project = await host.CreateProjectAsync("PERSONAL", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ParticipantId, ProjectMemberRole.Participant);
        using var participant = host.CreateClient(host.ParticipantId.ToString());
        using var created = await administrator.PostAsync("/api/assistant/admin/mcp-servers", AssistantSampleHost.Json(new
        {
            id = "my-calendar",
            displayName = "My calendar",
            url = calendar.Url,
            authMode = "oauth",
            connectionScope = "user",
            isEnabled = true,
            headlessUse = NhAssistantMcpHeadlessUses.Personal,
            oauth = new { clientId = "sample-assistant-people", clientSecret = "sample-spm-300-run-secret", scopes = "calendar:read", confirmAuthorization = true }
        }));
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        await SampleMcpOAuthBrowser.ConnectAsync(administrator, browser, "/api/assistant/admin/mcp-servers/my-calendar/connection/authorize");
        using var synced = await administrator.PostAsync("/api/assistant/admin/mcp-servers/my-calendar/sync", null);
        Assert.Equal(HttpStatusCode.OK, synced.StatusCode);
        using var enabled = await administrator.PutAsync(
            "/api/assistant/admin/mcp-servers/my-calendar/tools/next_milestone",
            AssistantSampleHost.Json(new { isEnabled = true, effect = "read-only", descriptionOverride = (string?)null }));
        Assert.Equal(HttpStatusCode.OK, enabled.StatusCode);
        await AssignMcpServerAsync(administrator, SampleStatusAdvisorComposition.AgentId, ["my-calendar"]);

        try
        {
            var model = new NhAiScriptedChatClient()
                .RespondWithText("I have no calendar information here.")
                .RespondWithFunctionCall("mcp_my-calendar_next_milestone", new { project = "PERSONAL" }, "call-calendar")
                .RespondWithText("The next milestone of PERSONAL is on Friday.");
            host.Model.UseFor(SampleStatusAdvisorComposition.AgentId, model);
            var start = new NhAssistantStartAgentRequest(
                SampleStatusAdvisorComposition.AgentId,
                ProjectSubjects.Type,
                project.ToString("D"),
                "When is the next milestone of this project?");

            // Connected without consent: the run is not offered the server.
            authorization.Options.Subject = "remote-participant";
            await SampleMcpOAuthBrowser.ConnectAsync(participant, browser, "/api/assistant/mcp-connections/my-calendar/authorize");
            var first = await participant.PostAsJsonAsync("/api/assistant/threads/start", start, Json);
            Assert.Equal(HttpStatusCode.Accepted, first.StatusCode);
            var conversationId = (await first.Content.ReadFromJsonAsync<NhAssistantTriggerReceiptDto>(Json))!.ConversationId!.Value;
            await WaitForRunCountAsync(participant, conversationId, 1);
            Assert.DoesNotContain(model.Requests[0].Options!.Tools!, tool => tool.Name == "mcp_my-calendar_next_milestone");

            // Connecting again with the consent to background use.
            var completion = await SampleMcpOAuthBrowser.ConnectAsync(
                participant,
                browser,
                "/api/assistant/mcp-connections/my-calendar/authorize",
                new { allowBackgroundUse = true });
            Assert.Equal("user", completion.GetProperty("ownerKind").GetString());
            var listed = (await host.GetJsonAsync(participant, "/api/assistant/mcp-connections")).EnumerateArray()
                .Single(item => item.GetProperty("serverId").GetString() == "my-calendar");
            Assert.True(listed.GetProperty("allowBackgroundUse").GetBoolean());

            var second = await participant.PostAsJsonAsync("/api/assistant/threads/start", start, Json);
            Assert.Equal(HttpStatusCode.Accepted, second.StatusCode);
            var runs = await WaitForRunCountAsync(participant, conversationId, 2);

            Assert.All(runs, run => Assert.Equal(NhAssistantRunStatuses.Completed, run.Status));
            Assert.Equal(["PERSONAL"], calendar.Calls);
            Assert.Equal("remote-participant", calendar.Resource!.Requests.Last().Subject);
            var audit = host.Services.GetRequiredService<SampleAssistantAuditLog>().Events;
            Assert.Contains(audit, evt => evt.Kind == NhAssistantAuditEventKind.ToolInvoked
                && evt.ToolId == "mcp.my-calendar.next-milestone"
                && evt.McpConnectionOwner == host.ParticipantId.ToString());
        }
        finally
        {
            using var deleted = await administrator.DeleteAsync("/api/assistant/admin/mcp-servers/my-calendar");
            using var reset = await administrator.PostAsync($"/api/assistant/admin/agents/{SampleStatusAdvisorComposition.AgentId}/reset", null);
            host.Model.Use(new SampleAssistantChatClient());
        }
    }

    private static async Task AssignMcpServerAsync(HttpClient administrator, string agentId, string[] serverIds)
    {
        var agents = await administrator.GetFromJsonAsync<JsonElement>("/api/assistant/admin/agents", Json);
        var agent = agents.EnumerateArray().Single(item => item.GetProperty("id").GetString() == agentId);
        using var updated = await administrator.PutAsync($"/api/assistant/admin/agents/{agentId}", AssistantSampleHost.Json(new
        {
            id = agentId,
            displayName = agent.GetProperty("displayName").GetString(),
            description = agent.GetProperty("description").GetString(),
            instructions = agent.GetProperty("instructions").GetString(),
            toolSelectors = agent.GetProperty("toolSelectors").EnumerateArray().Select(item => item.GetString()).ToArray(),
            mcpServerIds = serverIds,
            requiredPolicy = agent.GetProperty("requiredPolicy").GetString(),
            autonomy = agent.GetProperty("autonomy").GetString(),
            isEnabled = true,
            expectedVersion = agent.GetProperty("version").GetInt32()
        }));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
    }

    [Fact]
    public async Task The_project_closer_proposes_by_rule_once_stays_quiet_after_a_rejection_and_explains_why()
    {
        // SPM-283
        var project = await host.CreateProjectAsync("CLOSER", ownerId: host.OwnerId, status: ProjectStatus.Active);
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        await host.AddMemberAsync(project, host.ParticipantId, ProjectMemberRole.Participant);
        var documentation = await host.CreateTaskAsync(project, "Hand over the documentation");
        var budget = await host.CreateTaskAsync(project, "Close the budget");
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        colleague.DefaultRequestHeaders.AcceptLanguage.Clear();
        colleague.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en");
        using var participant = host.CreateClient(host.ParticipantId.ToString());

        // A task is completed while another one is open: the rules look and propose nothing.
        await host.DeliverAsync(await host.CompleteTaskByHandAsync(documentation, host.ParticipantId));
        var conversationId = await WaitForThreadAsync(colleague, project, SampleProjectCloserComposition.AgentId);
        var quiet = Assert.Single(await WaitForRunCountAsync(colleague, conversationId, 1));
        Assert.Equal(NhAssistantRunKinds.Rule, quiet.Kind);
        Assert.Equal(0, quiet.ProposalCount);

        // The last task completes the work. The rules propose to complete the project without a
        // model and without tokens; approvers read the rules' reason in their own language.
        await host.DeliverAsync(await host.CompleteTaskByHandAsync(budget, host.ParticipantId));
        var proposal = await WaitForProposalAsync(colleague, conversationId, NhAssistantApprovalStatuses.Pending);
        Assert.Equal(ProjectAiTools.ChangeStatusToolId, proposal.ToolId);
        Assert.Equal(NhAssistantApprovalModes.Deferred, proposal.Mode);
        Assert.Equal(SampleProjectCloserComposition.ApprovalPolicyId, proposal.PolicyId);
        Assert.Equal("All 2 tasks of the project are completed.", proposal.Rationale);
        var proposing = Assert.Single(await WaitForRunCountAsync(colleague, conversationId, 2), run => run.Id == proposal.RunId);
        Assert.Equal(NhAssistantRunKinds.Rule, proposing.Kind);
        Assert.Equal(0, proposing.InputTokens + proposing.OutputTokens);
        Assert.Equal(1, proposing.ProposalCount);

        // SPM-304: the closer works per project, so the Project management board counts its proposals
        // at the projects the colleague reads, this one among them, and shows its newest run there.
        var board = await colleague.GetFromJsonAsync<NhAssistantBoardDto>($"/api/assistant/boards/{SampleAgentGroupComposition.ProjectManagement}", Json);
        var closerTile = Assert.Single(board!.Agents, agent => agent.AgentId == SampleProjectCloserComposition.AgentId);
        Assert.Null(closerTile.SubjectType);
        Assert.True(closerTile.OpenProposals >= 1, $"The closer's tile counts {closerTile.OpenProposals} open proposals.");
        Assert.NotNull(closerTile.LatestRun);
        var thread = await ReadConversationAsync(colleague, conversationId);
        var ruleMessage = Assert.Single(
            thread.Messages,
            message => message.Parts.OfType<NhAssistantApprovalPartDto>().Any(part => part.ApprovalId == proposal.ApprovalId));
        Assert.Equal(NhAssistantMessageAuthorKinds.Rule, ruleMessage.AuthorKind);
        Assert.Null(ruleMessage.AuthorActorId);
        Assert.Equal("All 2 tasks of the project are completed.", ruleMessage.Parts.OfType<NhAssistantApprovalPartDto>().Single().Rationale);

        // The same task saved again does not add a second proposal.
        await host.DeliverAsync(await host.CompleteTaskByHandAsync(budget, host.ParticipantId));
        await WaitForRunCountAsync(colleague, conversationId, 3);
        var proposals = await colleague.GetFromJsonAsync<NhAssistantProposalDto[]>($"/api/assistant/threads/{conversationId}/proposals", Json);
        Assert.Equal(proposal.ApprovalId, Assert.Single(proposals!).ApprovalId);
        Assert.Contains(host.Services.GetRequiredService<SampleAssistantAuditLog>().Events, evt => evt.Kind == NhAssistantAuditEventKind.AgentProposalDeduplicated
            && evt.ApprovalId == proposal.ApprovalId);

        // A participant asks the closer why. A person's question goes to the agent's model, which
        // answers from the reason the rules wrote; headless runs write in the application's default
        // language, Dutch.
        var dutch = CultureInfo.GetCultureInfo("nl-NL");
        var reason = string.Format(
            dutch,
            new ResourceManager(typeof(SampleAssistantToolPresenter)).GetString("CloserReason", dutch)!,
            2);
        Assert.Contains("- " + reason, TextOf(ruleMessage));
        await host.SendAsync(participant, conversationId, "Why do you propose to complete this project?");
        var answer = (await ReadConversationAsync(participant, conversationId)).Messages
            .Last(message => message.Role == NhAssistantMessageRoles.Assistant);
        Assert.NotEqual(NhAssistantMessageAuthorKinds.Rule, answer.AuthorKind);
        Assert.Equal("My rules proposed it because: " + reason, TextOf(answer));

        // The approver rejects it; however often tasks change, the rules stay quiet for the cooldown.
        Assert.Equal(HttpStatusCode.OK, (await DecideAsync(colleague, proposal, "reject")).StatusCode);
        await host.DeliverAsync(await host.CompleteTaskByHandAsync(documentation, host.ParticipantId));
        var runs = await WaitForRunCountAsync(colleague, conversationId, 4);
        Assert.All(runs, run => Assert.Equal(NhAssistantRunKinds.Rule, run.Kind));
        proposals = await colleague.GetFromJsonAsync<NhAssistantProposalDto[]>($"/api/assistant/threads/{conversationId}/proposals", Json);
        Assert.Equal(NhAssistantApprovalStatuses.Rejected, Assert.Single(proposals!).Status);
        Assert.DoesNotContain(host.Projects.StatusChanges, change => change.ProjectId == project);
    }

    [Fact]
    public async Task An_operator_puts_the_project_closer_and_a_planner_skill_in_shadow_while_the_team_evaluates_them()
    {
        // SPM-293
        const string closer = SampleProjectCloserComposition.AgentId;
        const string planner = SampleProjectPlannerComposition.AgentId;
        const string skill = SampleProjectPlannerComposition.TaskFollowUpSkill;
        var evaluated = await host.CreateProjectAsync("SHADOW", ownerId: host.OwnerId, status: ProjectStatus.Active);
        var live = await host.CreateProjectAsync("LIVE", ownerId: host.OwnerId, status: ProjectStatus.Active);
        await host.AddMemberAsync(evaluated, host.ColleagueId, ProjectMemberRole.Approver);
        await host.AddMemberAsync(live, host.ColleagueId, ProjectMemberRole.Approver);
        var report = await host.CreateTaskAsync(evaluated, "Write the report");
        var handover = await host.CreateTaskAsync(live, "Hand the project over");
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        try
        {
            // While the team evaluates the closer's rules and the planner's follow-ups, the operator
            // puts the closer and the planner's task follow-up skill in shadow.
            var closerState = await ChangeShadowAsync(closer, SampleShadowChange.Shadow, "Evaluate the closing rules");
            Assert.True(closerState.Shadow!.Shadow);
            Assert.True(closerState.Shadow.Override);
            var skillState = await ChangeSkillShadowAsync(planner, skill, SampleShadowChange.Shadow, "Evaluate the follow-ups");
            Assert.True(skillState.Shadow.Shadow);
            await host.DeliverAsync(await host.CompleteTaskByHandAsync(report, host.ParticipantId));

            // The closer proposes in its shadow thread, which only administrators see; the proposal
            // never executes and the approver hears nothing of it.
            var closerShadow = await WaitForShadowThreadAsync(administrator, evaluated, closer);
            var shadowProposal = await WaitForProposalAsync(administrator, closerShadow, NhAssistantApprovalStatuses.Shadow);
            Assert.Equal(ProjectAiTools.ChangeStatusToolId, shadowProposal.ToolId);
            var plannerShadow = await WaitForShadowThreadAsync(administrator, evaluated, planner);
            var plannerRun = Assert.Single(await WaitForRunCountAsync(administrator, plannerShadow, 1));
            Assert.True(plannerRun.Shadow);
            Assert.Equal(skill, plannerRun.Skill);
            var memberWork = (await colleague.GetFromJsonAsync<NhAssistantSubjectWorkDto>($"/api/assistant/subjects/project/{evaluated:D}/work", Json))!;
            Assert.All(memberWork.Agents, agent => Assert.Null(agent.ShadowThread));
            Assert.DoesNotContain(memberWork.Agents, agent => agent.AgentId == closer && agent.Thread is not null);
            Assert.DoesNotContain(memberWork.OpenProposals, proposal => proposal.Proposal.ConversationId == closerShadow);
            Assert.Equal(HttpStatusCode.NotFound, (await colleague.GetAsync($"/api/assistant/conversations/{closerShadow}")).StatusCode);
            Assert.DoesNotContain(host.Projects.StatusChanges, change => change.ProjectId == evaluated);

            // The rules convinced the team: the operator lets the code decide again, and the closer
            // proposes live, in the live thread the approver decides in.
            var liveState = await ChangeShadowAsync(closer, SampleShadowChange.Code, "The closing rules are good");
            Assert.False(liveState.Shadow!.Shadow);
            Assert.Null(liveState.Shadow.Override);
            await host.DeliverAsync(await host.CompleteTaskByHandAsync(handover, host.ParticipantId));
            var liveThread = await WaitForThreadAsync(colleague, live, closer);
            var liveProposal = await WaitForProposalAsync(colleague, liveThread, NhAssistantApprovalStatuses.Pending);
            Assert.Equal(ProjectAiTools.ChangeStatusToolId, liveProposal.ToolId);
        }
        finally
        {
            // Other samples share the host, its closer and its planner.
            await ChangeShadowAsync(closer, SampleShadowChange.Code, null);
            await ChangeSkillShadowAsync(planner, skill, SampleShadowChange.Code, null);
        }
    }

    [Fact]
    public async Task SPM_324_the_project_closer_in_shadow_proposes_an_unchanged_finding_once_within_its_lifetime()
    {
        // A shadow proposal never waits for people, but it follows the live duplicate rules as if it
        // were open for its proposal lifetime, so the evaluation counts what live would propose.
        const string closer = SampleProjectCloserComposition.AgentId;
        var project = await host.CreateProjectAsync("SHADOW-ONCE", ownerId: host.OwnerId, status: ProjectStatus.Active);
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        var report = await host.CreateTaskAsync(project, "Write the closing report");
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        try
        {
            await ChangeShadowAsync(closer, SampleShadowChange.Shadow, "Evaluate the closing rules");
            await host.DeliverAsync(await host.CompleteTaskByHandAsync(report, host.ParticipantId));
            var shadowThread = await WaitForShadowThreadAsync(administrator, project, closer);
            var first = await WaitForProposalAsync(administrator, shadowThread, NhAssistantApprovalStatuses.Shadow);

            // The task is saved again; the rules find the same finding in the next shadow run.
            await host.DeliverAsync(await host.CompleteTaskByHandAsync(report, host.ParticipantId));
            var runs = await WaitForRunCountAsync(administrator, shadowThread, 2);

            Assert.All(runs, run => Assert.True(run.Shadow));
            Assert.Equal(0, Assert.Single(runs, run => run.Id != first.RunId).ProposalCount);
            var proposals = await administrator.GetFromJsonAsync<NhAssistantProposalDto[]>($"/api/assistant/threads/{shadowThread}/proposals", Json, TestContext.Current.CancellationToken);
            Assert.Equal(first.ApprovalId, Assert.Single(proposals!).ApprovalId);
            Assert.Contains(
                host.Services.GetRequiredService<SampleAssistantAuditLog>().Events,
                evt => evt.Kind == NhAssistantAuditEventKind.AgentProposalDeduplicated
                    && evt.ApprovalId == first.ApprovalId
                    && evt.ResultCode == NhAssistantErrorCodes.ProposalAlreadyOpen);
        }
        finally
        {
            // Other samples share the host and its closer.
            await ChangeShadowAsync(closer, SampleShadowChange.Code, null);
        }
    }

    [Fact]
    public async Task An_operator_replaces_the_technical_account_of_the_project_closer_for_its_new_runs()
    {
        // SPM-294
        const string closer = SampleProjectCloserComposition.AgentId;
        var configured = host.TechnicalAccountId.ToString("D");
        var operations = host.OperationsAccountId.ToString("D");
        var before = await host.CreateProjectAsync("ACCOUNT", ownerId: host.OwnerId, status: ProjectStatus.Active);
        var after = await host.CreateProjectAsync("ACCOUNT", ownerId: host.OwnerId, status: ProjectStatus.Active);
        await host.AddMemberAsync(before, host.ColleagueId, ProjectMemberRole.Approver);
        await host.AddMemberAsync(after, host.ColleagueId, ProjectMemberRole.Approver);
        var first = await host.CreateTaskAsync(before, "Close the books");
        var second = await host.CreateTaskAsync(after, "Close the books");
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        colleague.DefaultRequestHeaders.AcceptLanguage.Clear();
        colleague.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en");
        try
        {
            // The closer answers to the technical account in the application's configuration.
            var initial = (await AgentStateAsync(closer)).ServiceAccount!;
            Assert.Equal(configured, initial.ActorId);
            Assert.Equal(configured, initial.ConfiguredActorId);
            Assert.False(initial.Overridden);
            await host.DeliverAsync(await host.CompleteTaskByHandAsync(first, host.ParticipantId));
            var beforeThread = await WaitForThreadAsync(colleague, before, closer);
            var beforeProposal = await WaitForProposalAsync(colleague, beforeThread, NhAssistantApprovalStatuses.Pending);
            Assert.Equal(configured, Assert.Single(await RunsAsync(colleague, beforeThread)).AccountableOwnerId);

            // An account that does not exist is refused; the operations account takes over.
            var unknown = await ChangeServiceAccountAsync(closer, Guid.NewGuid(), "A typo");
            Assert.Contains(unknown.GetResultItems(), item => item.Name == NhAssistantErrorCodes.ServiceAccountNotFound);
            var changed = await ChangeServiceAccountAsync(closer, host.OperationsAccountId, "The operations account takes over");
            Assert.True(changed.Success);
            Assert.Equal(operations, changed.Data!.ServiceAccount!.ActorId);
            Assert.True(changed.Data.ServiceAccount.Overridden);
            Assert.Equal("The operations account takes over", changed.Data.ServiceAccount.Reason);

            // New runs answer to the operations account; the earlier run keeps its account, and its
            // proposal still executes after the approval.
            await host.DeliverAsync(await host.CompleteTaskByHandAsync(second, host.ParticipantId));
            var afterThread = await WaitForThreadAsync(colleague, after, closer);
            await WaitForProposalAsync(colleague, afterThread, NhAssistantApprovalStatuses.Pending);
            Assert.Equal(operations, Assert.Single(await RunsAsync(colleague, afterThread)).AccountableOwnerId);
            Assert.Equal(configured, Assert.Single(await RunsAsync(colleague, beforeThread)).AccountableOwnerId);
            Assert.Equal(HttpStatusCode.OK, (await DecideAsync(colleague, beforeProposal, "approve")).StatusCode);
            await WaitForProposalAsync(colleague, beforeThread, NhAssistantApprovalStatuses.Executed);
            Assert.Contains(host.Projects.StatusChanges, change => change.ProjectId == before && change.Status == ProjectStatus.Completed);
        }
        finally
        {
            var back = await ChangeServiceAccountAsync(closer, null, null);
            Assert.Equal(configured, back.Data!.ServiceAccount!.ActorId);
        }
    }

    [Fact]
    public async Task An_administrator_adds_a_progress_note_to_the_planner_without_a_deploy_and_puts_it_live_after_shadow()
    {
        // SPM-295
        const string planner = SampleProjectPlannerComposition.AgentId;
        const string note = SampleAgentConfigurationService.ProgressNoteSkill;
        var evaluated = await host.CreateProjectAsync("NOTE-SHADOW", ownerId: host.OwnerId, status: ProjectStatus.Active);
        var live = await host.CreateProjectAsync("NOTE-LIVE", ownerId: host.OwnerId, status: ProjectStatus.Active);
        await host.AddMemberAsync(live, host.ColleagueId, ProjectMemberRole.Approver);
        var draft = await host.CreateTaskAsync(evaluated, "Draft the plan");
        await host.CreateTaskAsync(evaluated, "Review the plan");
        var handover = await host.CreateTaskAsync(live, "Hand the plan over");
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        try
        {
            // The application imports the progress note: a skill and its trigger, made of building
            // blocks the planner's composition registered. Both start in shadow.
            Assert.True((await ConfigureAgentsAsync(service => service.AddProgressNoteAsync(host.OwnerId, CancellationToken.None))).Success);
            var configured = (await administrator.GetFromJsonAsync<NhAssistantAgentConfigurationDto>($"/api/assistant/admin/agents/{planner}/configuration", Json))!;
            var skill = Assert.Single(configured.DataSkills);
            // Versions continue after an earlier note was removed; the live one is in effect.
            Assert.Equal((note, SampleProjectPlannerComposition.ProgressNoteRules, true), (skill.SkillId, skill.RuleHandler, skill.InEffect));
            var trigger = Assert.Single(configured.DataTriggers);
            Assert.Equal((SampleProjectPlannerComposition.TaskCompletedEvent, note, true), (trigger.Event, trigger.SkillId, trigger.Shadow));
            Assert.True(Assert.Single((await AgentStateAsync(planner)).Skills, state => state.SkillId == note).Shadow.Shadow);

            // A completed task starts the note in the planner's shadow thread, which only
            // administrators see; the planner's own follow-up stays live.
            await host.DeliverAsync(await host.CompleteTaskByHandAsync(draft, host.ParticipantId));
            var shadowThread = await WaitForShadowThreadAsync(administrator, evaluated, planner);
            var shadowNote = await WaitForRunWithTriggerAsync(administrator, shadowThread, SampleAgentConfigurationService.ProgressNoteTriggerId);
            Assert.Equal((NhAssistantRunStatuses.Completed, note, true, NhAssistantRunKinds.Rule), (shadowNote.Status, shadowNote.Skill, shadowNote.Shadow, shadowNote.Kind));
            Assert.Contains("1", shadowNote.Summary);
            // The rules read from their context which skill version they run for; the note is written
            // in the run's culture, here Dutch.
            Assert.Contains($"genoteerd door versie {skill.Version} van {note}.", shadowNote.Summary);

            // The team agrees with the notes: the operator puts the trigger and the skill live, and
            // the next completed task gets its note in the live thread after the follow-up.
            Assert.True((await ConfigureAgentsAsync(service => service.PutProgressNoteLiveAsync(host.OwnerId, "The notes are right", CancellationToken.None))).Success);
            await host.DeliverAsync(await host.CompleteTaskByHandAsync(handover, host.ParticipantId));
            var liveThread = await WaitForThreadAsync(colleague, live, planner);
            var liveNote = await WaitForRunWithTriggerAsync(colleague, liveThread, SampleAgentConfigurationService.ProgressNoteTriggerId);
            Assert.Equal((NhAssistantRunStatuses.Completed, note, false), (liveNote.Status, liveNote.Skill, liveNote.Shadow));
        }
        finally
        {
            // Other samples share the host and its planner.
            Assert.True((await ConfigureAgentsAsync(service => service.RemoveProgressNoteAsync(host.OwnerId, CancellationToken.None))).Success);
        }
    }

    [Fact]
    public async Task A_changed_progress_note_is_evaluated_in_shadow_next_to_the_live_note_and_promoted()
    {
        // SPM-297
        const string planner = SampleProjectPlannerComposition.AgentId;
        const string trigger = SampleAgentConfigurationService.ProgressNoteTriggerId;
        var project = await host.CreateProjectAsync("NOTE-CANDIDATE", ownerId: host.OwnerId, status: ProjectStatus.Active);
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        var first = await host.CreateTaskAsync(project, "Draft the plan");
        var second = await host.CreateTaskAsync(project, "Review the plan");
        await host.CreateTaskAsync(project, "Hand the plan over");
        await host.CreateTaskAsync(project, "Close the plan");
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        try
        {
            // The progress note is live; its change is saved for shadow as the note's candidate.
            Assert.True((await ConfigureAgentsAsync(service => service.AddProgressNoteAsync(host.OwnerId, CancellationToken.None))).Success);
            Assert.True((await ConfigureAgentsAsync(service => service.PutProgressNoteLiveAsync(host.OwnerId, "The notes are right", CancellationToken.None))).Success);
            var candidate = await ConfigureAgentsAsync(service => service.EvaluateProgressPercentageAsync(host.OwnerId, CancellationToken.None));
            Assert.True(candidate.Success);
            var live = candidate.Data!.Version - 1;

            // One completed task: the live note in the live thread, the candidate in the shadow thread.
            await host.DeliverAsync(await host.CompleteTaskByHandAsync(first, host.ParticipantId));
            var liveThread = await WaitForThreadAsync(colleague, project, planner);
            var liveNote = await WaitForRunWithTriggerAsync(colleague, liveThread, trigger);
            Assert.Equal((live, false, false), (liveNote.SkillVersion, liveNote.SkillCandidate, liveNote.Shadow));
            Assert.DoesNotContain("%", liveNote.Summary);
            var shadowThread = await WaitForShadowThreadAsync(administrator, project, planner);
            var candidateNote = await WaitForRunWithTriggerAsync(administrator, shadowThread, trigger);
            Assert.Equal((candidate.Data.Version, true, true), (candidateNote.SkillVersion, candidateNote.SkillCandidate, candidateNote.Shadow));
            Assert.Contains("25%", candidateNote.Summary);

            var comparison = (await administrator.GetFromJsonAsync<NhAssistantSkillComparisonDto>(
                $"/api/assistant/admin/agents/{planner}/skills/{SampleAgentConfigurationService.ProgressNoteSkill}/candidate/comparison", Json))!;
            Assert.Equal((1, 1, 1), (comparison.Live.Runs, comparison.Candidate.Runs, comparison.PairedEvents));

            // Promoted, the candidate notes the next task live.
            var promoted = await ConfigureAgentsAsync(service => service.PromoteProgressNoteAsync(host.OwnerId, "Percentages read better", CancellationToken.None));
            Assert.True(promoted.Success);
            await host.DeliverAsync(await host.CompleteTaskByHandAsync(second, host.ParticipantId));
            var runs = await WaitForRunCountAsync(colleague, liveThread, 4);
            var promotedNote = runs.Where(run => run.TriggerId == trigger).OrderBy(run => run.CreatedAt).Last();
            Assert.Equal((candidate.Data.Version, false), (promotedNote.SkillVersion, promotedNote.SkillCandidate));
            Assert.Contains("50%", promotedNote.Summary);
        }
        finally
        {
            Assert.True((await ConfigureAgentsAsync(service => service.RemoveProgressNoteAsync(host.OwnerId, CancellationToken.None))).Success);
        }
    }

    [Fact]
    public async Task The_planner_is_not_started_again_by_its_own_status_change_of_a_project_but_by_every_other_change()
    {
        // SPM-308
        const string planner = SampleProjectPlannerComposition.AgentId;
        const string triggerId = SampleAgentConfigurationService.StatusFollowUpTriggerId;
        var project = await host.CreateProjectAsync("OWN-CHANGE", ownerId: host.OwnerId, status: ProjectStatus.Active);
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        try
        {
            // The run catalog lists the status event with its filter; the application adds a trigger
            // that selects it.
            var catalog = (await administrator.GetFromJsonAsync<NhAssistantRunCatalogDto>("/api/assistant/admin/run-catalog", Json))!;
            var statusEvent = Assert.Single(catalog.TriggerEvents, item => item.Name == SampleProjectPlannerComposition.StatusChangedEvent);
            var filter = Assert.Single(statusEvent.Filters!);
            Assert.Equal(SampleProjectPlannerComposition.NotOwnChangeFilter, filter.Name);
            Assert.Contains("the agent made itself", filter.Description);
            var added = await ConfigureAgentsAsync(service => service.AddStatusFollowUpAsync(host.OwnerId, CancellationToken.None));
            Assert.True(added.Success);
            Assert.Equal([SampleProjectPlannerComposition.NotOwnChangeFilter], added.Data!.Filters);

            // The planner's status tool puts the project on hold while a run of the planner works on
            // it: the event names the planner, the project and the run (the tool's AgentRunId), and the
            // filter skips it.
            var plannerRunId = Guid.NewGuid();
            var own = await host.ChangeStatusAsAgentAsync(project, ProjectStatus.OnHold, planner, ProjectSubjects.For(project), plannerRunId);
            Assert.Equal(("assistant-agent:" + planner, ProjectSubjects.Type, ProjectSubjects.IdOf(project)), (own.ChangedByAgentActorId, own.ChangedInSubjectType, own.ChangedInSubjectId));
            Assert.Equal(plannerRunId, own.ChangedByAgentRunId);
            var ignored = Assert.Single(await host.PublishAsync(own), receipt => receipt.TriggerId == triggerId);
            Assert.Equal((NhAssistantTriggerOutcomes.Ignored, NhAssistantTriggerReasons.Filtered, (Guid?)null), (ignored.Outcome, ignored.ReasonCode, ignored.RunId));

            // The same planner changes the project while it works on another project: that change
            // starts the follow-up on this project.
            var elsewhere = await host.ChangeStatusAsAgentAsync(project, ProjectStatus.Active, planner, ProjectSubjects.For(Guid.NewGuid()));
            var started = Assert.Single(await host.PublishAsync(elsewhere), receipt => receipt.TriggerId == triggerId);
            Assert.Equal(NhAssistantTriggerOutcomes.Started, started.Outcome);
            Assert.NotNull(started.RunId);

            // A person's change starts it as well; the event names the person.
            var byPerson = await host.SetStatusByHandAsync(project, ProjectStatus.OnHold, host.OwnerId);
            Assert.Equal((host.OwnerId, (string?)null, (Guid?)null), (byPerson.ChangedByUserId, byPerson.ChangedByAgentActorId, byPerson.ChangedByAgentRunId));
            var person = Assert.Single(await host.PublishAsync(byPerson), receipt => receipt.TriggerId == triggerId);
            Assert.Contains(person.Outcome, new[] { NhAssistantTriggerOutcomes.Started, NhAssistantTriggerOutcomes.Queued });
            Assert.NotNull(person.RunId);
        }
        finally
        {
            // Other samples share the host and its planner.
            Assert.True((await ConfigureAgentsAsync(service => service.RemoveStatusFollowUpAsync(host.OwnerId, CancellationToken.None))).Success);
        }
    }

    [Fact]
    public async Task SPM_316_a_changed_trigger_fires_as_a_candidate_in_shadow_next_to_the_live_trigger_and_is_discarded()
    {
        const string planner = SampleProjectPlannerComposition.AgentId;
        const string triggerId = SampleAgentConfigurationService.StatusFollowUpTriggerId;
        var project = await host.CreateProjectAsync("TRIGGER-CANDIDATE", ownerId: host.OwnerId, status: ProjectStatus.Active);
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        try
        {
            // The status follow-up is live and skips the planner's own changes; the change that drops
            // the filter is saved for shadow, as the trigger's candidate.
            var added = await ConfigureAgentsAsync(service => service.AddStatusFollowUpAsync(host.OwnerId, CancellationToken.None));
            Assert.True(added.Success);
            Assert.True((await ConfigureAgentsAsync(service => service.PutStatusFollowUpLiveAsync(host.OwnerId, "Follow up status changes", CancellationToken.None))).Success);
            var candidate = await ConfigureAgentsAsync(service => service.EvaluateStatusFollowUpWithoutFilterAsync(host.OwnerId, CancellationToken.None));
            Assert.True(candidate.Success);
            Assert.Equal((added.Data!.Version + 1, true), (candidate.Data!.Version, candidate.Data.Shadow));
            Assert.Empty(candidate.Data.Filters);
            var configured = (await administrator.GetFromJsonAsync<NhAssistantAgentConfigurationDto>($"/api/assistant/admin/agents/{planner}/configuration", Json))!;
            var trigger = Assert.Single(configured.DataTriggers, item => item.TriggerId == triggerId);
            Assert.Equal((added.Data.Version, false, candidate.Data.Version), (trigger.Version, trigger.Shadow, trigger.Candidate!.Version));

            // The planner's own change: the live trigger skips it, its receipt says so, and only the
            // candidate starts a run, in the planner's shadow thread of the project.
            var own = await host.ChangeStatusAsAgentAsync(project, ProjectStatus.OnHold, planner, ProjectSubjects.For(project));
            var ignored = Assert.Single(await host.PublishAsync(own), receipt => receipt.TriggerId == triggerId);
            Assert.Equal((NhAssistantTriggerOutcomes.Ignored, NhAssistantTriggerReasons.Filtered), (ignored.Outcome, ignored.ReasonCode));
            var shadowThread = await WaitForShadowThreadAsync(administrator, project, planner);
            var candidateRun = await WaitForRunWithTriggerAsync(administrator, shadowThread, triggerId);
            Assert.Equal((true, true, (int?)candidate.Data.Version), (candidateRun.Shadow, candidateRun.TriggerCandidate, candidateRun.TriggerVersion));

            // A person's change starts both: the live trigger in the live thread, as before.
            var byPerson = await host.SetStatusByHandAsync(project, ProjectStatus.Active, host.OwnerId);
            var live = Assert.Single(await host.PublishAsync(byPerson), receipt => receipt.TriggerId == triggerId);
            Assert.NotNull(live.RunId);
            var liveRun = await WaitForRunWithTriggerAsync(administrator, live.ConversationId!.Value, triggerId);
            Assert.Equal((false, false, (int?)added.Data.Version), (liveRun.Shadow, liveRun.TriggerCandidate, liveRun.TriggerVersion));
            await WaitForRunCountAsync(administrator, shadowThread, 2);

            // The comparison: one event both versions started a run for, one only the candidate did.
            var comparison = await ConfigureAgentsAsync(service => service.CompareStatusFollowUpAsync(CancellationToken.None));
            Assert.Equal((1, 2, 1, 0, 1), (
                comparison.Data!.Live.Runs,
                comparison.Data.Candidate.Runs,
                comparison.Data.PairedEvents,
                comparison.Data.LiveOnlyEvents,
                comparison.Data.CandidateOnlyEvents));

            // The team keeps the filter: the candidate is discarded and stays as history.
            Assert.True((await ConfigureAgentsAsync(service => service.DiscardStatusFollowUpCandidateAsync(host.OwnerId, "Keep skipping own changes", CancellationToken.None))).Success);
            var versions = (await administrator.GetFromJsonAsync<NhAssistantDataTriggerVersionDto[]>($"/api/assistant/admin/agents/{planner}/triggers/{triggerId}/versions", Json))!;
            Assert.Equal(
                [
                    (candidate.Data.Version, NewHeap.Platform.AI.Chat.Entities.NhAssistantSkillDefinitionStatuses.Discarded),
                    (added.Data.Version, NewHeap.Platform.AI.Chat.Entities.NhAssistantSkillDefinitionStatuses.Live)
                ],
                versions.Take(2).Select(item => (item.Version, item.Status)));
        }
        finally
        {
            // Other samples share the host and its planner.
            Assert.True((await ConfigureAgentsAsync(service => service.RemoveStatusFollowUpAsync(host.OwnerId, CancellationToken.None))).Success);
        }
    }

    [Fact]
    public async Task SPM_317_an_agent_created_to_start_in_shadow_works_in_shadow_and_its_consultation_is_offered_only_once_switched_on()
    {
        const string agentId = SampleAgentConfigurationService.ShadowStarterAgentId;
        const string consultToolId = "assistant.consult." + agentId + ".project";
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        try
        {
            // One call creates the agent with its run settings and a live trigger; the agent starts in
            // shadow, which applies as soon as its run settings exist.
            Assert.True((await ConfigureAgentsAsync(service => service.CreateShadowStarterAsync(host.OperationsAccountId, host.OwnerId, CancellationToken.None))).Success);
            var shadow = (await administrator.GetFromJsonAsync<JsonElement>("/api/assistant/admin/agents", Json)).EnumerateArray()
                .Single(agent => agent.GetProperty("id").GetString() == agentId)
                .GetProperty("shadow");
            Assert.Equal((true, true), (shadow.GetProperty("shadow").GetBoolean(), shadow.GetProperty("override").GetBoolean()));

            // A created project starts it at once, in its shadow thread, where nobody is notified and
            // nothing it proposes executes.
            var project = await host.CreateProjectAsync("SHADOWSTART", ownerId: host.OwnerId);
            var receipt = Assert.Single(
                await host.PublishAsync(new ProjectCreatedEvent { ProjectId = project, ProjectKey = "SHADOWSTART", CreatedByUserId = host.OwnerId }),
                item => item.TriggerId == SampleAgentConfigurationService.ShadowStarterTriggerId);
            Assert.Equal(NhAssistantTriggerOutcomes.Started, receipt.Outcome);
            var run = await WaitForRunWithTriggerAsync(administrator, receipt.ConversationId!.Value, SampleAgentConfigurationService.ShadowStarterTriggerId);
            Assert.True(run.Shadow);

            // Its consultation starts off: asking agents get no tool until an administrator switches it on.
            var off = await ConfigureAgentsAsync(service => service.MakeShadowStarterConsultableAsync(host.OwnerId, CancellationToken.None));
            Assert.True(off.Success);
            Assert.Equal((true, false, (string?)null), (off.Data!.Off, off.Data.InEffect, off.Data.Problem));
            Assert.DoesNotContain(await ToolIdsAsync(administrator), id => id == consultToolId);
            var on = await ConfigureAgentsAsync(service => service.SwitchShadowStarterConsultationAsync(true, host.OwnerId, CancellationToken.None));
            Assert.Equal((false, true, 1), (on.Data!.Off, on.Data.InEffect, on.Data.Version));
            Assert.Contains(await ToolIdsAsync(administrator), id => id == consultToolId);
        }
        finally
        {
            // Other samples share the host.
            Assert.True((await ConfigureAgentsAsync(service => service.RemoveShadowStarterAsync(host.OwnerId, CancellationToken.None))).Success);
            using var deleted = await administrator.DeleteAsync($"/api/assistant/admin/agents/{agentId}");
            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        }
    }

    [Fact]
    public async Task An_administrator_creates_a_project_starter_that_proposes_with_the_rights_of_its_technical_account()
    {
        // SPM-296
        const string starter = "sample-project-starter";
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        using var created = await administrator.PostAsJsonAsync("/api/assistant/admin/agents", new
        {
            id = starter,
            displayName = "Project starter",
            description = "Starts projects that were created as drafts.",
            instructions = "Explain why you proposed to start the project.",
            toolSelectors = new[] { ProjectAiTools.ChangeStatusToolId },
            mcpServerIds = Array.Empty<string>(),
            requiredPolicy = (string?)null,
            autonomy = "execute",
            isEnabled = true
        });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        try
        {
            // The agent answers to the operations account and works by the kickoff rules; it has no
            // grants, so it proposes with that account's rights.
            Assert.True((await ConfigureAgentsAsync(service => service.ConfigureStarterAsync(
                starter, host.OperationsAccountId, live: true, host.OwnerId, CancellationToken.None))).Success);
            var configured = (await administrator.GetFromJsonAsync<NhAssistantAgentConfigurationDto>($"/api/assistant/admin/agents/{starter}/configuration", Json))!;
            Assert.Equal((NhAssistantAgentSources.Admin, NhAssistantAccountabilities.ServiceAccount, host.OperationsAccountId.ToString("D")),
                (configured.Source, configured.RunSettings!.Accountability, configured.RunSettings.ServiceAccountActorId));
            Assert.False(Assert.Single(configured.DataTriggers).Shadow);

            var project = await host.CreateProjectAsync("STARTER", ownerId: host.OwnerId);
            await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
            var receipt = Assert.Single(
                await host.PublishAsync(new ProjectCreatedEvent { ProjectId = project, ProjectKey = "STARTER", CreatedByUserId = host.OwnerId }),
                item => item.TriggerId == SampleAgentConfigurationService.StarterTriggerId);
            Assert.Equal(NhAssistantTriggerOutcomes.Started, receipt.Outcome);

            using var colleague = host.CreateClient(host.ColleagueId.ToString());
            var proposal = await WaitForProposalAsync(colleague, receipt.ConversationId!.Value, NhAssistantApprovalStatuses.Pending);
            Assert.Equal(ProjectAiTools.ChangeStatusToolId, proposal.ToolId);
            var run = Assert.Single(await WaitForRunCountAsync(colleague, receipt.ConversationId.Value, 1));
            Assert.Equal((host.OperationsAccountId.ToString("D"), NhAssistantRunKinds.Rule), (run.AccountableOwnerId, run.Kind));
            var conversation = await ReadConversationAsync(colleague, receipt.ConversationId.Value);
            var call = conversation.Messages.SelectMany(message => message.Parts).OfType<NhAssistantToolCallPartDto>().Single();
            Assert.Equal("accountable", call.GrantSource);
        }
        finally
        {
            Assert.True((await ConfigureAgentsAsync(service => service.RemoveStarterAsync(starter, host.OwnerId, CancellationToken.None))).Success);
            using var deleted = await administrator.DeleteAsync($"/api/assistant/admin/agents/{starter}");
            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        }
    }

    [Fact]
    public async Task A_runtime_agent_created_as_data_starts_projects_without_being_offered_in_the_chat()
    {
        // SPM-298
        const string starter = SampleRuntimeAgentSeeder.AgentId;
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        try
        {
            await using (var scope = host.Services.CreateAsyncScope())
            {
                Assert.True((await SampleRuntimeAgentSeeder.SeedAsync(scope.ServiceProvider, host.OperationsAccountId, host.OwnerId, CancellationToken.None)).Success);
                // A second start finds the agent and changes nothing.
                Assert.True((await SampleRuntimeAgentSeeder.SeedAsync(scope.ServiceProvider, host.OperationsAccountId, host.OwnerId, CancellationToken.None)).Success);
            }

            var configured = (await administrator.GetFromJsonAsync<NhAssistantAgentConfigurationDto>($"/api/assistant/admin/agents/{starter}/configuration", Json))!;
            Assert.Equal((NhAssistantAgentSources.Admin, NhAssistantAccountabilities.ServiceAccount, host.OperationsAccountId.ToString("D")),
                (configured.Source, configured.RunSettings!.Accountability, configured.RunSettings.ServiceAccountActorId));
            Assert.Equal(SampleRuntimeAgentSeeder.KickoffSkill, Assert.Single(configured.DataSkills).SkillId);
            Assert.False(Assert.Single(configured.DataTriggers).Shadow);
            var agents = (await administrator.GetFromJsonAsync<JsonElement>("/api/assistant/admin/agents", Json)).EnumerateArray();
            Assert.False(agents.Single(agent => agent.GetProperty("id").GetString() == starter).GetProperty("offeredInChat").GetBoolean());

            // People do not find it in the chat.
            var status = await colleague.GetFromJsonAsync<JsonElement>("/api/assistant/status", Json);
            Assert.DoesNotContain(status.GetProperty("agents").EnumerateArray(), agent => agent.GetProperty("id").GetString() == starter);
            using var chat = await colleague.PostAsJsonAsync("/api/assistant/conversations", new { agentId = starter });
            Assert.Equal(HttpStatusCode.NotFound, chat.StatusCode);

            // A draft project gets the kickoff proposal, with the operations account's rights.
            var project = await host.CreateProjectAsync("RUNTIME", ownerId: host.OwnerId);
            await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
            var receipt = Assert.Single(
                await host.PublishAsync(new ProjectCreatedEvent { ProjectId = project, ProjectKey = "RUNTIME", CreatedByUserId = host.OwnerId }),
                item => item.TriggerId == SampleRuntimeAgentSeeder.TriggerId);
            Assert.Equal(NhAssistantTriggerOutcomes.Started, receipt.Outcome);
            var proposal = await WaitForProposalAsync(colleague, receipt.ConversationId!.Value, NhAssistantApprovalStatuses.Pending);
            Assert.Equal(ProjectAiTools.ChangeStatusToolId, proposal.ToolId);
            var run = Assert.Single(await WaitForRunCountAsync(colleague, receipt.ConversationId.Value, 1));
            Assert.Equal((host.OperationsAccountId.ToString("D"), SampleRuntimeAgentSeeder.KickoffSkill),
                (run.AccountableOwnerId, run.Skill));
        }
        finally
        {
            await using var scope = host.Services.CreateAsyncScope();
            var configuration = scope.ServiceProvider.GetRequiredService<INhAssistantAgentConfiguration>();
            var actor = host.OwnerId.ToString("D");
            await configuration.RemoveTriggerAsync(starter, SampleRuntimeAgentSeeder.TriggerId, null, actor, cancellationToken: CancellationToken.None);
            await configuration.RemoveSkillAsync(starter, SampleRuntimeAgentSeeder.KickoffSkill, null, actor, cancellationToken: CancellationToken.None);
            await configuration.RemoveRunSettingsAsync(starter, null, actor, cancellationToken: CancellationToken.None);
            using var deleted = await administrator.DeleteAsync($"/api/assistant/admin/agents/{starter}");
            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        }
    }

    [Fact]
    public async Task The_flow_view_shows_where_proposals_wait_what_triggers_run_for_and_whom_the_agents_answer_to()
    {
        // SPM-298: the run configuration opens with the agent's flow view, composed of the endpoints the
        // administration already reads: the tool catalog says which tool places a run's proposal at the
        // project it names, the run configuration what each trigger runs for and how an agent in code
        // runs, and the agent's runs its latest results.
        const string starter = SampleRuntimeAgentSeeder.AgentId;
        const string followUp = SampleRuntimeAgentSeeder.FollowUpAgentId;
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        try
        {
            await using (var scope = host.Services.CreateAsyncScope())
            {
                Assert.True((await SampleRuntimeAgentSeeder.SeedAsync(scope.ServiceProvider, host.OperationsAccountId, host.OwnerId, CancellationToken.None)).Success);
                Assert.True((await SampleRuntimeAgentSeeder.SeedFollowUpAsync(scope.ServiceProvider, host.OperationsAccountId, host.OwnerId, CancellationToken.None)).Success);
            }

            // How it works: the status tool names its project, so a run's proposal waits at that project.
            var tools = (await administrator.GetFromJsonAsync<JsonElement>("/api/assistant/admin/tools", Json)).EnumerateArray().ToArray();
            Assert.Equal(ProjectSubjects.Type, tools
                .Single(tool => tool.GetProperty("id").GetString() == ProjectAiTools.ChangeStatusToolId)
                .GetProperty("subjectType").GetString());

            // The starter answers to the operations account under the intake policy; its trigger on
            // created projects runs for the project the event names.
            var starting = (await administrator.GetFromJsonAsync<NhAssistantAgentConfigurationDto>($"/api/assistant/admin/agents/{starter}/configuration", Json))!;
            Assert.Null(starting.CodeRunSettings);
            Assert.Equal((NhAssistantAccountabilities.ServiceAccount, host.OperationsAccountId.ToString("D"), SampleIntakeReviewerComposition.ApprovalPolicyId),
                (starting.RunSettings!.Accountability, starting.RunSettings.ServiceAccountActorId, starting.RunSettings.ApprovalPolicy));
            Assert.Equal(SampleProjectStarterComposition.ProjectCreatedEvent, Assert.Single(starting.DataTriggers).Event);
            var catalog = await administrator.GetFromJsonAsync<JsonElement>("/api/assistant/admin/run-catalog", Json);
            Assert.Equal(ProjectSubjects.Type, catalog.GetProperty("triggerEvents").EnumerateArray()
                .Single(item => item.GetProperty("name").GetString() == SampleProjectStarterComposition.ProjectCreatedEvent)
                .GetProperty("subjectType").GetString());

            // The follow-up works by its routing rules; its Monday schedule names no set, so it runs for
            // the whole application, and nothing is out of effect.
            var following = (await administrator.GetFromJsonAsync<NhAssistantAgentConfigurationDto>($"/api/assistant/admin/agents/{followUp}/configuration", Json))!;
            Assert.Equal(SampleProjectStarterComposition.FollowUpRoutingRules, following.RunSettings!.RuleHandler);
            // Its run settings keep a plan, which an administrator switched on as data.
            Assert.True(following.RunSettings.KeepsPlan);
            var schedule = Assert.Single(following.DataTriggers);
            Assert.Equal((NewHeap.Platform.AI.Chat.Entities.NhAssistantDataTriggerSources.Schedule, (string?)null), (schedule.Source, schedule.SubjectSet));
            Assert.Empty(following.Problems);

            // The planner in code answers to the person responsible for the project, approves by the
            // intake policy and names the project of its task trigger up front; its daily check runs over
            // a set of projects that is known only when it ticks.
            var planner = (await administrator.GetFromJsonAsync<NhAssistantAgentConfigurationDto>($"/api/assistant/admin/agents/{SampleProjectPlannerComposition.AgentId}/configuration", Json))!;
            // The administration's guardrails show what its code sets, read only: its skills in the
            // chat, triage, gateway reads, its budget and its token ceiling. It lists no alert kinds; the
            // list is compared on its own, as a record compares a list by reference.
            var codeRunSettings = Assert.IsType<NhAssistantCodeRunSettingsDto>(planner.CodeRunSettings);
            Assert.Empty(codeRunSettings.AlertKinds);
            var expectedRunSettings = new NhAssistantCodeRunSettingsDto(NhAssistantAccountabilities.SubjectResponsible, false, SampleIntakeReviewerComposition.ApprovalPolicyId, false)
            {
                SkillsInChat = true,
                ChatRoutesFirst = true,
                KeepsPlan = true,
                TriageProfile = SampleProjectPlannerComposition.TriageProfileName,
                RetryCount = 3,
                MaxConcurrentRuns = 2,
                MaxRunsPerSubjectPerDay = 20,
                DailyToolCalls = 100,
                DailyTokens = 300_000,
                MaxTokensPerRun = 40_000,
                AllowGatewayReads = true
            };
            Assert.Equal(expectedRunSettings, codeRunSettings with { AlertKinds = expectedRunSettings.AlertKinds });
            Assert.Equal(ProjectSubjects.Type, planner.CodeTriggers.Single(trigger => trigger.TriggerId == SampleProjectPlannerComposition.TaskTriggerId).SubjectType);
            Assert.Null(planner.CodeTriggers.Single(trigger => trigger.TriggerId == SampleProjectPlannerComposition.DeadlineCheckTriggerId).SubjectType);

            // Its results: the latest runs, newest first, three at a time.
            var runs = await administrator.GetFromJsonAsync<JsonElement>($"/api/assistant/admin/agents/{followUp}/runs?page=1&itemsPerPage=3", Json);
            Assert.True(runs.GetProperty("items").GetArrayLength() <= 3);
        }
        finally
        {
            await using (var scope = host.Services.CreateAsyncScope())
            {
                var configuration = scope.ServiceProvider.GetRequiredService<INhAssistantAgentConfiguration>();
                var actor = host.OwnerId.ToString("D");
                await configuration.RemoveTriggerAsync(starter, SampleRuntimeAgentSeeder.TriggerId, null, actor, cancellationToken: CancellationToken.None);
                await configuration.RemoveSkillAsync(starter, SampleRuntimeAgentSeeder.KickoffSkill, null, actor, cancellationToken: CancellationToken.None);
                await configuration.RemoveRunSettingsAsync(starter, null, actor, cancellationToken: CancellationToken.None);
            }
            using (var deleted = await administrator.DeleteAsync($"/api/assistant/admin/agents/{starter}"))
            {
                Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
            }
            await RemoveFollowUpAsync(administrator);
        }
    }

    [Fact]
    public async Task The_project_follow_up_says_what_it_works_on_and_people_start_it_only_there()
    {
        // SPM-302: what an agent works on, in code and as data.
        const string followUp = SampleRuntimeAgentSeeder.FollowUpAgentId;
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        try
        {
            await using (var scope = host.Services.CreateAsyncScope())
            {
                Assert.True((await SampleRuntimeAgentSeeder.SeedFollowUpAsync(scope.ServiceProvider, host.OperationsAccountId, host.OwnerId, CancellationToken.None)).Success);
                // A second start finds the agent and changes nothing.
                Assert.True((await SampleRuntimeAgentSeeder.SeedFollowUpAsync(scope.ServiceProvider, host.OperationsAccountId, host.OwnerId, CancellationToken.None)).Success);
            }

            // The administration lists the policies to choose and the project type the events name.
            var catalog = await administrator.GetFromJsonAsync<JsonElement>("/api/assistant/admin/run-catalog", Json);
            Assert.Equal(
                [SampleProjectStarterComposition.ProjectManagePolicy, SampleProjectStarterComposition.ProjectViewPolicy],
                catalog.GetProperty("agentPolicies").EnumerateArray().Select(policy => policy.GetProperty("name").GetString()));
            // The sample uses NewHeap Identity, whose divisions are listed, so agents may work per division.
            Assert.True(catalog.GetProperty("divisions").GetBoolean());
            Assert.Equal(ProjectSubjects.Type, catalog.GetProperty("triggerEvents").EnumerateArray()
                .Single(item => item.GetProperty("name").GetString() == SampleProjectStarterComposition.ProjectCreatedEvent)
                .GetProperty("subjectType").GetString());

            // The follow-up works on projects and the whole application; the reviewer in code on projects.
            var agents = (await administrator.GetFromJsonAsync<JsonElement>("/api/assistant/admin/agents", Json)).EnumerateArray()
                .ToDictionary(agent => agent.GetProperty("id").GetString()!);
            var stored = agents[followUp];
            Assert.Equal([ProjectSubjects.Type], stored.GetProperty("worksOnSubjectTypes").EnumerateArray().Select(type => type.GetString()));
            Assert.Equal((false, true, false), (stored.GetProperty("worksOnAllSubjects").GetBoolean(), stored.GetProperty("worksOnApplication").GetBoolean(), stored.GetProperty("offeredInChat").GetBoolean()));
            Assert.Equal((SampleProjectStarterComposition.ProjectManagePolicy, SampleProjectStarterComposition.ProjectViewPolicy),
                (stored.GetProperty("runPolicy").GetString(), stored.GetProperty("viewPolicy").GetString()));
            var reviewer = agents[SampleIntakeReviewerComposition.AgentId];
            Assert.Equal([ProjectSubjects.Type], reviewer.GetProperty("worksOnSubjectTypes").EnumerateArray().Select(type => type.GetString()));
            Assert.True(reviewer.GetProperty("worksOnDeclared").GetBoolean());
            Assert.Contains(ProjectSubjects.Type, reviewer.GetProperty("knownSubjectTypes").EnumerateArray().Select(type => type.GetString()));

            // A participant of a project may start it there.
            var project = await host.CreateProjectAsync("FOLLOW", ownerId: host.OwnerId);
            await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Participant);
            var lookup = $"/api/assistant/threads?agentId={followUp}&subjectType={ProjectSubjects.Type}&subjectId={project:D}";
            Assert.True((await colleague.GetFromJsonAsync<JsonElement>(lookup, Json)).GetProperty("canStart").GetBoolean());

            // The editor's round trip: errors at their fields, then the whole application only.
            var input = new Dictionary<string, object?>
            {
                ["id"] = followUp,
                ["displayName"] = stored.GetProperty("displayName").GetString(),
                ["description"] = stored.GetProperty("description").GetString(),
                ["instructions"] = stored.GetProperty("instructions").GetString(),
                ["toolSelectors"] = stored.GetProperty("toolSelectors").EnumerateArray().Select(item => item.GetString()).ToArray(),
                ["mcpServerIds"] = Array.Empty<string>(),
                ["requiredPolicy"] = null,
                ["autonomy"] = stored.GetProperty("autonomy").GetString(),
                ["worksOnSubjectTypes"] = new[] { "invoice" },
                ["worksOnAllSubjects"] = false,
                ["worksOnApplication"] = true,
                ["viewPolicy"] = "app.unlisted",
                ["expectedVersion"] = stored.GetProperty("version").GetInt32()
            };
            using (var invalid = await administrator.PutAsJsonAsync($"/api/assistant/admin/agents/{followUp}", input))
            {
                Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
                var errors = (await invalid.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("errors");
                Assert.Equal("not-found", errors.GetProperty("worksOnSubjectTypes")[0].GetString());
                Assert.Equal("not-found", errors.GetProperty("viewPolicy")[0].GetString());
            }

            input["worksOnSubjectTypes"] = Array.Empty<string>();
            input["viewPolicy"] = SampleProjectStarterComposition.ProjectViewPolicy;
            using (var applicationOnly = await administrator.PutAsJsonAsync($"/api/assistant/admin/agents/{followUp}", input))
            {
                Assert.Equal(HttpStatusCode.OK, applicationOnly.StatusCode);
                var body = await applicationOnly.Content.ReadFromJsonAsync<JsonElement>(Json);
                Assert.Empty(body.GetProperty("worksOnSubjectTypes").EnumerateArray());
                input["expectedVersion"] = body.GetProperty("version").GetInt32();
            }

            // Now nobody starts it on a project, and a trigger on created projects does not fit it.
            Assert.False((await colleague.GetFromJsonAsync<JsonElement>(lookup, Json)).GetProperty("canStart").GetBoolean());
            using (var start = await colleague.PostAsJsonAsync("/api/assistant/threads/start", new { agentId = followUp, subjectType = ProjectSubjects.Type, subjectId = project.ToString("D") }))
            {
                Assert.Equal(HttpStatusCode.Conflict, start.StatusCode);
                Assert.Equal(NhAssistantErrorCodes.AgentDoesNotWorkOn, (await start.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("code").GetString());
            }
            using (var trigger = await administrator.PutAsJsonAsync(
                $"/api/assistant/admin/agents/{followUp}/triggers/follow-up-created",
                new { source = "event", @event = SampleProjectStarterComposition.ProjectCreatedEvent }))
            {
                Assert.Equal(HttpStatusCode.BadRequest, trigger.StatusCode);
                Assert.Equal("invalid", (await trigger.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("errors").GetProperty("event")[0].GetString());
            }

            // Back to projects, and people start it there again.
            input["worksOnSubjectTypes"] = new[] { ProjectSubjects.Type };
            using (var projects = await administrator.PutAsJsonAsync($"/api/assistant/admin/agents/{followUp}", input))
            {
                Assert.Equal(HttpStatusCode.OK, projects.StatusCode);
            }
            Assert.True((await colleague.GetFromJsonAsync<JsonElement>(lookup, Json)).GetProperty("canStart").GetBoolean());
        }
        finally
        {
            await RemoveFollowUpAsync(administrator);
        }
    }

    [Fact]
    public async Task The_project_follow_up_runs_every_monday_for_the_whole_application_in_its_own_thread()
    {
        // SPM-302: a schedule without a subject set runs for the whole application.
        const string followUp = SampleRuntimeAgentSeeder.FollowUpAgentId;
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        // The whole application is read by everyone who reads the projects (UseSystemSubject), as the
        // principal factory rebuilds them for headless runs.
        var readerId = await host.CreatePersonAsync(SampleProjectStarterComposition.ProjectViewPolicy);
        using var reader = host.CreateClient(readerId.ToString());
        reader.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US");
        var outsiderId = await host.CreatePersonAsync();
        using var outsider = host.CreateClient(outsiderId.ToString());
        try
        {
            await using (var scope = host.Services.CreateAsyncScope())
            {
                Assert.True((await SampleRuntimeAgentSeeder.SeedFollowUpAsync(scope.ServiceProvider, host.OperationsAccountId, host.OwnerId, CancellationToken.None)).Success);
                var configured = (await scope.ServiceProvider.GetRequiredService<INhAssistantAgentConfiguration>().GetAsync(followUp))!;
                var schedule = Assert.Single(configured.DataTriggers);
                Assert.Equal(
                    (SampleRuntimeAgentSeeder.FollowUpScheduleId, NewHeap.Platform.AI.Chat.Entities.NhAssistantDataTriggerSources.Schedule, "0 7 * * 1", (string?)null, false, true),
                    (schedule.TriggerId, schedule.Source, schedule.Cron, schedule.SubjectSet, schedule.Shadow, schedule.InEffect));
            }

            // NewHeap Identity lists the sample's divisions by name, so the agent editor offers to work
            // per division; the follow-up works app-wide.
            await using (var scope = host.Services.CreateAsyncScope())
            {
                var directory = scope.ServiceProvider.GetRequiredService<INhDivisionDirectory>();
                var divisions = await directory.ListAsync(NhDivisionInfo.MaxListLimit);
                Assert.Contains(divisions, division => division.Id == host.DivisionId && division.Name == "Assistant sample division");
                Assert.Equal("Other division", (await directory.GetAsync([host.OtherDivisionId]))[host.OtherDivisionId].Name);
            }

            // The run catalog names the whole application next to the projects.
            var catalog = await administrator.GetFromJsonAsync<JsonElement>("/api/assistant/admin/run-catalog", Json);
            Assert.True(catalog.GetProperty("divisions").GetBoolean());
            var system = catalog.GetProperty("subjectTypes").EnumerateArray().Single(type => type.GetProperty("id").GetString() == NhAiSubjectRef.SystemType);
            Assert.True(system.GetProperty("isSystem").GetBoolean());

            // One tick starts one run, in the follow-up's thread of the whole application. The thread
            // outlives the agent, so runs of other tests on the shared host may be there before.
            var lookup = $"/api/assistant/threads?agentId={followUp}&subjectType={NhAiSubjectRef.SystemType}&subjectId={NhAiSystemSubjects.GlobalId}";
            var before = await CountSystemRunsAsync(reader, lookup);
            // A schedule ticks once per minute of the application's clock, so the host's clock moves
            // to its next minute instead of waiting for it after an earlier test's tick.
            host.AdvanceToNextMinute();
            host.Services.GetRequiredService<IRecurringJobManager>()
                .Trigger("nh-assistant-data-trigger-" + SampleRuntimeAgentSeeder.FollowUpScheduleId);
            var thread = await WaitForSystemThreadAsync(reader, lookup);
            Assert.Equal(("The whole application", "The whole application", (string?)null), (thread.SubjectDisplayName, thread.SubjectTypeName, thread.SubjectLink));
            var runs = await WaitForRunCountAsync(reader, thread.ConversationId, before + 1);
            Assert.Equal(before + 1, runs.Length);
            var run = runs.OrderByDescending(item => item.CreatedAt).First();
            Assert.Equal((SampleRuntimeAgentSeeder.FollowUpScheduleId, (string?)null, host.OperationsAccountId.ToString("D")), (run.TriggerId, run.InitiatorActorId, run.AccountableOwnerId));

            // People who do not read the projects do not see the whole application.
            using (var hidden = await outsider.GetAsync(lookup))
            {
                Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
            }

            // The run ends before the follow-up is removed, so it counts no projects of a later test.
            await WaitForRunResultAsync(reader, run.Id);
        }
        finally
        {
            await RemoveFollowUpAsync(administrator);
        }
    }

    [Fact]
    public async Task Project_managers_run_the_project_follow_up_now_for_the_whole_application_and_participants_on_their_project()
    {
        // SPM-303: run now, for the whole application and on a project.
        const string followUp = SampleRuntimeAgentSeeder.FollowUpAgentId;
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        var managerId = await host.CreatePersonAsync(SampleProjectStarterComposition.ProjectViewPolicy, SampleProjectStarterComposition.ProjectManagePolicy);
        using var manager = host.CreateClient(managerId.ToString());
        var readerId = await host.CreatePersonAsync(SampleProjectStarterComposition.ProjectViewPolicy);
        using var reader = host.CreateClient(readerId.ToString());
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        try
        {
            await using (var scope = host.Services.CreateAsyncScope())
            {
                Assert.True((await SampleRuntimeAgentSeeder.SeedFollowUpAsync(scope.ServiceProvider, host.OperationsAccountId, host.OwnerId, CancellationToken.None)).Success);
            }

            // The follow-up's run policy decides who runs it for the whole application: project
            // managers may, people who only read the projects may not.
            const string applicationAgents = "/api/assistant/subjects/nh-system/global/agents";
            var listed = await manager.GetFromJsonAsync<NhAssistantObjectAgentsDto>(applicationAgents, Json);
            var forManager = Assert.Single(listed!.Agents, agent => agent.AgentId == followUp);
            // The schedule of the shared host may have run it before; its latest run is listed then.
            Assert.True(forManager.CanStart);
            var forReader = Assert.Single((await reader.GetFromJsonAsync<NhAssistantObjectAgentsDto>(applicationAgents, Json))!.Agents, agent => agent.AgentId == followUp);
            Assert.False(forReader.CanStart);
            var start = new { agentId = followUp, subjectType = NhAiSubjectRef.SystemType, subjectId = NhAiSystemSubjects.GlobalId, message = "Count the open projects now." };
            using (var refused = await reader.PostAsJsonAsync("/api/assistant/threads/start", start))
            {
                Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
                Assert.Equal(NhAssistantErrorCodes.AgentForbidden, (await refused.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("code").GetString());
            }

            // A manager runs it now; the run works in the follow-up's thread of the whole application,
            // started by hand by the manager and answering to the operations account like its schedule.
            NhAssistantTriggerReceiptDto receipt;
            using (var started = await manager.PostAsJsonAsync("/api/assistant/threads/start", start))
            {
                Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
                receipt = (await started.Content.ReadFromJsonAsync<NhAssistantTriggerReceiptDto>(Json))!;
            }
            Assert.Equal(NhAssistantTriggerOutcomes.Started, receipt.Outcome);
            var run = Assert.Single(await WaitForRunCountAsync(manager, receipt.ConversationId!.Value, 1), item => item.Id == receipt.RunId);
            Assert.Equal((NhAssistantTriggerIds.Manual, managerId.ToString("D"), host.OperationsAccountId.ToString("D")), (run.TriggerId, run.InitiatorActorId, run.AccountableOwnerId));
            var afterRun = Assert.Single((await manager.GetFromJsonAsync<NhAssistantObjectAgentsDto>(applicationAgents, Json))!.Agents, agent => agent.AgentId == followUp);
            Assert.Equal((receipt.ConversationId, receipt.RunId), (afterRun.ConversationId, afterRun.LatestRun?.RunId));

            // On a project its participants run it: the project page lists the agents that work on
            // projects with nh-assistant-object-agents.
            var project = await host.CreateProjectAsync("RUNNOW", ownerId: host.OwnerId);
            await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Participant);
            var onProject = await colleague.GetFromJsonAsync<NhAssistantObjectAgentsDto>($"/api/assistant/subjects/{ProjectSubjects.Type}/{project:D}/agents", Json);
            Assert.Equal("participant", onProject!.Role);
            Assert.Contains(onProject.Agents, agent => agent.AgentId == SampleIntakeReviewerComposition.AgentId);
            Assert.True(Assert.Single(onProject.Agents, agent => agent.AgentId == followUp).CanStart);

            // The run ends before the follow-up is removed, so it counts no projects of a later test.
            await WaitForRunResultAsync(manager, run.Id);
        }
        finally
        {
            await RemoveFollowUpAsync(administrator);
        }
    }

    [Fact]
    public async Task The_project_follow_up_proposes_to_complete_finished_projects_at_each_project_where_its_approvers_decide()
    {
        // SPM-302: proposals placed at their object. The follow-up runs for the whole application; the
        // status tool's input names its project with [NhAiSubject("project")], so each proposal waits
        // in the follow-up's thread at that project and reaches that project's approvers.
        const string followUp = SampleRuntimeAgentSeeder.FollowUpAgentId;
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        colleague.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en-US");
        var readerId = await host.CreatePersonAsync(SampleProjectStarterComposition.ProjectViewPolicy);
        using var reader = host.CreateClient(readerId.ToString());
        var managerId = await host.CreatePersonAsync(SampleProjectStarterComposition.ProjectViewPolicy, SampleProjectStarterComposition.ProjectManagePolicy);
        using var manager = host.CreateClient(managerId.ToString());
        var placed = Array.Empty<NhAssistantProposalDto>();
        try
        {
            await using (var scope = host.Services.CreateAsyncScope())
            {
                Assert.True((await SampleRuntimeAgentSeeder.SeedFollowUpAsync(scope.ServiceProvider, host.OperationsAccountId, host.OwnerId, CancellationToken.None)).Success);
                var configured = (await scope.ServiceProvider.GetRequiredService<INhAssistantAgentConfiguration>().GetAsync(followUp))!;
                Assert.Equal(SampleRuntimeAgentSeeder.FollowUpSkill, Assert.Single(configured.DataTriggers).SkillId);
            }

            // Four finished projects, whose tasks are all completed, approved by the colleague, and an
            // active project with an open task. The operations account the follow-up answers to must
            // read a project before a proposal is placed there: here it is a reader of these projects
            // only, so the finished projects of other tests on the shared host are not proposed; the
            // development account reads every project through the application-wide view permission.
            var finished = new List<Guid>();
            for (var index = 0; index < 4; index++)
            {
                var project = await host.CreateProjectAsync("FINISHED", ownerId: host.OwnerId, status: ProjectStatus.Active);
                await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
                await host.AddMemberAsync(project, host.OperationsAccountId, ProjectMemberRole.Reader);
                await host.CompleteTaskByHandAsync(await host.CreateTaskAsync(project, "Hand the project over"), host.ColleagueId);
                finished.Add(project);
            }
            var unfinished = await host.CreateProjectAsync("UNFINISHED", ownerId: host.OwnerId, status: ProjectStatus.Active);
            await host.AddMemberAsync(unfinished, host.ColleagueId, ProjectMemberRole.Approver);
            await host.AddMemberAsync(unfinished, host.OperationsAccountId, ProjectMemberRole.Reader);
            await host.CreateTaskAsync(unfinished, "Write the report");
            // A second approver approves the last finished project only.
            var secondApproverId = await host.CreatePersonAsync();
            await host.AddMemberAsync(finished[3], secondApproverId, ProjectMemberRole.Approver);

            // People with the application-wide view permission read every project's agent work.
            Assert.Equal("reader", (await reader.GetFromJsonAsync<NhAssistantSubjectWorkDto>($"/api/assistant/subjects/{ProjectSubjects.Type}/{unfinished:D}/work", Json))!.Role);

            // One tick of the weekly schedule counts the open projects by the skill's rules and
            // places one proposal at each finished project.
            var lookup = $"/api/assistant/threads?agentId={followUp}&subjectType={NhAiSubjectRef.SystemType}&subjectId={NhAiSystemSubjects.GlobalId}";
            var before = await CountSystemRunsAsync(reader, lookup);
            // A schedule ticks once per minute of the application's clock, so the host's clock moves
            // to its next minute instead of waiting for it after an earlier test's tick.
            host.AdvanceToNextMinute();
            host.Services.GetRequiredService<IRecurringJobManager>()
                .Trigger("nh-assistant-data-trigger-" + SampleRuntimeAgentSeeder.FollowUpScheduleId);
            var thread = await WaitForSystemThreadAsync(reader, lookup);
            var tick = (await WaitForRunCountAsync(reader, thread.ConversationId, before + 1)).OrderByDescending(run => run.CreatedAt).First();
            Assert.Equal((SampleRuntimeAgentSeeder.FollowUpScheduleId, SampleRuntimeAgentSeeder.FollowUpSkill, NhAssistantRunKinds.Rule), (tick.TriggerId, tick.Skill, tick.Kind));
            Assert.True(tick.ProposalCount >= finished.Count, $"The tick proposed {tick.ProposalCount} completions.");
            Assert.Contains("Placed at other objects:", tick.Summary);

            // The project's approver finds each proposal in the inbox, at its project, with the run
            // for the whole application that placed it; the unfinished project has none.
            var inbox = (await colleague.GetFromJsonAsync<NhAssistantInboxDto>("/api/assistant/approvals/inbox?itemsPerPage=100", Json))!;
            placed = finished
                .Select(project => Assert.Single(inbox.Items, item => item.AgentId == followUp && item.SubjectId == project.ToString("D")))
                .ToArray();
            Assert.All(placed, proposal =>
            {
                Assert.Equal((ProjectAiTools.ChangeStatusToolId, tick.Id, NhAssistantApprovalModes.Deferred), (proposal.ToolId, proposal.RunId, proposal.Mode));
                Assert.Equal((thread.ConversationId, NhAiSubjectRef.SystemType, "The whole application"), (proposal.PlacedBy!.ConversationId, proposal.PlacedBy.SubjectType, proposal.PlacedBy.SubjectDisplayName));
                Assert.NotEqual(thread.ConversationId, proposal.ConversationId);
                Assert.Equal("Project", proposal.SubjectTypeName);
            });
            Assert.DoesNotContain(inbox.Items, item => item.SubjectId == unfinished.ToString("D"));

            // One notification per approver and run, in the application's inbox and grouped per run:
            // the colleague, who approves every finished project, reads how many proposals wait at
            // how many projects, named by the project type's plural and without the projects' names;
            // the second approver reads only about the one project it approves, by its name. A message
            // speaks the recipient's language, or that of the work that sends it: English or the
            // host's Dutch.
            var runGroup = $"assistant-agent:run:{tick.Id:N}";
            var waitingForColleague = inbox.Items.Count(item => item.RunId == tick.Id);
            var projectsInDutch = new ResourceManager(typeof(SampleAssistantToolPresenter))
                .GetString("SubjectTypeProjects", CultureInfo.GetCultureInfo("nl-NL"))!
                .ToLowerInvariant();
            var toColleague = Assert.Single(await WaitForInboxAsync(host.ColleagueId, runGroup, 1));
            Assert.Contains(toColleague.Title, new[] { "Assistant", "Assistent" });
            Assert.Contains(toColleague.Message, new[]
            {
                $"{waitingForColleague} proposals at {waitingForColleague} projects wait for your decision.",
                $"{waitingForColleague} voorstellen bij {waitingForColleague} {projectsInDutch} wachten op je besluit."
            });
            var toSecondApprover = Assert.Single(await WaitForInboxAsync(secondApproverId, runGroup, 1));
            Assert.Equal(placed[3].SubjectDisplayName, toSecondApprover.Title);
            Assert.Contains(toSecondApprover.Message, new[] { "A proposal waits for a decision.", "Een voorstel wacht op een besluit." });

            // A day later the reminders of the run's proposals fall due together. The host's clock moves
            // forward instead of waiting, and one maintenance pass reminds each approver once for the
            // run, in the same group.
            host.Clock.Advance(TimeSpan.FromDays(1));
            await host.RunMaintenanceAsync();
            var remindColleague = await WaitForInboxAsync(host.ColleagueId, runGroup, 2);
            Assert.Equal(2, remindColleague.Length);
            Assert.Contains(remindColleague[1].Message, new[]
            {
                $"{waitingForColleague} proposals at {waitingForColleague} projects still wait for your decision.",
                $"{waitingForColleague} voorstellen bij {waitingForColleague} {projectsInDutch} wachten nog op je besluit."
            });
            var remindSecondApprover = await WaitForInboxAsync(secondApproverId, runGroup, 2);
            Assert.Equal(2, remindSecondApprover.Length);
            Assert.Contains(remindSecondApprover[1].Message, new[] { "A proposal still waits for a decision.", "Een voorstel wacht nog op een besluit." });

            // The project page shows the proposal in the follow-up's thread at the project.
            var work = await colleague.GetFromJsonAsync<NhAssistantSubjectWorkDto>($"/api/assistant/subjects/{ProjectSubjects.Type}/{finished[0]:D}/work", Json);
            var atProject = Assert.Single(work!.OpenProposals, item => item.Proposal.ApprovalId == placed[0].ApprovalId);
            Assert.True(atProject.CanDecide);
            Assert.Equal(followUp, Assert.Single(work.Agents, agent => agent.AgentId == followUp).Thread!.AgentId);

            // The colleague approves one; it executes at that project with the operations account's
            // rights and changes that project's status.
            using (var decision = await DecideAsync(colleague, placed[0], "approve"))
            {
                Assert.Equal(HttpStatusCode.OK, decision.StatusCode);
            }
            var executed = await WaitForProposalAsync(colleague, placed[0].ConversationId, NhAssistantApprovalStatuses.Executed);
            Assert.Equal(placed[0].ApprovalId, executed.ApprovalId);
            Assert.Equal(host.ColleagueId.ToString(), executed.DecidedByActorId);
            Assert.Contains(host.Projects.StatusChanges, change => change.ProjectId == finished[0] && change.Status == ProjectStatus.Completed);
            Assert.DoesNotContain(host.Projects.StatusChanges, change => change.ProjectId == finished[1]);

            // A project manager's run now for the whole application works in the same skill, chosen
            // by the follow-up's routing rules; the proposals that wait are not placed again.
            NhAssistantTriggerReceiptDto receipt;
            using (var started = await manager.PostAsJsonAsync(
                "/api/assistant/threads/start",
                new { agentId = followUp, subjectType = NhAiSubjectRef.SystemType, subjectId = NhAiSystemSubjects.GlobalId }))
            {
                Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
                receipt = (await started.Content.ReadFromJsonAsync<NhAssistantTriggerReceiptDto>(Json))!;
            }
            var byHand = Assert.Single(await WaitForRunCountAsync(manager, receipt.ConversationId!.Value, before + 2), run => run.Id == receipt.RunId);
            Assert.Equal((SampleRuntimeAgentSeeder.FollowUpSkill, NhAssistantSkillChoosers.Rules), (byHand.Skill, byHand.SkillChosenBy));
            var afterRunNow = (await colleague.GetFromJsonAsync<NhAssistantInboxDto>("/api/assistant/approvals/inbox?itemsPerPage=100", Json))!;
            foreach (var project in finished.Skip(1))
            {
                Assert.Single(afterRunNow.Items, item => item.AgentId == followUp && item.SubjectId == project.ToString("D"));
            }

            // The run ends before the follow-up is removed, so it counts no projects of a later test.
            await WaitForRunResultAsync(manager, byHand.Id);
        }
        finally
        {
            // The colleague rejects what still waits, so later ticks on the shared host stay quiet.
            foreach (var proposal in placed.Skip(1))
            {
                using var rejected = await DecideAsync(colleague, proposal, "reject");
            }
            await RemoveFollowUpAsync(administrator);
        }
    }

    [Fact]
    public async Task The_project_follow_ups_result_is_shown_to_people_who_pass_its_view_policy_and_in_the_administrations_runs_view()
    {
        // SPM-304: results and history. A run keeps its whole answer; people who pass the follow-up's
        // view policy (app.project.view) read its runs for the whole application, others do not, and
        // the administration lists every run of the agent.
        const string followUp = SampleRuntimeAgentSeeder.FollowUpAgentId;
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        var viewerId = await host.CreatePersonAsync(SampleProjectStarterComposition.ProjectViewPolicy);
        using var viewer = host.CreateClient(viewerId.ToString());
        var managerId = await host.CreatePersonAsync(SampleProjectStarterComposition.ProjectViewPolicy, SampleProjectStarterComposition.ProjectManagePolicy);
        using var manager = host.CreateClient(managerId.ToString());
        var keys = new List<string>();
        var placed = Array.Empty<NhAssistantProposalDto>();
        // The application's own audit sink counts what the follow-up's runs did (SPM-304, run facts).
        var facts = host.Services.GetRequiredService<SampleAgentRunFacts>();
        var before = facts.Get(followUp, SampleRuntimeAgentSeeder.FollowUpSkill);
        try
        {
            await using (var scope = host.Services.CreateAsyncScope())
            {
                Assert.True((await SampleRuntimeAgentSeeder.SeedFollowUpAsync(scope.ServiceProvider, host.OperationsAccountId, host.OwnerId, CancellationToken.None)).Success);
            }

            // Four finished projects that the operations account reads, approved by the colleague.
            var finished = new List<Guid>();
            for (var index = 0; index < 4; index++)
            {
                var project = await host.CreateProjectAsync("RESULT", ownerId: host.OwnerId, status: ProjectStatus.Active);
                await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
                await host.AddMemberAsync(project, host.OperationsAccountId, ProjectMemberRole.Reader);
                await host.CompleteTaskByHandAsync(await host.CreateTaskAsync(project, "Hand the project over"), host.ColleagueId);
                finished.Add(project);
            }
            await using (var scope = host.Services.CreateAsyncScope())
            {
                var projects = scope.ServiceProvider.GetRequiredService<SampleProjectManagementDbContext>().Projects;
                keys.AddRange(await projects.Where(project => finished.Contains(project.Id)).Select(project => project.Key).ToListAsync());
            }

            // A project manager runs the follow-up now for the whole application; its rules write the result.
            NhAssistantTriggerReceiptDto receipt;
            using (var started = await manager.PostAsJsonAsync(
                "/api/assistant/threads/start",
                new { agentId = followUp, subjectType = NhAiSubjectRef.SystemType, subjectId = NhAiSystemSubjects.GlobalId }))
            {
                Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
                receipt = (await started.Content.ReadFromJsonAsync<NhAssistantTriggerReceiptDto>(Json))!;
            }
            var result = await WaitForRunResultAsync(viewer, receipt.RunId!.Value);
            Assert.Equal(NhAssistantRunStatuses.Completed, result.Run.Status);
            // Runs work in the application's default culture, Dutch on this host, and the follow-up's
            // rules write their result per culture: "N open projects; proposed completing X, Y" in
            // English for the viewer, whose browser asks for English, and in the follow-up's Dutch text
            // for a Dutch reader, each with the keys of the projects.
            AssertFollowUpProposed(result.Result, "en-US", keys);
            var dutch = await GetInAsync<NhAssistantRunResultDto>(viewer, $"/api/assistant/runs/{receipt.RunId}", "nl-NL");
            AssertFollowUpProposed(dutch.Result, "nl-NL", keys);
            var english = await GetInAsync<NhAssistantRunResultDto>(viewer, $"/api/assistant/runs/{receipt.RunId}", "en");
            AssertFollowUpProposed(english.Result, "en-US", keys);
            Assert.Equal(result.Run.Id, english.Run.Id);
            Assert.Equal((followUp, NhAiSubjectRef.SystemType, NhAiSystemSubjects.GlobalId), (result.Run.AgentId, result.Run.SubjectType, result.Run.SubjectId));
            Assert.False(result.ResultTruncated);
            // The summary for the follow-up's memory stays next to it.
            Assert.Contains("Placed at other objects:", result.Summary);
            // The proposals it placed at the projects, which the viewer reads through the application-wide view permission.
            Assert.True(result.Proposals.Count(proposal => proposal.PlacedBy is not null) >= finished.Count);

            // People who pass the view policy find the run in their history; others do not.
            var history = (await viewer.GetFromJsonAsync<NhAssistantRunHistoryListDto>($"/api/assistant/runs?agentId={followUp}&subjectType=nh-system", Json))!;
            var listed = Assert.Single(history.Items, item => item.Id == receipt.RunId);
            Assert.StartsWith(result.Result![..20], listed.Result, StringComparison.Ordinal);
            var hidden = (await colleague.GetFromJsonAsync<NhAssistantRunHistoryListDto>($"/api/assistant/runs?agentId={followUp}", Json))!;
            Assert.DoesNotContain(hidden.Items, item => item.Id == receipt.RunId);
            using (var refused = await colleague.GetAsync($"/api/assistant/runs/{receipt.RunId}"))
            {
                Assert.Equal(HttpStatusCode.NotFound, refused.StatusCode);
            }

            // The administration's runs view lists every run of the follow-up with its result.
            var view = (await administrator.GetFromJsonAsync<NhAssistantRunHistoryListDto>($"/api/assistant/admin/agents/{followUp}/runs?status=completed", Json))!;
            var inView = Assert.Single(view.Items, item => item.Id == receipt.RunId);
            Assert.Equal((NhAssistantTriggerIds.Manual, NhAssistantRunKinds.Rule), (inView.TriggerId, inView.Kind));
            Assert.True(inView.ProposalCount >= finished.Count);

            // The sample's audit sink counted the run from its content-free AgentRunEnded event alone:
            // one more live run of the follow-up in its completion skill, started by hand, done by its
            // rules without a model call.
            Assert.Equal(SampleRuntimeAgentSeeder.FollowUpSkill, result.Run.Skill);
            var after = await WaitForRunFactsAsync(facts, followUp, SampleRuntimeAgentSeeder.FollowUpSkill, before.Runs + 1);
            var counted = after.Runs - before.Runs;
            Assert.Equal(
                (counted, before.ShadowRuns, before.FailedRuns, before.ModelCalls),
                (after.RuleOnlyRuns - before.RuleOnlyRuns, after.ShadowRuns, after.FailedRuns, after.ModelCalls));
            Assert.True(after.RunsStartedBy(NhAssistantTriggerKinds.Manual) > before.RunsStartedBy(NhAssistantTriggerKinds.Manual));
            // An English administrator reads the result in English in the runs view and its flow view.
            var englishView = await GetInAsync<NhAssistantRunHistoryListDto>(administrator, $"/api/assistant/admin/agents/{followUp}/runs?status=completed", "en");
            Assert.StartsWith(english.Result![..20], Assert.Single(englishView.Items, item => item.Id == receipt.RunId).Result, StringComparison.Ordinal);
            var englishHistory = await GetInAsync<NhAssistantRunHistoryListDto>(viewer, $"/api/assistant/runs?agentId={followUp}&subjectType=nh-system", "en");
            Assert.StartsWith(english.Result![..20], Assert.Single(englishHistory.Items, item => item.Id == receipt.RunId).Result, StringComparison.Ordinal);

            var inbox = (await colleague.GetFromJsonAsync<NhAssistantInboxDto>("/api/assistant/approvals/inbox?itemsPerPage=100", Json))!;
            placed = inbox.Items.Where(item => item.AgentId == followUp && item.RunId == receipt.RunId).ToArray();
        }
        finally
        {
            // The colleague rejects what waits, so later ticks on the shared host stay quiet.
            foreach (var proposal in placed)
            {
                using var rejected = await DecideAsync(colleague, proposal, "reject");
            }
            await RemoveFollowUpAsync(administrator);
        }
    }

    [Fact]
    public async Task SPM_313_the_planners_cost_center_is_set_in_code_overridden_in_the_administration_and_found_by_its_code()
    {
        // SPM-313: the cost center is the application's own data about its agents, an entry of agent
        // metadata. The planner sets CC-4100 in code; administrators override it in the administration,
        // where the portal's editor shows it, and give agents created there their own; the application
        // finds the agents of a cost center by its code. NewHeap never reads it to decide anything.
        const string planner = SampleProjectPlannerComposition.AgentId;
        const string entry = SampleAgentCostCenterComposition.Entry;
        const string created = "spm-313-cost-reporter";
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        try
        {
            var catalog = (await administrator.GetFromJsonAsync<NhAssistantRunCatalogDto>("/api/assistant/admin/run-catalog", Json))!;
            // The departments of SPM-313's IndexByEach are another entry, next to the cost center.
            Assert.Equal(new NhAssistantAgentMetadataEntryDto(entry, true, 512, true), Assert.Single(catalog.AgentMetadata, item => item.Name == entry));
            var inCode = Assert.Single(
                (await administrator.GetFromJsonAsync<NhAssistantAgentMetadataDto[]>($"/api/assistant/admin/agents/{planner}/metadata", Json))!,
                item => item.Name == entry);
            Assert.Equal((NhAssistantAgentMetadataSources.Code, true, (int?)null), (inCode.Source, inCode.Editable, inCode.Version));
            Assert.Equal("CC-4100", inCode.Value!.Value.GetProperty("code").GetString());

            // The validator refuses a code that is no cost center, as startup would refuse it in code.
            using (var refused = await administrator.PutAsJsonAsync(
                $"/api/assistant/admin/agents/{planner}/metadata/{entry}",
                new { value = new { code = "4100" } },
                Json))
            {
                Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
                var errors = (await refused.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("errors");
                Assert.Equal("unknown-cost-center", errors.GetProperty("value.code")[0].GetString());
            }

            // An administrator books the planner on another cost center: an override over the code.
            using (var saved = await administrator.PutAsJsonAsync(
                $"/api/assistant/admin/agents/{planner}/metadata/{entry}",
                new { value = new { code = "CC-4200", owner = "Operations" } },
                Json))
            {
                Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
                var overridden = (await saved.Content.ReadFromJsonAsync<NhAssistantAgentMetadataDto>(Json))!;
                Assert.Equal((NhAssistantAgentMetadataSources.Override, (int?)1), (overridden.Source, overridden.Version));
                Assert.Equal("CC-4100", overridden.CodeValue!.Value.GetProperty("code").GetString());
            }

            // An agent created in the administration carries its cost center with its first version.
            using (var agent = await administrator.PostAsJsonAsync(
                "/api/assistant/admin/agents",
                new
                {
                    id = created,
                    displayName = "Cost reporter",
                    description = "Reports what the projects of a cost center cost.",
                    instructions = "Report the costs of the projects briefly.",
                    toolSelectors = new[] { ProjectAiTools.ChangeStatusToolId },
                    mcpServerIds = Array.Empty<string>(),
                    autonomy = "propose",
                    offeredInChat = false,
                    metadata = new Dictionary<string, object> { [entry] = new { code = "CC-4200" } }
                },
                Json))
            {
                Assert.Equal(HttpStatusCode.Created, agent.StatusCode);
            }

            // The application finds the agents of a cost center by its code, whatever its case.
            await using (var scope = host.Services.CreateAsyncScope())
            {
                var metadata = scope.ServiceProvider.GetRequiredService<INhAssistantAgentMetadata>();
                var booked = await metadata.ListAgentsAsync(entry, "cc-4200");
                Assert.Equal([planner, created], booked.Select(item => item.AgentId).Order(StringComparer.Ordinal).ToArray());
                Assert.Equal("Operations", booked.Single(item => item.AgentId == planner).Get<SampleAgentCostCenter>(entry)!.Owner);
                Assert.DoesNotContain(await metadata.ListAgentsAsync(entry, "CC-4100"), item => item.AgentId == planner);
            }

            // People who do not administer neither read nor change it.
            Assert.Equal(HttpStatusCode.Forbidden, (await colleague.GetAsync($"/api/assistant/admin/agents/{planner}/metadata")).StatusCode);
        }
        finally
        {
            await administrator.DeleteAsync($"/api/assistant/admin/agents/{created}");
            var restored = await administrator.DeleteAsync($"/api/assistant/admin/agents/{planner}/metadata/{entry}?expectedVersion=1");
            Assert.Equal(HttpStatusCode.OK, restored.StatusCode);
        }

        // Without the override the code decides again.
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var planned = (await scope.ServiceProvider.GetRequiredService<INhAssistantAgentMetadata>().GetAgentAsync(planner))!;
            Assert.Equal("CC-4100", planned.Get<SampleAgentCostCenter>(entry)!.Code);
        }
    }

    [Fact]
    public async Task The_project_management_board_shows_the_follow_ups_latest_result_what_is_new_and_its_history()
    {
        // SPM-304: groups and boards. The project management group is registered in code with English
        // and Dutch names; the closer and the planner join it in code, the follow-up, created as data,
        // in the administration. Its board shows people who pass the follow-up's view policy its latest
        // result for the whole application, marks it new until they visit the board again, offers run
        // now to project managers and lists its history.
        const string followUp = SampleRuntimeAgentSeeder.FollowUpAgentId;
        const string group = SampleAgentGroupComposition.ProjectManagement;
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        var viewerId = await host.CreatePersonAsync(SampleProjectStarterComposition.ProjectViewPolicy);
        using var viewer = host.CreateClient(viewerId.ToString());
        var managerId = await host.CreatePersonAsync(SampleProjectStarterComposition.ProjectViewPolicy, SampleProjectStarterComposition.ProjectManagePolicy);
        using var manager = host.CreateClient(managerId.ToString());
        Guid? runId = null;
        try
        {
            await using (var scope = host.Services.CreateAsyncScope())
            {
                Assert.True((await SampleRuntimeAgentSeeder.SeedFollowUpAsync(scope.ServiceProvider, host.OperationsAccountId, host.OwnerId, CancellationToken.None)).Success);
            }

            // The administration shows who is in the group and why: code for the closer, an
            // administrator's choice for the follow-up.
            var agents = (await administrator.GetFromJsonAsync<NhAssistantAdminAgentDto[]>("/api/assistant/admin/agents", Json))!;
            var closer = Assert.Single(agents, agent => agent.Id == SampleProjectCloserComposition.AgentId);
            Assert.Contains(group, closer.CodeGroups);
            Assert.Contains(group, closer.Groups);
            var seeded = Assert.Single(agents, agent => agent.Id == followUp);
            Assert.Equal([group], seeded.Groups);
            Assert.Empty(seeded.CodeGroups);
            var catalog = (await administrator.GetFromJsonAsync<NhAssistantRunCatalogDto>("/api/assistant/admin/run-catalog", Json))!;
            var named = Assert.Single(catalog.AgentGroups, item => item.Id == group);
            Assert.False(string.IsNullOrWhiteSpace(named.Description));

            // People who pass the follow-up's view policy see it on the board; others do not.
            var boards = (await viewer.GetFromJsonAsync<NhAssistantBoardListDto>("/api/assistant/boards", Json))!;
            Assert.Contains(boards.Items, item => item.Id == group);
            var hidden = await colleague.GetAsync($"/api/assistant/boards/{group}");
            if (hidden.IsSuccessStatusCode)
            {
                Assert.DoesNotContain((await hidden.Content.ReadFromJsonAsync<NhAssistantBoardDto>(Json))!.Agents, agent => agent.AgentId == followUp);
            }
            else
            {
                Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
            }

            // A project manager runs the follow-up now from the board's tile.
            var board = (await manager.GetFromJsonAsync<NhAssistantBoardDto>($"/api/assistant/boards/{group}", Json))!;
            var tile = Assert.Single(board.Agents, agent => agent.AgentId == followUp);
            Assert.True(tile.CanStart);
            Assert.Equal((NhAiSubjectRef.SystemType, NhAiSystemSubjects.GlobalId), (tile.SubjectType, tile.SubjectId));
            Assert.True(tile.WorksOn.Application);
            Assert.Contains(tile.WorksOn.SubjectTypes, type => type.Id == ProjectSubjects.Type);
            using (var started = await manager.PostAsJsonAsync(
                "/api/assistant/threads/start",
                new { agentId = followUp, subjectType = tile.SubjectType, subjectId = tile.SubjectId }))
            {
                Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
                runId = (await started.Content.ReadFromJsonAsync<NhAssistantTriggerReceiptDto>(Json))!.RunId;
            }
            var result = await WaitForRunResultAsync(viewer, runId!.Value);
            Assert.Equal(NhAssistantRunStatuses.Completed, result.Run.Status);

            // The viewer's board shows the result as new until the viewer visits the board.
            board = (await viewer.GetFromJsonAsync<NhAssistantBoardDto>($"/api/assistant/boards/{group}", Json))!;
            tile = Assert.Single(board.Agents, agent => agent.AgentId == followUp);
            Assert.Equal((runId, true), (tile.LatestRun?.RunId, tile.IsNew));
            Assert.False(tile.CanStart);
            Assert.StartsWith(result.Result![..20], tile.LatestRun!.Result, StringComparison.Ordinal);
            // The rules wrote the result per culture: the board shows a Dutch reader the Dutch result.
            var resultInDutch = await GetInAsync<NhAssistantRunResultDto>(viewer, $"/api/assistant/runs/{runId}", "nl-NL");
            Assert.NotEqual(result.Result, resultInDutch.Result);
            var dutchTile = Assert.Single((await GetInAsync<NhAssistantBoardDto>(viewer, $"/api/assistant/boards/{group}", "nl-NL")).Agents, agent => agent.AgentId == followUp);
            Assert.StartsWith(resultInDutch.Result![..20], dutchTile.LatestRun!.Result, StringComparison.Ordinal);
            using (var visited = await viewer.PostAsync($"/api/assistant/boards/{group}/visit", null))
            {
                Assert.Equal(HttpStatusCode.OK, visited.StatusCode);
            }
            board = (await viewer.GetFromJsonAsync<NhAssistantBoardDto>($"/api/assistant/boards/{group}", Json))!;
            Assert.NotNull(board.LastVisitedAt);
            Assert.False(Assert.Single(board.Agents, agent => agent.AgentId == followUp).IsNew);
            // The visit is the viewer's own: the manager's board still marks the result new.
            Assert.True(Assert.Single((await manager.GetFromJsonAsync<NhAssistantBoardDto>($"/api/assistant/boards/{group}", Json))!.Agents, agent => agent.AgentId == followUp).IsNew);

            // The tile's history is the people's history of the whole application.
            var history = (await viewer.GetFromJsonAsync<NhAssistantRunHistoryListDto>($"/api/assistant/runs?agentId={followUp}&subjectType=nh-system&subjectId=global", Json))!;
            Assert.Contains(history.Items, item => item.Id == runId);
        }
        finally
        {
            // The colleague rejects what the run placed, so later ticks on the shared host stay quiet.
            if (runId is { } started)
            {
                var inbox = (await colleague.GetFromJsonAsync<NhAssistantInboxDto>("/api/assistant/approvals/inbox?itemsPerPage=100", Json))!;
                foreach (var proposal in inbox.Items.Where(item => item.AgentId == followUp && item.RunId == started))
                {
                    using var rejected = await DecideAsync(colleague, proposal, "reject");
                }
            }
            await RemoveFollowUpAsync(administrator);
        }
    }

    [Fact]
    public async Task People_who_watch_the_project_follow_ups_work_for_the_whole_application_see_its_runs_live()
    {
        // SPM-304: the whole application lists no members, so its agents' work reaches people only while
        // a screen of theirs, such as the Project management board or the approval inbox, watches it on
        // the assistant hub. The hub joins the work the server decides the person reads: the follow-up's
        // view policy (app.project.view) lets the viewer follow it, the colleague without it does not.
        const string followUp = SampleRuntimeAgentSeeder.FollowUpAgentId;
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        var viewerId = await host.CreatePersonAsync(SampleProjectStarterComposition.ProjectViewPolicy);
        var managerId = await host.CreatePersonAsync(SampleProjectStarterComposition.ProjectViewPolicy, SampleProjectStarterComposition.ProjectManagePolicy);
        using var manager = host.CreateClient(managerId.ToString());
        try
        {
            await using (var scope = host.Services.CreateAsyncScope())
            {
                Assert.True((await SampleRuntimeAgentSeeder.SeedFollowUpAsync(scope.ServiceProvider, host.OperationsAccountId, host.OwnerId, CancellationToken.None)).Success);
            }

            var viewerUpdates = Channel.CreateUnbounded<NhAssistantLiveAgentWorkDto>();
            var colleagueUpdates = Channel.CreateUnbounded<NhAssistantLiveAgentWorkDto>();
            await using var viewerHub = await host.ConnectAssistantHubAsync(viewerId.ToString());
            await using var colleagueHub = await host.ConnectAssistantHubAsync(host.ColleagueId.ToString());
            viewerHub.On<NhAssistantLiveAgentWorkDto>(nameof(INhAssistantHubClient.AgentWorkChanged), update => viewerUpdates.Writer.TryWrite(update));
            colleagueHub.On<NhAssistantLiveAgentWorkDto>(nameof(INhAssistantHubClient.AgentWorkChanged), update => colleagueUpdates.Writer.TryWrite(update));
            var viewerWatch = await viewerHub.InvokeAsync<NhAssistantLiveWatchDto>(nameof(NhAssistantHub.WatchAgentWork));
            await colleagueHub.InvokeAsync<NhAssistantLiveWatchDto>(nameof(NhAssistantHub.WatchAgentWork));
            Assert.True(viewerWatch.Watched >= 1);
            Assert.Equal(300, viewerWatch.RefreshAfterSeconds);

            // A project manager runs the follow-up now for the whole application; the viewer's board hears
            // that it started and ended without reloading.
            NhAssistantTriggerReceiptDto receipt;
            using (var started = await manager.PostAsJsonAsync(
                "/api/assistant/threads/start",
                new { agentId = followUp, subjectType = NhAiSubjectRef.SystemType, subjectId = NhAiSystemSubjects.GlobalId }))
            {
                Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
                receipt = (await started.Content.ReadFromJsonAsync<NhAssistantTriggerReceiptDto>(Json))!;
            }
            var seen = await ReadRunUpdatesAsync(viewerUpdates.Reader, receipt.RunId!.Value, count: 2);
            Assert.All(seen, update => Assert.Equal(
                (receipt.ConversationId, NhAiSubjectRef.SystemType, NhAiSystemSubjects.GlobalId),
                (update.ConversationId, update.SubjectType, update.SubjectId)));

            // The colleague, who does not pass the follow-up's view policy, heard nothing of its run.
            await Task.Delay(TimeSpan.FromSeconds(1));
            while (colleagueUpdates.Reader.TryRead(out var update))
            {
                Assert.NotEqual(receipt.ConversationId, update.ConversationId);
            }
        }
        finally
        {
            await RemoveFollowUpAsync(administrator);
        }
    }

    /// <summary>
    /// Reads <paramref name="path"/> as a person whose browser asks for <paramref name="language"/>.
    /// </summary>
    private static async Task<T> GetInAsync<T>(HttpClient client, string path, string language)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.AcceptLanguage.ParseAdd(language);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }

    /// <summary>
    /// Checks that <paramref name="result"/> is the project follow-up's "N open projects; proposed
    /// completing X, Y" in the text of <paramref name="culture"/> and names every project of
    /// <paramref name="keys"/>.
    /// </summary>
    private static void AssertFollowUpProposed(string? result, string culture, IReadOnlyCollection<string> keys)
    {
        var template = new ResourceManager(typeof(SampleAssistantToolPresenter)).GetString("FollowUpProposed", CultureInfo.GetCultureInfo(culture))!;
        var pattern = "^" + System.Text.RegularExpressions.Regex.Escape(template)
            .Replace(@"\{0}", @"\d+", StringComparison.Ordinal)
            .Replace(@"\{1}", "(?<keys>[^.]+)", StringComparison.Ordinal)
            .Replace(@"\{2}", @"\d+", StringComparison.Ordinal)
            .Replace(@"\{3}", @"\d+", StringComparison.Ordinal);
        var match = System.Text.RegularExpressions.Regex.Match(result ?? string.Empty, pattern);
        Assert.True(match.Success, result);
        Assert.All(keys, key => Assert.Contains(key, match.Groups["keys"].Value, StringComparison.Ordinal));
    }

    /// <summary>
    /// The messages in the application's inbox for <paramref name="userId"/> in <paramref name="groupKey"/>, once
    /// there are at least <paramref name="count"/>. Agent notifications arrive after the run or the
    /// maintenance pass that sends them, so the test waits for them.
    /// </summary>
    private async Task<NhUserNotificationRequest[]> WaitForInboxAsync(Guid userId, string groupKey, int count)
    {
        var started = DateTimeOffset.UtcNow;
        var deadline = started.AddSeconds(90);
        NhUserNotificationRequest[] found = [];
        while (DateTimeOffset.UtcNow < deadline)
        {
            found = host.Inbox.Requests
                .Where(request => request.UserId == userId && request.GroupKey == groupKey)
                .ToArray();
            if (found.Length >= count)
            {
                return found;
            }

            await Task.Delay(AssistantAgentRunSampleHost.PollInterval);
        }

        throw new TimeoutException(
            $"Waited {Elapsed(started)} for {count} inbox messages of {userId} in {groupKey}; found {found.Length}: "
            + string.Join("; ", found.Select(request => request.Message)));
    }

    /// <summary>
    /// The run facts of an agent and skill once the sample's audit sink counted at least
    /// <paramref name="runs"/> ended runs; the event follows the run's end.
    /// </summary>
    private static async Task<SampleAgentRunCounts> WaitForRunFactsAsync(SampleAgentRunFacts facts, string agentId, string? skillId, int runs)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(30);
        var counts = facts.Get(agentId, skillId);
        while (counts.Runs < runs && DateTimeOffset.UtcNow < deadline)
        {
            await Task.Delay(AssistantAgentRunSampleHost.PollInterval);
            counts = facts.Get(agentId, skillId);
        }

        Assert.True(counts.Runs >= runs, $"The sample counted {counts.Runs} ended runs of {agentId} in {skillId}, not {runs}.");
        return counts;
    }

    /// <summary>
    /// Reads a run with its result until it ended (see <see cref="HasEnded"/>): its status is
    /// terminal, and the run stored its summary in the same write.
    /// </summary>
    private static async Task<NhAssistantRunResultDto> WaitForRunResultAsync(HttpClient client, Guid runId)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(90);
        NhAssistantRunResultDto? read = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync($"/api/assistant/runs/{runId}");
            if (response.IsSuccessStatusCode)
            {
                read = await response.Content.ReadFromJsonAsync<NhAssistantRunResultDto>(Json);
                if (read is not null && NhAssistantRunStatuses.IsTerminal(read.Run.Status))
                {
                    return read;
                }
            }

            await Task.Delay(AssistantAgentRunSampleHost.PollInterval);
        }

        throw new TimeoutException(
            $"Run {runId} did not end within 90 seconds; last read {read?.Run.Status ?? "nothing"}"
            + (read?.Run.FailureCode is { } code ? $" ({code})." : "."));
    }

    /// <summary>
    /// The runs of the follow-up's thread of the whole application so far.
    /// </summary>
    private static async Task<int> CountSystemRunsAsync(HttpClient client, string lookup)
    {
        using var response = await client.GetAsync(lookup);
        if (response.StatusCode != HttpStatusCode.OK
            || (await response.Content.ReadFromJsonAsync<NhAssistantThreadLookupDto>(Json))?.Thread is not { } thread)
        {
            return 0;
        }

        var runs = (await client.GetFromJsonAsync<NhAssistantRunListDto>($"/api/assistant/threads/{thread.ConversationId}/runs", Json))!;
        return runs.Total;
    }

    /// <summary>
    /// Removes the project follow-up as an administrator does: its schedule, its skill, its run
    /// settings and the agent.
    /// </summary>
    private async Task RemoveFollowUpAsync(HttpClient administrator)
    {
        const string followUp = SampleRuntimeAgentSeeder.FollowUpAgentId;
        await using var scope = host.Services.CreateAsyncScope();
        var configuration = scope.ServiceProvider.GetRequiredService<INhAssistantAgentConfiguration>();
        await configuration.RemoveTriggerAsync(followUp, SampleRuntimeAgentSeeder.FollowUpScheduleId, null, host.OwnerId.ToString("D"), cancellationToken: CancellationToken.None);
        await configuration.RemoveSkillAsync(followUp, SampleRuntimeAgentSeeder.FollowUpSkill, null, host.OwnerId.ToString("D"), cancellationToken: CancellationToken.None);
        await configuration.RemoveRunSettingsAsync(followUp, null, host.OwnerId.ToString("D"), cancellationToken: CancellationToken.None);
        using var deleted = await administrator.DeleteAsync($"/api/assistant/admin/agents/{followUp}");
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
    }

    private static async Task<NhAssistantThreadDto> WaitForSystemThreadAsync(HttpClient client, string lookup)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(90);
        while (DateTimeOffset.UtcNow < deadline)
        {
            var found = await client.GetFromJsonAsync<NhAssistantThreadLookupDto>(lookup, Json);
            if (found?.Thread is { } thread)
            {
                Assert.Equal(("reader", false), (found.Role, found.CanStart));
                return thread;
            }

            await Task.Delay(AssistantAgentRunSampleHost.PollInterval);
        }

        throw new TimeoutException("No thread of the whole application was created.");
    }

    [Fact]
    public async Task An_operator_pauses_the_project_closer_for_an_import_and_stops_it_without_losing_approved_work()
    {
        // SPM-284
        const string closer = SampleProjectCloserComposition.AgentId;
        var first = await host.CreateProjectAsync("IMPORT", ownerId: host.OwnerId, status: ProjectStatus.Active);
        var second = await host.CreateProjectAsync("IMPORT", ownerId: host.OwnerId, status: ProjectStatus.Active);
        await host.AddMemberAsync(first, host.ColleagueId, ProjectMemberRole.Approver);
        await host.AddMemberAsync(second, host.ColleagueId, ProjectMemberRole.Approver);
        Guid[] imported =
        [
            await host.CreateTaskAsync(first, "Import the planning"),
            await host.CreateTaskAsync(first, "Import the budget"),
            await host.CreateTaskAsync(second, "Import the contacts")
        ];
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        colleague.DefaultRequestHeaders.AcceptLanguage.Clear();
        colleague.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en");
        try
        {
            // Before the import the operator pauses the closer. The import completes three tasks of
            // two projects; their events wait in the projects' threads instead of starting runs.
            var paused = await ChangeAgentAsync(closer, SampleAgentStateChange.Pause, "Task import");
            Assert.Equal(NhAssistantAgentRunStates.Paused, paused.RunState);
            Assert.Equal("Task import", paused.Reason);
            foreach (var task in imported)
            {
                await host.DeliverAsync(await host.CompleteTaskByHandAsync(task, host.ParticipantId));
            }

            var firstThread = await WaitForThreadAsync(colleague, first, closer);
            var secondThread = await WaitForThreadAsync(colleague, second, closer);
            Assert.True((await AgentStateAsync(closer)).WaitingInputs >= 3);
            Assert.Empty(await RunsAsync(colleague, firstThread));
            Assert.Empty(await RunsAsync(colleague, secondThread));

            // Resumed, each project gets one run that sees all its completed tasks.
            var resumed = await ChangeAgentAsync(closer, SampleAgentStateChange.Resume, "Import finished");
            Assert.True(resumed.StartedRuns >= 2);
            var firstProposal = await WaitForProposalAsync(colleague, firstThread, NhAssistantApprovalStatuses.Pending);
            var secondProposal = await WaitForProposalAsync(colleague, secondThread, NhAssistantApprovalStatuses.Pending);
            Assert.Single(await WaitForRunCountAsync(colleague, firstThread, 1));
            Assert.Single(await WaitForRunCountAsync(colleague, secondThread, 1));
            Assert.Equal("All 2 tasks of the project are completed.", firstProposal.Rationale);
            Assert.Equal("All 1 tasks of the project are completed.", secondProposal.Rationale);

            // The operator stops the closer. The approver still approves the first proposal, but
            // its execution waits: nothing is queued while the closer is stopped.
            var stopped = await ChangeAgentAsync(closer, SampleAgentStateChange.Stop, "Check the closer's proposals");
            Assert.Equal(NhAssistantAgentRunStates.Stopped, stopped.RunState);
            // It was not off when it stopped: releasing the kill switch would make it work again.
            Assert.False(stopped.OffBeforeStop);
            Assert.Equal(HttpStatusCode.OK, (await DecideAsync(colleague, firstProposal, "approve")).StatusCode);
            var held = await colleague.GetFromJsonAsync<NhAssistantSubjectProposalDto>($"/api/assistant/approvals/{firstProposal.ApprovalId}", Json);
            Assert.Equal(NhAssistantApprovalStatuses.Approved, held!.Proposal.Status);
            Assert.DoesNotContain(host.Projects.StatusChanges, change => change.ProjectId == first);

            // Resumed, the held execution runs and completes the project.
            await ChangeAgentAsync(closer, SampleAgentStateChange.Resume, null);
            await WaitForProposalAsync(colleague, firstThread, NhAssistantApprovalStatuses.Executed);
            Assert.Contains(host.Projects.StatusChanges, change => change.ProjectId == first && change.Status == ProjectStatus.Completed);
            Assert.Equal(NhAssistantApprovalStatuses.Pending, (await WaitForProposalAsync(colleague, secondThread, NhAssistantApprovalStatuses.Pending)).Status);
            Assert.Equal(NhAssistantAgentRunStates.Active, (await AgentStateAsync(closer)).RunState);
        }
        finally
        {
            // Other samples share the host and its closer.
            await ChangeAgentAsync(closer, SampleAgentStateChange.Resume, null);
        }
    }

    [Fact]
    public async Task An_operator_switches_on_the_planners_variant_that_was_deployed_off_without_replaying_earlier_events()
    {
        // SPM-284
        const string planner = SampleProjectPlannerComposition.AgentId;
        const string variant = SampleProjectPlannerVariantComposition.AgentId;
        var project = await host.CreateProjectAsync("VARIANTOFF", ownerId: host.OwnerId, status: ProjectStatus.Active);
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        var task = await host.CreateTaskAsync(project, "Plan the evaluation");
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        using var admin = host.CreateClient(host.ColleagueId.ToString(), admin: true);

        // Deployed off with StartsOff(): the variant ignores the planner's events, which the live
        // planner handles as before.
        Assert.Equal(NhAssistantAgentRunStates.Off, (await AgentStateAsync(variant)).RunState);
        var configuration = await admin.GetFromJsonAsync<NhAssistantAgentConfigurationDto>($"/api/assistant/admin/agents/{variant}/configuration", Json);
        Assert.True(configuration!.CodeRunSettings!.StartsOff);
        await host.DeliverAsync(await host.CompleteTaskByHandAsync(task, host.ParticipantId));
        var plannerThread = await WaitForThreadAsync(colleague, project, planner);
        await WaitForRunWithTriggerAsync(colleague, plannerThread, SampleProjectPlannerComposition.TaskTriggerId);
        Assert.Null(await ThreadOfAsync(admin, project, variant));
        try
        {
            // The kill switch stops the variant while it is off. Its state says that releasing the
            // switch puts it back off, and releasing does; only switching on makes it work.
            var killSwitch = $"/api/assistant/admin/agents/{variant}/kill-switch";
            using var engaged = await admin.PostAsJsonAsync(killSwitch, new NhAssistantKillSwitchRequest(true), Json);
            Assert.Equal(HttpStatusCode.OK, engaged.StatusCode);
            var stoppedWhileOff = await AgentStateAsync(variant);
            Assert.Equal((NhAssistantAgentRunStates.Stopped, true), (stoppedWhileOff.RunState, stoppedWhileOff.OffBeforeStop));
            using var released = await admin.PostAsJsonAsync(killSwitch, new NhAssistantKillSwitchRequest(false), Json);
            Assert.Equal(NhAssistantAgentRunStates.Off, (await released.Content.ReadFromJsonAsync<NhAssistantKillSwitchDto>(Json))!.RunState);
            Assert.False((await AgentStateAsync(variant)).OffBeforeStop);

            // Switched on to evaluate it, the variant starts no run for the event from before.
            var on = await ChangeAgentAsync(variant, SampleAgentStateChange.Resume, "Evaluate the stricter triage");
            Assert.Equal((NhAssistantAgentRunStates.Active, 0), (on.RunState, on.StartedRuns));
            Assert.Null(await ThreadOfAsync(admin, project, variant));
        }
        finally
        {
            // As deployed, for the other samples that share the host.
            var off = await ChangeAgentAsync(variant, SampleAgentStateChange.SwitchOff, null);
            Assert.Equal(NhAssistantAgentRunStates.Off, off.RunState);
        }
    }

    [Fact]
    public async Task The_intake_reviewer_starts_from_a_briefing_of_the_project_and_stops_at_its_token_ceiling()
    {
        // SPM-285
        var project = await host.CreateProjectAsync("BRIEFING", ownerId: host.OwnerId, deadline: DateTimeOffset.UtcNow.AddDays(10));
        await host.AddMemberAsync(project, host.ParticipantId, ProjectMemberRole.Participant);
        var budget = await host.CreateTaskAsync(project, "Close the budget");
        await host.CreateTaskAsync(project, "Hand over the documentation");
        await host.DeliverAsync(await host.CompleteTaskByHandAsync(budget, host.ParticipantId));
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var participant = host.CreateClient(host.ParticipantId.ToString());
        var model = new NhAiScriptedChatClient()
            .RespondWithText("One of two tasks is still open, so the intake is not complete.")
            .RespondWithText("The documentation hand-over is still open.");
        host.Model.Use(model);
        try
        {
            // The reviewer's run starts from the project's briefing and reads no task through a tool.
            var receipt = Assert.Single(await host.PublishProjectCreatedAsync(project, createdBy: host.OwnerId));
            var conversationId = receipt.ConversationId!.Value;
            var first = Assert.Single(await WaitForRunCountAsync(owner, conversationId, 1));
            Assert.Equal(NhAssistantRunStatuses.Completed, first.Status);
            Assert.Equal(0, first.ToolCalls);
            var briefing = model.Requests[0].Messages
                .Select(message => message.Text)
                .Single(text => text.Contains("<subject-briefing>", StringComparison.Ordinal));
            Assert.Contains("Status draft", briefing);
            Assert.Contains("Deadline ", briefing);
            Assert.Contains("1 of 2 tasks are open.", briefing);
            Assert.Contains("- open: Hand over the documentation", briefing);
            Assert.Contains(": Close the budget", briefing);
            Assert.Contains("The project is not active, so the project closer leaves it alone.", briefing);

            // A participant's question in the project's thread reads the same briefing.
            await host.SendAsync(participant, conversationId, "What is still open?");
            Assert.Contains(model.Requests[1].Messages, message => message.Text.Contains("1 of 2 tasks are open.", StringComparison.Ordinal));

            // A run that keeps calling tools stops before its next model call once it used its
            // ceiling of 60,000 tokens; an approver may resume it.
            host.Model.Use(new FixedTokenChatClient(
                new NhAiScriptedChatClient()
                    .RespondWithFunctionCall("projects_draft_intake_note_v1", new { input = new { projectId = project } }, "call-note-1")
                    .RespondWithFunctionCall("projects_draft_intake_note_v1", new { input = new { projectId = project } }, "call-note-2"),
                tokensPerCall: 30_000));
            var restart = await participant.PostAsJsonAsync(
                "/api/assistant/threads/start",
                new NhAssistantStartAgentRequest(SampleIntakeReviewerComposition.AgentId, ProjectSubjects.Type, project.ToString("D"), "Draft the intake note."),
                Json);
            Assert.Equal(HttpStatusCode.Accepted, restart.StatusCode);
            var stopped = Assert.Single(await WaitForRunCountAsync(owner, conversationId, 2), run => run.Id != first.Id);
            Assert.Equal(NhAssistantRunStatuses.Failed, stopped.Status);
            Assert.Equal(NhAssistantRunFailureClasses.Budget, stopped.FailureClass);
            Assert.Equal(NhAssistantErrorCodes.RunTokenLimit, stopped.FailureCode);
            Assert.Equal(60_000, stopped.InputTokens + stopped.OutputTokens);
            // The first call's tool ran; the second call's tool was refused at the ceiling.
            Assert.Equal(1, stopped.ToolCalls);
        }
        finally
        {
            host.Model.Use(new SampleAssistantChatClient());
        }
    }

    [Fact]
    public async Task The_project_planner_follows_up_tasks_by_rule_and_triage_sends_its_deadline_check_to_a_skill()
    {
        // SPM-286
        const string planner = SampleProjectPlannerComposition.AgentId;
        var project = await host.CreateProjectAsync("PLANNER", ownerId: host.OwnerId, status: ProjectStatus.Active, deadline: DateTimeOffset.UtcNow.AddDays(3));
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        var plan = await host.CreateTaskAsync(project, "Plan the release");
        var notes = await host.CreateTaskAsync(project, "Write the release notes");
        await host.CreateTaskAsync(project, "Train the support desk");
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        var projectText = project.ToString("D");
        var triage = new NhAiScriptedChatClient()
            .RespondWithText("""{"skill":"deadline-risk","reason":"Two of three tasks are open three days before the deadline."}""")
            .RespondWithText("""{"skill":null,"reason":"The deadline check needs no skill that is available."}""");
        var deadline = new NhAiScriptedChatClient()
            .RespondWithFunctionCall("projects_change_status_v1", new { input = new { projectId = project, status = "OnHold" } }, "call-hold")
            .RespondWithText("The project will miss its deadline; I proposed to put it on hold.");
        host.Model.Use(new RoutingChatClient(
            new SampleAssistantChatClient(),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, "You route the work of an assistant agent")
                && RoutingChatClient.Mentions(messages, options, projectText)
                && !RoutingChatClient.Mentions(messages, options, VariantDeadlineSkill), triage),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, "## Skill: deadline-risk")
                && RoutingChatClient.Mentions(messages, options, projectText), deadline)));
        try
        {
            // A completed task starts the follow-up skill through its trigger; its rules answer
            // without a model.
            await host.DeliverAsync(await host.CompleteTaskByHandAsync(plan, host.ParticipantId));
            var conversationId = await WaitForThreadAsync(colleague, project, planner);
            var followUp = Assert.Single(await WaitForRunCountAsync(colleague, conversationId, 1));
            Assert.Equal(NhAssistantRunStatuses.Completed, followUp.Status);
            Assert.Equal(SampleProjectPlannerComposition.TaskFollowUpSkill, followUp.Skill);
            Assert.Equal(NhAssistantSkillChoosers.Trigger, followUp.SkillChosenBy);
            Assert.Equal(NhAssistantRunKinds.Rule, followUp.Kind);
            Assert.Equal(0, followUp.InputTokens + followUp.OutputTokens);

            // The daily deadline check names no skill: triage sends it to the deadline skill, whose
            // model sees only the status tool and proposes to put the project on hold. The tick also
            // fires for the active projects of earlier tests, so the waits move the host's clock past
            // a run that gives way to the planner's other runs.
            host.Services.GetRequiredService<IRecurringJobManager>()
                .Trigger("nh-assistant-trigger-" + SampleProjectPlannerComposition.DeadlineCheckTriggerId);
            var proposal = await WaitForProposalAsync(colleague, conversationId, NhAssistantApprovalStatuses.Pending, whileWaiting: host.AdvanceToNextAgentRetryAsync);
            Assert.Equal(ProjectAiTools.ChangeStatusToolId, proposal.ToolId);
            var risk = Assert.Single(await WaitForRunCountAsync(colleague, conversationId, 2, host.AdvanceToNextAgentRetryAsync), run => run.Id == proposal.RunId);
            Assert.Equal(SampleProjectPlannerComposition.DeadlineRiskSkill, risk.Skill);
            Assert.Equal(NhAssistantSkillChoosers.Triage, risk.SkillChosenBy);
            var routed = triage.Requests[0];
            Assert.Contains(routed.Messages, message => message.Text.Contains("- deadline-risk:", StringComparison.Ordinal));
            Assert.Contains(routed.Messages, message => message.Text.Contains("2 of 3 tasks are open.", StringComparison.Ordinal));
            var tools = deadline.Requests[0].Options?.Tools?.Select(tool => tool.Name).ToArray() ?? [];
            Assert.Contains("projects_change_status_v1", tools);
            Assert.DoesNotContain(tools, name => name.Contains("intake", StringComparison.Ordinal));

            // Stopping the deadline skill keeps the task follow-up working, and triage no longer
            // offers the stopped skill: the next check ends with nothing to do.
            await using (var scope = host.Services.CreateAsyncScope())
            {
                var stopped = await scope.ServiceProvider.GetRequiredService<SampleAgentMaintenanceService>().ChangeSkillAsync(
                    planner,
                    SampleProjectPlannerComposition.DeadlineRiskSkill,
                    SampleAgentStateChange.Stop,
                    host.OwnerId,
                    "Too many holds",
                    CancellationToken.None);
                Assert.Equal(NhAssistantAgentRunStates.Stopped, stopped!.Data!.RunState);
            }
            await host.DeliverAsync(await host.CompleteTaskByHandAsync(notes, host.ParticipantId));
            var afterStop = await WaitForRunCountAsync(colleague, conversationId, 3);
            Assert.Equal(2, afterStop.Count(run => run.Skill == SampleProjectPlannerComposition.TaskFollowUpSkill && run.Status == NhAssistantRunStatuses.Completed));
            // A tick of the schedule runs once per minute, so the approver asks for the next check.
            var asked = await colleague.PostAsJsonAsync(
                "/api/assistant/threads/start",
                new NhAssistantStartAgentRequest(planner, ProjectSubjects.Type, projectText, $"Check the deadline of project {projectText} again."),
                Json);
            Assert.Equal(HttpStatusCode.Accepted, asked.StatusCode);
            var quiet = Assert.Single(await WaitForRunCountAsync(colleague, conversationId, 4), run => afterStop.All(earlier => earlier.Id != run.Id));
            Assert.Equal(NhAssistantRunStatuses.Completed, quiet.Status);
            Assert.Null(quiet.Skill);
            Assert.Contains("needs no skill that is available", quiet.Summary);
            Assert.DoesNotContain(triage.Requests[1].Messages, message => message.Text.Contains("- deadline-risk:", StringComparison.Ordinal));
            // The deadline skill's model worked in one run only: its proposal and its answer.
            Assert.Equal(2, deadline.Requests.Count);
        }
        finally
        {
            host.Model.Use(new SampleAssistantChatClient());
            await using var scope = host.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<SampleAgentMaintenanceService>().ChangeSkillAsync(
                planner,
                SampleProjectPlannerComposition.DeadlineRiskSkill,
                SampleAgentStateChange.Resume,
                host.OwnerId,
                null,
                CancellationToken.None);
        }
    }

    [Fact]
    public async Task SPM_304_a_planner_runs_result_shows_the_plan_it_kept_of_its_work()
    {
        // SPM-304 with KeepPlan(): the run's result (GET runs/{id}) shows the plan as the run left it.
        const string planner = SampleProjectPlannerComposition.AgentId;
        var project = await host.CreateProjectAsync("PLANKEPT", ownerId: host.OwnerId, status: ProjectStatus.Active, deadline: DateTimeOffset.UtcNow.AddDays(4));
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        await host.CreateTaskAsync(project, "Plan the release");
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        var projectText = project.ToString("D");
        var triage = new NhAiScriptedChatClient()
            .RespondWithText("""{"skill":"deadline-risk","reason":"The deadline is close."}""");
        var deadline = new NhAiScriptedChatClient()
            .RespondWithFunctionCall(
                "update_plan",
                new
                {
                    steps = new[]
                    {
                        new { text = "Count the open tasks", status = "in_progress" },
                        new { text = "Judge the deadline", status = "pending" }
                    }
                },
                "call-plan")
            .RespondWithFunctionCall("update_plan", new { advance = true }, "call-advance")
            .RespondWithFunctionCall("update_plan", new { advance = true }, "call-finish")
            .RespondWithText("The project will make its deadline.");
        host.Model.Use(new RoutingChatClient(
            new SampleAssistantChatClient(),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, "You route the work of an assistant agent")
                && RoutingChatClient.Mentions(messages, options, projectText), triage),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, "## Skill: deadline-risk")
                && RoutingChatClient.Mentions(messages, options, projectText), deadline)));
        try
        {
            var started = await colleague.PostAsJsonAsync(
                "/api/assistant/threads/start",
                new NhAssistantStartAgentRequest(planner, ProjectSubjects.Type, projectText, $"Check the deadline of project {projectText}."),
                Json);
            Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
            var conversationId = await WaitForThreadAsync(colleague, project, planner);
            var run = Assert.Single(await WaitForRunCountAsync(colleague, conversationId, 1));

            var result = await WaitForRunResultAsync(colleague, run.Id);

            Assert.Equal(NhAssistantRunStatuses.Completed, result.Run.Status);
            var plan = Assert.IsType<NhAssistantPlanDto>(result.Plan);
            Assert.Equal(
                [("Count the open tasks", NhAssistantPlanStepStatuses.Completed), ("Judge the deadline", NhAssistantPlanStepStatuses.Completed)],
                plan.Steps.Select(step => (step.Text, step.Status)));
            // The plan's updates are calls of the run, next to the model's answer.
            Assert.Equal(3, result.Run.ToolCalls);
        }
        finally
        {
            host.Model.Use(new SampleAssistantChatClient());
        }
    }

    [Fact]
    public async Task The_project_planner_hands_a_finished_project_to_the_closer_and_hears_its_answer()
    {
        // SPM-287
        const string planner = SampleProjectPlannerComposition.AgentId;
        const string closer = SampleProjectCloserComposition.AgentId;
        var project = await host.CreateProjectAsync("HANDOFF", ownerId: host.OwnerId, status: ProjectStatus.Active, deadline: DateTimeOffset.UtcNow.AddDays(5));
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        var design = await host.CreateTaskAsync(project, "Approve the design");
        var delivery = await host.CreateTaskAsync(project, "Deliver the release");
        using var colleague = host.CreateClient(host.ColleagueId.ToString());

        // The first task leaves work open. Both agents' runs for it end before the last task is
        // completed, so the last task starts one follow-up run of the planner. Two completions in
        // quick succession may start two follow-up runs that each find the work finished and hand
        // it over, or let the closer's answer join a follow-up run that still waits for its turn.
        await host.DeliverAsync(await host.CompleteTaskByHandAsync(design, host.ParticipantId));
        var plannerThread = await WaitForThreadAsync(colleague, project, planner);
        var closerThread = await WaitForThreadAsync(colleague, project, closer);
        await WaitForRunCountAsync(colleague, plannerThread, 1);
        await WaitForRunCountAsync(colleague, closerThread, 1);

        // The last task completes the project's work. The planner's rules hand the project to the
        // closer instead of proposing the closer's work themselves.
        await host.DeliverAsync(await host.CompleteTaskByHandAsync(delivery, host.ParticipantId));

        // The closer works in its own thread, without an initiator, and proposes under its own
        // policy; the run names the planner and links to its thread for a reader of both.
        var handedOff = await WaitForRunWithTriggerAsync(colleague, closerThread, NhAssistantTriggerIds.HandOff);
        Assert.True(
            handedOff.Status == NhAssistantRunStatuses.Completed
                && handedOff.RequestedByAgentId == planner
                && handedOff.RequestedByConversationId == plannerThread
                && handedOff.HandOffDepth == 1
                && handedOff.InitiatorActorId is null
                && handedOff.Kind == NhAssistantRunKinds.Rule,
            $"Expected the closer's run completed by rule without an initiator, handed off at depth 1 by {planner} from thread {plannerThread}; found {Describe(handedOff)}, handed off at depth {handedOff.HandOffDepth} by {handedOff.RequestedByAgentId ?? "nobody"} from thread {handedOff.RequestedByConversationId?.ToString() ?? "none"}, initiator {handedOff.InitiatorActorId ?? "none"}.");
        var proposal = await WaitForProposalAsync(colleague, closerThread, NhAssistantApprovalStatuses.Pending);
        Assert.True(
            proposal.ToolId == ProjectAiTools.ChangeStatusToolId && proposal.PolicyId == SampleProjectCloserComposition.ApprovalPolicyId,
            $"Expected a proposal of {ProjectAiTools.ChangeStatusToolId} under policy {SampleProjectCloserComposition.ApprovalPolicyId}; found {Describe(proposal)}.");
        // The closer's own task trigger and the hand-off record one proposal together.
        var proposals = (await colleague.GetFromJsonAsync<NhAssistantProposalDto[]>($"/api/assistant/threads/{closerThread}/proposals", Json))!;
        Assert.True(
            proposals.Length == 1,
            $"Expected one proposal in the closer's thread {closerThread}; found {proposals.Length}: {string.Join("; ", proposals.Select(Describe))}. Runs of the thread: {string.Join("; ", (await RunsAsync(colleague, closerThread)).Select(Describe))}.");

        // The planner hears how the closer's run ended, with its summary: both work on the project.
        var answered = await WaitForRunWithTriggerAsync(colleague, plannerThread, NhAssistantTriggerIds.HandOffEnded);
        var dutch = CultureInfo.GetCultureInfo("nl-NL");
        var prefix = string.Format(
            dutch,
            new ResourceManager(typeof(SampleAssistantToolPresenter)).GetString("PlannerCloserAnswered", dutch)!,
            string.Empty).Trim();
        Assert.True(
            answered.Status == NhAssistantRunStatuses.Completed
                && answered.Skill == SampleProjectPlannerComposition.TaskFollowUpSkill
                && answered.Summary?.Contains(prefix, StringComparison.Ordinal) == true,
            $"Expected the planner's run completed in skill {SampleProjectPlannerComposition.TaskFollowUpSkill} with a summary that contains '{prefix}'; found {Describe(answered)}, summary '{answered.Summary}'.");
        var handOffs = host.Services.GetRequiredService<SampleAssistantAuditLog>().Events
            .Where(evt => evt.Kind == NhAssistantAuditEventKind.AgentHandedOff
                && evt.SubjectId == project.ToString("D")
                && evt.AskingAgentId == planner)
            .ToArray();
        Assert.True(
            handOffs is [{ } audit] && audit.AgentId == closer && audit.ResultCode == NhAssistantHandOffOutcomes.Accepted,
            $"Expected one hand-off of project {project} from {planner} to {closer}, {NhAssistantHandOffOutcomes.Accepted}; the audit has {handOffs.Length}: {string.Join("; ", handOffs.Select(evt => $"to {evt.AgentId}: {evt.ResultCode} at {evt.OccurredAt:O}"))}. Runs of the planner's thread {plannerThread}: {string.Join("; ", (await RunsAsync(colleague, plannerThread)).Select(Describe))}.");
    }

    [Fact]
    public async Task A_planner_run_without_a_completed_task_of_its_own_does_not_hand_the_project_to_the_closer()
    {
        // SPM-287
        const string planner = SampleProjectPlannerComposition.AgentId;
        var project = await host.CreateProjectAsync("NO-HANDOFF", ownerId: host.OwnerId, status: ProjectStatus.Active, deadline: DateTimeOffset.UtcNow.AddDays(5));
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        // The project's only task is completed, but its update is not delivered: no run receives it,
        // as when an earlier follow-up run took every waiting completion.
        await host.CompleteTaskByHandAsync(await host.CreateTaskAsync(project, "Deliver the release"), host.ParticipantId);
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        var projectText = project.ToString("D");
        var triage = new NhAiScriptedChatClient()
            .RespondWithText("""{"skill":"task-follow-up","reason":"The approver asks for a follow-up of the project's tasks."}""");
        host.Model.Use(new RoutingChatClient(
            new SampleAssistantChatClient(),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, "You route the work of an assistant agent")
                && RoutingChatClient.Mentions(messages, options, projectText)
                && !RoutingChatClient.Mentions(messages, options, VariantDeadlineSkill), triage)));
        try
        {
            // The approver starts the planner on the finished project, and triage sends the run to the
            // task follow-up skill. Its rules find every task completed, but no completed task among
            // the run's inputs, so they leave the hand-off to the run that received the completion.
            var asked = await colleague.PostAsJsonAsync(
                "/api/assistant/threads/start",
                new NhAssistantStartAgentRequest(planner, ProjectSubjects.Type, projectText, $"Follow up the tasks of project {projectText}."),
                Json);
            Assert.Equal(HttpStatusCode.Accepted, asked.StatusCode);
            var plannerThread = await WaitForThreadAsync(colleague, project, planner);
            var run = Assert.Single(await WaitForRunCountAsync(colleague, plannerThread, 1));
            var dutch = CultureInfo.GetCultureInfo("nl-NL");
            var expected = string.Format(
                dutch,
                new ResourceManager(typeof(SampleAssistantToolPresenter)).GetString("PlannerNoTaskCompleted", dutch)!,
                1);
            Assert.True(
                run.Status == NhAssistantRunStatuses.Completed
                    && run.Skill == SampleProjectPlannerComposition.TaskFollowUpSkill
                    && run.SkillChosenBy == NhAssistantSkillChoosers.Triage
                    && run.Kind == NhAssistantRunKinds.Rule
                    && run.Summary?.Contains(expected, StringComparison.Ordinal) == true,
                $"Expected the planner's run completed by rule in skill {SampleProjectPlannerComposition.TaskFollowUpSkill}, chosen by triage, with the summary '{expected}'; found {Describe(run)}, chosen by {run.SkillChosenBy ?? "nobody"}, summary '{run.Summary}'.");

            // The run ended without handing the project over: the audit has no hand-off of it.
            var handOffs = host.Services.GetRequiredService<SampleAssistantAuditLog>().Events
                .Where(evt => evt.Kind == NhAssistantAuditEventKind.AgentHandedOff && evt.SubjectId == projectText)
                .ToArray();
            Assert.True(
                handOffs.Length == 0,
                $"Expected no hand-off of project {project}; the audit has {handOffs.Length}: {string.Join("; ", handOffs.Select(evt => $"from {evt.AskingAgentId} to {evt.AgentId}: {evt.ResultCode} at {evt.OccurredAt:O}"))}.");
        }
        finally
        {
            host.Model.Use(new SampleAssistantChatClient());
        }
    }

    [Fact]
    public async Task The_planner_hands_a_finished_project_to_the_closer_in_shadow_and_hears_its_answer_only_in_its_shadow_thread()
    {
        // SPM-287
        const string planner = SampleProjectPlannerComposition.AgentId;
        const string closer = SampleProjectCloserComposition.AgentId;
        var project = await host.CreateProjectAsync("HANDOFF-SHADOW", ownerId: host.OwnerId, status: ProjectStatus.Active, deadline: DateTimeOffset.UtcNow.AddDays(5));
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        var design = await host.CreateTaskAsync(project, "Approve the design");
        var delivery = await host.CreateTaskAsync(project, "Deliver the release");
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        try
        {
            // While the team evaluates the closer in shadow, the planner works live.
            await ChangeShadowAsync(closer, SampleShadowChange.Shadow, "Evaluate the closing rules");
            await host.DeliverAsync(await host.CompleteTaskByHandAsync(design, host.ParticipantId));
            var plannerThread = await WaitForThreadAsync(colleague, project, planner);
            await WaitForRunCountAsync(colleague, plannerThread, 1);
            var closerShadow = await WaitForShadowThreadAsync(administrator, project, closer);
            await WaitForRunCountAsync(administrator, closerShadow, 1);

            // The last task: the live planner hands the project to the closer, which answers in its
            // shadow thread.
            await host.DeliverAsync(await host.CompleteTaskByHandAsync(delivery, host.ParticipantId));
            var handedOff = await WaitForRunWithTriggerAsync(administrator, closerShadow, NhAssistantTriggerIds.HandOff);
            Assert.True(
                handedOff.Shadow && handedOff.RequestedByAgentId == planner,
                $"Expected the closer's hand-off run in shadow, requested by {planner}; found {Describe(handedOff)}.");

            // Shadow work never starts live work: the planner hears how the closer's run ended in its
            // own shadow thread, which only administrators see, and no live planner run reads the
            // closer's shadow answer.
            var plannerShadow = await WaitForShadowThreadAsync(administrator, project, planner);
            var answered = await WaitForRunWithTriggerAsync(administrator, plannerShadow, NhAssistantTriggerIds.HandOffEnded);
            Assert.True(answered.Shadow, $"Expected the planner's follow-up in shadow; found {Describe(answered)}.");
            var liveRuns = await RunsAsync(colleague, plannerThread);
            Assert.True(
                liveRuns.All(run => run.TriggerId != NhAssistantTriggerIds.HandOffEnded),
                $"Expected no follow-up in the planner's live thread {plannerThread}; found {string.Join("; ", liveRuns.Select(Describe))}.");
            Assert.Equal(HttpStatusCode.NotFound, (await colleague.GetAsync($"/api/assistant/conversations/{plannerShadow}")).StatusCode);
        }
        finally
        {
            // Other samples share the host and its closer.
            await ChangeShadowAsync(closer, SampleShadowChange.Code, null);
        }
    }

    [Fact]
    public async Task A_variant_of_the_project_planner_runs_in_the_shadow_and_is_compared_with_the_live_planner()
    {
        // SPM-288
        const string planner = SampleProjectPlannerComposition.AgentId;
        const string variant = SampleProjectPlannerVariantComposition.AgentId;
        var from = DateTimeOffset.UtcNow.AddSeconds(-1);
        var project = await host.CreateProjectAsync("VARIANT", ownerId: host.OwnerId, status: ProjectStatus.Active, deadline: DateTimeOffset.UtcNow.AddDays(3));
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        await host.CreateTaskAsync(project, "Design the release");
        await host.CreateTaskAsync(project, "Ship the release");
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        using var admin = host.CreateClient(host.ColleagueId.ToString(), admin: true);
        var projectText = project.ToString("D");
        var liveTriage = new NhAiScriptedChatClient()
            .RespondWithText("""{"skill":"deadline-risk","reason":"No task is completed three days before the deadline."}""");
        var variantTriage = new NhAiScriptedChatClient()
            .RespondWithText("""{"skill":null,"reason":"No task is completed yet, so it is too early to judge."}""")
            .RespondWithText("""{"skill":null,"reason":"No task is completed yet, so it is too early to judge."}""");
        var deadline = new NhAiScriptedChatClient()
            .RespondWithFunctionCall("projects_change_status_v1", new { input = new { projectId = project, status = "OnHold" } }, "call-hold")
            .RespondWithText("The project will miss its deadline; I proposed to put it on hold.");
        host.Model.Use(new RoutingChatClient(
            new SampleAssistantChatClient(),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, "You route the work of an assistant agent")
                && RoutingChatClient.Mentions(messages, options, projectText)
                && RoutingChatClient.Mentions(messages, options, VariantDeadlineSkill), variantTriage),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, "You route the work of an assistant agent")
                && RoutingChatClient.Mentions(messages, options, projectText), liveTriage),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, "## Skill: deadline-risk")
                && RoutingChatClient.Mentions(messages, options, projectText), deadline)));
        try
        {
            // The variant is deployed off; the team switches it on to evaluate it (SPM-284).
            await ChangeAgentAsync(variant, SampleAgentStateChange.Resume, "Evaluate the stricter triage");

            // The daily deadline check fires for the live planner and for its shadow variant. The
            // planner's triage sends it to the deadline skill, which proposes to put the project on
            // hold; the variant's stricter triage finds it too early and proposes nothing.
            // The tick fires for every active project with a deadline soon on the shared host, also
            // those of earlier tests, and the planner and its variant run two runs at a time: a run
            // that finds both slots in use gives way for 30 seconds on the application's clock. The
            // waits move the host's clock past such a backoff instead of waiting it out.
            host.Services.GetRequiredService<IRecurringJobManager>()
                .Trigger("nh-assistant-trigger-" + SampleProjectPlannerComposition.DeadlineCheckTriggerId);
            var plannerThread = await WaitForThreadAsync(colleague, project, planner, host.AdvanceToNextAgentRetryAsync);
            var proposal = await WaitForProposalAsync(colleague, plannerThread, NhAssistantApprovalStatuses.Pending, whileWaiting: host.AdvanceToNextAgentRetryAsync);
            var variantThread = await WaitForThreadAsync(admin, project, variant, host.AdvanceToNextAgentRetryAsync);
            var shadowRun = await WaitForRunWithTriggerAsync(admin, variantThread, SampleProjectPlannerComposition.DeadlineCheckTriggerId, host.AdvanceToNextAgentRetryAsync);
            Assert.True(shadowRun.Shadow);
            Assert.Null(shadowRun.Skill);
            Assert.Contains("too early to judge", shadowRun.Summary);
            // People who are no administrators do not see the variant's thread.
            Assert.Equal(HttpStatusCode.NotFound, (await colleague.GetAsync($"/api/assistant/threads/{variantThread}/runs")).StatusCode);

            // The approver rejects the live proposal.
            Assert.Equal(HttpStatusCode.OK, (await DecideAsync(colleague, proposal, "reject")).StatusCode);
            // The comparison and the replay read ended runs: a replay leaves out a run that still
            // works, and a run's usage is final once it ended. The live run may still write its
            // answer after its proposal appeared, so the test waits for it to end.
            var liveRun = await WaitForRunWithTriggerAsync(colleague, plannerThread, SampleProjectPlannerComposition.DeadlineCheckTriggerId, host.AdvanceToNextAgentRetryAsync);
            Assert.Equal(proposal.RunId, liveRun.Id);

            // The comparison: the variant did not propose what people rejected.
            var period = $"from={Uri.EscapeDataString(from.ToString("O"))}&to={Uri.EscapeDataString(DateTimeOffset.UtcNow.AddSeconds(1).ToString("O"))}";
            var report = (await admin.GetFromJsonAsync<NhAssistantEvaluationDto>(
                $"/api/assistant/admin/agents/{planner}/evaluation?variant={variant}&{period}",
                Json))!;
            Assert.True(report.Runs.Paired >= 1, $"The comparison paired no runs: {JsonSerializer.Serialize(report.Runs, Json)}.");
            var tool = Assert.Single(report.Tools, row => row.ToolId == ProjectAiTools.ChangeStatusToolId);
            Assert.True(tool.RejectedLiveNotProposed >= 1, $"The comparison counts no rejected live proposal the variant left out: {JsonSerializer.Serialize(tool, Json)}.");
            Assert.Contains(report.Differences, difference => difference.LiveConversationId == plannerThread
                && difference.Kind == NhAssistantEvaluationDifferenceKinds.LiveOnly
                && difference.LiveStatus == NhAssistantApprovalStatuses.Rejected);

            // A replay fires the planner's recorded runs of a period into the variant. This one
            // starts at the live run and replays one run, so the runs that other projects on the
            // shared host got from the same tick stay out of it.
            var started = await admin.PostAsJsonAsync(
                $"/api/assistant/admin/agents/{variant}/replay",
                new NhAssistantReplayRequest(planner, liveRun.CreatedAt, DateTimeOffset.UtcNow.AddSeconds(1), 1),
                Json);
            Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
            var replay = await WaitForReplayAsync(admin, variant, (await started.Content.ReadFromJsonAsync<NhAssistantReplayDto>(Json))!.Id, host.AdvanceToNextAgentRetryAsync);
            Assert.Equal((NhAssistantReplayStatuses.Completed, 1, (string?)null), (replay.Status, replay.RunsReplayed, replay.StopReason));
            await WaitForRunCountAsync(admin, variantThread, 2, host.AdvanceToNextAgentRetryAsync);

            // The export pairs the live run with the variant's run and with its replay, without content.
            var export = await admin.GetStringAsync(
                $"/api/assistant/admin/agents/{planner}/evaluation/export?variant={variant}&from={Uri.EscapeDataString(from.ToString("O"))}");
            Assert.DoesNotContain("OnHold", export, StringComparison.Ordinal);
            var records = export
                .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                .Select(line => JsonSerializer.Deserialize<NhAssistantEvaluationExportRecord>(line, Json)!)
                .Where(record => record.SubjectId == projectText && record.TriggerId == SampleProjectPlannerComposition.DeadlineCheckTriggerId)
                .ToArray();
            var mirrored = Assert.Single(records, record => !record.Replayed);
            Assert.Single(records, record => record.Replayed);
            Assert.Equal(NhAssistantApprovalStatuses.Rejected, Assert.Single(mirrored.Live.Proposals).Status);
            Assert.Empty(mirrored.Variant.Proposals);
            Assert.True(
                mirrored.Live.ModelCalls > mirrored.Variant.ModelCalls,
                $"The live run made {mirrored.Live.ModelCalls} model calls and the variant's run {mirrored.Variant.ModelCalls}.");
            var audit = host.Services.GetRequiredService<SampleAssistantAuditLog>().Events;
            Assert.Contains(audit, evt => evt.Kind == NhAssistantAuditEventKind.AdminAgentReplayStarted && evt.AgentId == variant);
            Assert.Contains(audit, evt => evt.Kind == NhAssistantAuditEventKind.AdminAgentEvaluationExported && evt.ObjectId == variant);
        }
        finally
        {
            await ChangeAgentAsync(variant, SampleAgentStateChange.SwitchOff, null);
            host.Model.Use(new SampleAssistantChatClient());
        }
    }

    [Fact]
    public async Task SPM_318_an_administrator_connects_two_agents_created_at_runtime_with_a_hand_off_within_the_ceiling_in_code()
    {
        // SPM-318
        const string desk = "sample-project-intake-desk";
        const string kickoff = "sample-project-kickoff-desk";
        const string handOffFunction = "handoff_" + kickoff + "_project";
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        var project = await host.CreateProjectAsync("HANDDATA", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        // The intake desk's model hands every draft project to the kickoff desk through the tool the
        // hand-off generates; it is offered only while the hand-off is in effect.
        var deskModel = new NhAiScriptedChatClient()
            .RespondWithFunctionCall(handOffFunction, new { message = "A draft project waits to be started." }, "call-handoff")
            .RespondWithText("I handed the project to the kickoff desk.");
        host.Model.Use(new RoutingChatClient(
            new SampleAssistantChatClient(),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, "Hand every draft project to the kickoff desk"), deskModel)));
        try
        {
            // Two agents created in the administration, each answering to the operations account: the
            // intake desk works with the model and may select hand-off tools, the kickoff desk works
            // by the kickoff rules (SPM-296).
            await CreateRuntimeAgentAsync(administrator, desk, "Intake desk", "Hand every draft project to the kickoff desk.", ["assistant.handoff.*"]);
            await CreateRuntimeAgentAsync(administrator, kickoff, "Kickoff desk", "Explain why you proposed to start the project.", [ProjectAiTools.ChangeStatusToolId]);
            await SaveRuntimeRunSettingsAsync(desk, ruleHandler: null);
            await SaveRuntimeRunSettingsAsync(kickoff, SampleProjectStarterComposition.KickoffRules);

            // The ceiling in code decides who may be connected: agents created in the administration
            // accept hand-offs about projects from each other and from the planner, nobody else.
            var handOffs = (await administrator.GetFromJsonAsync<NhAssistantAgentHandOffsDto>($"/api/assistant/admin/agents/{kickoff}/hand-offs", Json))!;
            var allowance = Assert.Single(handOffs.Ceiling!.SubjectTypes);
            Assert.Equal((ProjectSubjects.Type, true, SampleAgentLinksAsDataComposition.MaxHandOffsPerProjectPerDay),
                (allowance.SubjectType, allowance.SourcesCreatedInAdministration, handOffs.Ceiling.MaxPerSubjectPerDay));
            Assert.Contains(desk, allowance.Sources);
            Assert.Contains(SampleProjectPlannerComposition.AgentId, allowance.Sources);
            Assert.DoesNotContain(SampleStatusAdvisorComposition.AgentId, allowance.Sources);
            using (var outside = await administrator.PutAsJsonAsync(
                       $"/api/assistant/admin/agents/{kickoff}/hand-offs/{ProjectSubjects.Type}",
                       new NhAssistantDataHandOffRequest([SampleStatusAdvisorComposition.AgentId]),
                       Json))
            {
                Assert.Equal(HttpStatusCode.BadRequest, outside.StatusCode);
                Assert.Contains("not-allowed", await outside.Content.ReadAsStringAsync());
            }
            using (var closer = await administrator.PutAsJsonAsync(
                       $"/api/assistant/admin/agents/{SampleProjectCloserComposition.AgentId}/hand-offs/{ProjectSubjects.Type}",
                       new NhAssistantDataHandOffRequest([desk]),
                       Json))
            {
                Assert.Equal(HttpStatusCode.Conflict, closer.StatusCode);
                Assert.Contains(NhAssistantErrorCodes.HandOffsNotAllowed, await closer.Content.ReadAsStringAsync());
            }

            // Within the ceiling the hand-off is in effect at once, without a deploy.
            using var saved = await administrator.PutAsJsonAsync(
                $"/api/assistant/admin/agents/{kickoff}/hand-offs/{ProjectSubjects.Type}",
                new NhAssistantDataHandOffRequest([desk], "Starts draft projects that are ready to start.", NotifySource: true, MaxPerSubjectPerDay: 2, Reason: "Connect the intake"),
                Json);
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
            var handOff = (await saved.Content.ReadFromJsonAsync<NhAssistantDataHandOffDto>(Json))!;
            Assert.Equal((1, true, "assistant.handoff." + kickoff + "." + ProjectSubjects.Type), (handOff.Version, handOff.InEffect, handOff.ToolId));

            // The intake desk's run hands the project over; the kickoff desk works on it in its own
            // thread, by its rules, and proposes to start it for the project's approvers.
            await using (var scope = host.Services.CreateAsyncScope())
            {
                var started = await scope.ServiceProvider.GetRequiredService<INhAssistantAgentTriggers>().StartAsync(
                    desk,
                    ProjectSubjects.For(project),
                    host.OwnerId.ToString("D"),
                    "Look at this draft project.");
                Assert.NotEqual(NhAssistantTriggerOutcomes.Rejected, started.Outcome);
            }
            var kickoffThread = await WaitForThreadAsync(colleague, project, kickoff, host.AdvanceToNextAgentRetryAsync);
            var handedOff = await WaitForRunWithTriggerAsync(colleague, kickoffThread, NhAssistantTriggerIds.HandOff, host.AdvanceToNextAgentRetryAsync);
            Assert.True(
                handedOff.Status == NhAssistantRunStatuses.Completed && handedOff.RequestedByAgentId == desk && handedOff.HandOffDepth == 1,
                $"Expected the kickoff desk's run completed, handed off at depth 1 by {desk}; found {Describe(handedOff)}, handed off by {handedOff.RequestedByAgentId ?? "nobody"} at depth {handedOff.HandOffDepth}.");
            var proposal = await WaitForProposalAsync(colleague, kickoffThread, NhAssistantApprovalStatuses.Pending);
            Assert.Equal(ProjectAiTools.ChangeStatusToolId, proposal.ToolId);
            var tools = deskModel.Requests[0].Options?.Tools?.Select(tool => tool.Name).ToArray() ?? [];
            Assert.Contains(handOffFunction, tools);
            Assert.Contains(host.Services.GetRequiredService<SampleAssistantAuditLog>().Events, evt =>
                evt.Kind == NhAssistantAuditEventKind.AdminAgentHandOffDefinitionChanged && evt.AgentId == kickoff && evt.ResultCode == "created");

            // The hand-off keeps the kickoff desk's run settings; removed, its tool is gone.
            Assert.Equal(NhAssistantErrorCodes.RunSettingsInUse, Code(await ConfigureAsync(configuration => configuration.RemoveRunSettingsAsync(kickoff, null, host.OwnerId.ToString("D")))));
            using var removed = await administrator.DeleteAsync($"/api/assistant/admin/agents/{kickoff}/hand-offs/{ProjectSubjects.Type}?expectedVersion=1");
            Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
            Assert.Empty((await administrator.GetFromJsonAsync<NhAssistantAgentHandOffsDto>($"/api/assistant/admin/agents/{kickoff}/hand-offs", Json))!.DataHandOffs);
        }
        finally
        {
            host.Model.Use(new SampleAssistantChatClient());
            await RemoveRuntimeAgentAsync(administrator, desk);
            await RemoveRuntimeAgentAsync(administrator, kickoff);
        }
    }

    [Fact]
    public async Task SPM_319_an_administrator_tries_a_shadow_variant_of_the_planner_created_at_runtime_next_to_the_live_planner()
    {
        // SPM-319
        const string planner = SampleProjectPlannerComposition.AgentId;
        const string trial = "sample-project-planner-trial";
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        var from = DateTimeOffset.UtcNow.AddSeconds(-1);
        try
        {
            // The variant starts from the planner's definition and tries progress notes by rule. It
            // names its live agent once, within the ceiling in code; other agents get no variants.
            using (var refused = await administrator.PostAsJsonAsync("/api/assistant/admin/agents", VariantOf(SampleProjectCloserComposition.AgentId, "sample-project-closer-trial"), Json))
            {
                Assert.Equal(HttpStatusCode.Conflict, refused.StatusCode);
                Assert.Contains(NhAssistantErrorCodes.ShadowVariantsNotAllowed, await refused.Content.ReadAsStringAsync());
            }
            using (var created = await administrator.PostAsJsonAsync("/api/assistant/admin/agents", VariantOf(planner, trial), Json))
            {
                Assert.Equal(HttpStatusCode.Created, created.StatusCode);
                var agent = await created.Content.ReadFromJsonAsync<JsonElement>(Json);
                // A variant is never offered in the chat.
                Assert.Equal((planner, false), (agent.GetProperty("shadowOf").GetString(), agent.GetProperty("offeredInChat").GetBoolean()));
            }
            await SaveRuntimeRunSettingsAsync(trial, SampleProjectPlannerComposition.ProgressNoteRules);

            var variants = (await administrator.GetFromJsonAsync<NhAssistantShadowVariantsDto>($"/api/assistant/admin/agents/{planner}/shadow-variants", Json))!;
            Assert.Equal((true, SampleAgentLinksAsDataComposition.MaxVariantsPerAgent), (variants.AllowsDataVariants, variants.MaxDataVariants));
            Assert.Contains(variants.Variants, variant => variant.AgentId == SampleProjectPlannerVariantComposition.AgentId && variant.Source == NhAssistantShadowVariantSources.Code);
            var data = Assert.Single(variants.Variants, variant => variant.Source == NhAssistantShadowVariantSources.Data);
            Assert.Equal((trial, true, true, (string?)null), (data.AgentId, data.HasRunSettings, data.InEffect, data.Problem));

            // It always works in shadow; its mode cannot change.
            using (var live = await administrator.PostAsJsonAsync($"/api/assistant/admin/agents/{trial}/shadow", new { mode = "live" }, Json))
            {
                Assert.Equal(HttpStatusCode.Conflict, live.StatusCode);
                Assert.Contains(NhAssistantErrorCodes.ShadowVariant, await live.Content.ReadAsStringAsync());
            }

            // A completed task starts the planner; the variant receives the same event in a shadow
            // thread only administrators see.
            var project = await host.CreateProjectAsync("TRIAL", ownerId: host.OwnerId, status: ProjectStatus.Active);
            await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
            var task = await host.CreateTaskAsync(project, "Prepare the trial");
            await host.CreateTaskAsync(project, "Close the trial");
            await host.DeliverAsync(await host.CompleteTaskByHandAsync(task, host.ParticipantId));
            var plannerThread = await WaitForThreadAsync(colleague, project, planner, host.AdvanceToNextAgentRetryAsync);
            var liveRun = await WaitForRunWithTriggerAsync(colleague, plannerThread, SampleProjectPlannerComposition.TaskTriggerId, host.AdvanceToNextAgentRetryAsync);
            var trialThread = await WaitForThreadAsync(administrator, project, trial, host.AdvanceToNextAgentRetryAsync);
            var shadowRun = await WaitForRunWithTriggerAsync(administrator, trialThread, SampleProjectPlannerComposition.TaskTriggerId, host.AdvanceToNextAgentRetryAsync);
            Assert.True(
                shadowRun.Shadow && shadowRun.Status == NhAssistantRunStatuses.Completed && shadowRun.Kind == NhAssistantRunKinds.Rule,
                $"Expected the variant's run completed by rule in shadow; found {Describe(shadowRun)}.");
            Assert.Equal(HttpStatusCode.NotFound, (await colleague.GetAsync($"/api/assistant/threads/{trialThread}/runs")).StatusCode);

            // The evaluation pairs the runs that handled the same event, as for the variant in code.
            var period = $"from={Uri.EscapeDataString(from.ToString("O"))}&to={Uri.EscapeDataString(DateTimeOffset.UtcNow.AddSeconds(1).ToString("O"))}";
            var report = (await administrator.GetFromJsonAsync<NhAssistantEvaluationDto>(
                $"/api/assistant/admin/agents/{planner}/evaluation?variant={trial}&{period}",
                Json))!;
            Assert.True(report.Runs.Paired >= 1, $"The comparison paired no runs of {liveRun.Id}: {JsonSerializer.Serialize(report.Runs, Json)}.");
            Assert.Contains(host.Services.GetRequiredService<SampleAssistantAuditLog>().Events, evt =>
                evt.Kind == NhAssistantAuditEventKind.AdminAgentCreated && evt.ObjectId == trial && evt.LiveAgentId == planner);
        }
        finally
        {
            await RemoveRuntimeAgentAsync(administrator, trial);
        }
    }

    /// <summary>
    /// SPM-319: a variant of the live agent as an administrator creates it from the agent's definition.
    /// </summary>
    private static object VariantOf(string liveAgentId, string variantId)
    {
        return new
        {
            id = variantId,
            displayName = "Planner trial",
            description = "Tries progress notes by rule next to the live planner.",
            instructions = "Note the progress of the project.",
            toolSelectors = new[] { ProjectAiTools.ChangeStatusToolId },
            mcpServerIds = Array.Empty<string>(),
            requiredPolicy = SampleAssistantComposition.AccessPolicy,
            autonomy = "execute",
            worksOnSubjectTypes = new[] { ProjectSubjects.Type },
            worksOnAllSubjects = false,
            shadowOf = liveAgentId
        };
    }

    [Fact]
    public async Task SPM_321_an_operator_exports_the_two_desks_as_one_package_upgrades_it_in_shadow_and_unlinks_a_locked_part()
    {
        // SPM-321
        const string desk = SampleAgentPackagesComposition.IntakeDeskId;
        const string kickoff = SampleAgentPackagesComposition.KickoffDeskId;
        const string review = SampleAgentPackagesComposition.KickoffReviewSkillId;
        var actor = host.OwnerId.ToString("D");
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        try
        {
            // The two desks of SPM-318, connected by a hand-off about projects; the kickoff desk reviews
            // a project before it proposes to start it.
            await CreateRuntimeAgentAsync(administrator, desk, "Intake desk", "Hand every draft project to the kickoff desk.", ["assistant.handoff.*"]);
            await CreateRuntimeAgentAsync(administrator, kickoff, "Kickoff desk", "Explain why you proposed to start the project.", [ProjectAiTools.ChangeStatusToolId]);
            await SaveRuntimeRunSettingsAsync(desk, ruleHandler: null);
            await SaveRuntimeRunSettingsAsync(kickoff, SampleProjectStarterComposition.KickoffRules);
            using (var connected = await administrator.PutAsJsonAsync(
                       $"/api/assistant/admin/agents/{kickoff}/hand-offs/{ProjectSubjects.Type}",
                       new NhAssistantDataHandOffRequest([desk], "Starts draft projects that are ready to start."),
                       Json))
            {
                Assert.Equal(HttpStatusCode.OK, connected.StatusCode);
            }
            Assert.True((await ConfigureAsync(configuration => configuration.SaveSkillAsync(
                kickoff,
                review,
                new NhAssistantDataSkillRequest("Reviews a project before it starts.", "Check that the plan is complete before you propose to start.", [ProjectAiTools.ChangeStatusToolId]),
                actor))).Success);
            // AO-28: the intake desk's escalations land in a queue of this installation only.
            const string queue = SampleAgentEscalationQueueComposition.Entry;
            var queueVersion = (await ConfigureAsync(configuration => configuration.GetMetadataAsync(desk))).Data!.Single(entry => entry.Name == queue).Version;
            Assert.True((await ConfigureAsync(configuration => configuration.SaveMetadataAsync(
                desk,
                queue,
                new NhAssistantAgentMetadataRequest(JsonSerializer.SerializeToElement(new SampleAgentEscalationQueue("escalations-north"), Json), queueVersion),
                actor))).Success);

            // Another test of this host may have imported the desks' package before: a package never goes
            // back, so the versions here count on from the installed one.
            var installed = await InstalledVersionAsync(SampleAgentPackagesComposition.PackageId);

            // The operator exports both desks as one package with the kickoff desk's instructions locked.
            using var export = await administrator.PostAsJsonAsync(
                "/api/assistant/admin/agent-packages/export",
                new NhAssistantAgentPackageExportRequest([desk, kickoff], SampleAgentPackagesComposition.ExportOptions(installed + 1)),
                Json);
            Assert.Equal(HttpStatusCode.OK, export.StatusCode);
            Assert.Equal(
                "agent-package-" + SampleAgentPackagesComposition.PackageId + ".json",
                export.Content.Headers.ContentDisposition!.FileNameStar ?? export.Content.Headers.ContentDisposition.FileName);
            // No reference leaves the package; the only warning names the queue the export left out (AO-28).
            var warnings = JsonSerializer.Deserialize<NhAssistantAgentPackageWarningDto[]>(Assert.Single(export.Headers.GetValues(NhAssistantAgentPackageRoutes.WarningsHeader)), Json)!;
            Assert.Equal([new NhAssistantAgentPackageWarningDto(desk, "metadata:" + queue, NhAssistantAgentPackageWarnings.HostOwnMetadata, desk)], warnings);
            var package = NhAssistantAgentPackageFormat.Read(await export.Content.ReadAsStringAsync()).Data!;
            Assert.Equal((SampleAgentPackagesComposition.PackageId, installed + 1), (package.Package.Id, package.Package.Version));
            // The technical account never travels, nor does this installation's queue.
            Assert.DoesNotContain(host.OperationsAccountId.ToString("D"), NhAssistantAgentPackageFormat.Write(package), StringComparison.Ordinal);
            Assert.DoesNotContain("escalations-north", NhAssistantAgentPackageFormat.Write(package), StringComparison.Ordinal);

            // The host made the desks by hand, so they belong to no package: Join lets them join it, and the preview
            // says so per desk (AO-27).
            var join = new NhAssistantAgentPackageImportOptions { Join = [desk, kickoff] };
            using (var joining = await administrator.PostAsJsonAsync(
                       "/api/assistant/admin/agent-packages/preview",
                       new { package = JsonSerializer.SerializeToElement(package, NhAssistantAgentPackageFormatJsonSerializerContext.Default.NhAssistantAgentPackage), options = join },
                       Json))
            {
                var previewed = (await joining.Content.ReadFromJsonAsync<NhAssistantAgentPackagePreviewDto>(Json))!;
                Assert.True(previewed.Importable);
                Assert.All(previewed.Parts.Where(part => part.Part == NhAssistantPackagePartKinds.Agent), part => Assert.True(part.JoinsPackage));
            }

            // Imported with Join, the host's desks belong to the package and nothing changes.
            var linked = await ImportPackageAsync(administrator, package, join);
            Assert.All(linked.Parts, part => Assert.Equal(NhAssistantPackagePartOutcomes.Unchanged, part.Outcome));
            // The import kept this installation's queue as it was and linked nothing of it (AO-28).
            Assert.DoesNotContain(linked.Parts, part => part.Part == "metadata:" + queue);
            var keptQueue = (await ConfigureAsync(configuration => configuration.GetMetadataAsync(desk))).Data!.Single(entry => entry.Name == queue);
            Assert.Equal(("escalations-north", true, (NhAssistantPackagePartLinkDto?)null), (keptQueue.Value!.Value.GetProperty("queue").GetString(), keptQueue.HostOwn, keptQueue.Package));

            // A changed copy of the package is an upgrade: the changed skill runs as a candidate in
            // shadow next to the live version, until it is promoted.
            var upgrade = package with
            {
                Package = package.Package with { Version = installed + 2 },
                Agents = package.Agents
                    .Select(agent => agent.Id == kickoff
                        ? agent with
                        {
                            Skills = [agent.Skills!.Single() with { Instructions = "Check that the plan and the budget are complete before you propose to start." }],
                            Hashes = null
                        }
                        : agent)
                    .ToArray()
            };
            var shadow = new NhAssistantAgentPackageImportOptions(Apply: NhAssistantSkillApplyModes.Shadow);
            using (var preview = await administrator.PostAsJsonAsync(
                       "/api/assistant/admin/agent-packages/preview",
                       new { package = JsonSerializer.SerializeToElement(upgrade, NhAssistantAgentPackageFormatJsonSerializerContext.Default.NhAssistantAgentPackage), options = shadow },
                       Json))
            {
                var previewed = (await preview.Content.ReadFromJsonAsync<NhAssistantAgentPackagePreviewDto>(Json))!;
                Assert.Equal((true, (int?)(installed + 1)), (previewed.Importable, previewed.InstalledVersion));
                Assert.Equal(NhAssistantPackagePartOutcomes.Changed, previewed.Parts.Single(part => part.AgentId == kickoff && part.Part == "skill:" + review).Outcome);
            }
            var upgraded = await ImportPackageAsync(administrator, upgrade, shadow);
            var candidate = upgraded.Parts.Single(part => part.Part == "skill:" + review).CandidateVersion!.Value;
            var promoted = await ConfigureAsync(configuration => configuration.PromoteSkillCandidateAsync(kickoff, review, candidate, actor, "The trial went well"));
            Assert.True(promoted.Success, string.Join("; ", promoted.GetResultItems().Select(item => item.Name)));
            Assert.Equal("Check that the plan and the budget are complete before you propose to start.", promoted.Data!.Instructions);
            var handOffs = (await administrator.GetFromJsonAsync<NhAssistantAgentHandOffsDto>($"/api/assistant/admin/agents/{kickoff}/hand-offs", Json))!;
            var handOff = Assert.Single(handOffs.DataHandOffs);
            Assert.True(handOff.InEffect);
            Assert.Equal(SampleAgentPackagesComposition.PackageId, handOff.Package!.PackageId);

            // The administration shows the locked instructions read-only; a change of them is refused.
            var agent = (await administrator.GetFromJsonAsync<NhAssistantAdminAgentDto[]>("/api/assistant/admin/agents", Json))!.Single(item => item.Id == kickoff);
            Assert.Equal(["instructions"], agent.Package!.Parts.Single(part => part.Part == "agent").LockedFields);
            var change = new
            {
                displayName = agent.DisplayName,
                description = agent.Description,
                instructions = "Start every draft project at once.",
                toolSelectors = agent.ToolSelectors,
                mcpServerIds = Array.Empty<string>(),
                requiredPolicy = agent.RequiredPolicy,
                autonomy = agent.Autonomy,
                isEnabled = true,
                expectedVersion = agent.Version
            };
            using (var refused = await administrator.PutAsJsonAsync($"/api/assistant/admin/agents/{kickoff}", change, Json))
            {
                Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
                Assert.Equal(NhAssistantFieldErrors.Locked, (await refused.Content.ReadFromJsonAsync<NhAssistantErrorDto>(Json))!.Errors!["instructions"].Single());
            }

            // Unlinked, the instructions are the host's own, and the next upgrade keeps them.
            using (var unlinked = await administrator.PostAsJsonAsync(
                       $"/api/assistant/admin/agents/{kickoff}/package/unlink",
                       new NhAssistantAgentPackageUnlinkRequest("agent", "Our own kickoff wording"),
                       Json))
            {
                Assert.Equal(HttpStatusCode.OK, unlinked.StatusCode);
            }
            using (var changed = await administrator.PutAsJsonAsync($"/api/assistant/admin/agents/{kickoff}", change, Json))
            {
                Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
            }
            var next = await ImportPackageAsync(administrator, upgrade with { Package = upgrade.Package with { Version = installed + 3 } }, new NhAssistantAgentPackageImportOptions());
            Assert.Equal(NhAssistantPackagePartOutcomes.KeptLocal, next.Parts.Single(part => part.AgentId == kickoff && part.Part == "agent").Outcome);
            Assert.Equal(
                "Start every draft project at once.",
                (await administrator.GetFromJsonAsync<NhAssistantAdminAgentDto[]>("/api/assistant/admin/agents", Json))!.Single(item => item.Id == kickoff).Instructions);
            var audit = host.Services.GetRequiredService<SampleAssistantAuditLog>().Events;
            Assert.Contains(audit, evt => evt.Kind == NhAssistantAuditEventKind.AdminAgentPackageExported && evt.PackageId == SampleAgentPackagesComposition.PackageId);
            Assert.Contains(audit, evt => evt.Kind == NhAssistantAuditEventKind.AdminAgentPackageImported && evt.PackageVersion == installed + 2 && evt.ResultCode == "upgraded");
            Assert.Contains(audit, evt => evt.Kind == NhAssistantAuditEventKind.AdminAgentPackageUnlinked && evt.AgentId == kickoff && evt.PackagePart == "agent");
        }
        finally
        {
            // Unlinked first: an agent that belongs to a package cannot be deleted.
            await using (var scope = host.Services.CreateAsyncScope())
            {
                var packages = scope.ServiceProvider.GetRequiredService<INhAssistantAgentPackages>();
                await packages.UnlinkAsync(desk, null, actor);
                await packages.UnlinkAsync(kickoff, null, actor);
            }

            await RemoveRuntimeAgentAsync(administrator, desk);
            await RemoveRuntimeAgentAsync(administrator, kickoff);
        }
    }

    [Fact]
    public async Task SPM_344_an_operator_promotes_the_kickoff_desks_next_version_from_its_shadow_variant_as_the_packages_version()
    {
        // SPM-344
        const string desk = SampleAgentPackagesComposition.IntakeDeskId;
        const string kickoff = SampleAgentPackagesComposition.KickoffDeskId;
        const string trial = SampleAgentPackagesComposition.KickoffTrialId;
        const string review = SampleAgentPackagesComposition.KickoffReviewSkillId;
        const string nextInstructions = "Explain the plan and the budget before you propose to start the project.";
        const string nextReview = "Check that the plan and the budget are complete before you propose to start.";
        var actor = host.OwnerId.ToString("D");
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        try
        {
            // The two desks of SPM-321 belong to their package, with the kickoff desk's instructions locked.
            await CreateRuntimeAgentAsync(administrator, desk, "Intake desk", "Hand every draft project to the kickoff desk.", ["assistant.handoff.*"]);
            await CreateRuntimeAgentAsync(administrator, kickoff, "Kickoff desk", "Explain why you proposed to start the project.", [ProjectAiTools.ChangeStatusToolId]);
            await SaveRuntimeRunSettingsAsync(desk, ruleHandler: null);
            await SaveRuntimeRunSettingsAsync(kickoff, SampleProjectStarterComposition.KickoffRules);
            Assert.True((await ConfigureAsync(configuration => configuration.SaveSkillAsync(
                kickoff,
                review,
                new NhAssistantDataSkillRequest("Reviews a project before it starts.", "Check that the plan is complete before you propose to start.", [ProjectAiTools.ChangeStatusToolId]),
                actor))).Success);
            // SPM-321 may have imported the desks' package on this host before: a package never goes back.
            var installed = await InstalledVersionAsync(SampleAgentPackagesComposition.PackageId);
            var installedNext = await InstalledVersionAsync(SampleAgentPackagesComposition.NextVersionPackageId);
            using var export = await administrator.PostAsJsonAsync(
                "/api/assistant/admin/agent-packages/export",
                new NhAssistantAgentPackageExportRequest([desk, kickoff], SampleAgentPackagesComposition.ExportOptions(installed + 1)),
                Json);
            Assert.Equal(HttpStatusCode.OK, export.StatusCode);
            var package = NhAssistantAgentPackageFormat.Read(await export.Content.ReadAsStringAsync()).Data!;
            await ImportPackageAsync(administrator, package, new NhAssistantAgentPackageImportOptions { Join = [desk, kickoff] });

            // The next version of the kickoff desk waits as a shadow variant in a package of its own,
            // with the same locks; it answers to the operations account while it is evaluated.
            var current = package.Agents.Single(agent => agent.Id == kickoff);
            var next = SampleAgentPackagesComposition.NextKickoffVersion(
                current with
                {
                    Definition = current.Definition! with { Instructions = nextInstructions },
                    Skills = [current.Skills!.Single() with { Instructions = nextReview }]
                },
                Math.Max(2, installedNext + 1));
            await ImportPackageAsync(
                administrator,
                next,
                new NhAssistantAgentPackageImportOptions(new Dictionary<string, string> { [trial] = host.OperationsAccountId.ToString("D") }));
            var variants = (await administrator.GetFromJsonAsync<NhAssistantShadowVariantsDto>($"/api/assistant/admin/agents/{kickoff}/shadow-variants", Json))!;
            var waiting = variants.Variants.Single(variant => variant.AgentId == trial);
            Assert.Equal((SampleAgentPackagesComposition.NextVersionPackageId, (int?)next.Package.Version), (waiting.PackageId, waiting.PackageVersion));

            // Without the option the package holds its variant, as before.
            var live = (await administrator.GetFromJsonAsync<NhAssistantAdminAgentDto[]>("/api/assistant/admin/agents", Json))!.Single(item => item.Id == kickoff);
            using (var locked = await administrator.PostAsJsonAsync($"/api/assistant/admin/agents/{trial}/promote", new { expectedVersion = live.Version }, Json))
            {
                Assert.Equal(HttpStatusCode.Conflict, locked.StatusCode);
                Assert.Equal(NhAssistantErrorCodes.PackageLocked, (await locked.Content.ReadFromJsonAsync<NhAssistantErrorDto>(Json))!.Code);
            }

            // As the package's next version, the variant's parts apply to the live desk in one step.
            using var promotion = await administrator.PostAsJsonAsync(
                $"/api/assistant/admin/agents/{trial}/promote",
                new { expectedVersion = live.Version, expectedVariantVersion = waiting.Version, asPackageVersion = true, reason = "The next version starts projects carefully" },
                Json);
            Assert.True(promotion.StatusCode == HttpStatusCode.OK, await promotion.Content.ReadAsStringAsync());
            var promoted = (await promotion.Content.ReadFromJsonAsync<NhAssistantShadowVariantPromotedDto>(Json))!;
            Assert.Equal((kickoff, live.Version + 1, "Kickoff desk", nextInstructions), (promoted.Agent.Id, promoted.Agent.Version, promoted.Agent.DisplayName, promoted.Agent.Instructions));
            Assert.Equal((SampleAgentPackagesComposition.NextVersionPackageId, next.Package.Version), (promoted.Package!.PackageId, promoted.Package.PackageVersion));
            Assert.Equal([review], promoted.MovedSkills);
            // The live desk is linked to the package version with its locks, and the skill's next
            // version is live.
            Assert.Equal(SampleAgentPackagesComposition.NextVersionPackageId, promoted.Agent.Package!.PackageId);
            Assert.Equal(["instructions"], promoted.Agent.Package.Parts.Single(part => part.Part == "agent").LockedFields);
            var configuration = (await ConfigureAsync(service => service.GetAsync(kickoff)))!;
            var skill = configuration.DataSkills.Single(item => item.SkillId == review);
            Assert.Equal((nextReview, "The next version starts projects carefully"), (skill.Instructions, skill.Reason));
            Assert.Equal(host.OperationsAccountId.ToString("D"), configuration.RunSettings!.ServiceAccountActorId);
            // The variant is gone with its links; the intake desk stays in its package.
            Assert.DoesNotContain((await administrator.GetFromJsonAsync<NhAssistantAdminAgentDto[]>("/api/assistant/admin/agents", Json))!, item => item.Id == trial);
            await using (var scope = host.Services.CreateAsyncScope())
            {
                var packages = scope.ServiceProvider.GetRequiredService<INhAssistantAgentPackages>();
                Assert.Equal([kickoff], (await packages.GetPackageAsync(SampleAgentPackagesComposition.NextVersionPackageId))!.AgentIds);
                Assert.Equal([desk], (await packages.GetPackageAsync(SampleAgentPackagesComposition.PackageId))!.AgentIds);
            }

            // One audit event records the promotion with the package, never its content.
            // Another test of this host promotes the same variant into an earlier version of the package.
            var audit = Assert.Single(
                host.Services.GetRequiredService<SampleAssistantAuditLog>().Events,
                evt => evt.Kind == NhAssistantAuditEventKind.AdminAgentShadowVariantPromoted
                    && evt.ObjectId == trial
                    && evt.PackageId == SampleAgentPackagesComposition.NextVersionPackageId
                    && evt.PackageVersion == next.Package.Version);
            Assert.Equal(
                (NhAssistantShadowVariantPromotions.PromotedAsPackageVersion, SampleAgentPackagesComposition.NextVersionPackageId, (int?)next.Package.Version),
                (audit.ResultCode, audit.PackageId, audit.PackageVersion));
        }
        finally
        {
            // Unlinked first: an agent that belongs to a package cannot be deleted.
            await using (var scope = host.Services.CreateAsyncScope())
            {
                var packages = scope.ServiceProvider.GetRequiredService<INhAssistantAgentPackages>();
                await packages.UnlinkAsync(desk, null, actor);
                await packages.UnlinkAsync(kickoff, null, actor);
                await packages.UnlinkAsync(trial, null, actor);
            }

            await RemoveRuntimeAgentAsync(administrator, trial);
            await RemoveRuntimeAgentAsync(administrator, desk);
            await RemoveRuntimeAgentAsync(administrator, kickoff);
        }
    }

    [Fact]
    public async Task SPM_352_promoted_with_relink_the_kickoff_desks_hand_off_stays_linked_to_the_next_package_version()
    {
        // SPM-352
        const string desk = SampleAgentPackagesComposition.IntakeDeskId;
        const string kickoff = SampleAgentPackagesComposition.KickoffDeskId;
        const string trial = SampleAgentPackagesComposition.KickoffTrialId;
        const string review = SampleAgentPackagesComposition.KickoffReviewSkillId;
        var handOffPart = NhAssistantPackagePartKinds.PartOf(NhAssistantPackagePartKinds.HandOff, ProjectSubjects.Type);
        var actor = host.OwnerId.ToString("D");
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        try
        {
            // The two desks of SPM-321, connected by a hand-off about projects, belong to their package.
            await CreateRuntimeAgentAsync(administrator, desk, "Intake desk", "Hand every draft project to the kickoff desk.", ["assistant.handoff.*"]);
            await CreateRuntimeAgentAsync(administrator, kickoff, "Kickoff desk", "Explain why you proposed to start the project.", [ProjectAiTools.ChangeStatusToolId]);
            await SaveRuntimeRunSettingsAsync(desk, ruleHandler: null);
            await SaveRuntimeRunSettingsAsync(kickoff, SampleProjectStarterComposition.KickoffRules);
            using (var connected = await administrator.PutAsJsonAsync(
                       $"/api/assistant/admin/agents/{kickoff}/hand-offs/{ProjectSubjects.Type}",
                       new NhAssistantDataHandOffRequest([desk], "Starts draft projects that are ready to start."),
                       Json))
            {
                Assert.Equal(HttpStatusCode.OK, connected.StatusCode);
            }
            Assert.True((await ConfigureAsync(configuration => configuration.SaveSkillAsync(
                kickoff,
                review,
                new NhAssistantDataSkillRequest("Reviews a project before it starts.", "Check that the plan is complete before you propose to start.", [ProjectAiTools.ChangeStatusToolId]),
                actor))).Success);
            // SPM-321 and SPM-344 may have imported the packages on this host before: a package never goes back.
            var installed = await InstalledVersionAsync(SampleAgentPackagesComposition.PackageId);
            var installedNext = await InstalledVersionAsync(SampleAgentPackagesComposition.NextVersionPackageId);
            using var export = await administrator.PostAsJsonAsync(
                "/api/assistant/admin/agent-packages/export",
                new NhAssistantAgentPackageExportRequest([desk, kickoff], SampleAgentPackagesComposition.ExportOptions(installed + 1)),
                Json);
            Assert.Equal(HttpStatusCode.OK, export.StatusCode);
            var package = NhAssistantAgentPackageFormat.Read(await export.Content.ReadAsStringAsync()).Data!;
            await ImportPackageAsync(administrator, package, new NhAssistantAgentPackageImportOptions { Join = [desk, kickoff] });

            // The next version of the kickoff desk carries the desk's parts without its hand-off.
            var current = package.Agents.Single(agent => agent.Id == kickoff);
            Assert.NotNull(current.HandOffs);
            var next = SampleAgentPackagesComposition.NextKickoffVersion(
                current with { Definition = current.Definition! with { Instructions = "Explain the plan and the budget before you propose to start the project." } },
                Math.Max(2, installedNext + 1));
            await ImportPackageAsync(
                administrator,
                next,
                new NhAssistantAgentPackageImportOptions(new Dictionary<string, string> { [trial] = host.OperationsAccountId.ToString("D") }));
            var live = (await administrator.GetFromJsonAsync<NhAssistantAdminAgentDto[]>("/api/assistant/admin/agents", Json))!.Single(item => item.Id == kickoff);
            var waiting = (await administrator.GetFromJsonAsync<NhAssistantShadowVariantsDto>($"/api/assistant/admin/agents/{kickoff}/shadow-variants", Json))!
                .Variants.Single(variant => variant.AgentId == trial);

            // Promoted as the package's next version with relink, the hand-off the version does not
            // carry stays as it is and stays linked, now to the next package version.
            using var promotion = await administrator.PostAsJsonAsync(
                $"/api/assistant/admin/agents/{trial}/promote",
                new { expectedVersion = live.Version, expectedVariantVersion = waiting.Version, asPackageVersion = true, uncarriedParts = "relink" },
                Json);
            Assert.True(promotion.StatusCode == HttpStatusCode.OK, await promotion.Content.ReadAsStringAsync());
            var promoted = (await promotion.Content.ReadFromJsonAsync<NhAssistantShadowVariantPromotedDto>(Json))!;
            var kept = Assert.Single(promoted.Package!.Parts, part => part.Outcome == NhAssistantPackagePartOutcomes.KeptLinked);
            Assert.Equal((kickoff, handOffPart, false), (kept.AgentId, kept.Part, kept.ChangedLocally));
            Assert.Equal(SampleAgentPackagesComposition.NextVersionPackageId, promoted.Agent.Package!.PackageId);
            Assert.Contains(promoted.Agent.Package.Parts, part => part.Part == handOffPart);
            var handOffs = (await administrator.GetFromJsonAsync<NhAssistantAgentHandOffsDto>($"/api/assistant/admin/agents/{kickoff}/hand-offs", Json))!;
            var handOff = Assert.Single(handOffs.DataHandOffs);
            Assert.Equal([desk], handOff.Sources);
            Assert.True(handOff.InEffect);
            Assert.Equal((SampleAgentPackagesComposition.NextVersionPackageId, next.Package.Version), (handOff.Package!.PackageId, handOff.Package.PackageVersion));
            await using (var scope = host.Services.CreateAsyncScope())
            {
                var packages = scope.ServiceProvider.GetRequiredService<INhAssistantAgentPackages>();
                var nextVersion = (await packages.GetPackageAsync(SampleAgentPackagesComposition.NextVersionPackageId))!;
                Assert.Contains(handOffPart, Assert.Single(nextVersion.Agents).Parts.Select(part => part.Part));
                Assert.DoesNotContain((await packages.GetPackageAsync(SampleAgentPackagesComposition.PackageId))!.Agents, agent => agent.AgentId == kickoff);
            }
        }
        finally
        {
            // Unlinked first: an agent that belongs to a package cannot be deleted.
            await using (var scope = host.Services.CreateAsyncScope())
            {
                var packages = scope.ServiceProvider.GetRequiredService<INhAssistantAgentPackages>();
                await packages.UnlinkAsync(desk, null, actor);
                await packages.UnlinkAsync(kickoff, null, actor);
                await packages.UnlinkAsync(trial, null, actor);
            }

            await RemoveRuntimeAgentAsync(administrator, trial);
            await RemoveRuntimeAgentAsync(administrator, desk);
            await RemoveRuntimeAgentAsync(administrator, kickoff);
        }
    }

    [Fact]
    public async Task SPM_420_an_operator_keeps_the_two_desks_as_a_folder_of_files_and_imports_the_folder_from_its_zip()
    {
        // SPM-420
        const string desk = SampleAgentPackagesComposition.IntakeDeskId;
        const string kickoff = SampleAgentPackagesComposition.KickoffDeskId;
        const string review = SampleAgentPackagesComposition.KickoffReviewSkillId;
        var reviewPart = NhAssistantPackagePartKinds.PartOf(NhAssistantPackagePartKinds.Skill, review);
        var actor = host.OwnerId.ToString("D");
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        var work = Directory.CreateTempSubdirectory("spm-420-");
        try
        {
            // The two desks of SPM-321, connected by a hand-off about projects; the kickoff desk reviews a
            // project before it proposes to start it.
            await CreateRuntimeAgentAsync(administrator, desk, "Intake desk", "Hand every draft project to the kickoff desk.", ["assistant.handoff.*"]);
            await CreateRuntimeAgentAsync(administrator, kickoff, "Kickoff desk", "Explain why you proposed to start the project.", [ProjectAiTools.ChangeStatusToolId]);
            await SaveRuntimeRunSettingsAsync(desk, ruleHandler: null);
            await SaveRuntimeRunSettingsAsync(kickoff, SampleProjectStarterComposition.KickoffRules);
            using (var connected = await administrator.PutAsJsonAsync(
                       $"/api/assistant/admin/agents/{kickoff}/hand-offs/{ProjectSubjects.Type}",
                       new NhAssistantDataHandOffRequest([desk], "Starts draft projects that are ready to start."),
                       Json))
            {
                Assert.Equal(HttpStatusCode.OK, connected.StatusCode);
            }
            Assert.True((await ConfigureAsync(configuration => configuration.SaveSkillAsync(
                kickoff,
                review,
                new NhAssistantDataSkillRequest("Reviews a project before it starts.", "Check that the plan is complete before you propose to start.", [ProjectAiTools.ChangeStatusToolId]),
                actor))).Success);

            // Other tests of this host may have imported the desks' package before: a package never goes back.
            var installed = await InstalledVersionAsync(SampleAgentPackagesComposition.PackageId);
            var request = new NhAssistantAgentPackageExportRequest([desk, kickoff], SampleAgentPackagesComposition.ExportOptions(installed + 1));
            using var json = await administrator.PostAsJsonAsync("/api/assistant/admin/agent-packages/export", request, Json);
            var exported = await json.Content.ReadAsStringAsync();

            // The operator downloads the same export as the ZIP of its folder of files.
            using var download = await administrator.PostAsJsonAsync("/api/assistant/admin/agent-packages/export-files", request, Json);
            Assert.Equal(HttpStatusCode.OK, download.StatusCode);
            Assert.Equal("application/zip", download.Content.Headers.ContentType!.MediaType);
            Assert.Equal(
                "agent-package-" + SampleAgentPackagesComposition.PackageId + ".zip",
                download.Content.Headers.ContentDisposition!.FileNameStar ?? download.Content.Headers.ContentDisposition.FileName);
            var zip = await download.Content.ReadAsByteArrayAsync();

            // The repository keeps the folder: the sample's command writes it from the JSON, which gives the
            // files the ZIP holds, and reads it back to the export's JSON without a difference.
            var jsonPath = Path.Combine(work.FullName, "agent-package-" + SampleAgentPackagesComposition.PackageId + ".json");
            var folder = Path.Combine(work.FullName, SampleAgentPackagesComposition.PackageId);
            var backPath = Path.Combine(work.FullName, "back.json");
            await File.WriteAllTextAsync(jsonPath, exported);
            using var output = new StringWriter();
            Assert.Equal(0, await SampleAgentPackageCommand.RunAsync([SampleAgentPackageCommand.Name, "to-files", jsonPath, folder], output));
            var written = await SampleAgentPackageCommand.ReadFolderAsync(folder);
            Assert.Equal(NhAssistantAgentPackageFiles.ReadZip(zip).Data!, written);
            var reviewInstructions = Path.Combine(folder, "agents", kickoff, "skills", review, "instructions.md");
            Assert.Equal("Check that the plan is complete before you propose to start.\n", await File.ReadAllTextAsync(reviewInstructions));
            Assert.Contains(written, file => file.Path == $"agents/{kickoff}/hand-offs/{ProjectSubjects.Type}.json");
            // The technical account never travels, in the folder either.
            Assert.DoesNotContain(written, file => file.Content.Contains(host.OperationsAccountId.ToString("D"), StringComparison.Ordinal));
            Assert.Equal(0, await SampleAgentPackageCommand.RunAsync([SampleAgentPackageCommand.Name, "to-json", folder, backPath], output));
            Assert.Equal(exported, await File.ReadAllTextAsync(backPath));

            // A colleague edits the review skill's instructions in the repository; the host reads the
            // folder's ZIP, names the edited skill and gives the package with its fresh hash.
            const string edited = "Check that the plan and the budget are complete before you propose to start.";
            await File.WriteAllTextAsync(reviewInstructions, edited + "\n");
            var content = new ByteArrayContent(NhAssistantAgentPackageFiles.ToZip(await SampleAgentPackageCommand.ReadFolderAsync(folder)));
            content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/zip");
            using var read = await administrator.PostAsync("/api/assistant/admin/agent-packages/read-files", content);
            Assert.Equal(HttpStatusCode.OK, read.StatusCode);
            var folderPackage = (await read.Content.ReadFromJsonAsync<NhAssistantAgentPackageFilesReadDto>(Json))!;
            Assert.Equal([new NhAssistantPackageEditedPart(kickoff, reviewPart, NhAssistantPackageEditedPartChanges.Changed)], folderPackage.EditedParts);
            var package = NhAssistantAgentPackageFormat.Read(folderPackage.Package).Data!;

            // The existing import takes it: the desks join the package, the edited skill changes and the rest
            // stays as it is.
            var imported = await ImportPackageAsync(administrator, package, new NhAssistantAgentPackageImportOptions { Join = [desk, kickoff] });
            Assert.Equal(NhAssistantPackagePartOutcomes.Changed, imported.Parts.Single(part => part.AgentId == kickoff && part.Part == reviewPart).Outcome);
            Assert.All(imported.Parts.Where(part => part.Part != reviewPart), part => Assert.Equal(NhAssistantPackagePartOutcomes.Unchanged, part.Outcome));
            using (var parts = await administrator.PostAsJsonAsync("/api/assistant/admin/agent-packages/read", new NhAssistantAgentPackageReadRequest([kickoff]), Json))
            {
                var onHost = (await parts.Content.ReadFromJsonAsync<NhAssistantAgentPackageReadDto>(Json))!;
                Assert.Equal(edited, Assert.Single(onHost.Agents.Single().Skills!).Instructions);
            }

            // A ZIP whose entry leaves the folder is refused before anything is read.
            var outside = NhAssistantAgentPackageFiles.ReadZip(zip).Data!
                .Select(file => file.Path == NhAssistantAgentPackageFiles.ManifestPath ? file : file with { Path = "../" + file.Path });
            using var slip = new MemoryStream();
            using (var archive = new System.IO.Compression.ZipArchive(slip, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
            {
                foreach (var file in outside)
                {
                    await using var entry = archive.CreateEntry(file.Path).Open();
                    await entry.WriteAsync(System.Text.Encoding.UTF8.GetBytes(file.Content));
                }
            }
            var refusedContent = new ByteArrayContent(slip.ToArray());
            refusedContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/zip");
            using (var refused = await administrator.PostAsync("/api/assistant/admin/agent-packages/read-files", refusedContent))
            {
                Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
                Assert.Equal(NhAssistantErrorCodes.PackageFilesInvalid, (await refused.Content.ReadFromJsonAsync<NhAssistantErrorDto>(Json))!.Code);
            }

            var audit = host.Services.GetRequiredService<SampleAssistantAuditLog>().Events;
            Assert.Contains(audit, evt => evt.Kind == NhAssistantAuditEventKind.AdminAgentPackageExported && evt.PackageId == SampleAgentPackagesComposition.PackageId && evt.PackageVersion == installed + 1);
        }
        finally
        {
            // Unlinked first: an agent that belongs to a package cannot be deleted.
            await using (var scope = host.Services.CreateAsyncScope())
            {
                var packages = scope.ServiceProvider.GetRequiredService<INhAssistantAgentPackages>();
                await packages.UnlinkAsync(desk, null, actor);
                await packages.UnlinkAsync(kickoff, null, actor);
            }

            await RemoveRuntimeAgentAsync(administrator, desk);
            await RemoveRuntimeAgentAsync(administrator, kickoff);
            work.Delete(recursive: true);
        }
    }

    /// <summary>
    /// SPM-344: the version of a package the host imported, or 0 for one it never imported.
    /// </summary>
    private async Task<int> InstalledVersionAsync(string packageId)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var installed = await scope.ServiceProvider.GetRequiredService<INhAssistantAgentPackages>().GetPackageAsync(packageId);
        return installed?.Version ?? 0;
    }

    /// <summary>
    /// SPM-321: imports a package through the endpoint and answers what it did.
    /// </summary>
    private static async Task<NhAssistantAgentPackageImportDto> ImportPackageAsync(
        HttpClient administrator,
        NhAssistantAgentPackage package,
        NhAssistantAgentPackageImportOptions options)
    {
        using var imported = await administrator.PostAsJsonAsync(
            "/api/assistant/admin/agent-packages/import",
            new { package = JsonSerializer.SerializeToElement(package, NhAssistantAgentPackageFormatJsonSerializerContext.Default.NhAssistantAgentPackage), options },
            Json);
        Assert.True(imported.StatusCode == HttpStatusCode.OK, await imported.Content.ReadAsStringAsync());
        return (await imported.Content.ReadFromJsonAsync<NhAssistantAgentPackageImportDto>(Json))!;
    }

    /// <summary>
    /// SPM-318: an agent created in the administration that works on projects and is not offered in the chat.
    /// </summary>
    private static async Task CreateRuntimeAgentAsync(HttpClient administrator, string agentId, string name, string instructions, string[] toolSelectors)
    {
        using var created = await administrator.PostAsJsonAsync("/api/assistant/admin/agents", new
        {
            id = agentId,
            displayName = name,
            description = name + " of the sample.",
            instructions,
            toolSelectors,
            mcpServerIds = Array.Empty<string>(),
            requiredPolicy = SampleAssistantComposition.AccessPolicy,
            autonomy = "execute",
            offeredInChat = false,
            worksOnSubjectTypes = new[] { ProjectSubjects.Type },
            worksOnAllSubjects = false
        }, Json);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
    }

    /// <summary>
    /// SPM-318 and SPM-319: run settings that answer to the operations account, by the rules named or
    /// with the model.
    /// </summary>
    private async Task SaveRuntimeRunSettingsAsync(string agentId, string? ruleHandler)
    {
        var saved = await ConfigureAsync(configuration => configuration.SaveRunSettingsAsync(
            agentId,
            new NhAssistantAgentRunSettingsRequest(
                NhAssistantAccountabilities.ServiceAccount,
                host.OperationsAccountId.ToString("D"),
                ApprovalPolicy: SampleIntakeReviewerComposition.ApprovalPolicyId,
                RuleHandler: ruleHandler,
                Reason: "Try it at runtime"),
            host.OwnerId.ToString("D")));
        Assert.True(saved.Success, string.Join("; ", saved.GetResultItems().Select(item => item.Name)));
    }

    /// <summary>
    /// SPM-318 and SPM-319: removes an agent created in a test, with its run settings and hand-offs.
    /// </summary>
    private async Task RemoveRuntimeAgentAsync(HttpClient administrator, string agentId)
    {
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var actor = host.OwnerId.ToString("D");
            await scope.ServiceProvider.GetRequiredService<INhAssistantDataHandOffs>()
                .RemoveAsync(agentId, ProjectSubjects.Type, null, actor, cancellationToken: CancellationToken.None);
            await scope.ServiceProvider.GetRequiredService<INhAssistantAgentConfiguration>()
                .RemoveRunSettingsAsync(agentId, null, actor, cancellationToken: CancellationToken.None);
        }
        using var deleted = await administrator.DeleteAsync($"/api/assistant/admin/agents/{agentId}");
    }

    private async Task<T> ConfigureAsync<T>(Func<INhAssistantAgentConfiguration, Task<T>> action)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<INhAssistantAgentConfiguration>());
    }

    private static string? Code(TaskResult result)
    {
        return result.GetResultItems().Select(item => item.Name).FirstOrDefault(name => !string.IsNullOrWhiteSpace(name));
    }

    [Fact]
    public async Task A_participant_starts_the_status_advisor_which_uses_their_rights_and_waits_inline_for_their_approval()
    {
        // SPM-272 and SPM-273
        var project = await host.CreateProjectAsync("ADVISOR", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ParticipantId, ProjectMemberRole.Participant);
        await host.AddMemberAsync(project, host.ReaderId, ProjectMemberRole.Reader);
        using var reader = host.CreateClient(host.ReaderId.ToString());
        using var participant = host.CreateClient(host.ParticipantId.ToString());
        var start = new NhAssistantStartAgentRequest(
            SampleStatusAdvisorComposition.AgentId,
            ProjectSubjects.Type,
            project.ToString("D"),
            $"Set project {project:D} to onhold.");

        var readerStart = await reader.PostAsJsonAsync("/api/assistant/threads/start", start, Json);
        Assert.Equal(HttpStatusCode.Forbidden, readerStart.StatusCode);
        var started = await participant.PostAsJsonAsync("/api/assistant/threads/start", start, Json);
        Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
        var receipt = (await started.Content.ReadFromJsonAsync<NhAssistantTriggerReceiptDto>(Json))!;
        Assert.Equal(NhAssistantTriggerIds.Manual, receipt.TriggerId);
        var conversationId = receipt.ConversationId!.Value;

        // The advisor has no grants: it proposes with the participant's own rights, checked again
        // without a request, and its run waits as a suspended background operation.
        var proposal = await WaitForProposalAsync(participant, conversationId, NhAssistantApprovalStatuses.Pending);
        Assert.Equal(NhAssistantApprovalModes.Inline, proposal.Mode);
        Assert.Equal("delegated", proposal.GrantSource);
        Assert.Equal(host.ParticipantId.ToString(), proposal.InitiatorActorId);
        var waiting = await WaitForRunAsync(participant, conversationId, NhAssistantRunStatuses.WaitingForApproval);
        // The operation releases its worker while it waits for the decision.
        await host.WaitForOperationAsync(waiting.BackgroundOperationId!.Value, NhBackgroundOperationStatus.WaitingForSignal);
        Assert.DoesNotContain(host.Projects.StatusChanges, change => change.ProjectId == project);

        var decision = await DecideAsync(participant, proposal, "approve");
        Assert.Equal(HttpStatusCode.OK, decision.StatusCode);

        var completed = await WaitForRunAsync(participant, conversationId, NhAssistantRunStatuses.Completed);
        Assert.Equal(waiting.Id, completed.Id);
        Assert.Contains(host.Projects.StatusChanges, change => change.ProjectId == project && change.Status == ProjectStatus.OnHold);
    }

    [Fact]
    public async Task An_inline_proposal_nobody_decides_expires_on_the_applications_clock_and_fails_its_run_by_its_policy()
    {
        // SPM-272: the status advisor's proposal waits four hours for the participant who started it.
        // Nobody decides. The proposal lives by the application's clock, which the run's suspended
        // background operation waits on too, so the host's clock moves past those four hours instead
        // of waiting: the wait expires, the proposal expires and the run fails without a change, as
        // the policy's OnExpiry(FailRun) says. The maintenance job may expire the proposal before
        // the run's operation wakes; the operation ends the run by the policy either way.
        var project = await host.CreateProjectAsync("EXPIRING", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ParticipantId, ProjectMemberRole.Participant);
        using var participant = host.CreateClient(host.ParticipantId.ToString());
        var started = await participant.PostAsJsonAsync(
            "/api/assistant/threads/start",
            new NhAssistantStartAgentRequest(
                SampleStatusAdvisorComposition.AgentId,
                ProjectSubjects.Type,
                project.ToString("D"),
                $"Set project {project:D} to onhold."),
            Json);
        Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
        var conversationId = (await started.Content.ReadFromJsonAsync<NhAssistantTriggerReceiptDto>(Json))!.ConversationId!.Value;
        var proposal = await WaitForProposalAsync(participant, conversationId, NhAssistantApprovalStatuses.Pending);
        Assert.Equal(NhAssistantApprovalModes.Inline, proposal.Mode);
        // Its four hours count from the host's clock, which may already run ahead of real time.
        Assert.InRange(proposal.ExpiresAt - host.Clock.GetUtcNow(), TimeSpan.FromHours(4) - TimeSpan.FromMinutes(1), TimeSpan.FromHours(4));
        var waiting = await WaitForRunAsync(participant, conversationId, NhAssistantRunStatuses.WaitingForApproval);
        await host.WaitForOperationAsync(waiting.BackgroundOperationId!.Value, NhBackgroundOperationStatus.WaitingForSignal);

        await host.AdvanceToDueTimeAsync(waiting.BackgroundOperationId!.Value);

        var expired = await WaitForProposalAsync(participant, conversationId, NhAssistantApprovalStatuses.Expired);
        Assert.Equal(proposal.ApprovalId, expired.ApprovalId);
        var ended = await WaitForRunResultAsync(participant, waiting.Id);
        Assert.Equal(NhAssistantRunStatuses.Failed, ended.Run.Status);
        Assert.Equal(NhAssistantErrorCodes.ApprovalExpired, ended.Run.FailureCode);
        Assert.Equal(NhAssistantRunFailureClasses.Policy, ended.Run.FailureClass);
        Assert.DoesNotContain(host.Projects.StatusChanges, change => change.ProjectId == project);

        // A decision after the expiry comes too late.
        var late = await DecideAsync(participant, proposal, "approve");
        Assert.Equal(HttpStatusCode.Conflict, late.StatusCode);
        Assert.DoesNotContain(host.Projects.StatusChanges, change => change.ProjectId == project);
    }

    [Fact]
    public async Task An_approved_request_that_fails_without_a_result_waits_for_a_person_instead_of_running_again()
    {
        // SPM-274
        var project = await host.CreateProjectAsync("REVIEW", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ParticipantId, ProjectMemberRole.Participant);
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        host.Reviews.FailFor(project);
        using var participant = host.CreateClient(host.ParticipantId.ToString());
        using var colleague = host.CreateClient(host.ColleagueId.ToString());

        var started = await participant.PostAsJsonAsync(
            "/api/assistant/threads/start",
            new NhAssistantStartAgentRequest(
                SampleIntakeReviewerComposition.AgentId,
                ProjectSubjects.Type,
                project.ToString("D"),
                $"Please request a review of project {project:D}."),
            Json);
        Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
        var conversationId = (await started.Content.ReadFromJsonAsync<NhAssistantTriggerReceiptDto>(Json))!.ConversationId!.Value;
        var proposal = await WaitForProposalAsync(colleague, conversationId, NhAssistantApprovalStatuses.Pending);
        Assert.Equal(ProjectAiReviewTools.RequestReviewToolId, proposal.ToolId);

        Assert.Equal(HttpStatusCode.OK, (await DecideAsync(colleague, proposal, "approve")).StatusCode);

        // The review board may have received the request before the call failed, so the proposal
        // is neither failed nor retried: a person decides what happened.
        var unknown = await WaitForProposalAsync(colleague, conversationId, NhAssistantApprovalStatuses.ExecutionUnknown);
        Assert.Equal(1, host.Reviews.Attempts(project));
        var resolve = await colleague.PostAsJsonAsync(
            $"/api/assistant/approvals/{unknown.ApprovalId}/resolve",
            new NhAssistantResolveExecutionRequest("mark-resolved", "The review board confirmed the request."),
            Json);
        Assert.Equal(HttpStatusCode.OK, resolve.StatusCode);
        var resolved = await WaitForProposalAsync(colleague, conversationId, NhAssistantApprovalStatuses.Resolved);
        Assert.Equal(unknown.ApprovalId, resolved.ApprovalId);
        Assert.Equal(1, host.Reviews.Attempts(project));
    }

    [Fact]
    public async Task SPM_314_the_order_desk_executes_an_approved_equipment_order_and_reports_how_the_supplier_answered()
    {
        // SPM-314: the application executes approved equipment orders itself and reports within eight hours.
        var project = await host.CreateProjectAsync("EQUIP", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ParticipantId, ProjectMemberRole.Participant);
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        using var participant = host.CreateClient(host.ParticipantId.ToString());
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        var desk = host.Services.GetRequiredService<SampleEquipmentOrderDesk>();

        var conversationId = await StartIntakeReviewerAsync(participant, project, $"Please order 3 laptops for project {project:D}.");
        var proposal = await WaitForProposalAsync(colleague, conversationId, NhAssistantApprovalStatuses.Pending, ProjectAiEquipmentTools.OrderEquipmentToolId);
        Assert.Equal(NhAssistantApprovalModes.Deferred, proposal.Mode);
        Assert.Null(proposal.ExecutionReportDueAt);
        Assert.DoesNotContain(desk.Orders, order => order.ProjectId == project);

        // Approved, the proposal goes to the order desk instead of the tool's function and waits for its report.
        Assert.Equal(HttpStatusCode.OK, (await DecideAsync(colleague, proposal, "approve")).StatusCode);
        var waiting = await WaitForProposalAsync(colleague, conversationId, NhAssistantApprovalStatuses.AwaitingApplication, ProjectAiEquipmentTools.OrderEquipmentToolId);
        Assert.InRange(
            waiting.ExecutionReportDueAt!.Value - host.Clock.GetUtcNow(),
            SampleEquipmentOrderComposition.ReportWithin - TimeSpan.FromMinutes(1),
            SampleEquipmentOrderComposition.ReportWithin);
        // The status reads awaiting-application before the executor puts the order on the desk.
        var order = await WaitForOrderAsync(desk, item => item.ProjectId == project && item.HandOff is not null, "the laptops");
        Assert.Equal((3, "laptops"), (order.Quantity, order.Item));
        Assert.Equal(
            (waiting.ApprovalId, waiting.ProposalHash, host.ColleagueId.ToString(), 1),
            (order.HandOff!.ApprovalId, order.HandOff.ProposalHash, order.HandOff.DecidedByActorId, order.HandOff.Attempt));

        // The supplier confirms: the desk reports, and the proposal closes with the supplier's code.
        var reported = await desk.ConfirmAsync(order.OrderNumber, NhAssistantExecutionOutcome.Completed, "order-placed");
        Assert.True(reported.Success);
        Assert.Equal(NhAssistantApprovalStatuses.Executed, reported.Data!.Status);
        var executed = await WaitForProposalAsync(colleague, conversationId, NhAssistantApprovalStatuses.Executed, ProjectAiEquipmentTools.OrderEquipmentToolId);
        Assert.Equal("order-placed", executed.ExecutionResultCode);
        // People of the thread read the desk's summary as a message of the application, its Markdown escaped.
        var thread = await ReadConversationAsync(colleague, conversationId);
        Assert.Contains(thread.Messages, message => message.Role == NhAssistantMessageRoles.Application
            && TextOf(message).Contains(NhAssistantMarkdown.Escape(order.OrderNumber), StringComparison.Ordinal));
        // A confirmation the supplier sends twice is the same report.
        Assert.True((await desk.ConfirmAsync(order.OrderNumber, NhAssistantExecutionOutcome.Completed, "order-placed")).Data!.Duplicate);

        // A second order the supplier does not confirm in time becomes uncertain on the application's
        // clock; a project approver hands it to the order desk again, which keeps its order number.
        var second = await StartIntakeReviewerAsync(participant, project, $"Please order 2 monitors for project {project:D}.");
        var pending = await WaitForProposalAsync(colleague, second, NhAssistantApprovalStatuses.Pending, ProjectAiEquipmentTools.OrderEquipmentToolId);
        Assert.Equal(HttpStatusCode.OK, (await DecideAsync(colleague, pending, "approve")).StatusCode);
        await WaitForProposalAsync(colleague, second, NhAssistantApprovalStatuses.AwaitingApplication, ProjectAiEquipmentTools.OrderEquipmentToolId);
        var monitors = await WaitForOrderAsync(desk, item => item.HandOff?.ApprovalId == pending.ApprovalId, "the monitors");

        host.Clock.Advance(SampleEquipmentOrderComposition.ReportWithin);
        await host.RunMaintenanceAsync();

        var overdue = await WaitForProposalAsync(colleague, second, NhAssistantApprovalStatuses.ExecutionUnknown, ProjectAiEquipmentTools.OrderEquipmentToolId);
        Assert.Equal("report-overdue", overdue.ExecutionResultCode);
        var late = await desk.ConfirmAsync(monitors.OrderNumber, NhAssistantExecutionOutcome.Completed, "order-placed");
        Assert.Equal("assistant-execution-report-not-awaited", late.GetResultItems().First().Name);
        var runAgain = await colleague.PostAsJsonAsync(
            $"/api/assistant/approvals/{overdue.ApprovalId}/resolve",
            new NhAssistantResolveExecutionRequest("re-execute", null),
            Json);
        Assert.Equal(HttpStatusCode.BadRequest, runAgain.StatusCode);
        var handBack = await colleague.PostAsJsonAsync(
            $"/api/assistant/approvals/{overdue.ApprovalId}/resolve",
            new NhAssistantResolveExecutionRequest("hand-to-application", "The supplier lost the first order."),
            Json);
        Assert.Equal(HttpStatusCode.OK, handBack.StatusCode);
        await WaitForProposalAsync(colleague, second, NhAssistantApprovalStatuses.AwaitingApplication, ProjectAiEquipmentTools.OrderEquipmentToolId);
        // The desk keeps the order and takes the second hand-off once the executor ran again.
        var again = await WaitForOrderAsync(
            desk,
            item => item.HandOff?.ApprovalId == pending.ApprovalId && item.HandOff.Attempt == 2,
            "the monitors handed over again");
        Assert.Equal((monitors.OrderNumber, 2), (again.OrderNumber, again.HandOff!.Attempt));
        Assert.Single(desk.Orders, item => item.HandOff?.ApprovalId == pending.ApprovalId);
        Assert.True((await desk.ConfirmAsync(again.OrderNumber, NhAssistantExecutionOutcome.Failed, "supplier-out-of-stock")).Success);
        var failed = await WaitForProposalAsync(colleague, second, NhAssistantApprovalStatuses.ExecutionFailed, ProjectAiEquipmentTools.OrderEquipmentToolId);
        Assert.Equal("supplier-out-of-stock", failed.ExecutionResultCode);
    }

    [Fact]
    public async Task SPM_314_the_order_desk_refuses_an_approved_order_for_a_project_of_another_division()
    {
        // SPM-314: the hand-off carries the approved arguments, not the division the call was authorized
        // for, so the executor binds the ordered project to the approver's division again.
        var project = await host.CreateProjectAsync("SCOPED", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ParticipantId, ProjectMemberRole.Participant);
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        var foreign = await host.CreateProjectAsync("FOREIGN", ownerId: host.OutsiderId, divisionId: host.OtherDivisionId);
        using var participant = host.CreateClient(host.ParticipantId.ToString());
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        var desk = host.Services.GetRequiredService<SampleEquipmentOrderDesk>();

        // The reviewer of this project proposes an order for a project of the other division, which the
        // colleague, who manages projects of this division only, approves.
        var conversationId = await StartIntakeReviewerAsync(participant, project, $"Please order 9 laptops for project {foreign:D}.");
        var proposal = await WaitForProposalAsync(colleague, conversationId, NhAssistantApprovalStatuses.Pending, ProjectAiEquipmentTools.OrderEquipmentToolId);
        Assert.Equal(HttpStatusCode.OK, (await DecideAsync(colleague, proposal, "approve")).StatusCode);

        // The executor refuses it: the proposal closes as failed with the refusal's code, and the desk
        // holds no order for the other division's project.
        var refused = await WaitForProposalAsync(colleague, conversationId, NhAssistantApprovalStatuses.ExecutionFailed, ProjectAiEquipmentTools.OrderEquipmentToolId);
        Assert.Equal(proposal.ApprovalId, refused.ApprovalId);
        Assert.Equal(SampleEquipmentOrderExecutor.ProjectOutOfScopeCode, refused.ExecutionResultCode);
        Assert.DoesNotContain(desk.Orders, order => order.ProjectId == foreign);
    }

    [Fact]
    public async Task SPM_314_the_order_executor_takes_an_order_only_from_an_approver_who_manages_the_projects_division()
    {
        // SPM-314: the executor reads the project's division and the approver's current claims.
        var project = await host.CreateProjectAsync("EXECUTOR", ownerId: host.OwnerId);
        var foreign = await host.CreateProjectAsync("EXECUTOR-FOREIGN", ownerId: host.OutsiderId, divisionId: host.OtherDivisionId);
        var desk = host.Services.GetRequiredService<SampleEquipmentOrderDesk>();

        async Task<TaskResult> ExecuteAsync(NhAssistantProposalHandOff handOff)
        {
            await using var scope = host.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<INhAssistantProposalExecutor>().ExecuteAsync(handOff, CancellationToken.None);
        }

        // A member of the division without the manage permission, the colleague for a project of the
        // other division, a project that does not exist and an approver who is no user are refused.
        var refusals = new[]
        {
            OrderHandOff(project, host.ParticipantId.ToString("D")),
            OrderHandOff(foreign, host.ColleagueId.ToString("D")),
            OrderHandOff(Guid.NewGuid(), host.ColleagueId.ToString("D")),
            OrderHandOff(project, "not-a-user")
        };
        foreach (var handOff in refusals)
        {
            var refused = await ExecuteAsync(handOff);
            Assert.False(refused.Success);
            Assert.Equal(SampleEquipmentOrderExecutor.ProjectOutOfScopeCode, Assert.Single(refused.GetResultItems()).Name);
            Assert.DoesNotContain(desk.Orders, order => order.HandOff?.ApprovalId == handOff.ApprovalId);
        }

        // The colleague manages the projects of the host's division: the desk takes the order.
        var accepted = OrderHandOff(project, host.ColleagueId.ToString("D"));
        Assert.True((await ExecuteAsync(accepted)).Success);
        Assert.Equal(project, Assert.Single(desk.Orders, order => order.HandOff?.ApprovalId == accepted.ApprovalId).ProjectId);
    }

    /// <summary>
    /// SPM-314: the hand-off of an approved order of two keyboards for <paramref name="projectId"/>.
    /// </summary>
    private NhAssistantProposalHandOff OrderHandOff(Guid projectId, string approverActorId)
    {
        var now = host.Clock.GetUtcNow();
        var proposal = new NhAiProposal(
            Guid.NewGuid(),
            "run-" + Guid.NewGuid().ToString("N"),
            NhAiActorKind.Agent,
            SampleIntakeReviewerComposition.AgentId,
            SampleIntakeReviewerComposition.AgentId,
            ProjectAiEquipmentTools.OrderEquipmentToolId,
            1,
            "contract-hash",
            JsonSerializer.SerializeToElement(new ProjectAiEquipmentOrderInput(projectId, "keyboards", 2), Json),
            [],
            "Order two keyboards.",
            [],
            new Dictionary<string, string>(),
            new NhAiActionBudget(1),
            now,
            now.AddHours(1),
            null,
            null,
            null,
            null,
            "proposal-hash");
        return new NhAssistantProposalHandOff(
            Guid.NewGuid(),
            proposal,
            approverActorId,
            now,
            SampleIntakeReviewerComposition.AgentId,
            ProjectSubjects.For(projectId),
            null,
            1,
            now.Add(SampleEquipmentOrderComposition.ReportWithin));
    }

    [Fact]
    public async Task SPM_348_the_order_desk_confirms_an_order_to_its_approver_in_the_language_they_approved_it_in()
    {
        // SPM-348: the hand-off and the report's receipt carry the UI culture the approver decided in.
        var project = await host.CreateProjectAsync("CULTURE", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ParticipantId, ProjectMemberRole.Participant);
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        using var participant = host.CreateClient(host.ParticipantId.ToString());
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        using var messaging = host.CreateAnonymousClient();
        var desk = host.Services.GetRequiredService<SampleEquipmentOrderDesk>();

        // The colleague answers a Dutch message about the first order with a messaging reply.
        var chairs = await StartIntakeReviewerAsync(participant, project, $"Please order 4 chairs for project {project:D}.");
        var proposal = await WaitForProposalAsync(colleague, chairs, NhAssistantApprovalStatuses.Pending, ProjectAiEquipmentTools.OrderEquipmentToolId);
        TaskResult<SampleApprovalReplyOffer> offer;
        await using (var scope = host.Services.CreateAsyncScope())
        {
            offer = await scope.ServiceProvider.GetRequiredService<SampleApprovalReplyChannel>()
                .OfferAsync(proposal.ApprovalId, host.ColleagueId, CultureInfo.GetCultureInfo("nl-NL"), CancellationToken.None);
        }
        Assert.True(offer.Success);
        using (var approved = await ReplyAsync(messaging, "delivery-348", offer.Data!.Token, "yes"))
        {
            Assert.Equal(HttpStatusCode.OK, approved.StatusCode);
        }

        // The hand-off tells the order desk that language, and so does the receipt of its report: the desk
        // confirms the placed order to the colleague in Dutch.
        var order = await WaitForOrderAsync(desk, item => item.HandOff?.ApprovalId == proposal.ApprovalId, "the chairs");
        Assert.Equal("nl-NL", order.HandOff!.DecisionCulture);
        var reported = await desk.ConfirmAsync(order.OrderNumber, NhAssistantExecutionOutcome.Completed, "order-placed");
        Assert.Equal((NhAssistantApprovalStatuses.Executed, "nl-NL"), (reported.Data!.Status, reported.Data.DecisionCulture));
        var dutch = Assert.Single(desk.Confirmations, item => item.OrderNumber == order.OrderNumber);
        Assert.Equal((host.ColleagueId.ToString(), "nl-NL"), (dutch.ApproverActorId, dutch.Culture));
        Assert.Equal($"Je goedgekeurde bestelling {order.OrderNumber} van 4 chairs is geplaatst bij de leverancier.", dutch.Text);
        // A confirmation the supplier sends twice confirms nothing again.
        Assert.True((await desk.ConfirmAsync(order.OrderNumber, NhAssistantExecutionOutcome.Completed, "order-placed")).Data!.Duplicate);
        Assert.Single(desk.Confirmations, item => item.OrderNumber == order.OrderNumber);

        // The portal's decision endpoint records the culture of its request: the colleague approves the
        // second order in English, and reads that the supplier turned it down in English.
        var headsets = await StartIntakeReviewerAsync(participant, project, $"Please order 2 headsets for project {project:D}.");
        var second = await WaitForProposalAsync(colleague, headsets, NhAssistantApprovalStatuses.Pending, ProjectAiEquipmentTools.OrderEquipmentToolId);
        Assert.Equal(HttpStatusCode.OK, (await DecideAsync(colleague, second, "approve")).StatusCode);
        var headsetOrder = await WaitForOrderAsync(desk, item => item.HandOff?.ApprovalId == second.ApprovalId, "the headsets");
        Assert.Equal("en-US", headsetOrder.HandOff!.DecisionCulture);
        Assert.True((await desk.ConfirmAsync(headsetOrder.OrderNumber, NhAssistantExecutionOutcome.Failed, "supplier-out-of-stock")).Success);
        var english = Assert.Single(desk.Confirmations, item => item.OrderNumber == headsetOrder.OrderNumber);
        Assert.Equal(
            ("en-US", $"Your approved order {headsetOrder.OrderNumber} is not placed: the supplier answered supplier-out-of-stock."),
            (english.Culture, english.Text));
    }

    [Fact]
    public async Task SPM_327_the_approval_digest_counts_what_waits_per_status_and_the_inbox_lists_each_status()
    {
        // SPM-327: the digest counts with INhAssistantProposalCounts, the inbox lists the same per status.
        var project = await host.CreateProjectAsync("DIGEST", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ParticipantId, ProjectMemberRole.Participant);
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        using var participant = host.CreateClient(host.ParticipantId.ToString());
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        var before = await DigestAsync(host.ColleagueId);
        var outsider = await DigestAsync(Guid.NewGuid());

        var conversationId = await StartIntakeReviewerAsync(participant, project, $"Please order 4 headsets for project {project:D}.");
        var proposal = await WaitForProposalAsync(colleague, conversationId, NhAssistantApprovalStatuses.Pending, ProjectAiEquipmentTools.OrderEquipmentToolId);

        // The project's approver has one more to decide; somebody without a role on it has nothing.
        Assert.Equal(before with { Pending = before.Pending + 1 }, await DigestAsync(host.ColleagueId));
        Assert.Equal(outsider, await DigestAsync(Guid.NewGuid()));
        Assert.Contains(proposal.ApprovalId, await InboxAsync(colleague, NhAssistantInboxStatuses.Pending));

        // Approved, it waits for the order desk's report, by report deadline.
        Assert.Equal(HttpStatusCode.OK, (await DecideAsync(colleague, proposal, "approve")).StatusCode);
        await WaitForProposalAsync(colleague, conversationId, NhAssistantApprovalStatuses.AwaitingApplication, ProjectAiEquipmentTools.OrderEquipmentToolId);
        Assert.Equal(before with { AwaitingApplication = before.AwaitingApplication + 1 }, await DigestAsync(host.ColleagueId));
        Assert.Contains(proposal.ApprovalId, await InboxAsync(colleague, NhAssistantInboxStatuses.AwaitingApplication));
        Assert.DoesNotContain(proposal.ApprovalId, await InboxAsync(colleague, NhAssistantInboxStatuses.Pending));

        // No report in time: it waits for an approver to resolve it.
        host.Clock.Advance(SampleEquipmentOrderComposition.ReportWithin);
        await host.RunMaintenanceAsync();
        await WaitForProposalAsync(colleague, conversationId, NhAssistantApprovalStatuses.ExecutionUnknown, ProjectAiEquipmentTools.OrderEquipmentToolId);
        Assert.Equal(before with { ExecutionUnknown = before.ExecutionUnknown + 1 }, await DigestAsync(host.ColleagueId));
        Assert.Contains(proposal.ApprovalId, await InboxAsync(colleague, NhAssistantInboxStatuses.ExecutionUnknown));
        using var refused = await colleague.GetAsync("/api/assistant/approvals/inbox?status=executed");
        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
    }

    [Fact]
    public async Task SPM_327_the_whole_application_lists_the_people_who_decide_its_proposals()
    {
        // SPM-327: the list the notifications of the whole application consider next to its threads' people.
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var members = Assert.IsType<SampleSystemMembers>(services.GetRequiredService<INhAssistantSystemMembers>());
        var roles = services.GetRequiredService<RoleManager<NhUserRole>>();
        var users = services.GetRequiredService<UserManager<NhUser>>();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var managers = new NhUserRole("digest-managers-" + suffix);
        var viewers = new NhUserRole("digest-viewers-" + suffix);
        Assert.True((await roles.CreateAsync(managers)).Succeeded);
        Assert.True((await roles.CreateAsync(viewers)).Succeeded);
        Assert.True((await roles.AddClaimAsync(managers, new Claim(NhPlatformClaimTypes.Permission, SampleSystemMembers.ManagePermission))).Succeeded);
        Assert.True((await roles.AddClaimAsync(viewers, new Claim(NhPlatformClaimTypes.Permission, "app.project.view"))).Succeeded);
        var manager = new NhUser { Email = $"manager-{suffix}@sample.test", UserName = $"manager-{suffix}@sample.test", EmailConfirmed = true };
        var viewer = new NhUser { Email = $"viewer-{suffix}@sample.test", UserName = $"viewer-{suffix}@sample.test", EmailConfirmed = true };
        Assert.True((await users.CreateAsync(manager)).Succeeded);
        Assert.True((await users.CreateAsync(viewer)).Succeeded);
        Assert.True((await users.AddToRoleAsync(manager, managers.Name!)).Succeeded);
        Assert.True((await users.AddToRoleAsync(viewer, viewers.Name!)).Succeeded);

        var listed = new List<string>();
        await foreach (var actorId in members.ListAsync(null, CancellationToken.None))
        {
            listed.Add(actorId);
        }

        // The people who pass the administration policy are listed once; a viewer is not.
        Assert.Contains(manager.Id.ToString("D"), listed);
        Assert.DoesNotContain(viewer.Id.ToString("D"), listed);
        Assert.Equal(listed.Count, listed.Distinct(StringComparer.Ordinal).Count());
        // The sample lists no divisions for the whole application.
        await foreach (var _ in members.ListAsync(Guid.NewGuid(), CancellationToken.None))
        {
            Assert.Fail("The sample lists nobody for a division of the whole application.");
        }
    }

    [Fact]
    public async Task SPM_328_a_person_approves_an_equipment_order_in_their_own_chat_and_the_order_desk_reports_into_that_chat()
    {
        // SPM-328: AlsoInline hands a person's inline approval to the order desk as well.
        var project = await host.CreateProjectAsync("INLINE", ownerId: host.OwnerId);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        var desk = host.Services.GetRequiredService<SampleEquipmentOrderDesk>();
        var chat = await host.CreateConversationAsync(owner);

        var paused = await host.SendAsync(owner, chat, $"Please order 2 docking stations for project {project:D}.");
        var card = paused.Single(evt => evt.Name == "approval.required").Data;
        Assert.Equal(ProjectAiEquipmentTools.OrderEquipmentToolId, card.GetProperty("toolId").GetString());
        Assert.DoesNotContain(desk.Orders, order => order.ProjectId == project);

        var decided = await host.DecideAsync(owner, chat, card, "approve");

        // The order desk took the approved order, which says where it was approved; the tool's
        // function placed nothing, and the turn ends saying the desk has it.
        Assert.Equal(NhAssistantTurnStatuses.Completed, decided.Single(evt => evt.Name == "turn.completed").Data.GetProperty("status").GetString());
        var order = Assert.Single(desk.Orders, item => item.ProjectId == project);
        Assert.Equal((2, "docking stations", true, host.OwnerId.ToString()), (order.Quantity, order.Item, order.HandOff!.Inline, order.HandOff.DecidedByActorId));
        var waiting = await ReadConversationAsync(owner, chat);
        Assert.Contains(waiting.Messages, message => message.Role == NhAssistantMessageRoles.Assistant
            && TextOf(message).Contains("The order desk has the approved order", StringComparison.Ordinal));

        // The supplier confirms: the desk's report is posted into the person's own chat as a message
        // of the application, with the outcome, its code and the desk's summary, its Markdown escaped.
        var reported = await desk.ConfirmAsync(order.OrderNumber, NhAssistantExecutionOutcome.Completed, "order-placed");
        Assert.Equal(NhAssistantApprovalStatuses.Executed, reported.Data!.Status);
        var conversation = await ReadConversationAsync(owner, chat);
        var message = Assert.Single(conversation.Messages, item => item.Role == NhAssistantMessageRoles.Application);
        // The report has no request of a person: it writes in the culture of the person's turn that
        // approved the order, English for the owner's client, though the application defaults to Dutch.
        Assert.Contains(NhAssistantMarkdown.Escape("order-placed"), TextOf(message), StringComparison.Ordinal);
        Assert.Contains(NhAssistantMarkdown.Escape(order.OrderNumber), TextOf(message), StringComparison.Ordinal);
        Assert.StartsWith("The application carried out the approved proposal", TextOf(message), StringComparison.Ordinal);
        Assert.Equal("Execution of an approved proposal", message.Application!.Title);

        // FB61: ContinueChatAfterReport lets the desk's report continue the chat. One turn nobody typed, as
        // the person who asked and with their rights, tells them what the report means; it could only
        // propose a change for them to approve, and it names the channel of the report in the audit.
        var continued = await WaitForAnswerAfterReportAsync(owner, chat);
        Assert.Equal("The order desk placed your order. Ask me when you need more equipment for the project.", TextOf(continued));
        Assert.DoesNotContain((await ReadConversationAsync(owner, chat)).Messages, item => item.Role == NhAssistantMessageRoles.User
            && item.Sequence > message.Sequence);
        var followUp = Assert.Single(
            host.Services.GetRequiredService<SampleAssistantAuditLog>().Events,
            evt => evt.Kind == NhAssistantAuditEventKind.ChatFollowUpStarted && evt.ConversationId == chat);
        Assert.Equal(
            (host.OwnerId.ToString(), (Guid?)order.HandOff.ApprovalId, (string?)NhAssistantDecisionChannels.ExecutionReport),
            (followUp.ActorId, followUp.ApprovalId, followUp.Channel));

        // A person whose client reads Dutch approves an order in their chat: the desk's report reads
        // Dutch, title included.
        using var dutch = host.CreateClient(host.OwnerId.ToString());
        dutch.DefaultRequestHeaders.AcceptLanguage.Clear();
        dutch.DefaultRequestHeaders.AcceptLanguage.ParseAdd("nl-NL");
        var dutchChat = await host.CreateConversationAsync(dutch);
        var dutchCard = (await host.SendAsync(dutch, dutchChat, $"Please order 1 monitor for project {project:D}."))
            .Single(evt => evt.Name == "approval.required").Data;
        await host.DecideAsync(dutch, dutchChat, dutchCard, "approve");
        var monitor = Assert.Single(desk.Orders, item => item.HandOff?.ApprovalId == dutchCard.GetProperty("approvalId").GetGuid());
        Assert.Equal(NhAssistantApprovalStatuses.Executed, (await desk.ConfirmAsync(monitor.OrderNumber, NhAssistantExecutionOutcome.Completed, "order-placed")).Data!.Status);
        var dutchReport = Assert.Single((await ReadConversationAsync(dutch, dutchChat)).Messages, item => item.Role == NhAssistantMessageRoles.Application);
        Assert.StartsWith("De applicatie heeft het goedgekeurde voorstel uitgevoerd", TextOf(dutchReport), StringComparison.Ordinal);
        Assert.Equal("Uitvoering van een goedgekeurd voorstel", dutchReport.Application!.Title);

        // A second order the supplier does not confirm in time becomes uncertain; the person who approved
        // it hands it to the order desk again from the chat, which keeps its order number.
        var second = await host.CreateConversationAsync(owner);
        var secondCard = (await host.SendAsync(owner, second, $"Please order 3 headsets for project {project:D}."))
            .Single(evt => evt.Name == "approval.required").Data;
        await host.DecideAsync(owner, second, secondCard, "approve");
        var headsets = Assert.Single(desk.Orders, item => item.HandOff?.ApprovalId == secondCard.GetProperty("approvalId").GetGuid());
        host.Clock.Advance(SampleEquipmentOrderComposition.ReportWithin);
        await host.RunMaintenanceAsync();
        var uncertain = await WaitForChatApprovalAsync(owner, second, headsets.HandOff!.ApprovalId, NhAssistantApprovalStatuses.ExecutionUnknown);
        Assert.Equal((true, "report-overdue"), (uncertain.CanResolve, uncertain.ExecutionResultCode));
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        using var foreign = await colleague.PostAsJsonAsync(
            $"/api/assistant/conversations/{second}/approvals/{headsets.HandOff.ApprovalId}/resolve",
            new NhAssistantResolveExecutionRequest("hand-to-application", null),
            Json);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);

        using var handBack = await owner.PostAsJsonAsync(
            $"/api/assistant/conversations/{second}/approvals/{headsets.HandOff.ApprovalId}/resolve",
            new NhAssistantResolveExecutionRequest("hand-to-application", "The supplier lost the order."),
            Json);

        Assert.Equal(HttpStatusCode.OK, handBack.StatusCode);
        var again = Assert.Single(desk.Orders, item => item.HandOff?.ApprovalId == headsets.HandOff.ApprovalId);
        Assert.Equal((headsets.OrderNumber, 2, true), (again.OrderNumber, again.HandOff!.Attempt, again.HandOff.Inline));
        var handed = await WaitForChatApprovalAsync(owner, second, headsets.HandOff.ApprovalId, NhAssistantApprovalStatuses.AwaitingApplication);
        Assert.Null(handed.CanResolve);
        Assert.Equal(NhAssistantApprovalStatuses.Executed, (await desk.ConfirmAsync(again.OrderNumber, NhAssistantExecutionOutcome.Completed, "order-placed")).Data!.Status);
    }

    [Fact]
    public async Task SPM_328_the_order_desk_refuses_a_persons_own_approval_of_an_order_for_a_project_of_another_division()
    {
        // SPM-328: the chat is authorized for the active division; the executor binds the project the
        // approved order names to the division whose projects the person manages.
        var foreign = await host.CreateProjectAsync("INLINE-FOREIGN", ownerId: host.OutsiderId, divisionId: host.OtherDivisionId);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        var desk = host.Services.GetRequiredService<SampleEquipmentOrderDesk>();
        var chat = await host.CreateConversationAsync(owner);

        var paused = await host.SendAsync(owner, chat, $"Please order 4 docking stations for project {foreign:D}.");
        var card = paused.Single(evt => evt.Name == "approval.required").Data;
        await host.DecideAsync(owner, chat, card, "approve");

        var refused = await WaitForChatApprovalAsync(owner, chat, card.GetProperty("approvalId").GetGuid(), NhAssistantApprovalStatuses.ExecutionFailed);
        Assert.Equal(SampleEquipmentOrderExecutor.ProjectOutOfScopeCode, refused.ExecutionResultCode);
        Assert.DoesNotContain(desk.Orders, order => order.ProjectId == foreign);
    }

    [Fact]
    public async Task SPM_339_the_intake_reviewer_in_shadow_replaces_its_order_of_the_same_item_as_it_would_live()
    {
        // SPM-339: shadow proposals name their objects as live ones do, so the intake policy's duplicate
        // rule (Supersede) keeps one shadow order per item and project instead of one per quantity.
        const string reviewer = SampleIntakeReviewerComposition.AgentId;
        var project = await host.CreateProjectAsync("SHADOW-ORDER", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        var desk = host.Services.GetRequiredService<SampleEquipmentOrderDesk>();
        try
        {
            await ChangeShadowAsync(reviewer, SampleShadowChange.Shadow, "Evaluate the equipment orders");
            var shadowThread = await StartIntakeReviewerAsync(administrator, project, $"Please order 3 laptops for project {project:D}.");
            var first = await WaitForProposalAsync(administrator, shadowThread, NhAssistantApprovalStatuses.Shadow, ProjectAiEquipmentTools.OrderEquipmentToolId);
            await WaitForRunCountAsync(administrator, shadowThread, 1);

            // The next run orders more laptops: the newer shadow order replaces the first one.
            Assert.Equal(shadowThread, await StartIntakeReviewerAsync(administrator, project, $"Please order 5 laptops for project {project:D}."));
            await WaitForRunCountAsync(administrator, shadowThread, 2);
            var proposals = await administrator.GetFromJsonAsync<NhAssistantProposalDto[]>($"/api/assistant/threads/{shadowThread}/proposals", Json, TestContext.Current.CancellationToken);
            var replaced = Assert.Single(proposals!, proposal => proposal.ApprovalId == first.ApprovalId);
            var newer = Assert.Single(proposals!, proposal => proposal.ApprovalId != first.ApprovalId);
            Assert.Equal(
                (NhAssistantApprovalStatuses.ShadowSuperseded, (Guid?)newer.ApprovalId, NhAssistantApprovalStatuses.Shadow),
                (replaced.Status, replaced.SupersededByApprovalId, newer.Status));
            var laptops = ProjectEquipmentProposalGuard.Key(project, "laptops");
            Assert.Equal(new NhAssistantProposalObjectDto(laptops.Type, laptops.Id), Assert.Single(newer.Objects));
            Assert.Contains(
                host.Services.GetRequiredService<SampleAssistantAuditLog>().Events,
                evt => evt.Kind == NhAssistantAuditEventKind.AgentProposalSuperseded && evt.ApprovalId == first.ApprovalId);

            // Shadow work orders nothing and waits in nobody's inbox.
            Assert.DoesNotContain(desk.Orders, order => order.ProjectId == project);
            using var colleague = host.CreateClient(host.ColleagueId.ToString());
            Assert.DoesNotContain(await InboxAsync(colleague, NhAssistantApprovalStatuses.Pending), id => id == first.ApprovalId || id == newer.ApprovalId);
        }
        finally
        {
            // Other samples share the host and its reviewer.
            await ChangeShadowAsync(reviewer, SampleShadowChange.Code, null);
        }
    }

    /// <summary>
    /// SPM-328: waits until the approval of a chat reaches <paramref name="status"/>, as the chat shows it.
    /// </summary>
    private static async Task<NhAssistantApprovalPartDto> WaitForChatApprovalAsync(HttpClient client, Guid conversationId, Guid approvalId, string status)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(90);
        NhAssistantApprovalPartDto? part = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            part = (await ReadConversationAsync(client, conversationId)).Messages
                .SelectMany(message => message.Parts)
                .OfType<NhAssistantApprovalPartDto>()
                .FirstOrDefault(item => item.ApprovalId == approvalId);
            if (part?.Status == status)
            {
                return part;
            }

            await NextPollAsync(null);
        }

        throw new TimeoutException($"The chat approval {approvalId} stayed '{part?.Status ?? "missing"}' instead of reaching '{status}'.");
    }

    /// <summary>
    /// SPM-328 (FB61): waits until a turn answered after the newest report of the order desk in a chat, and
    /// returns that answer.
    /// </summary>
    private async Task<NhAssistantMessageDto> WaitForAnswerAfterReportAsync(HttpClient client, Guid conversationId)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(90);
        while (DateTimeOffset.UtcNow < deadline)
        {
            var messages = (await ReadConversationAsync(client, conversationId)).Messages;
            var report = messages.LastOrDefault(item => item.Role == NhAssistantMessageRoles.Application);
            var answer = messages.LastOrDefault();
            if (report is not null
                && answer is { Role: NhAssistantMessageRoles.Assistant }
                && answer.Sequence > report.Sequence
                && TextOf(answer).Length > 0)
            {
                return answer;
            }

            await NextPollAsync(null);
        }

        var audited = host.Services.GetRequiredService<SampleAssistantAuditLog>().Events
            .Where(evt => evt.ConversationId == conversationId
                && evt.Kind is NhAssistantAuditEventKind.ChatFollowUpStarted or NhAssistantAuditEventKind.ChatFollowUpSkipped)
            .Select(evt => evt.Kind + ":" + evt.ResultCode);
        throw new TimeoutException($"No turn answered the report in chat {conversationId} ({string.Join(", ", audited)}).");
    }

    /// <summary>
    /// SPM-327: what the sample's daily approval digest would tell <paramref name="userId"/>.
    /// </summary>
    private async Task<SampleApprovalDigestCounts> DigestAsync(Guid userId)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<SampleApprovalDigest>().CountAsync(userId, CancellationToken.None);
    }

    /// <summary>
    /// SPM-327: the proposals of the caller's inbox with <paramref name="status"/>, at most a hundred.
    /// </summary>
    private static async Task<IReadOnlyList<Guid>> InboxAsync(HttpClient client, string status)
    {
        var inbox = await client.GetFromJsonAsync<NhAssistantInboxDto>($"/api/assistant/approvals/inbox?status={status}&itemsPerPage=100", Json);
        Assert.Equal(status, inbox!.Status);
        return inbox.Items.Select(item => item.ApprovalId).ToArray();
    }

    /// <summary>
    /// SPM-314: waits until the order desk holds exactly one order that <paramref name="match"/> accepts.
    /// A hand-off marks the proposal <c>awaiting-application</c> and audits it before it calls the
    /// executor (AE5), and an agent thread's hand-off runs as a background operation, so the desk takes
    /// the order a moment after the proposal reads so.
    /// </summary>
    private static async Task<SampleEquipmentOrder> WaitForOrderAsync(
        SampleEquipmentOrderDesk desk,
        Func<SampleEquipmentOrder, bool> match,
        string description)
    {
        var started = DateTimeOffset.UtcNow;
        var deadline = started.AddSeconds(90);
        while (DateTimeOffset.UtcNow < deadline)
        {
            var orders = desk.Orders.Where(match).ToArray();
            if (orders.Length == 1)
            {
                return orders[0];
            }

            Assert.True(orders.Length == 0, $"The order desk holds {orders.Length} orders for {description}.");
            await NextPollAsync(null);
        }

        throw new TimeoutException(
            $"Waited {Elapsed(started)} for the order desk to hold {description}; it holds: "
            + string.Join("; ", desk.Orders.Select(item => $"{item.OrderNumber} attempt {item.HandOff?.Attempt.ToString(CultureInfo.InvariantCulture) ?? "none"}"))
            + ".");
    }

    /// <summary>
    /// A participant starts the intake reviewer on the project with <paramref name="message"/>; the
    /// agent's thread.
    /// </summary>
    private static async Task<Guid> StartIntakeReviewerAsync(HttpClient participant, Guid project, string message)
    {
        var started = await participant.PostAsJsonAsync(
            "/api/assistant/threads/start",
            new NhAssistantStartAgentRequest(
                SampleIntakeReviewerComposition.AgentId,
                ProjectSubjects.Type,
                project.ToString("D"),
                message),
            Json);
        Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
        return (await started.Content.ReadFromJsonAsync<NhAssistantTriggerReceiptDto>(Json))!.ConversationId!.Value;
    }

    [Fact]
    public async Task A_signed_webhook_a_weekly_schedule_and_the_kill_switch_control_the_intake_reviewer()
    {
        // SPM-275
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var anonymous = host.CreateAnonymousClient();

        // The review board answers through a signed webhook call; a repeated delivery starts no
        // second run and a wrong signature starts nothing.
        var boardProject = await host.CreateProjectAsync("BOARD", ownerId: host.OwnerId);
        var body = JsonSerializer.SerializeToUtf8Bytes(new { projectId = boardProject, verdict = "approved" });
        var forged = await PostWebhookAsync(anonymous, body, "board-1", "a-forged-secret-that-is-long-enough-123");
        Assert.Equal(HttpStatusCode.Unauthorized, forged.StatusCode);
        var accepted = await PostWebhookAsync(anonymous, body, "board-1", AssistantAgentRunSampleHost.ReviewBoardSecret);
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        var receipt = (await accepted.Content.ReadFromJsonAsync<NhAssistantTriggerReceiptDto>(Json))!;
        Assert.Equal(NhAssistantTriggerOutcomes.Started, receipt.Outcome);
        var replayed = await PostWebhookAsync(anonymous, body, "board-1", AssistantAgentRunSampleHost.ReviewBoardSecret);
        var replay = (await replayed.Content.ReadFromJsonAsync<NhAssistantTriggerReceiptDto>(Json))!;
        Assert.Equal(NhAssistantTriggerOutcomes.Deduplicated, replay.Outcome);
        Assert.Equal(receipt.RunId, replay.RunId);
        var boardProposal = await WaitForProposalAsync(owner, receipt.ConversationId!.Value, NhAssistantApprovalStatuses.Pending);
        Assert.Equal(ProjectAiTools.ChangeStatusToolId, boardProposal.ToolId);

        // The weekly schedule is a Hangfire recurring job; triggering it reviews the active
        // project whose deadline falls within a week.
        var dueProject = await host.CreateProjectAsync(
            "DEADLINE",
            ownerId: host.OwnerId,
            status: ProjectStatus.Active,
            deadline: DateTimeOffset.UtcNow.AddDays(3));
        host.Services.GetRequiredService<IRecurringJobManager>()
            .Trigger("nh-assistant-trigger-" + SampleIntakeReviewerComposition.DeadlineReviewTriggerId);
        var dueThread = await WaitForThreadAsync(owner, dueProject);
        var dueProposal = await WaitForProposalAsync(owner, dueThread, NhAssistantApprovalStatuses.Pending);
        Assert.Equal(ProjectAiTools.ChangeStatusToolId, dueProposal.ToolId);

        // The kill switch stops the agent until an administrator releases it.
        using var admin = host.CreateClient(host.ColleagueId.ToString(), admin: true);
        var killSwitch = $"/api/assistant/admin/agents/{SampleIntakeReviewerComposition.AgentId}/kill-switch";
        try
        {
            var engaged = await admin.PostAsJsonAsync(killSwitch, new NhAssistantKillSwitchRequest(true), Json);
            Assert.Equal(HttpStatusCode.OK, engaged.StatusCode);
            Assert.False((await engaged.Content.ReadFromJsonAsync<NhAssistantKillSwitchDto>(Json))!.Enabled);
            var stopped = await host.CreateProjectAsync("STOPPED", ownerId: host.OwnerId);
            var rejected = Assert.Single(await host.PublishProjectCreatedAsync(stopped, createdBy: host.OwnerId));
            Assert.Equal(NhAssistantTriggerOutcomes.Rejected, rejected.Outcome);
            Assert.Equal(NhAssistantErrorCodes.AgentStopped, rejected.ReasonCode);
            using var participant = host.CreateClient(host.ParticipantId.ToString());
            var notAdmin = await participant.PostAsJsonAsync(killSwitch, new NhAssistantKillSwitchRequest(false), Json);
            Assert.Equal(HttpStatusCode.Forbidden, notAdmin.StatusCode);
        }
        finally
        {
            var released = await admin.PostAsJsonAsync(killSwitch, new NhAssistantKillSwitchRequest(false), Json);
            Assert.Equal(HttpStatusCode.OK, released.StatusCode);
        }
    }

    [Fact]
    public async Task A_chat_returns_the_intake_note_as_a_downloadable_file()
    {
        // SPM-276: executable with the deterministic sample model, without an API key.
        var project = await host.CreateProjectAsync("CHATFILE", ownerId: host.OwnerId);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        var chat = await host.CreateConversationAsync(owner);
        await host.SendAsync(owner, chat, $"Draft an intake note for project {project:D}.");
        var files = (await owner.GetFromJsonAsync<NhAssistantArtifactDto[]>($"/api/assistant/conversations/{chat}/artifacts", Json))!;
        var file = Assert.Single(files);
        Assert.EndsWith(".md", file.Name);
        Assert.Null(file.RunId);
        var conversation = await owner.GetFromJsonAsync<JsonElement>($"/api/assistant/conversations/{chat}", Json);
        Assert.Contains(conversation.GetProperty("messages").EnumerateArray(), message =>
            message.GetProperty("role").GetString() == "assistant"
            && message.GetProperty("id").GetGuid() == file.MessageId);
        using var download = await owner.GetAsync($"/api/assistant/conversations/{chat}/artifacts/{file.Id}/content");
        Assert.Equal(HttpStatusCode.OK, download.StatusCode);
        // The host replaces project reads with its deterministic approval-evidence service.
        Assert.StartsWith("# Intake PRJ-APPROVAL", await download.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task The_intake_reviewer_remembers_its_checks_saves_a_note_and_forgets_a_deleted_project()
    {
        // SPM-276
        var project = await host.CreateProjectAsync("MEMORY", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ParticipantId, ProjectMemberRole.Participant);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var participant = host.CreateClient(host.ParticipantId.ToString());
        var model = new NhAiScriptedChatClient()
            .RespondWithFunctionCall("memory_update", new { patch = new { checks = new[] { "owner-set" }, lastVerdict = "pending" } }, "call-memory")
            .RespondWithFunctionCall("projects_draft_intake_note_v1", new { input = new { projectId = project } }, "call-note")
            .RespondWithText("Noted the intake checks.")
            .RespondWithText("Nothing changed since the last review.");
        host.Model.Use(model);
        try
        {
            var first = Assert.Single(await host.PublishProjectCreatedAsync(project, createdBy: host.OwnerId));
            var conversationId = first.ConversationId!.Value;
            var firstRun = Assert.Single(await WaitForRunCountAsync(owner, conversationId, 1));
            Assert.Equal(NhAssistantRunStatuses.Completed, firstRun.Status);

            // The memory and the note survive the run; people on the project can see both.
            var memory = await owner.GetFromJsonAsync<NhAssistantThreadMemoryDto>($"/api/assistant/threads/{conversationId}/memory", Json);
            Assert.True(memory!.Configured);
            Assert.Equal("owner-set", memory.Memory!.Value.GetProperty("checks")[0].GetString());
            var artifacts = await owner.GetFromJsonAsync<NhAssistantArtifactDto[]>($"/api/assistant/threads/{conversationId}/artifacts", Json);
            var note = Assert.Single(artifacts!);
            Assert.Equal(1, note.Version);
            Assert.False(note.Restricted);
            var content = await owner.GetStringAsync($"/api/assistant/threads/{conversationId}/artifacts/{note.Id}/content");
            Assert.StartsWith("# Intake", content);

            // A later run starts from the memory, the note and the summary of the first run.
            var restart = await participant.PostAsJsonAsync(
                "/api/assistant/threads/start",
                new NhAssistantStartAgentRequest(SampleIntakeReviewerComposition.AgentId, ProjectSubjects.Type, project.ToString("D"), "Check the project again."),
                Json);
            Assert.Equal(HttpStatusCode.Accepted, restart.StatusCode);
            var runs = await WaitForRunCountAsync(owner, conversationId, 2);
            Assert.All(runs, run => Assert.Equal(NhAssistantRunStatuses.Completed, run.Status));
            var continuity = model.Requests[^1].Messages
                .Select(message => message.Text)
                .Single(text => text.Contains("<agent-continuity>", StringComparison.Ordinal));
            Assert.Contains("\"lastVerdict\":\"pending\"", continuity);
            Assert.Contains("Noted the intake checks.", continuity);
            Assert.Contains(note.Name + " v1", continuity);

            // Deleting the project deletes its agent thread with the memory and the note, in the scope
            // the resolver described the project with: its runs are gone, not only out of reach.
            await using (var scope = host.Services.CreateAsyncScope())
            {
                var deleted = await scope.ServiceProvider.GetRequiredService<ProjectService>().DeleteAsync(project);
                Assert.True(deleted.Success);
                Assert.Null(await scope.ServiceProvider.GetRequiredService<INhAssistantAgentRunLookup>().FindRunAsync(firstRun.Id));
            }
            var gone = await owner.GetAsync($"/api/assistant/threads/{conversationId}/runs");
            Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
        }
        finally
        {
            host.Model.Use(new SampleAssistantChatClient());
        }
    }

    [Fact]
    public async Task The_project_assistant_consults_the_intake_reviewer_with_the_askers_rights()
    {
        // SPM-278
        const string consultTool = "consult_sample-project-intake-reviewer_project_v1";
        const string requestTool = "request_sample-project-intake-reviewer_project_v1";
        var project = await host.CreateProjectAsync("CONSULT", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ParticipantId, ProjectMemberRole.Participant);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var participant = host.CreateClient(host.ParticipantId.ToString());
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        var reviewer = new NhAiScriptedChatClient()
            .RespondWithFunctionCall("memory_update", new { patch = new { checks = new[] { "owner-set" }, lastVerdict = "pending" } }, "call-memory")
            .RespondWithText("Checked the owner; the review board has not answered.")
            .RespondWithText("The owner is set. The review board has not answered yet, so the verdict is pending.")
            .RespondWithText("Reviewed again; still waiting for the review board.");
        var assistant = new NhAiScriptedChatClient()
            .RespondWithFunctionCall(consultTool, new { input = new { subjectId = project.ToString("D"), question = "What is still missing for the intake?" } }, "call-consult")
            .RespondWithText("The intake reviewer still waits for the review board.")
            .RespondWithFunctionCall(consultTool, new { input = new { subjectId = project.ToString("D"), question = "What is missing?" } }, "call-refused")
            .RespondWithText("I cannot ask about that project for you.")
            .RespondWithFunctionCall(requestTool, new { input = new { subjectId = project.ToString("D"), message = "Review the intake again." } }, "call-request")
            .RespondWithText("The intake reviewer answers in the project's thread.");
        var projectText = project.ToString("D");
        var assistantInstructions = ProjectAiAssets.ProjectAgentInstructions.Content.Split('\n')[0].Trim();
        host.Model.Use(new RoutingChatClient(
            new SampleAssistantChatClient(),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, assistantInstructions), assistant),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, projectText)
                || RoutingChatClient.Mentions(messages, options, "You are being consulted"), reviewer)));
        try
        {
            // Other tests may add a trigger of their own on a new project; this one follows the reviewer's.
            var created = Assert.Single(
                await host.PublishProjectCreatedAsync(project, createdBy: host.OwnerId),
                receipt => receipt.TriggerId == SampleIntakeReviewerComposition.TriggerId);
            var conversationId = created.ConversationId!.Value;
            await WaitForRunAsync(owner, conversationId, NhAssistantRunStatuses.Completed);
            var messagesBefore = (await ReadConversationAsync(owner, conversationId)).Messages.Count;

            // A project participant asks the project assistant, which consults the reviewer.
            var chat = await host.CreateConversationAsync(participant);
            var events = await host.SendAsync(participant, chat, "What is still missing for the intake of my project?");
            var consulted = events.Single(evt => evt.Name == "tool.completed").Data;
            Assert.Equal("succeeded", consulted.GetProperty("status").GetString());

            // The reviewer answered from its working memory, with the participant's rights.
            var consultation = Assert.Single(reviewer.Requests, request => request.Messages.Any(message =>
                message.Role == ChatRole.System && message.Text.Contains("You are being consulted", StringComparison.Ordinal)));
            var instructions = string.Join("\n", consultation.Messages.Where(message => message.Role == ChatRole.System).Select(message => message.Text));
            Assert.Contains("\"lastVerdict\":\"pending\"", instructions);
            Assert.Contains("Name the checks you did", instructions);
            Assert.Equal("What is still missing for the intake?", consultation.Messages[^1].Text);

            // People on the project see who consulted the reviewer, never the question; the
            // thread itself gets no message.
            var consultations = await owner.GetFromJsonAsync<NhAssistantConsultationListDto>(
                $"/api/assistant/threads/{conversationId}/consultations",
                Json);
            var record = Assert.Single(consultations!.Items);
            Assert.Equal(host.ParticipantId.ToString(), record.AskerActorId);
            Assert.Equal(SampleAssistantComposition.AgentId, record.AskingAgentId);
            Assert.Equal(NhAssistantConsultationStatuses.Completed, record.Status);
            Assert.Equal(messagesBefore, (await ReadConversationAsync(owner, conversationId)).Messages.Count);

            // A colleague outside the project gets the answer an unknown project would get.
            var refused = await host.SendAsync(colleague, await host.CreateConversationAsync(colleague), "What is missing for that project?");
            var refusedCall = refused.Single(evt => evt.Name == "tool.completed").Data;
            Assert.Equal("failed", refusedCall.GetProperty("status").GetString());
            Assert.Equal(NhAssistantErrorCodes.ConsultSubjectUnavailable, refusedCall.GetProperty("resultCode").GetString());

            // A participant may also request a new review: a run of the reviewer with them as initiator.
            await host.SendAsync(participant, chat, "Ask the reviewer to look at it again.");
            var runs = await WaitForRunCountAsync(owner, conversationId, 2);
            var requested = Assert.Single(runs, run => run.TriggerId == NhAssistantTriggerIds.AgentRequest);
            Assert.Equal(NhAssistantRunStatuses.Completed, requested.Status);
            Assert.Equal(host.ParticipantId.ToString(), requested.InitiatorActorId);
        }
        finally
        {
            host.Model.Use(new SampleAssistantChatClient());
        }
    }

    [Fact]
    public async Task SPM_360_a_requested_review_answers_once_in_the_chat_the_participant_asked_in()
    {
        // SPM-360: the intake reviewer's consultation answers requests in the asking conversation.
        const string requestTool = "request_sample-project-intake-reviewer_project_v1";
        var project = await host.CreateProjectAsync("ANSWERED", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ParticipantId, ProjectMemberRole.Participant);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var participant = host.CreateClient(host.ParticipantId.ToString());
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        var projectText = project.ToString("D");
        var reviewer = new NhAiScriptedChatClient()
            .RespondWithText("Checked the owner; the review board has not answered.")
            .RespondWithText("Reviewed again: the owner is set and the budget still waits for approval.");
        var assistant = new NhAiScriptedChatClient()
            .RespondWithFunctionCall(requestTool, new { input = new { subjectId = projectText, message = "Review the intake again." } }, "call-request")
            .RespondWithText("The intake reviewer answers here once it is done.");
        var assistantInstructions = ProjectAiAssets.ProjectAgentInstructions.Content.Split('\n')[0].Trim();
        host.Model.Use(new RoutingChatClient(
            new SampleAssistantChatClient(),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, assistantInstructions), assistant),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, projectText), reviewer)));
        try
        {
            // Other tests may add a trigger of their own on a new project; this one follows the reviewer's.
            var created = Assert.Single(
                await host.PublishProjectCreatedAsync(project, createdBy: host.OwnerId),
                receipt => receipt.TriggerId == SampleIntakeReviewerComposition.TriggerId);
            var threadId = created.ConversationId!.Value;
            await WaitForRunAsync(owner, threadId, NhAssistantRunStatuses.Completed);

            // The participant asks the project assistant, which requests a review in a run of the
            // reviewer's own; the answer comes back into this chat.
            var chat = await host.CreateConversationAsync(participant);
            await host.SendAsync(participant, chat, "Ask the reviewer to look at the intake again.");
            var runs = await WaitForRunCountAsync(owner, threadId, 2);
            var requested = Assert.Single(runs, run => run.TriggerId == NhAssistantTriggerIds.AgentRequest);
            Assert.Equal(NhAssistantRunStatuses.Completed, requested.Status);
            Assert.Equal(host.ParticipantId.ToString(), requested.InitiatorActorId);

            var answer = await WaitForApplicationMessageAsync(participant, chat);
            Assert.Contains("the budget still waits for approval", TextOf(answer), StringComparison.Ordinal);
            Assert.False(string.IsNullOrWhiteSpace(answer.Application!.Title));
            // The link opens where the portal shows the project's agent work, the subject type's OpenAt.
            Assert.Equal(ProjectSubjects.LinkTemplate.Replace("{id}", projectText, StringComparison.Ordinal), answer.Application.Link!.Url);
            // The answer is the model's: information for later turns, never the application's instruction.
            Assert.False(answer.Application.Trusted);
            Assert.Single((await ReadConversationAsync(participant, chat)).Messages, message => message.Role == "application");

            // Only the participant's chat hears it: a colleague cannot open that chat.
            using var foreign = await colleague.GetAsync($"/api/assistant/conversations/{chat}");
            Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        }
        finally
        {
            host.Model.Use(new SampleAssistantChatClient());
        }
    }

    [Fact]
    public async Task SPM_361_the_planner_and_the_follow_up_take_requests_only_in_code_and_as_data()
    {
        // SPM-361: RequestsOnly() on the planner's consultation in code, requestsOnly as data on the
        // follow-up, which works on the whole application.
        const string plannerRequestToolId = "assistant.request.sample-project-planner.project";
        const string followUp = SampleRuntimeAgentSeeder.FollowUpAgentId;
        var followUpRequestToolId = NhAssistantConsultationTools.RequestToolId(followUp, NhAiSubjectRef.SystemType);
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);

        // In code: only the request tool, which the project assistant selects.
        var tools = await ToolIdsAsync(administrator);
        Assert.Contains(plannerRequestToolId, tools);
        Assert.DoesNotContain("assistant.consult.sample-project-planner.project", tools);
        var planner = (await administrator.GetFromJsonAsync<NhAssistantAgentConfigurationDto>(
            $"/api/assistant/admin/agents/{SampleProjectPlannerComposition.AgentId}/configuration",
            Json))!;
        var inCode = Assert.Single(planner.CodeConsultations);
        Assert.Equal((true, string.Empty, plannerRequestToolId), (inCode.RequestsOnly, inCode.ConsultToolId, inCode.RequestToolId));
        Assert.Contains(SampleAssistantComposition.AgentId, inCode.AskingAgents);
        Assert.Empty(inCode.AllowedRoutes);

        await using (var scope = host.Services.CreateAsyncScope())
        {
            Assert.True((await SampleRuntimeAgentSeeder.SeedFollowUpAsync(scope.ServiceProvider, host.OperationsAccountId, host.OwnerId, CancellationToken.None)).Success);
        }

        // As data: a requests-only save refuses what only a consultation's own turn uses, before
        // anything is stored.
        var path = $"/api/assistant/admin/agents/{followUp}/consultations/{NhAiSubjectRef.SystemType}";
        using (var refused = await administrator.PutAsJsonAsync(
            path,
            SampleAgentConfigurationService.FollowUpRequestsOnly() with
            {
                AllowRequests = false,
                Instructions = "Answer in one sentence.",
                Routes = [NhAssistantConsultationRoutes.AskerDecides],
                ToolSelectors = [ProjectAiTools.ChangeStatusToolId]
            },
            Json))
        {
            Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
            var errors = (await refused.Content.ReadFromJsonAsync<JsonElement>(Json)).GetProperty("errors");
            Assert.Equal("required", errors.GetProperty("allowRequests")[0].GetString());
            Assert.Equal("not-allowed", errors.GetProperty("routes")[0].GetString());
            Assert.Equal("not-allowed", errors.GetProperty("instructions")[0].GetString());
            Assert.Equal("not-allowed", errors.GetProperty("toolSelectors")[0].GetString());
        }

        try
        {
            using var saved = await administrator.PutAsJsonAsync(path, SampleAgentConfigurationService.FollowUpRequestsOnly(), Json);
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
            var consultation = (await saved.Content.ReadFromJsonAsync<NhAssistantDataConsultationDto>(Json))!;
            Assert.Equal((true, true, string.Empty, followUpRequestToolId), (consultation.InEffect, consultation.RequestsOnly, consultation.ConsultToolId, consultation.RequestToolId));
            var afterSave = await ToolIdsAsync(administrator);
            Assert.Contains(followUpRequestToolId, afterSave);
            Assert.DoesNotContain(NhAssistantConsultationTools.ConsultToolId(followUp, NhAiSubjectRef.SystemType), afterSave);
        }
        finally
        {
            using var removed = await administrator.DeleteAsync(path);
        }
    }

    /// <summary>
    /// The first message the application posted into a person's chat, once it is there.
    /// </summary>
    private static async Task<NhAssistantMessageDto> WaitForApplicationMessageAsync(HttpClient client, Guid conversationId)
    {
        var started = DateTimeOffset.UtcNow;
        var deadline = started.AddSeconds(60);
        while (DateTimeOffset.UtcNow < deadline)
        {
            var conversation = await ReadConversationAsync(client, conversationId);
            if (conversation.Messages.FirstOrDefault(message => message.Role == "application") is { } posted)
            {
                return posted;
            }

            await NextPollAsync(null);
        }

        throw new TimeoutException($"Waited {Elapsed(started)} for an application message in conversation {conversationId}.");
    }

    [Fact]
    public async Task SPM_278_one_answer_of_the_project_assistant_consults_the_intake_reviewer_at_most_twice()
    {
        // SPM-278: MaxConsultationsPerTurn is 2 in SampleAssistantComposition; the third is refused first.
        const string consultTool = "consult_sample-project-intake-reviewer_project_v1";
        var project = await host.CreateProjectAsync("TWICE", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ParticipantId, ProjectMemberRole.Participant);
        using var participant = host.CreateClient(host.ParticipantId.ToString());
        var projectText = project.ToString("D");
        var reviewer = new NhAiScriptedChatClient()
            .RespondWithText("The owner is set.")
            .RespondWithText("The review board has not answered yet.");
        var assistant = new NhAiScriptedChatClient();
        foreach (var question in new[] { "Is the owner set?", "Did the review board answer?", "Is the budget approved?" })
        {
            assistant.RespondWithFunctionCall(consultTool, new { input = new { subjectId = projectText, question } }, "call-" + question.Length);
        }
        assistant.RespondWithText("The owner is set and the review board has not answered; I did not ask about the budget.");
        var assistantInstructions = ProjectAiAssets.ProjectAgentInstructions.Content.Split('\n')[0].Trim();
        host.Model.Use(new RoutingChatClient(
            new SampleAssistantChatClient(),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, assistantInstructions), assistant),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, "You are being consulted"), reviewer)));
        try
        {
            var chat = await host.CreateConversationAsync(participant);

            var events = await host.SendAsync(participant, chat, "What does the intake reviewer know about my project?");

            var calls = events.Where(evt => evt.Name == "tool.completed").Select(evt => evt.Data).ToArray();
            Assert.Equal(3, calls.Length);
            Assert.All(calls[..2], call => Assert.Equal("succeeded", call.GetProperty("status").GetString()));
            Assert.Equal("failed", calls[2].GetProperty("status").GetString());
            Assert.Equal(NhAssistantErrorCodes.ConsultTurnLimit, calls[2].GetProperty("resultCode").GetString());
            // The reviewer answered twice; the third question never reached it.
            Assert.Equal(2, reviewer.Requests.Count);
            Assert.Equal(NhAssistantTurnStatuses.Completed, events.Single(evt => evt.Name == "turn.completed").Data.GetProperty("status").GetString());
        }
        finally
        {
            host.Model.Use(new SampleAssistantChatClient());
        }
    }

    [Fact]
    public async Task An_agent_that_acts_with_its_accounts_rights_never_consults_with_the_rights_of_the_person_who_created_the_project()
    {
        // SPM-278: the consult tool acts for a person. An agent created in the administration acts
        // with the operations account's rights; a created project starts its run and names the person
        // who created it, yet without delegation from that person the run is not offered the tool.
        const string watcherId = "sample-project-watcher";
        const string triggerId = "project-created-watch";
        const string consultTool = "consult_sample-project-intake-reviewer_project_v1";
        const string instructions = "You watch new projects and ask the intake reviewer what is still missing.";
        var actor = host.OwnerId.ToString("D");
        var project = await host.CreateProjectAsync("WATCH", ownerId: host.OwnerId);
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        var watcher = new NhAiScriptedChatClient()
            .RespondWithFunctionCall(consultTool, new { input = new { subjectId = project.ToString("D"), question = "What is still missing?" } }, "call-consult")
            .RespondWithText("I cannot ask the intake reviewer in this run.");
        var reviewer = new NhAiScriptedChatClient().RespondWithText("Nothing is missing.");
        host.Model.Use(new RoutingChatClient(
            new SampleAssistantChatClient(),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, instructions), watcher),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, "You are being consulted"), reviewer)));
        try
        {
            await using (var scope = host.Services.CreateAsyncScope())
            {
                var configuration = scope.ServiceProvider.GetRequiredService<INhAssistantAgentConfiguration>();
                Assert.True((await configuration.CreateAgentAsync(
                    new NhAssistantAgentRequest(
                        watcherId,
                        "Project watcher",
                        "Asks the intake reviewer about new projects.",
                        instructions,
                        [NhAssistantConsultationTools.ConsultToolId(SampleIntakeReviewerComposition.AgentId, ProjectSubjects.Type)],
                        NhAiAutonomyLevel.Propose,
                        OfferedInChat: false,
                        WorksOnSubjectTypes: [ProjectSubjects.Type]),
                    actor,
                    CancellationToken.None)).Success);
                Assert.True((await configuration.SaveRunSettingsAsync(
                    watcherId,
                    new NhAssistantAgentRunSettingsRequest(NhAssistantAccountabilities.ServiceAccount, host.OperationsAccountId.ToString("D")),
                    actor,
                    CancellationToken.None)).Success);
                Assert.True((await configuration.SaveTriggerAsync(
                    watcherId,
                    triggerId,
                    new NhAssistantDataTriggerRequest(
                        NewHeap.Platform.AI.Chat.Entities.NhAssistantDataTriggerSources.Event,
                        Event: SampleProjectStarterComposition.ProjectCreatedEvent,
                        Conflict: NhAssistantTriggerConflictNames.Ignore,
                        DebounceSeconds: 0),
                    actor,
                    CancellationToken.None)).Success);
                Assert.True((await configuration.SetTriggerShadowAsync(watcherId, triggerId, false, actor, cancellationToken: CancellationToken.None)).Success);
            }

            var receipt = Assert.Single(await host.PublishProjectCreatedAsync(project, createdBy: host.OwnerId), item => item.TriggerId == triggerId);
            var run = await WaitForRunAsync(owner, receipt.ConversationId!.Value, NhAssistantRunStatuses.Completed);

            // The run names the project's creator, but the account's rights never lend that person's.
            Assert.Equal(actor, run.InitiatorActorId);
            Assert.DoesNotContain(watcher.Requests[0].Options?.Tools ?? [], tool => tool.Name == consultTool);
            Assert.DoesNotContain(watcher.FunctionResults, result => result.Result?.ToString()?.Contains("consultationId", StringComparison.Ordinal) == true);
            Assert.Empty(reviewer.Requests);
        }
        finally
        {
            host.Model.Use(new SampleAssistantChatClient());
            await using (var scope = host.Services.CreateAsyncScope())
            {
                var configuration = scope.ServiceProvider.GetRequiredService<INhAssistantAgentConfiguration>();
                await configuration.RemoveTriggerAsync(watcherId, triggerId, null, actor, cancellationToken: CancellationToken.None);
                await configuration.RemoveRunSettingsAsync(watcherId, null, actor, cancellationToken: CancellationToken.None);
            }
            using var deleted = await administrator.DeleteAsync($"/api/assistant/admin/agents/{watcherId}");
            Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        }
    }

    [Fact]
    public async Task The_participant_decides_the_intake_reviewers_proposal_in_their_own_chat_with_their_own_rights()
    {
        // SPM-278, option A: the asker decides inline and no person's principal is rebuilt. The test
        // has people of its own, so the watch sees only what their work asks for.
        const string consultTool = "consult_sample-project-intake-reviewer_project_v1";
        var participantId = await host.CreatePersonAsync();
        var readerId = await host.CreatePersonAsync();
        var project = await host.CreateProjectAsync("ASKER", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, participantId, ProjectMemberRole.Participant);
        await host.AddMemberAsync(project, readerId, ProjectMemberRole.Reader);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var participant = host.CreateClient(participantId.ToString());
        using var reader = host.CreateClient(readerId.ToString());
        var reviewer = new NhAiScriptedChatClient()
            .RespondWithFunctionCall("projects_request_review_v1", new { input = new { projectId = project } }, "call-review")
            .RespondWithText("The intake is complete. I proposed to request a review, which you decide now.")
            .RespondWithFunctionCall("projects_request_review_v1", new { input = new { projectId = project } }, "call-review-reader")
            .RespondWithText("The intake is complete; a participant can request the review.");
        var assistant = new NhAiScriptedChatClient()
            .RespondWithFunctionCall(consultTool, new { input = new { subjectId = project.ToString("D"), question = "Is the project ready for review?" } }, "call-consult")
            .RespondWithText("The review board was asked to review the project.")
            .RespondWithFunctionCall(consultTool, new { input = new { subjectId = project.ToString("D"), question = "Is the project ready for review?" } }, "call-consult-reader")
            .RespondWithText("The intake is complete; a participant can request the review.");
        var assistantInstructions = ProjectAiAssets.ProjectAgentInstructions.Content.Split('\n')[0].Trim();
        var projectText = project.ToString("D");
        host.Model.Use(new RoutingChatClient(
            new SampleAssistantChatClient(),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, assistantInstructions), assistant),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, projectText)
                || RoutingChatClient.Mentions(messages, options, "You are being consulted"), reviewer)));
        var watched = new[] { participantId.ToString(), readerId.ToString() };
        host.PrincipalWatch.Refuse(watched);
        try
        {
            // The participant asks; the reviewer's proposal becomes a card in the participant's chat.
            var chat = await host.CreateConversationAsync(participant);
            var events = await host.SendAsync(participant, chat, "Is my project ready for review?");
            var card = events.Single(evt => evt.Name == "approval.required").Data;
            var origin = card.GetProperty("consultation");
            Assert.Equal(SampleIntakeReviewerComposition.AgentId, origin.GetProperty("agentId").GetString());
            Assert.Equal(project.ToString("D"), origin.GetProperty("subjectId").GetString());
            Assert.Contains("which you decide now", origin.GetProperty("answer").GetString());
            Assert.Equal(JsonValueKind.Null, origin.GetProperty("leaveRoute").ValueKind);
            Assert.Equal(NhAssistantTurnStatuses.WaitingForApproval, events.Single(evt => evt.Name == "turn.completed").Data.GetProperty("status").GetString());
            Assert.Equal(0, host.Reviews.Attempts(project));

            // Approving executes the request in the participant's own request, with their rights.
            var decided = await host.DecideAsync(participant, chat, card, "approve");
            Assert.Equal(NhAssistantTurnStatuses.Completed, decided.Single(evt => evt.Name == "turn.completed").Data.GetProperty("status").GetString());
            Assert.Equal(1, host.Reviews.Attempts(project));
            var thread = await WaitForThreadAsync(owner, project, SampleIntakeReviewerComposition.AgentId);
            var executed = await WaitForProposalAsync(owner, thread, NhAssistantApprovalStatuses.Executed);
            Assert.Equal(NhAssistantConsultationRoutes.AskerDecides, executed.ConsultationRoute);
            Assert.Equal(participantId.ToString(), executed.DecidedByActorId);

            // A reader may consult but not propose: the reviewer is offered no tool that changes
            // anything, no card appears and it describes the step instead.
            var readerChat = await host.CreateConversationAsync(reader);
            var readerEvents = await host.SendAsync(reader, readerChat, "Is the project ready for review?");
            Assert.DoesNotContain(readerEvents, evt => evt.Name == "approval.required");
            Assert.Equal(1, host.Reviews.Attempts(project));

            // Nothing asked for a person's principal outside that person's request.
            Assert.DoesNotContain(host.PrincipalWatch.Asked, actor => watched.Contains(actor));
        }
        finally
        {
            host.PrincipalWatch.Allow(watched);
            host.Model.Use(new SampleAssistantChatClient());
        }
    }

    [Fact]
    public async Task The_intake_reviewer_is_offered_only_the_tools_its_consultation_names()
    {
        // SPM-278: the consultation about projects names its tools with Tools(...). The participant may
        // propose, yet the reviewer's status tool is not offered, and when its model names it anyway
        // nothing runs and nothing waits for a decision.
        const string consultTool = "consult_sample-project-intake-reviewer_project_v1";
        var participantId = await host.CreatePersonAsync();
        var project = await host.CreateProjectAsync("TOOLS", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, participantId, ProjectMemberRole.Participant);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var participant = host.CreateClient(participantId.ToString());
        var reviewer = new NhAiScriptedChatClient()
            .RespondWithFunctionCall("projects_change_status_v1", new { input = new { projectId = project, status = "Active" } }, "call-status")
            .RespondWithText("I cannot activate the project in a consultation; I can request a review.");
        var assistant = new NhAiScriptedChatClient()
            .RespondWithFunctionCall(consultTool, new { input = new { subjectId = project.ToString("D"), question = "Activate the project if its intake is complete." } }, "call-consult")
            .RespondWithText("The intake reviewer cannot activate it, but can request a review.");
        var assistantInstructions = ProjectAiAssets.ProjectAgentInstructions.Content.Split('\n')[0].Trim();
        host.Model.Use(new RoutingChatClient(
            new SampleAssistantChatClient(),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, assistantInstructions), assistant),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, "You are being consulted"), reviewer)));
        try
        {
            var chat = await host.CreateConversationAsync(participant);
            var events = await host.SendAsync(participant, chat, "Can the intake reviewer activate my project?");

            Assert.Equal(NhAssistantTurnStatuses.Completed, events.Single(evt => evt.Name == "turn.completed").Data.GetProperty("status").GetString());
            var offered = (reviewer.Requests[0].Options?.Tools ?? []).Select(tool => tool.Name).ToArray();
            Assert.Equal(["projects_request_review_v1"], offered.Where(name => name.StartsWith("project", StringComparison.Ordinal)));
            Assert.DoesNotContain(events, evt => evt.Name == "approval.required");
            Assert.DoesNotContain(host.Projects.StatusChanges, change => change.ProjectId == project);

            // The consultation completed without proposals; the reviewer's own runs keep their tools.
            var thread = await WaitForThreadAsync(owner, project);
            var consultations = await owner.GetFromJsonAsync<NhAssistantConsultationListDto>($"/api/assistant/threads/{thread}/consultations", Json);
            var record = Assert.Single(consultations!.Items);
            Assert.Equal((NhAssistantConsultationStatuses.Completed, 0), (record.Status, record.ProposalCount));
            Assert.Empty((await owner.GetFromJsonAsync<NhAssistantProposalDto[]>($"/api/assistant/threads/{thread}/proposals", Json))!);

            // The administration shows the selection of the consultation in code, read only.
            using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
            var configured = (await administrator.GetFromJsonAsync<NhAssistantAgentConfigurationDto>(
                $"/api/assistant/admin/agents/{SampleIntakeReviewerComposition.AgentId}/configuration",
                Json))!;
            Assert.Equal([ProjectAiReviewTools.RequestReviewToolId], Assert.Single(configured.CodeConsultations).ToolSelectors);
        }
        finally
        {
            host.Model.Use(new SampleAssistantChatClient());
        }
    }

    [Fact]
    public async Task Another_approver_decides_what_the_closer_proposes_in_a_consultation_and_it_runs_with_the_closers_rights()
    {
        // SPM-278, option B: four-eyes at the project, the agent's own rights, no person's principal.
        const string consultTool = "consult_sample-project-closer_project_v1";
        var participantId = await host.CreatePersonAsync();
        var colleagueId = await host.CreatePersonAsync();
        var project = await host.CreateProjectAsync("COMPLETE", ownerId: host.OwnerId, status: ProjectStatus.Active);
        // The participant approves the project's work too, yet never their own consultation's proposal.
        await host.AddMemberAsync(project, participantId, ProjectMemberRole.Approver);
        await host.AddMemberAsync(project, colleagueId, ProjectMemberRole.Approver);
        using var participant = host.CreateClient(participantId.ToString());
        using var colleague = host.CreateClient(colleagueId.ToString());
        var closer = new NhAiScriptedChatClient()
            .RespondWithFunctionCall("projects_change_status_v1", new { input = new { projectId = project, status = "Completed" } }, "call-complete")
            .RespondWithText("All tasks are completed. I proposed to complete the project; another approver decides it.");
        var assistant = new NhAiScriptedChatClient()
            .RespondWithFunctionCall(consultTool, new { input = new { subjectId = project.ToString("D"), question = "Can the project be completed?" } }, "call-consult")
            .RespondWithText("The closer proposed to complete it; another project approver decides.");
        var assistantInstructions = ProjectAiAssets.ProjectAgentInstructions.Content.Split('\n')[0].Trim();
        var closerInstructions = ProjectAiAssets.ProjectCloserConsultationInstructions.Content.Split('\n')[0].Trim();
        host.Model.Use(new RoutingChatClient(
            new SampleAssistantChatClient(),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, closerInstructions), closer),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, assistantInstructions), assistant)));
        var watched = new[] { participantId.ToString(), colleagueId.ToString() };
        host.PrincipalWatch.Refuse(watched);
        try
        {
            var chat = await host.CreateConversationAsync(participant);
            var events = await host.SendAsync(participant, chat, "Can my project be completed?");
            Assert.DoesNotContain(events, evt => evt.Name == "approval.required");
            Assert.Equal(NhAssistantTurnStatuses.Completed, events.Single(evt => evt.Name == "turn.completed").Data.GetProperty("status").GetString());

            // The proposal waits in the closer's thread with the closer's grant.
            var thread = await WaitForThreadAsync(colleague, project, SampleProjectCloserComposition.AgentId);
            var proposal = await WaitForProposalAsync(colleague, thread, NhAssistantApprovalStatuses.Pending, ProjectAiTools.ChangeStatusToolId);
            Assert.Equal(NhAssistantConsultationRoutes.SubjectAgentRights, proposal.ConsultationRoute);
            Assert.Equal("agent", proposal.GrantSource);
            Assert.Equal(participantId.ToString(), proposal.InitiatorActorId);

            // The participant may not approve it; the colleague does, and it runs as the closer.
            var own = await DecideAsync(participant, proposal, "approve");
            Assert.Equal(HttpStatusCode.Forbidden, own.StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await DecideAsync(colleague, proposal, "approve")).StatusCode);
            await WaitForProposalAsync(colleague, thread, NhAssistantApprovalStatuses.Executed, ProjectAiTools.ChangeStatusToolId);
            Assert.Contains(host.Projects.StatusChanges, change => change.ProjectId == project && change.Status == ProjectStatus.Completed);
            Assert.DoesNotContain(host.PrincipalWatch.Asked, actor => watched.Contains(actor));
        }
        finally
        {
            host.PrincipalWatch.Allow(watched);
            host.Model.Use(new SampleAssistantChatClient());
        }
    }

    [Fact]
    public async Task An_administrator_lets_the_project_assistant_consult_the_project_starter_without_a_deploy()
    {
        // SPM-311: a consultation defined as data within the ceiling of UseConsultationsAsData. The
        // test has people of its own, so the watch sees only what their work asks for.
        const string starter = SampleRuntimeAgentSeeder.AgentId;
        const string consultToolId = "assistant.consult.project-starter.project";
        const string consultTool = "consult_project-starter_project_v1";
        const string selfAnswering = "sample-consulted-self";
        var actor = host.OwnerId.ToString("D");
        var askerId = await host.CreatePersonAsync();
        var readerId = await host.CreatePersonAsync();
        var colleagueId = await host.CreatePersonAsync();
        var now = await host.CreateProjectAsync("STARTNOW", ownerId: host.OwnerId);
        var later = await host.CreateProjectAsync("STARTLATER", ownerId: host.OwnerId);
        foreach (var project in new[] { now, later })
        {
            await host.AddMemberAsync(project, askerId, ProjectMemberRole.Approver);
            await host.AddMemberAsync(project, readerId, ProjectMemberRole.Reader);
            await host.AddMemberAsync(project, colleagueId, ProjectMemberRole.Approver);
        }
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        using var asker = host.CreateClient(askerId.ToString());
        using var reader = host.CreateClient(readerId.ToString());
        using var colleague = host.CreateClient(colleagueId.ToString());
        var starterModel = new NhAiScriptedChatClient()
            .RespondWithFunctionCall("projects_change_status_v1", new { input = new { projectId = now, status = "Active" } }, "call-start-now")
            .RespondWithText("The draft can start. I proposed to make it active, which you decide now.")
            .RespondWithText("The draft can start; a project participant can ask me to propose it.")
            .RespondWithFunctionCall("projects_change_status_v1", new { input = new { projectId = later, status = "Active" } }, "call-start-later")
            .RespondWithText("The draft can start. I proposed to make it active for another project approver.")
            .RespondWithText("The draft can start; I have no tool to propose it now.");
        var assistant = new NhAiScriptedChatClient()
            .RespondWithFunctionCall(consultTool, new { input = new { subjectId = now.ToString("D"), question = "Can the draft project start?" } }, "call-consult")
            .RespondWithText("The project starter proposed to start the project; decide it on the card.")
            .RespondWithFunctionCall(consultTool, new { input = new { subjectId = now.ToString("D"), question = "Can the draft project start?" } }, "call-consult-reader")
            .RespondWithText("The draft can start.")
            .RespondWithFunctionCall(consultTool, new { input = new { subjectId = later.ToString("D"), question = "Can the draft project start?" } }, "call-consult-later")
            .RespondWithText("The project starter proposed it for another project approver.")
            .RespondWithFunctionCall(consultTool, new { input = new { subjectId = later.ToString("D"), question = "Can the draft project start?" } }, "call-consult-without-tools")
            .RespondWithText("The project starter answered, but cannot propose anything now.")
            .RespondWithText("I cannot ask the project starter any more.");
        var assistantInstructions = ProjectAiAssets.ProjectAgentInstructions.Content.Split('\n')[0].Trim();
        var routing = new RoutingChatClient(
            new SampleAssistantChatClient(),
            ((messages, options) => NhAiAgentInvocationScopes.Current is { AgentId: starter, IsRequestTurn: true } invocation
                && (invocation.Subject.Subject.Id == now.ToString("D") || invocation.Subject.Subject.Id == later.ToString("D"))
                && RoutingChatClient.Mentions(messages, options, "You are being consulted"), starterModel),
            // Only the person's chat with the project assistant: other agents about the new projects, such as
            // the intake reviewer once the outbox delivers their creation, read the same instructions.
            ((messages, options) => NhAiAgentInvocationScopes.Current is null
                && RoutingChatClient.Mentions(messages, options, assistantInstructions)
                && (RoutingChatClient.Mentions(messages, options, "STARTNOW")
                    || RoutingChatClient.Mentions(messages, options, "STARTLATER")), assistant));

        // Work left by another test must not consume either script, even with matching instructions.
        using (NhAiAgentInvocationScopes.Begin(new NhAiAgentInvocationScope(
            starter,
            starter,
            1,
            new NhAiSubjectInfo(
                new NhAiSubjectRef(ProjectSubjects.Type, Guid.NewGuid().ToString("D")),
                NhAiSubjectInfo.CreateScopeKey(null, null)),
            actor,
            "earlier-consultation",
            "project-assistance") { IsRequestTurn = true }))
        {
            await routing.GetResponseAsync([new ChatMessage(ChatRole.System, "You are being consulted")]);
        }
        await routing.GetResponseAsync(
            [new ChatMessage(ChatRole.User, "An earlier person's chat.")],
            new ChatOptions { Instructions = assistantInstructions });
        Assert.Empty(starterModel.Requests);
        Assert.Empty(assistant.Requests);
        host.Model.Use(routing);
        var watched = new[] { askerId.ToString(), readerId.ToString(), colleagueId.ToString() };
        host.PrincipalWatch.Refuse(watched);
        try
        {
            // The project assistant selects the starter's consult tool in code; it selects nothing
            // until an administrator defines the consultation.
            await using (var scope = host.Services.CreateAsyncScope())
            {
                Assert.True((await SampleRuntimeAgentSeeder.SeedAsync(scope.ServiceProvider, host.OperationsAccountId, host.OwnerId, CancellationToken.None)).Success);
            }
            Assert.DoesNotContain(await ToolIdsAsync(administrator), id => id == consultToolId);
            await using (var scope = host.Services.CreateAsyncScope())
            {
                Assert.True((await SampleRuntimeAgentSeeder.SeedConsultationAsync(scope.ServiceProvider, host.OwnerId, CancellationToken.None)).Success);
                // A second start finds the consultation and changes nothing.
                Assert.True((await SampleRuntimeAgentSeeder.SeedConsultationAsync(scope.ServiceProvider, host.OwnerId, CancellationToken.None)).Success);
            }

            var configured = (await administrator.GetFromJsonAsync<NhAssistantAgentConfigurationDto>($"/api/assistant/admin/agents/{starter}/configuration", Json))!;
            var consultation = Assert.Single(configured.DataConsultations);
            Assert.Equal((ProjectSubjects.Type, 1, true, consultToolId), (consultation.SubjectType, consultation.Version, consultation.InEffect, consultation.ConsultToolId));
            Assert.Equal([NhAssistantConsultationRoutes.AskerDecides, NhAssistantConsultationRoutes.SubjectAgentRights], consultation.RoutesInEffect);
            Assert.Contains(SampleAssistantComposition.AgentId, consultation.AskingAgents);
            // The administrator chose the starter's tools for the consultation, within its own.
            Assert.Equal([ProjectAiTools.ChangeStatusToolId], consultation.ToolSelectors);
            Assert.Equal([ProjectAiTools.ChangeStatusToolId], consultation.ToolSelectorsInEffect);
            Assert.Equal(
                [NhAssistantConsultationRoutes.AskerDecides, NhAssistantConsultationRoutes.SubjectAgentRights],
                configured.ConsultationCeiling!.Routes);
            Assert.Contains(await ToolIdsAsync(administrator), id => id == consultToolId);
            // The starter only proposes; a consultation with a proposal route offers it the status
            // tool all the same.
            var agents = (await administrator.GetFromJsonAsync<JsonElement>("/api/assistant/admin/agents", Json)).EnumerateArray();
            Assert.Equal("propose", agents.Single(agent => agent.GetProperty("id").GetString() == starter).GetProperty("autonomy").GetString());

            // The ceiling and the agent bound what data may say.
            using (var outside = await administrator.PutAsJsonAsync(
                $"/api/assistant/admin/agents/{starter}/consultations/{ProjectSubjects.Type}",
                SampleAgentConfigurationService.StarterConsultation() with
                {
                    Routes = [NhAssistantConsultationRoutes.SubjectAskerRights],
                    ExpectedVersion = 1
                },
                Json))
            {
                Assert.Equal(HttpStatusCode.BadRequest, outside.StatusCode);
                var error = await outside.Content.ReadFromJsonAsync<JsonElement>(Json);
                Assert.Equal("not-allowed", error.GetProperty("errors").GetProperty("routes")[0].GetString());
            }
            // A tool outside the starter's own is refused too (CT4).
            using (var outsideTools = await administrator.PutAsJsonAsync(
                $"/api/assistant/admin/agents/{starter}/consultations/{ProjectSubjects.Type}",
                SampleAgentConfigurationService.StarterConsultation() with
                {
                    ToolSelectors = [ProjectTaskAiTools.CompleteToolId],
                    ExpectedVersion = 1
                },
                Json))
            {
                Assert.Equal(HttpStatusCode.BadRequest, outsideTools.StatusCode);
                var error = await outsideTools.Content.ReadFromJsonAsync<JsonElement>(Json);
                Assert.Equal("not-allowed", error.GetProperty("errors").GetProperty("toolSelectors")[0].GetString());
            }
            await using (var scope = host.Services.CreateAsyncScope())
            {
                var configuration = scope.ServiceProvider.GetRequiredService<INhAssistantAgentConfiguration>();
                Assert.True((await configuration.CreateAgentAsync(
                    new NhAssistantAgentRequest(selfAnswering, "Self-answering agent", "Answers for itself.", "Answer.", [ProjectAiTools.ChangeStatusToolId], NhAiAutonomyLevel.Propose, OfferedInChat: false),
                    actor,
                    CancellationToken.None)).Success);
                Assert.True((await configuration.SaveRunSettingsAsync(selfAnswering, new NhAssistantAgentRunSettingsRequest(NhAssistantAccountabilities.Agent), actor, CancellationToken.None)).Success);
                // An agent that answers for itself has no rights of its own to lend.
                var refused = await configuration.SaveConsultationAsync(selfAnswering, ProjectSubjects.Type, SampleAgentConfigurationService.StarterConsultation(), actor, CancellationToken.None);
                Assert.False(refused.Success);
                Assert.Contains(refused.GetResultItems(), item => item.Name == "field:routes");
            }

            // A: the asker decides the starter's proposal on the card in their own chat, with their
            // own rights.
            var chat = await host.CreateConversationAsync(asker);
            var events = await host.SendAsync(asker, chat, "Can my draft project STARTNOW start?");
            Assert.True(events.Any(evt => evt.Name == "approval.required"), JsonSerializer.Serialize(events));
            var card = events.Single(evt => evt.Name == "approval.required").Data;
            Assert.Equal(starter, card.GetProperty("consultation").GetProperty("agentId").GetString());
            Assert.Contains(starterModel.Requests[0].Options?.Tools ?? [], tool => tool.Name == "projects_change_status_v1");
            Assert.DoesNotContain(host.Projects.StatusChanges, change => change.ProjectId == now);
            Assert.Equal(NhAssistantTurnStatuses.Completed, (await host.DecideAsync(asker, chat, card, "approve"))
                .Single(evt => evt.Name == "turn.completed").Data.GetProperty("status").GetString());
            Assert.Contains(host.Projects.StatusChanges, change => change.ProjectId == now && change.Status == ProjectStatus.Active);
            var nowThread = await WaitForThreadAsync(colleague, now, starter);
            var executed = await WaitForProposalAsync(colleague, nowThread, NhAssistantApprovalStatuses.Executed, ProjectAiTools.ChangeStatusToolId);
            Assert.Equal((NhAssistantConsultationRoutes.AskerDecides, askerId.ToString()), (executed.ConsultationRoute, executed.DecidedByActorId));

            // A reader gets the answer without a proposal.
            var readerEvents = await host.SendAsync(reader, await host.CreateConversationAsync(reader), "Can STARTNOW start?");
            Assert.DoesNotContain(readerEvents, evt => evt.Name == "approval.required");

            // B: an operator switches the asker's route off for all consultations of the starter; the
            // proposal then waits for a project approver other than the asker and executes with the
            // operations account the starter answers to.
            await using (var scope = host.Services.CreateAsyncScope())
            {
                Assert.True((await scope.ServiceProvider.GetRequiredService<INhAssistantAgentControl>().SetConsultationRoutesAsync(
                    starter,
                    new NhAssistantConsultationRouteOverrides(false, null, null),
                    actor,
                    "Approvers decide starts this week")).Success);
            }
            var laterEvents = await host.SendAsync(asker, chat, "And can STARTLATER start?");
            Assert.DoesNotContain(laterEvents, evt => evt.Name == "approval.required");
            var laterThread = await WaitForThreadAsync(colleague, later, starter);
            var waiting = await WaitForProposalAsync(colleague, laterThread, NhAssistantApprovalStatuses.Pending, ProjectAiTools.ChangeStatusToolId);
            Assert.Equal((NhAssistantConsultationRoutes.SubjectAgentRights, "accountable"), (waiting.ConsultationRoute, waiting.GrantSource));
            Assert.Equal(HttpStatusCode.Forbidden, (await DecideAsync(asker, waiting, "approve")).StatusCode);

            // The starter's own tools change and no longer cover the chosen one: the consultation
            // keeps answering with the problem tools-not-allowed, offering no tool at all instead of
            // every tool of the agent (CT4), until the tool is the starter's again.
            await ChangeAgentToolsAsync(administrator, starter, [ProjectDocumentAiTools.ReadToolId]);
            var narrowed = Assert.Single((await administrator.GetFromJsonAsync<NhAssistantAgentConfigurationDto>(
                $"/api/assistant/admin/agents/{starter}/configuration",
                Json))!.DataConsultations);
            Assert.Equal((true, NhAssistantRunConfigurationProblems.ToolsNotAllowed), (narrowed.InEffect, narrowed.Problem));
            Assert.Equal([ProjectAiTools.ChangeStatusToolId], narrowed.ToolSelectors);
            Assert.Empty(narrowed.ToolSelectorsInEffect!);
            await host.SendAsync(asker, chat, "Ask the starter about STARTLATER once more.");
            Assert.DoesNotContain(starterModel.Requests[^1].Options?.Tools ?? [], tool => tool.Name.StartsWith("project", StringComparison.Ordinal));
            await ChangeAgentToolsAsync(administrator, starter, [ProjectAiTools.ChangeStatusToolId]);

            // Removing the consultation takes the tool away from the next turn; the waiting proposal
            // can still be decided.
            Assert.True((await ConfigureAgentsAsync(service => service.RemoveStarterConsultationAsync(starter, host.OwnerId, CancellationToken.None))).Success);
            await host.SendAsync(asker, chat, "Ask the starter about STARTLATER again.");
            Assert.DoesNotContain(assistant.Requests[^1].Options?.Tools ?? [], tool => tool.Name == consultTool);
            Assert.Equal(HttpStatusCode.OK, (await DecideAsync(colleague, waiting, "approve")).StatusCode);
            await WaitForProposalAsync(colleague, laterThread, NhAssistantApprovalStatuses.Executed, ProjectAiTools.ChangeStatusToolId);
            Assert.Contains(host.Projects.StatusChanges, change => change.ProjectId == later && change.Status == ProjectStatus.Active);

            // Nothing asked for a person's principal outside that person's request.
            Assert.DoesNotContain(host.PrincipalWatch.Asked, asked => watched.Contains(asked));
        }
        finally
        {
            host.PrincipalWatch.Allow(watched);
            host.Model.Use(new SampleAssistantChatClient());
            await using var scope = host.Services.CreateAsyncScope();
            var configuration = scope.ServiceProvider.GetRequiredService<INhAssistantAgentConfiguration>();
            await configuration.RemoveConsultationAsync(starter, ProjectSubjects.Type, null, actor, cancellationToken: CancellationToken.None);
            await configuration.RemoveTriggerAsync(starter, SampleRuntimeAgentSeeder.TriggerId, null, actor, cancellationToken: CancellationToken.None);
            await configuration.RemoveSkillAsync(starter, SampleRuntimeAgentSeeder.KickoffSkill, null, actor, cancellationToken: CancellationToken.None);
            await configuration.RemoveRunSettingsAsync(starter, null, actor, cancellationToken: CancellationToken.None);
            await configuration.RemoveRunSettingsAsync(selfAnswering, null, actor, cancellationToken: CancellationToken.None);
            foreach (var agentId in new[] { starter, selfAnswering })
            {
                using var deleted = await administrator.DeleteAsync($"/api/assistant/admin/agents/{agentId}");
                Assert.True(deleted.StatusCode is HttpStatusCode.NoContent or HttpStatusCode.NotFound);
            }
        }
    }

    /// <summary>
    /// SPM-311: changes the tool selectors of an agent created in the administration, as its editor
    /// does; what it works on and whether it is offered in chat stay.
    /// </summary>
    private static async Task ChangeAgentToolsAsync(HttpClient administrator, string agentId, string[] toolSelectors)
    {
        var stored = (await administrator.GetFromJsonAsync<JsonElement>("/api/assistant/admin/agents", Json)).EnumerateArray()
            .Single(agent => agent.GetProperty("id").GetString() == agentId);
        var input = new Dictionary<string, object?>
        {
            ["id"] = agentId,
            ["displayName"] = stored.GetProperty("displayName").GetString(),
            ["description"] = stored.GetProperty("description").GetString(),
            ["instructions"] = stored.GetProperty("instructions").GetString(),
            ["toolSelectors"] = toolSelectors,
            ["mcpServerIds"] = Array.Empty<string>(),
            ["requiredPolicy"] = null,
            ["autonomy"] = stored.GetProperty("autonomy").GetString(),
            ["expectedVersion"] = stored.GetProperty("version").GetInt32()
        };
        using var updated = await administrator.PutAsJsonAsync($"/api/assistant/admin/agents/{agentId}", input);
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
    }

    /// <summary>
    /// SPM-311: the tool ids the agent editor offers, which the administration reads live.
    /// </summary>
    private static async Task<IReadOnlyList<string>> ToolIdsAsync(HttpClient administrator)
    {
        var tools = await administrator.GetFromJsonAsync<JsonElement>("/api/assistant/admin/tools", Json);
        return tools.EnumerateArray().Select(tool => tool.GetProperty("id").GetString()!).ToArray();
    }

    [Fact]
    public async Task The_project_documents_source_matches_the_words_of_a_question_in_the_active_division_only()
    {
        // SPM-291: the project assistant retrieves with the person's whole question, so the sample's
        // source matches any of its words, regardless of case, and never reads another division.
        var roadmap = await host.CreateProjectAsync("ROADMAP", ownerId: host.OwnerId);
        var budget = await host.CreateProjectAsync("BUDGET", ownerId: host.OwnerId);
        var elsewhere = await host.CreateProjectAsync("ROADMAP", ownerId: host.OutsiderId, divisionId: host.OtherDivisionId);

        await using var scope = host.Services.CreateAsyncScope();
        var documents = await scope.ServiceProvider.GetRequiredService<ProjectService>().SearchContextForAiAsync(
            host.DivisionId,
            "What does the Roadmap say about May?",
            25,
            TestContext.Current.CancellationToken);

        var found = documents.Select(document => document.ProjectId).ToArray();
        Assert.Contains(roadmap, found);
        Assert.DoesNotContain(budget, found);
        Assert.DoesNotContain(elsewhere, found);
    }

    [Fact]
    public async Task The_project_planner_reads_a_projects_tasks_through_the_gateway_with_the_rights_of_whom_it_reads_for()
    {
        // SPM-290
        const string planner = SampleProjectPlannerComposition.AgentId;
        const string listAction = "sample-api.project-task.get";
        const string getAction = "sample-api.project-task.get-by-id";
        var owner = await host.CreatePersonAsync("app.project.view");
        var approver = await host.CreatePersonAsync();
        var project = await host.CreateProjectAsync("GATEWAY", ownerId: owner, status: ProjectStatus.Active, deadline: DateTimeOffset.UtcNow.AddDays(2));
        await host.AddMemberAsync(project, approver, ProjectMemberRole.Approver);
        var migrate = await host.CreateTaskAsync(project, "Migrate the customer data");
        await host.CreateTaskAsync(project, "Rehearse the cutover");
        using var ownerClient = host.CreateClient(owner.ToString());
        using var approverClient = host.CreateClient(approver.ToString());
        var projectText = project.ToString("D");
        var openTasks = new
        {
            input = new
            {
                resource = "project-task",
                filter = new[] { new { key = "projectId", @operator = "==", value = projectText } }
            }
        };
        var triage = new NhAiScriptedChatClient()
            .RespondWithText("""{"skill":"deadline-risk","reason":"Two tasks are open two days before the deadline."}""")
            .RespondWithText("""{"skill":"deadline-risk","reason":"The approver asks for the deadline again."}""");
        var deadline = new NhAiScriptedChatClient()
            .RespondWithFunctionCall("sample-api-gateway_query_v1", openTasks, "call-owner")
            .RespondWithText("Both open tasks fit in the two days left, so the project holds.")
            .RespondWithFunctionCall("sample-api-gateway_query_v1", openTasks, "call-approver")
            .RespondWithText("I cannot read the tasks of this project for you.");
        host.Model.Use(new RoutingChatClient(
            new SampleAssistantChatClient(),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, "You route the work of an assistant agent")
                && RoutingChatClient.Mentions(messages, options, projectText)
                && !RoutingChatClient.Mentions(messages, options, VariantDeadlineSkill), triage),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, "## Skill: deadline-risk")
                && RoutingChatClient.Mentions(messages, options, projectText), deadline)));
        Guid conversationId;
        try
        {
            // The daily deadline check starts the planner without a person: it reads for the owner.
            // The tick also fires for the active projects of earlier tests, so the waits move the
            // host's clock past a run that gives way to the planner's other runs.
            host.Services.GetRequiredService<IRecurringJobManager>()
                .Trigger("nh-assistant-trigger-" + SampleProjectPlannerComposition.DeadlineCheckTriggerId);
            conversationId = await WaitForThreadAsync(approverClient, project, planner, host.AdvanceToNextAgentRetryAsync);
            var check = await WaitForRunAsync(approverClient, conversationId, NhAssistantRunStatuses.Completed, host.AdvanceToNextAgentRetryAsync);
            Assert.Null(check.InitiatorActorId);
            Assert.Equal(SampleProjectPlannerComposition.DeadlineRiskSkill, check.Skill);
            // The skill's model is offered the gateway's read tools and never the API's own actions.
            var tools = deadline.Requests[0].Options!.Tools!.Select(tool => tool.Name).ToArray();
            Assert.Contains("sample-api-gateway_query_v1", tools);
            Assert.Contains("projects_change_status_v1", tools);
            Assert.DoesNotContain(tools, name => name.StartsWith("sample-api_", StringComparison.Ordinal));
            // The query ran through the task controller with the owner's credential.
            var ownerRead = deadline.FunctionResults.First(result => result.CallId == "call-owner").Result?.ToString();
            Assert.Contains("Migrate the customer data", ownerRead);
            Assert.Contains("Rehearse the cutover", ownerRead);

            // Only the owner sees what was read with their rights; the approver sees that it happened,
            // also with the permission to read projects.
            var shown = ToolCall(await ReadConversationAsync(ownerClient, conversationId), "call-owner");
            Assert.Equal("delegated-read", shown.GrantSource);
            Assert.False(shown.Restricted);
            Assert.Contains("Migrate the customer data", shown.ResultPreview);
            using var approverWithRight = host.CreateClient(approver.ToString(), false, "app.project.view");
            var hidden = ToolCall(await ReadConversationAsync(approverWithRight, conversationId), "call-owner");
            Assert.True(hidden.Restricted);
            Assert.Null(hidden.ResultPreview);

            // When the approver asks for a check, the run reads with the approver's own rights, which
            // do not include tasks: asking the planner never lends the owner's rights.
            var asked = await approverClient.PostAsJsonAsync(
                "/api/assistant/threads/start",
                new NhAssistantStartAgentRequest(planner, ProjectSubjects.Type, projectText, $"Check the deadline of project {projectText} again."),
                Json);
            Assert.Equal(HttpStatusCode.Accepted, asked.StatusCode);
            await WaitForInitiatedRunAsync(approverClient, conversationId, approver.ToString());
            var approverRead = deadline.FunctionResults.First(result => result.CallId == "call-approver").Result?.ToString();
            Assert.DoesNotContain("Migrate the customer data", approverRead);
            Assert.Contains(NhAiBridgeFailureCodes.ResourceNotFound, approverRead);
        }
        finally
        {
            host.Model.Use(new SampleAssistantChatClient());
        }

        // The owner's credential from the built-in issuer reaches only the gateway action it was
        // issued for, with its invocation header: another gateway action, a write, an endpoint outside
        // the gateway and a call without the header fail.
        var invocation = Guid.NewGuid();
        var token = await IssueReadCredentialAsync(owner, invocation, listAction);
        using var api = host.CreateAnonymousClient();
        Assert.Equal(HttpStatusCode.OK, await SendWithTokenAsync(api, HttpMethod.Get, $"/project-tasks?projectId={projectText}", token, invocation));
        Assert.Equal(HttpStatusCode.Unauthorized, await SendWithTokenAsync(api, HttpMethod.Get, $"/project-tasks/{migrate:D}", token, invocation));
        Assert.Equal(HttpStatusCode.OK, await SendWithTokenAsync(api, HttpMethod.Get, $"/project-tasks/{migrate:D}", await IssueReadCredentialAsync(owner, invocation, getAction), invocation));
        Assert.Equal(HttpStatusCode.Unauthorized, await SendWithTokenAsync(api, HttpMethod.Post, "/project-tasks", token, invocation));
        Assert.Equal(HttpStatusCode.Unauthorized, await SendWithTokenAsync(api, HttpMethod.Get, "/project-members", token, invocation));
        Assert.Equal(HttpStatusCode.Unauthorized, await SendWithTokenAsync(api, HttpMethod.Get, $"/project-tasks?projectId={projectText}", token, null));

        // A locked-out owner gets no credential, while their earlier sessions are still valid.
        await host.LockOutAsync(owner);
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var refused = await scope.ServiceProvider.GetRequiredService<INhAiDelegatedReadCredentialIssuer>().IssueAsync(
                ReadRequest(owner, Guid.NewGuid(), listAction),
                CancellationToken.None);
            Assert.False(refused.Success);
        }

        // A read that gets no credential says why. The locked-out owner asks for a check: the run
        // reads for the owner, the issuer refuses, and the planner's query fails with that cause as
        // its code, which the model reads and the thread shows. This API routes before it
        // authenticates (UseEndpointRoutingOnly), so its reads never fail as
        // ai-delegated-read-target-unknown, the code of a host that authenticates before routing.
        var lockedOutTriage = new NhAiScriptedChatClient()
            .RespondWithText("""{"skill":"deadline-risk","reason":"The owner asks for the deadline."}""");
        var lockedOutDeadline = new NhAiScriptedChatClient()
            .RespondWithFunctionCall("sample-api-gateway_query_v1", openTasks, "call-locked-out")
            .RespondWithText("I could not read the tasks: no read credential was issued for you.");
        host.Model.Use(new RoutingChatClient(
            new SampleAssistantChatClient(),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, "You route the work of an assistant agent")
                && RoutingChatClient.Mentions(messages, options, projectText)
                && !RoutingChatClient.Mentions(messages, options, VariantDeadlineSkill), lockedOutTriage),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, "## Skill: deadline-risk")
                && RoutingChatClient.Mentions(messages, options, projectText), lockedOutDeadline)));
        try
        {
            var asked = await ownerClient.PostAsJsonAsync(
                "/api/assistant/threads/start",
                new NhAssistantStartAgentRequest(planner, ProjectSubjects.Type, projectText, $"Check the deadline of project {projectText}."),
                Json);
            Assert.Equal(HttpStatusCode.Accepted, asked.StatusCode);
            await WaitForInitiatedRunAsync(ownerClient, conversationId, owner.ToString());

            var refusedRead = lockedOutDeadline.FunctionResults.First(result => result.CallId == "call-locked-out").Result?.ToString();
            Assert.Contains(NhAiDelegatedReadFailureCodes.IssuerRefused, refusedRead);
            Assert.DoesNotContain("Migrate the customer data", refusedRead);
            var refusedCall = ToolCall(await ReadConversationAsync(ownerClient, conversationId), "call-locked-out");
            Assert.Equal(
                (NhAssistantToolCallStatuses.Failed, NhAiDelegatedReadFailureCodes.IssuerRefused),
                (refusedCall.Status, refusedCall.ResultCode));
        }
        finally
        {
            host.Model.Use(new SampleAssistantChatClient());
        }
    }

    private static NhAiDelegatedReadRequest ReadRequest(Guid person, Guid invocation, string action)
    {
        return new NhAiDelegatedReadRequest(
            person.ToString(),
            null,
            invocation,
            NhAiDelegatedReadDefaults.DefaultLifetime,
            [
                new Claim(NhAiDelegatedReadDefaults.ClaimType, invocation.ToString("D")),
                new Claim(NhAiDelegatedReadDefaults.ActionClaimType, action)
            ]);
    }

    private async Task<string> IssueReadCredentialAsync(Guid person, Guid invocation, string action)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var issued = await scope.ServiceProvider.GetRequiredService<INhAiDelegatedReadCredentialIssuer>()
            .IssueAsync(ReadRequest(person, invocation, action), CancellationToken.None);
        Assert.True(issued.Success);
        return issued.Data!.BearerToken;
    }

    private static async Task WaitForInitiatedRunAsync(HttpClient client, Guid conversationId, string initiator)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(90);
        while (DateTimeOffset.UtcNow < deadline)
        {
            var runs = await client.GetFromJsonAsync<NhAssistantRunListDto>($"/api/assistant/threads/{conversationId}/runs", Json);
            if (runs!.Items.Any(run => run.InitiatorActorId == initiator && run.Status == NhAssistantRunStatuses.Completed))
            {
                return;
            }
            await Task.Delay(AssistantAgentRunSampleHost.PollInterval);
        }
        throw new TimeoutException($"No completed run started by {initiator}.");
    }

    /// <summary>The tool call of the thread that answered the model's call <paramref name="callId"/>.</summary>
    private static NhAssistantToolCallPartDto ToolCall(NhAssistantConversationDto conversation, string callId)
    {
        var calls = conversation.Messages.SelectMany(message => message.Parts).OfType<NhAssistantToolCallPartDto>()
            .Where(part => part.ToolId == "sample-api-gateway.query")
            .ToArray();
        return callId == "call-owner" ? calls[0] : calls[^1];
    }

    private static async Task<HttpStatusCode> SendWithTokenAsync(HttpClient client, HttpMethod method, string path, string token, Guid? invocation)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);
        if (invocation is { } id)
        {
            request.Headers.Add(NhAiDelegatedReadDefaults.InvocationHeaderName, id.ToString("D"));
        }
        if (method == HttpMethod.Post)
        {
            request.Content = JsonContent.Create(new { title = "Written with a read credential" });
        }
        using var response = await client.SendAsync(request);
        return response.StatusCode;
    }

    [Fact]
    public async Task The_project_planner_hands_a_late_task_to_its_follow_up_skills_model_and_follows_up_the_decision_in_that_skill()
    {
        // SPM-292
        const string planner = SampleProjectPlannerComposition.AgentId;
        const string variant = SampleProjectPlannerVariantComposition.AgentId;
        const string skill = SampleProjectPlannerComposition.TaskFollowUpSkill;
        var project = await host.CreateProjectAsync("LATE", ownerId: host.OwnerId, status: ProjectStatus.Active, deadline: DateTimeOffset.UtcNow.AddDays(-2));
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        var foundation = await host.CreateTaskAsync(project, "Pour the foundation");
        await host.CreateTaskAsync(project, "Build the walls");
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        var projectText = project.ToString("D");
        var late = new NhAiScriptedChatClient()
            .RespondWithFunctionCall("projects_change_status_v1", new { input = new { projectId = project, status = "OnHold" } }, "call-hold")
            .RespondWithText("The walls cannot follow soon after the deadline; I proposed to put the project on hold.");
        host.Model.Use(new RoutingChatClient(
            new SampleAssistantChatClient(),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, "## Skill: task-follow-up")
                && RoutingChatClient.Mentions(messages, options, projectText), late)));
        // The shadow variant's copy of the skill would take the same task; it stays out of this case.
        var stopped = await ChangeSkillAsync(variant, skill, stop: true);
        Assert.True(stopped.Success, $"The variant's skill {skill} did not stop: {string.Join("; ", stopped.AllErrorMessages.Select(error => error.ToString()))}.");
        try
        {
            // A task completed after the deadline starts the follow-up skill; its rules hand the case
            // to the skill's own model, which proposes to put the project on hold.
            await host.DeliverAsync(await host.CompleteTaskByHandAsync(foundation, host.ParticipantId));
            var conversationId = await WaitForThreadAsync(colleague, project, planner);
            var proposal = await WaitForProposalAsync(colleague, conversationId, NhAssistantApprovalStatuses.Pending);
            Assert.Equal(ProjectAiTools.ChangeStatusToolId, proposal.ToolId);
            Assert.NotNull(proposal.RunId);
            // The deferred proposal shows while its run still works: the model answers after it, and
            // the run records how it worked once its turn ended. So the run is read when it ended.
            var handedOver = await WaitForEndedRunAsync(colleague, conversationId, proposal.RunId.Value);
            Assert.True(
                handedOver.Status == NhAssistantRunStatuses.Completed
                    && handedOver.Skill == skill
                    && handedOver.SkillChosenBy == NhAssistantSkillChoosers.Trigger
                    && handedOver.Kind == NhAssistantRunKinds.RuleThenModel,
                $"Expected the handed-over run completed in skill {skill}, chosen by {NhAssistantSkillChoosers.Trigger}, of kind {NhAssistantRunKinds.RuleThenModel}; found {Describe(handedOver)}.");
            // The model worked in the skill: its instructions, only its status tool, the rules' reason.
            Assert.True(late.Requests.Count == 2, $"The skill's model should have answered the handed-over run twice; it was asked {late.Requests.Count} times.");
            var request = late.Requests[0];
            Assert.Contains("The rules handed you a task that was completed after the project's deadline.", request.Options!.Instructions);
            var tools = request.Options.Tools!.Select(tool => tool.Name).ToArray();
            Assert.Contains("projects_change_status_v1", tools);
            Assert.DoesNotContain(tools, name => name.StartsWith("sample-api-gateway_", StringComparison.Ordinal));
            Assert.Contains(request.Messages, message => message.Text.Contains("completed after the project's deadline of", StringComparison.Ordinal));

            // The approver approves; once it executed, the follow-up run continues in the same skill
            // and its rules take the decision as the answer, without a model. The follow-up waits
            // thirty seconds for further decisions; the host's clock moves past them instead.
            var decision = await DecideAsync(colleague, proposal, "approve");
            Assert.True(
                decision.IsSuccessStatusCode,
                $"Approving proposal {proposal.ApprovalId} answered {(int)decision.StatusCode}: {await decision.Content.ReadAsStringAsync()}");
            var debounced = await WaitForEnqueuedRunWithTriggerAsync(colleague, conversationId, NhAssistantTriggerIds.ProposalExecuted);
            await host.AdvanceToDueTimeAsync(debounced.BackgroundOperationId!.Value);
            var followUp = await WaitForRunWithTriggerAsync(colleague, conversationId, NhAssistantTriggerIds.ProposalExecuted);
            Assert.True(
                followUp.Status == NhAssistantRunStatuses.Completed
                    && followUp.Skill == skill
                    && followUp.SkillChosenBy == NhAssistantSkillChoosers.FollowUp
                    && followUp.Kind == NhAssistantRunKinds.Rule,
                $"Expected the follow-up run completed in skill {skill}, chosen by {NhAssistantSkillChoosers.FollowUp}, of kind {NhAssistantRunKinds.Rule}; found {Describe(followUp)}.");
            // The follow-up continues the trigger's work, which nobody asked for: it has no initiator,
            // and the approver who decided lends it no rights.
            Assert.True(
                followUp.InitiatorActorId is null,
                $"The follow-up of trigger work should have no initiator; it names {followUp.InitiatorActorId}.");
            // The follow-up's rules took the decision as the answer without the model.
            Assert.True(
                late.Requests.Count == 2,
                $"The skill's model should not answer the follow-up run; it was asked {late.Requests.Count} times. Runs of the thread: {string.Join("; ", (await RunsAsync(colleague, conversationId)).Select(Describe))}.");
        }
        finally
        {
            host.Model.Use(new SampleAssistantChatClient());
            await ChangeSkillAsync(variant, skill, stop: false);
        }
    }

    /// <summary>Stops or resumes a skill of any agent, the shadow variant included.</summary>
    private async Task<TaskResult<NhAssistantSkillState>> ChangeSkillAsync(string agentId, string skillId, bool stop)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var control = scope.ServiceProvider.GetRequiredService<INhAssistantAgentControl>();
        var operatorId = host.OwnerId.ToString("D");
        return stop
            ? await control.StopSkillAsync(agentId, skillId, operatorId, "Outside this case", CancellationToken.None)
            : await control.ResumeSkillAsync(agentId, skillId, operatorId, null, CancellationToken.None);
    }

    [Fact]
    public async Task An_approver_explains_a_rejection_that_the_next_run_and_the_administrators_report_see()
    {
        // SPM-279
        var project = await host.CreateProjectAsync("FEEDBACK", ownerId: host.OwnerId);
        await host.AddMemberAsync(project, host.ColleagueId, ProjectMemberRole.Approver);
        await host.AddMemberAsync(project, host.ParticipantId, ProjectMemberRole.Participant);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        using var participant = host.CreateClient(host.ParticipantId.ToString());
        using var outsider = host.CreateClient(host.OutsiderId.ToString());
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        var created = Assert.Single(await host.PublishProjectCreatedAsync(project, createdBy: host.OwnerId));
        var conversationId = created.ConversationId!.Value;
        var proposal = await WaitForProposalAsync(owner, conversationId, NhAssistantApprovalStatuses.Pending);
        await WaitForRunCountAsync(owner, conversationId, 1);

        // Rejecting stays one decision; afterwards the approver may say what was wrong.
        var rejection = await DecideAsync(colleague, proposal, "reject");
        Assert.Equal(HttpStatusCode.OK, rejection.StatusCode);
        var rejected = (await rejection.Content.ReadFromJsonAsync<NhAssistantProposalDto>(Json))!;
        Assert.Equal(NhAssistantApprovalStatuses.Rejected, rejected.Status);
        Assert.True(rejected.CanGiveFeedback);
        // People read who decided by name, and the proposal in their own language, whichever
        // culture the headless run worked in.
        Assert.Equal("colleague@sample.localhost", rejected.DecidedByDisplayName);
        var resources = new ResourceManager(typeof(SampleAssistantToolPresenter));
        Assert.Equal(
            resources.GetString("ToolProjectStatusChange", CultureInfo.GetCultureInfo("en-US")),
            rejected.Presentation!.ToolDisplayName);
        // The Angular client names only the language; the assistant picks the supported culture of
        // that language instead of the application's default.
        using (var englishColleague = host.CreateClient(host.ColleagueId.ToString()))
        {
            englishColleague.DefaultRequestHeaders.AcceptLanguage.Clear();
            englishColleague.DefaultRequestHeaders.AcceptLanguage.ParseAdd("en");
            var english = Assert.Single(
                (await englishColleague.GetFromJsonAsync<NhAssistantProposalDto[]>($"/api/assistant/threads/{conversationId}/proposals", Json))!,
                item => item.ApprovalId == proposal.ApprovalId);
            Assert.Equal(
                resources.GetString("ToolProjectStatusChange", CultureInfo.GetCultureInfo("en-US")),
                english.Presentation!.ToolDisplayName);
        }
        using (var dutchColleague = host.CreateClient(host.ColleagueId.ToString()))
        {
            dutchColleague.DefaultRequestHeaders.AcceptLanguage.Clear();
            dutchColleague.DefaultRequestHeaders.AcceptLanguage.ParseAdd("nl-NL");
            var dutch = Assert.Single(
                (await dutchColleague.GetFromJsonAsync<NhAssistantProposalDto[]>($"/api/assistant/threads/{conversationId}/proposals", Json))!,
                item => item.ApprovalId == proposal.ApprovalId);
            Assert.Equal(
                resources.GetString("ToolProjectStatusChange", CultureInfo.GetCultureInfo("nl-NL")),
                dutch.Presentation!.ToolDisplayName);
        }

        var feedbackPath = $"/api/assistant/approvals/{proposal.ApprovalId}/feedback";
        var request = new NhAssistantProposalFeedbackRequest(
            NhAssistantProposalFeedbackCategories.NotNow,
            "Wait for the budget review before activating.");
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.PutAsJsonAsync(feedbackPath, request, Json)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await participant.PutAsJsonAsync(feedbackPath, request, Json)).StatusCode);
        var given = await colleague.PutAsJsonAsync(feedbackPath, request, Json);
        Assert.Equal(HttpStatusCode.OK, given.StatusCode);
        var feedback = (await given.Content.ReadFromJsonAsync<NhAssistantProposalFeedbackDto>(Json))!;
        Assert.Equal(NhAssistantProposalFeedbackGroups.RightButNotNow, feedback.Group);

        // Each person sees their own feedback on the proposal; others see none.
        var colleagueView = Assert.Single(
            (await colleague.GetFromJsonAsync<NhAssistantProposalDto[]>($"/api/assistant/threads/{conversationId}/proposals", Json))!,
            item => item.ApprovalId == proposal.ApprovalId);
        Assert.Equal(NhAssistantProposalFeedbackCategories.NotNow, colleagueView.Feedback!.Category);
        var participantView = Assert.Single(
            (await participant.GetFromJsonAsync<NhAssistantProposalDto[]>($"/api/assistant/threads/{conversationId}/proposals", Json))!,
            item => item.ApprovalId == proposal.ApprovalId);
        Assert.Null(participantView.Feedback);
        Assert.False(participantView.CanGiveFeedback);
        await using (var scope = host.Services.CreateAsyncScope())
        {
            Assert.Contains(
                scope.ServiceProvider.GetServices<INhAssistantProposalFeedbackSink>(),
                sink => sink is SampleProposalFeedbackLog);
        }

        // The next run on the project starts from the rejection and the approver's words.
        var model = new NhAiScriptedChatClient().RespondWithText("The budget review is still open, so I propose nothing yet.");
        host.Model.Use(model);
        try
        {
            var restart = await participant.PostAsJsonAsync(
                "/api/assistant/threads/start",
                new NhAssistantStartAgentRequest(SampleIntakeReviewerComposition.AgentId, ProjectSubjects.Type, project.ToString("D"), "Check the project again."),
                Json);
            Assert.Equal(HttpStatusCode.Accepted, restart.StatusCode);
            await WaitForRunCountAsync(owner, conversationId, 2);
            var continuity = model.Requests[^1].Messages
                .Select(message => message.Text)
                .Single(text => text.Contains("<agent-continuity>", StringComparison.Ordinal));
            Assert.Contains("<rejected-proposals>", continuity);
            Assert.Contains("not-now (right-but-not-now): \"Wait for the budget review before activating.\"", continuity);
        }
        finally
        {
            host.Model.Use(new SampleAssistantChatClient());
        }

        // Administrators read the rejection rate and the feedback per tool and agent version.
        var reportPath = $"/api/assistant/admin/agents/{SampleIntakeReviewerComposition.AgentId}/feedback";
        Assert.Equal(HttpStatusCode.Forbidden, (await colleague.GetAsync(reportPath + "/summary")).StatusCode);
        var summary = (await administrator.GetFromJsonAsync<NhAssistantFeedbackSummaryDto>(reportPath + "/summary", Json))!;
        Assert.Contains(summary.Rows, row => row.ToolId == ProjectAiTools.ChangeStatusToolId
            && row.Rejected > 0
            && row.RejectionRate is > 0
            && row.RejectedWithFeedback >= 1
            && row.Categories.Any(category => category.Category == NhAssistantProposalFeedbackCategories.NotNow));
        var list = (await administrator.GetFromJsonAsync<NhAssistantFeedbackListDto>(reportPath + "?category=not-now", Json))!;
        var listed = Assert.Single(list.Items, entry => entry.ApprovalId == proposal.ApprovalId);
        Assert.Equal("Wait for the budget review before activating.", listed.Text);
        Assert.Equal(host.ColleagueId.ToString(), listed.AuthorActorId);
        Assert.Equal("colleague@sample.localhost", listed.AuthorDisplayName);
        Assert.NotNull(listed.Presentation);

        using var export = await administrator.GetAsync(reportPath + "/export");
        Assert.Equal(HttpStatusCode.OK, export.StatusCode);
        Assert.Equal("application/x-ndjson", export.Content.Headers.ContentType?.MediaType);
        var exported = (await export.Content.ReadAsStringAsync())
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => JsonSerializer.Deserialize<NhAssistantFeedbackExportRecord>(line, Json)!)
            .Single(record => record.Feedback.ApprovalId == proposal.ApprovalId);
        Assert.Contains(project.ToString("D"), exported.Arguments.GetRawText(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_project_shows_its_agent_work_and_a_project_list_counts_it_in_one_request()
    {
        // SPM-280
        var busy = await host.CreateProjectAsync("SUBJECT-BUSY", ownerId: host.OwnerId);
        var quiet = await host.CreateProjectAsync("SUBJECT-QUIET", ownerId: host.OwnerId);
        await host.AddMemberAsync(busy, host.ColleagueId, ProjectMemberRole.Approver);
        await host.AddMemberAsync(quiet, host.ParticipantId, ProjectMemberRole.Participant);
        await host.AddMemberAsync(quiet, host.ReaderId, ProjectMemberRole.Reader);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var colleague = host.CreateClient(host.ColleagueId.ToString());
        using var participant = host.CreateClient(host.ParticipantId.ToString());
        using var reader = host.CreateClient(host.ReaderId.ToString());
        using var outsider = host.CreateClient(host.OutsiderId.ToString());
        var created = Assert.Single(await host.PublishProjectCreatedAsync(busy, createdBy: host.OwnerId));
        var proposal = await WaitForProposalAsync(owner, created.ConversationId!.Value, NhAssistantApprovalStatuses.Pending);

        // The project page reads all agent work on the project in one request, with live rights:
        // the approver decides, the creator is kept out by four eyes.
        var work = (await colleague.GetFromJsonAsync<NhAssistantSubjectWorkDto>($"/api/assistant/subjects/project/{busy:D}/work", Json))!;
        Assert.Equal("approver", work.Role);
        var reviewer = Assert.Single(work.Agents);
        Assert.Equal(SampleIntakeReviewerComposition.AgentId, reviewer.AgentId);
        Assert.Equal(created.ConversationId, reviewer.Thread!.ConversationId);
        var open = Assert.Single(work.OpenProposals);
        Assert.Equal(proposal.ApprovalId, open.Proposal.ApprovalId);
        Assert.True(open.CanDecide);
        var ownerWork = (await owner.GetFromJsonAsync<NhAssistantSubjectWorkDto>($"/api/assistant/subjects/project/{busy:D}/work", Json))!;
        Assert.Equal(NhAssistantErrorCodes.FourEyesRequired, Assert.Single(ownerWork.OpenProposals).ReasonCode);
        Assert.Equal(HttpStatusCode.NotFound, (await outsider.GetAsync($"/api/assistant/subjects/project/{busy:D}/work")).StatusCode);

        // A project list asks for every visible project at once.
        var summary = await colleague.PostAsJsonAsync(
            "/api/assistant/subjects/project/summary",
            new NhAssistantSubjectSummaryRequest([quiet.ToString("D"), busy.ToString("D")]),
            Json);
        Assert.Equal(HttpStatusCode.OK, summary.StatusCode);
        var counts = (await summary.Content.ReadFromJsonAsync<NhAssistantSubjectSummaryListDto>(Json))!.Items;
        Assert.Equal(0, counts[0].OpenProposals);
        Assert.Equal(1, counts[1].OpenProposals);
        Assert.Equal(1, counts[1].ProposalsToDecide);
        var outsiderCounts = (await (await outsider.PostAsJsonAsync(
                "/api/assistant/subjects/project/summary",
                new NhAssistantSubjectSummaryRequest([busy.ToString("D")]),
                Json))
            .Content.ReadFromJsonAsync<NhAssistantSubjectSummaryListDto>(Json))!.Items;
        Assert.Equal(0, Assert.Single(outsiderCounts).OpenProposals);

        // Opening the conversation about a project the reviewer never worked on creates its thread
        // without a run; a reader may not create it.
        var openRequest = new NhAssistantOpenThreadRequest(SampleIntakeReviewerComposition.AgentId, ProjectSubjects.Type, quiet.ToString("D"));
        Assert.Equal(HttpStatusCode.Forbidden, (await reader.PostAsJsonAsync("/api/assistant/threads/open", openRequest, Json)).StatusCode);
        var opened = await participant.PostAsJsonAsync("/api/assistant/threads/open", openRequest, Json);
        Assert.Equal(HttpStatusCode.OK, opened.StatusCode);
        var lookup = (await opened.Content.ReadFromJsonAsync<NhAssistantThreadLookupDto>(Json))!;
        Assert.NotNull(lookup.Thread);
        Assert.Null(lookup.Thread!.ActiveRun);
        var runs = (await participant.GetFromJsonAsync<NhAssistantRunListDto>($"/api/assistant/threads/{lookup.Thread.ConversationId}/runs", Json))!;
        Assert.Empty(runs.Items);
        var again = (await (await reader.PostAsJsonAsync("/api/assistant/threads/open", openRequest, Json))
            .Content.ReadFromJsonAsync<NhAssistantThreadLookupDto>(Json))!;
        Assert.Equal(lookup.Thread.ConversationId, again.Thread!.ConversationId);
    }

    [Fact]
    public async Task The_owner_who_starts_the_intake_reviewer_by_hand_sees_its_run_start_and_end_live()
    {
        // SPM-280: the project page refreshes its suggestions and run timeline on AgentWorkChanged.
        // Nobody changed the members of a new project, so the assistant has no member snapshot of
        // it yet, and the owner never opened the reviewer's thread.
        var project = await host.CreateProjectAsync("LIVE-START", ownerId: host.OwnerId);
        var updates = Channel.CreateUnbounded<NhAssistantLiveAgentWorkDto>();
        await using var hub = await host.ConnectAssistantHubAsync(host.OwnerId.ToString());
        hub.On<NhAssistantLiveAgentWorkDto>(nameof(INhAssistantHubClient.AgentWorkChanged), update => updates.Writer.TryWrite(update));
        using var owner = host.CreateClient(host.OwnerId.ToString());

        // The reviewer looks and proposes nothing, so no notification reaches anyone. Only the run the
        // owner starts gets that one scripted answer, by the message it starts with: the intake review
        // of a project that an earlier test published can still be on its way, and it keeps the
        // sample's own model.
        const string startMessage = "Have a look at this project.";
        var script = new NhAiScriptedChatClient().RespondWithText("The project needs nothing from me yet.");
        host.Model.Use(new RoutingChatClient(
            new SampleAssistantChatClient(),
            ((messages, options) => RoutingChatClient.Mentions(messages, options, startMessage), script)));
        try
        {
            var started = await owner.PostAsJsonAsync(
                "/api/assistant/threads/start",
                new NhAssistantStartAgentRequest(SampleIntakeReviewerComposition.AgentId, ProjectSubjects.Type, project.ToString("D"), startMessage),
                Json);
            Assert.Equal(HttpStatusCode.Accepted, started.StatusCode);
            var receipt = (await started.Content.ReadFromJsonAsync<NhAssistantTriggerReceiptDto>(Json))!;

            // The owner still hears that the run started and that it ended, without reloading.
            var seen = await ReadRunUpdatesAsync(updates.Reader, receipt.RunId!.Value, count: 2);
            Assert.All(seen, update =>
            {
                Assert.Equal(receipt.ConversationId, update.ConversationId);
                Assert.Equal(ProjectSubjects.Type, update.SubjectType);
                Assert.Equal(project.ToString("D"), update.SubjectId);
            });

            // Reloading on the update shows the ended run.
            var completed = await WaitForRunAsync(owner, receipt.ConversationId!.Value, NhAssistantRunStatuses.Completed);
            Assert.Equal(receipt.RunId, completed.Id);
            // The scripted answer went to that run and to no other.
            Assert.Single(script.Requests);
        }
        finally
        {
            host.Model.Use(new SampleAssistantChatClient());
        }
    }

    [Fact]
    public async Task People_find_their_own_projects_by_name_and_read_the_project_type_named_and_linked()
    {
        // SPM-301: the project subject type has English and Dutch names, stands for the Project
        // entity, links to the portal's page of a project's agent work and is searched by its
        // resolver, which looks among the caller's own projects.
        var owned = await host.CreateProjectAsync("FINDABLE", ownerId: host.OwnerId);
        var shared = await host.CreateProjectAsync("FINDABLE", ownerId: host.ColleagueId);
        await host.AddMemberAsync(shared, host.OwnerId, ProjectMemberRole.Reader);
        await host.CreateProjectAsync("FINDABLE", ownerId: host.ColleagueId);
        using var owner = host.CreateClient(host.OwnerId.ToString());
        using var outsider = host.CreateClient(host.OutsiderId.ToString());

        // Any case of the name finds the projects the owner owns or is a member of, never a
        // colleague's own project; each result links to the project's page.
        var found = (await owner.GetFromJsonAsync<NhAssistantSubjectSearchDto>(
            "/api/assistant/subjects/project/search?query=findable%20PROJ&limit=10",
            Json))!;
        Assert.Equal(ProjectSubjects.Type, found.SubjectType);
        Assert.Equal(
            new[] { owned, shared }.Select(id => id.ToString("D")).Order(StringComparer.Ordinal),
            found.Items.Select(item => item.Id).Order(StringComparer.Ordinal));
        var ownedResult = Assert.Single(found.Items, item => item.Id == owned.ToString("D"));
        Assert.EndsWith(" — FINDABLE project", ownedResult.DisplayName);
        Assert.Equal(host.DivisionId, ownedResult.DivisionId);
        Assert.Equal(NhAiSubjectInfo.CreateScopeKey(null, host.DivisionId), ownedResult.ScopeKey);
        Assert.Equal($"/management/intake-reviews?project={owned:D}", ownedResult.Link);
        Assert.Empty((await outsider.GetFromJsonAsync<NhAssistantSubjectSearchDto>(
            "/api/assistant/subjects/project/search?query=findable",
            Json))!.Items);
        using (var tooShort = await owner.GetAsync("/api/assistant/subjects/project/search?query=f"))
        {
            Assert.Equal(HttpStatusCode.BadRequest, tooShort.StatusCode);
        }

        // The thread and the work on a project name the type in the reader's language and link to it.
        using var opened = await owner.PostAsJsonAsync(
            "/api/assistant/threads/open",
            new NhAssistantOpenThreadRequest(SampleIntakeReviewerComposition.AgentId, ProjectSubjects.Type, owned.ToString("D")),
            Json);
        Assert.Equal(HttpStatusCode.OK, opened.StatusCode);
        var thread = (await opened.Content.ReadFromJsonAsync<NhAssistantThreadLookupDto>(Json))!.Thread!;
        Assert.Equal("Project", thread.SubjectTypeName);
        Assert.Equal(ownedResult.Link, thread.SubjectLink);
        var work = (await owner.GetFromJsonAsync<NhAssistantSubjectWorkDto>($"/api/assistant/subjects/project/{owned:D}/work", Json))!;
        Assert.Equal("Project", work.SubjectTypeName);
        Assert.Equal(ownedResult.Link, work.SubjectLink);

        // The run catalog describes the type for the administration, in Dutch for a Dutch reader.
        using var administrator = host.CreateClient(host.OwnerId.ToString(), admin: true);
        administrator.DefaultRequestHeaders.AcceptLanguage.Clear();
        administrator.DefaultRequestHeaders.AcceptLanguage.ParseAdd("nl-NL");
        var catalog = (await administrator.GetFromJsonAsync<NhAssistantRunCatalogDto>("/api/assistant/admin/run-catalog", Json))!;
        // The names come from the application's resources, as its other assistant texts do.
        var dutch = CultureInfo.GetCultureInfo("nl-NL");
        var resources = new ResourceManager(typeof(SampleAssistantToolPresenter));
        Assert.Equal(
            new NhAssistantSubjectTypeDto(
                ProjectSubjects.Type,
                resources.GetString("SubjectTypeProject", dutch)!,
                resources.GetString("SubjectTypeProjects", dutch)!,
                nameof(Project),
                typeof(Project).FullName,
                ProjectSubjects.LinkTemplate,
                Searchable: true,
                IsSystem: false),
            Assert.Single(catalog.SubjectTypes, type => type.Id == ProjectSubjects.Type));
    }

    /// <summary>
    /// Reads live updates until <paramref name="count"/> of them named the run.
    /// </summary>
    private static async Task<NhAssistantLiveAgentWorkDto[]> ReadRunUpdatesAsync(
        ChannelReader<NhAssistantLiveAgentWorkDto> updates,
        Guid runId,
        int count)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        var seen = new List<NhAssistantLiveAgentWorkDto>();
        try
        {
            while (seen.Count < count)
            {
                var update = await updates.ReadAsync(timeout.Token);
                if (update.Reason == "run" && update.RunId == runId)
                {
                    seen.Add(update);
                }
            }
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            throw new TimeoutException($"{seen.Count} of {count} live updates about run {runId} arrived.");
        }

        return seen.ToArray();
    }

    /// <summary>
    /// Waits until the thread has at least <paramref name="count"/> runs and every run has ended.
    /// </summary>
    /// <param name="whileWaiting">Runs between two polls, such as
    /// <see cref="AssistantAgentRunSampleHost.AdvanceToNextAgentRetryAsync"/>.</param>
    private static async Task<NhAssistantRunDto[]> WaitForRunCountAsync(
        HttpClient client,
        Guid conversationId,
        int count,
        Func<Task>? whileWaiting = null)
    {
        var started = DateTimeOffset.UtcNow;
        var deadline = started.AddSeconds(90);
        NhAssistantRunDto[] runs = [];
        while (DateTimeOffset.UtcNow < deadline)
        {
            runs = (await client.GetFromJsonAsync<NhAssistantRunListDto>($"/api/assistant/threads/{conversationId}/runs", Json))?.Items.ToArray() ?? [];
            if (runs.Length >= count && runs.All(HasEnded))
            {
                return runs;
            }

            await NextPollAsync(whileWaiting);
        }

        throw new TimeoutException(
            $"Waited {Elapsed(started)} for {count} ended runs in thread {conversationId}; it last had {runs.Length}: {string.Join("; ", runs.Select(Describe))}.");
    }

    /// <summary>
    /// How long a wait that started at <paramref name="started"/> took, for its failure message.
    /// </summary>
    private static string Elapsed(DateTimeOffset started)
    {
        return (DateTimeOffset.UtcNow - started).TotalSeconds.ToString("0.0", CultureInfo.InvariantCulture) + " s";
    }

    /// <summary>
    /// What a wait does between two polls: <paramref name="whileWaiting"/> moves the work along,
    /// such as the host's clock past a run's backoff, and the wait pauses for the poll interval.
    /// </summary>
    private static async Task NextPollAsync(Func<Task>? whileWaiting)
    {
        if (whileWaiting is not null)
        {
            await whileWaiting();
        }

        await Task.Delay(AssistantAgentRunSampleHost.PollInterval);
    }

    /// <summary>
    /// A run has ended once its status is terminal: it records its kind and usage when its turn
    /// ended, before its end, and stores the summary the next run of the thread starts from in the
    /// same write as its end.
    /// </summary>
    private static bool HasEnded(NhAssistantRunDto run)
    {
        return NhAssistantRunStatuses.IsTerminal(run.Status);
    }

    /// <summary>
    /// Waits until the run has ended (see <see cref="HasEnded"/>), so what it recorded when its turn
    /// ended, such as its kind and usage, is final.
    /// </summary>
    private static async Task<NhAssistantRunDto> WaitForEndedRunAsync(HttpClient client, Guid conversationId, Guid runId)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(90);
        NhAssistantRunDto[] runs = [];
        while (DateTimeOffset.UtcNow < deadline)
        {
            runs = await RunsAsync(client, conversationId);
            if (runs.FirstOrDefault(run => run.Id == runId) is { } found && HasEnded(found))
            {
                return found;
            }

            await Task.Delay(AssistantAgentRunSampleHost.PollInterval);
        }

        throw new TimeoutException(
            $"Run {runId} did not end within 90 seconds. Runs of the thread: {string.Join("; ", runs.Select(Describe))}.");
    }

    /// <summary>
    /// A run as a failure message names it: id, trigger, status and failure, skill and kind.
    /// </summary>
    private static string Describe(NhAssistantRunDto run)
    {
        return $"run {run.Id} of trigger {run.TriggerId}: {run.Status}"
            + (run.FailureCode is null ? string.Empty : $" ({run.FailureClass}/{run.FailureCode})")
            + $", skill {run.Skill ?? "none"} chosen by {run.SkillChosenBy ?? "nobody"}, kind {run.Kind}"
            + $", attempt {run.Attempt}, created {run.CreatedAt:HH:mm:ss.fff}"
            + (run.StartedAt is { } startedAt ? $", started {startedAt:HH:mm:ss.fff}" : ", not started")
            + (run.Summary is null ? ", no summary yet" : string.Empty);
    }

    /// <summary>
    /// A proposal as a failure message names it: approval id, tool, policy, status and run.
    /// </summary>
    private static string Describe(NhAssistantProposalDto proposal)
    {
        return $"proposal {proposal.ApprovalId} of tool {proposal.ToolId} under policy {proposal.PolicyId ?? "none"}: {proposal.Status}, of run {proposal.RunId?.ToString() ?? "none"}";
    }

    private static Task<HttpResponseMessage> PostWebhookAsync(HttpClient client, byte[] body, string deliveryId, string secret)
    {
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString(System.Globalization.CultureInfo.InvariantCulture);
        var prefix = System.Text.Encoding.UTF8.GetBytes(timestamp + "." + deliveryId + ".");
        var signature = Convert.ToHexStringLower(System.Security.Cryptography.HMACSHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes(secret),
            (byte[])[.. prefix, .. body]));
        var request = new HttpRequestMessage(
            HttpMethod.Post,
            "/api/assistant/triggers/" + SampleIntakeReviewerComposition.ReviewBoardTriggerId)
        {
            Content = new ByteArrayContent(body)
        };
        request.Content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/json");
        request.Headers.Add("X-NH-Timestamp", timestamp);
        request.Headers.Add("X-NH-Delivery", deliveryId);
        request.Headers.Add("X-NH-Signature", "sha256=" + signature);
        return client.SendAsync(request);
    }

    /// <summary>
    /// Waits until the agent has a thread about the project that the client sees.
    /// </summary>
    /// <param name="whileWaiting">Runs between two polls, such as
    /// <see cref="AssistantAgentRunSampleHost.AdvanceToNextAgentRetryAsync"/>.</param>
    private static async Task<Guid> WaitForThreadAsync(
        HttpClient client,
        Guid projectId,
        string agentId = SampleIntakeReviewerComposition.AgentId,
        Func<Task>? whileWaiting = null)
    {
        var started = DateTimeOffset.UtcNow;
        var deadline = started.AddSeconds(90);
        while (DateTimeOffset.UtcNow < deadline)
        {
            var lookup = await client.GetFromJsonAsync<NhAssistantThreadLookupDto>(
                $"/api/assistant/threads?agentId={agentId}&subjectType={ProjectSubjects.Type}&subjectId={projectId:D}",
                Json);
            if (lookup?.Thread is { } thread)
            {
                return thread.ConversationId;
            }

            await NextPollAsync(whileWaiting);
        }

        throw new TimeoutException(
            $"Waited {Elapsed(started)} for a thread of agent {agentId} about project {projectId}; the last lookup found none.");
    }

    /// <summary>
    /// Waits until the replay ended.
    /// </summary>
    /// <param name="whileWaiting">Runs between two polls, such as
    /// <see cref="AssistantAgentRunSampleHost.AdvanceToNextAgentRetryAsync"/>.</param>
    private static async Task<NhAssistantReplayDto> WaitForReplayAsync(
        HttpClient client,
        string variantId,
        Guid replayId,
        Func<Task>? whileWaiting = null)
    {
        var started = DateTimeOffset.UtcNow;
        var deadline = started.AddSeconds(90);
        NhAssistantReplayDto? replay = null;
        while (DateTimeOffset.UtcNow < deadline)
        {
            var list = await client.GetFromJsonAsync<NhAssistantReplayListDto>($"/api/assistant/admin/agents/{variantId}/replays", Json);
            replay = list?.Items.FirstOrDefault(item => item.Id == replayId);
            if (replay is not null && replay.Status != NhAssistantReplayStatuses.Running)
            {
                return replay;
            }

            await NextPollAsync(whileWaiting);
        }

        var seen = replay is null
            ? "the variant's replays do not list it"
            : $"it is still {replay.Status} with {replay.RunsReplayed} runs replayed and {replay.RunsSkipped} skipped of at most {replay.MaxRuns}, period {replay.From:O} to {replay.To:O}";
        throw new TimeoutException($"Waited {Elapsed(started)} for replay {replayId} into agent {variantId} to end; {seen}.");
    }

    /// <summary>
    /// Waits until the thread has an ended run of <paramref name="triggerId"/>.
    /// </summary>
    /// <param name="whileWaiting">Runs between two polls, such as
    /// <see cref="AssistantAgentRunSampleHost.AdvanceToNextAgentRetryAsync"/>.</param>
    private static async Task<NhAssistantRunDto> WaitForRunWithTriggerAsync(
        HttpClient client,
        Guid conversationId,
        string triggerId,
        Func<Task>? whileWaiting = null)
    {
        var started = DateTimeOffset.UtcNow;
        var deadline = started.AddSeconds(90);
        NhAssistantRunDto[] runs = [];
        while (DateTimeOffset.UtcNow < deadline)
        {
            runs = (await client.GetFromJsonAsync<NhAssistantRunListDto>($"/api/assistant/threads/{conversationId}/runs", Json))?.Items.ToArray() ?? [];
            if (runs.FirstOrDefault(run => run.TriggerId == triggerId && HasEnded(run)) is { } found)
            {
                return found;
            }

            await NextPollAsync(whileWaiting);
        }

        throw new TimeoutException(
            $"Waited {Elapsed(started)} for an ended run of trigger {triggerId} in thread {conversationId}; it last had {runs.Length} runs: {string.Join("; ", runs.Select(Describe))}.");
    }

    /// <summary>
    /// Waits until the thread has a run of <paramref name="triggerId"/> whose background operation
    /// was enqueued, so its due time is known.
    /// </summary>
    private static async Task<NhAssistantRunDto> WaitForEnqueuedRunWithTriggerAsync(HttpClient client, Guid conversationId, string triggerId)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(90);
        NhAssistantRunDto[] runs = [];
        while (DateTimeOffset.UtcNow < deadline)
        {
            runs = (await client.GetFromJsonAsync<NhAssistantRunListDto>($"/api/assistant/threads/{conversationId}/runs", Json))?.Items.ToArray() ?? [];
            if (runs.FirstOrDefault(run => run.TriggerId == triggerId && run.BackgroundOperationId is not null) is { } found)
            {
                return found;
            }

            await Task.Delay(AssistantAgentRunSampleHost.PollInterval);
        }

        throw new TimeoutException(
            $"The thread has no enqueued run of trigger {triggerId} within 90 seconds. Runs of the thread: {string.Join("; ", runs.Select(Describe))}.");
    }

    /// <summary>
    /// Waits until the thread has a run in <paramref name="status"/>.
    /// </summary>
    /// <param name="whileWaiting">Runs between two polls, such as
    /// <see cref="AssistantAgentRunSampleHost.AdvanceToNextAgentRetryAsync"/>.</param>
    private static async Task<NhAssistantRunDto> WaitForRunAsync(
        HttpClient client,
        Guid conversationId,
        string status,
        Func<Task>? whileWaiting = null)
    {
        var started = DateTimeOffset.UtcNow;
        var deadline = started.AddSeconds(90);
        NhAssistantRunDto[] runs = [];
        var lastRead = "none";
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync($"/api/assistant/threads/{conversationId}/runs");
            lastRead = ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture);
            if (response.IsSuccessStatusCode)
            {
                runs = (await response.Content.ReadFromJsonAsync<NhAssistantRunListDto>(Json))?.Items.ToArray() ?? [];
                if (runs.FirstOrDefault(item => item.Status == status) is { } match)
                {
                    return match;
                }
            }

            await NextPollAsync(whileWaiting);
        }

        throw new TimeoutException(
            $"Waited {Elapsed(started)} for a run in thread {conversationId} to reach '{status}'; the last read answered {lastRead} with {runs.Length} runs: {string.Join("; ", runs.Select(Describe))}.");
    }

    private static async Task<NhAssistantConversationDto> ReadConversationAsync(HttpClient client, Guid conversationId)
    {
        using var response = await client.GetAsync($"/api/assistant/conversations/{conversationId}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(NhAssistantJsonSerializerContext.Default.NhAssistantConversationDto))!;
    }

    private static string TextOf(NhAssistantMessageDto message)
    {
        return string.Concat(message.Parts.OfType<NhAssistantTextPartDto>().Select(part => part.Text));
    }

    private async Task<NhAssistantAgentState> ChangeShadowAsync(string agentId, SampleShadowChange change, string? reason)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var changed = await scope.ServiceProvider.GetRequiredService<SampleAgentMaintenanceService>()
            .ChangeShadowAsync(agentId, change, host.OwnerId, reason, CancellationToken.None);
        Assert.NotNull(changed);
        Assert.True(changed.Success);
        return changed.Data!;
    }

    private async Task<NhAssistantSkillState> ChangeSkillShadowAsync(string agentId, string skillId, SampleShadowChange change, string? reason)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var changed = await scope.ServiceProvider.GetRequiredService<SampleAgentMaintenanceService>()
            .ChangeSkillShadowAsync(agentId, skillId, change, host.OwnerId, reason, CancellationToken.None);
        Assert.NotNull(changed);
        Assert.True(changed.Success);
        return changed.Data!;
    }

    private async Task<TaskResult> ConfigureAgentsAsync(Func<SampleAgentConfigurationService, Task<TaskResult>> action)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<SampleAgentConfigurationService>());
    }

    private async Task<TaskResult<T>> ConfigureAgentsAsync<T>(Func<SampleAgentConfigurationService, Task<TaskResult<T>>> action)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<SampleAgentConfigurationService>());
    }

    private async Task<TaskResult<NhAssistantAgentState>> ChangeServiceAccountAsync(string agentId, Guid? accountId, string? reason)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var changed = await scope.ServiceProvider.GetRequiredService<SampleAgentMaintenanceService>()
            .ChangeServiceAccountAsync(agentId, accountId, host.OwnerId, reason, CancellationToken.None);
        Assert.NotNull(changed);
        return changed;
    }

    /// <summary>
    /// SPM-293: waits until an administrator sees the agent's shadow thread of the project.
    /// </summary>
    private static async Task<Guid> WaitForShadowThreadAsync(HttpClient administrator, Guid projectId, string agentId)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(90);
        while (DateTimeOffset.UtcNow < deadline)
        {
            var work = await administrator.GetFromJsonAsync<NhAssistantSubjectWorkDto>($"/api/assistant/subjects/project/{projectId:D}/work", Json);
            if (work?.Agents.FirstOrDefault(agent => agent.AgentId == agentId)?.ShadowThread is { } thread)
            {
                Assert.True(thread.Shadow);
                return thread.ConversationId;
            }

            await Task.Delay(AssistantAgentRunSampleHost.PollInterval);
        }

        throw new TimeoutException($"No shadow thread of agent {agentId} was created for project {projectId}.");
    }

    private async Task<NhAssistantAgentState> ChangeAgentAsync(string agentId, SampleAgentStateChange change, string? reason)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var changed = await scope.ServiceProvider.GetRequiredService<SampleAgentMaintenanceService>()
            .ChangeAsync(agentId, change, host.OwnerId, reason, CancellationToken.None);
        Assert.NotNull(changed);
        Assert.True(changed.Success);
        return changed.Data!;
    }

    /// <summary>
    /// The agent's thread of the project, or <see langword="null"/> while it has none.
    /// </summary>
    private static async Task<Guid?> ThreadOfAsync(HttpClient client, Guid projectId, string agentId)
    {
        var lookup = await client.GetFromJsonAsync<NhAssistantThreadLookupDto>(
            $"/api/assistant/threads?agentId={agentId}&subjectType={ProjectSubjects.Type}&subjectId={projectId:D}",
            Json);
        return lookup?.Thread?.ConversationId;
    }

    private async Task<NhAssistantAgentState> AgentStateAsync(string agentId)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var states = await scope.ServiceProvider.GetRequiredService<SampleAgentMaintenanceService>().ListAsync(CancellationToken.None);
        return states.Single(state => state.AgentId == agentId);
    }

    private static async Task<NhAssistantRunDto[]> RunsAsync(HttpClient client, Guid conversationId)
    {
        return (await client.GetFromJsonAsync<NhAssistantRunListDto>($"/api/assistant/threads/{conversationId}/runs", Json))?.Items.ToArray() ?? [];
    }

    private static Task<HttpResponseMessage> DecideAsync(HttpClient client, NhAssistantProposalDto proposal, string decision)
    {
        return client.PostAsJsonAsync(
            $"/api/assistant/approvals/{proposal.ApprovalId}/decisions",
            new NhAssistantProposalDecisionRequest(decision, proposal.ProposalHash, "Sample decision"),
            Json);
    }

    /// <summary>
    /// Delivers a reply as the messaging provider does, without a sign-in.
    /// </summary>
    private static Task<HttpResponseMessage> ReplyAsync(HttpClient client, string deliveryId, string token, string text)
    {
        return client.PostAsJsonAsync(
            "/approval-replies",
            new ApprovalReplyMutateModel { DeliveryId = deliveryId, Token = token, Text = text },
            Json);
    }

    private static string? FirstCode(TaskResult result)
    {
        Assert.False(result.Success);
        return result.GetResultItems().Select(item => item.Name).FirstOrDefault(name => !string.IsNullOrWhiteSpace(name));
    }

    /// <summary>
    /// Waits until the thread has a proposal in <paramref name="status"/>, of
    /// <paramref name="toolId"/> when it is given.
    /// </summary>
    /// <param name="whileWaiting">Runs between two polls, such as
    /// <see cref="AssistantAgentRunSampleHost.AdvanceToNextAgentRetryAsync"/>.</param>
    private static async Task<NhAssistantProposalDto> WaitForProposalAsync(
        HttpClient client,
        Guid conversationId,
        string status,
        string? toolId = null,
        Func<Task>? whileWaiting = null)
    {
        var started = DateTimeOffset.UtcNow;
        var deadline = started.AddSeconds(90);
        NhAssistantProposalDto[] proposals = [];
        var lastRead = "none";
        while (DateTimeOffset.UtcNow < deadline)
        {
            using var response = await client.GetAsync($"/api/assistant/threads/{conversationId}/proposals");
            lastRead = ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture);
            if (response.IsSuccessStatusCode)
            {
                proposals = await response.Content.ReadFromJsonAsync<NhAssistantProposalDto[]>(Json) ?? [];
                if (proposals.FirstOrDefault(item => item.Status == status && (toolId is null || item.ToolId == toolId)) is { } match)
                {
                    return match;
                }
            }

            await NextPollAsync(whileWaiting);
        }

        throw new TimeoutException(
            $"Waited {Elapsed(started)} for a proposal{(toolId is null ? string.Empty : " of tool " + toolId)} in thread {conversationId} to reach '{status}'; "
            + $"the last read answered {lastRead} with {proposals.Length}: {string.Join("; ", proposals.Select(Describe))}. "
            + await DescribeRunsAsync(client, conversationId));
    }

    /// <summary>
    /// The runs of the thread as a failure message names them, or why the client cannot read them.
    /// </summary>
    private static async Task<string> DescribeRunsAsync(HttpClient client, Guid conversationId)
    {
        using var response = await client.GetAsync($"/api/assistant/threads/{conversationId}/runs");
        if (!response.IsSuccessStatusCode)
        {
            return $"Its runs could not be read ({(int)response.StatusCode}).";
        }

        var runs = (await response.Content.ReadFromJsonAsync<NhAssistantRunListDto>(Json))?.Items.ToArray() ?? [];
        return $"Its {runs.Length} runs: {string.Join("; ", runs.Select(Describe))}.";
    }
}

/// <summary>
/// The assistant sample host with the platform's background operations on Hangfire in memory and
/// the intake reviewer of Program.cs. The host's database is a copy of the migrated sample
/// database, so the background-operation dispatcher finds its tables from its first poll. Derived
/// hosts, such as the one of the files evidence, add compositions of Program.cs.
/// </summary>
public class AssistantAgentRunSampleHost(SamplePostgreSqlServer postgreSql) : AssistantCollaborationSampleHost(postgreSql)
{
    public const string JwtIssuer = "sample-project-management";

    /// <summary>
    /// SPM-419 (AO-25): the public address of the assistant's endpoints, as the sample's development settings name it
    /// (<c>NewHeap:AI:Assistant:PublicBaseUrl</c>), so the platform reports every webhook trigger's full address.
    /// </summary>
    public const string PublicBaseUrl = "https://sample-project-management-api.dev.localhost:5281/api/assistant";

    /// <summary>
    /// SPM-251: the host signs its access tokens with ES256. The private key exists only in this
    /// process, as the secrets file holds it in a real deployment; other hosts validate the tokens
    /// with the public key the host publishes (<c>MapNewHeapJwks</c>) and cannot mint any.
    /// </summary>
    public const string JwtSigningKeyId = "sample-2026-10";

    private static readonly string JwtSigningPrivateKey = CreateSigningKey();
    private readonly InMemoryStorage _hangfireStorage = new();

    public Guid ReaderId { get; } = Guid.NewGuid();

    public Guid ParticipantId { get; } = Guid.NewGuid();

    /// <summary>
    /// SPM-294: the technical account the closer answers to by configuration, and the operations
    /// account an operator lets take over.
    /// </summary>
    public Guid TechnicalAccountId { get; } = Guid.NewGuid();

    public Guid OperationsAccountId { get; } = Guid.NewGuid();

    public FakeReviewRequests Reviews { get; } = new();

    /// <summary>
    /// SPM-278: the principal factory as the consultation evidence watches it.
    /// </summary>
    public SamplePrincipalWatch PrincipalWatch { get; } = new();

    /// <summary>
    /// The host's clock, which background operations and agent triggers read: a test moves it past
    /// a follow-up's debounce instead of waiting for it.
    /// </summary>
    public SampleTestClock Clock { get; } = new();

    public const string ReviewBoardSecret = "sample-review-board-secret-for-tests-only";

    /// <summary>
    /// How often the tests' wait helpers ask again for work that the host's background operations
    /// do. The host dispatches them every 50 ms, so the evidence waits little for them.
    /// </summary>
    public static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(50);

    /// <summary>
    /// How long <see cref="SettleAsync"/> waits for the work earlier tests left behind. Such work ends
    /// within a second; the bound only matters when it never ends, and the test then says what stayed.
    /// </summary>
    private static readonly TimeSpan SettleTimeout = TimeSpan.FromSeconds(90);

    /// <summary>
    /// A background operation that tries again within this time is on its way: the platform lets an
    /// operation that gave way to another of the same thread try again two seconds later.
    /// </summary>
    private static readonly TimeSpan ShortBackoff = TimeSpan.FromSeconds(5);

    /// <summary>The test that created each project of <see cref="CreateProjectAsync"/>.</summary>
    private readonly ConcurrentDictionary<Guid, int> _projectTests = new();

    public override async ValueTask InitializeAsync()
    {
        Model.Use(new SampleAssistantChatClient());
        // Work that the running test did not start keeps the sample's own model, whatever the test installs.
        Model.UseForOtherWork(new SampleAssistantChatClient(), IsWorkOfRunningTest);
        await base.InitializeAsync();
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SampleProjectManagementDbContext>();
        AddUser(dbContext, ReaderId, "reader@sample.localhost");
        AddUser(dbContext, ParticipantId, "participant@sample.localhost");
        AddUser(dbContext, TechnicalAccountId, "closer-account@sample.localhost");
        AddUser(dbContext, OperationsAccountId, "operations-account@sample.localhost");
        await dbContext.SaveChangesAsync();
        await AddProjectManagersAsync(dbContext, OwnerId, ColleagueId);
        // The technical accounts may sign in, so the closer's runs can answer to them.
        var users = scope.ServiceProvider.GetRequiredService<UserManager<NhUser>>();
        foreach (var account in new[] { TechnicalAccountId, OperationsAccountId })
        {
            await users.UpdateSecurityStampAsync((await users.FindByIdAsync(account.ToString()))!);
        }
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        _hangfireStorage.Dispose();
    }

    protected override void ConfigureSettings(IDictionary<string, string?> settings)
    {
        settings["NewHeap:PlatformAspNetCommon:Authorization:JWT:Token:Issuer"] = JwtIssuer;
        foreach (var (key, value) in SigningSettings())
        {
            settings[key] = value;
        }
        // As the sample's secrets.json provides it: NewHeap configuration loads that file under "Secrets".
        settings[$"{NhConfigurationSecrets.Prefix}:{SampleIntakeReviewerComposition.ReviewBoardSecretKey}"] = ReviewBoardSecret;
        // SPM-290: the bridge calls this host itself; the handler below sends it to the real port.
        settings[SampleAiBridgeComposition.SelfBaseUrlKey] = "http://sample.test/";
        // SPM-251: the first-party MCP server of the tests listens on loopback and may receive a
        // person's token.
        settings["NewHeap:AI:Assistant:Mcp:ForwardUserTokenHosts:0"] = "127.0.0.1";
        // SPM-419 (AO-25): the public address of the assistant's endpoints, as in appsettings.Development.json.
        settings["NewHeap:AI:Assistant:PublicBaseUrl"] = PublicBaseUrl;
    }

    protected override void ConfigureAuthorization(Microsoft.AspNetCore.Authorization.AuthorizationOptions options)
    {
        base.ConfigureAuthorization(options);
        // The API's controller policies follow the permission claims, as in Program.cs. Tokens of the
        // NewHeap identity carry them as NhPlatformClaimTypes.Permission, the test sign-in as "permission".
        options.AddPolicy("app.project.view", policy => policy.RequireAssertion(context => HasPermission(context.User, "app.project.view")));
        options.AddPolicy("app.project.manage", policy => policy.RequireAssertion(context => HasPermission(context.User, "app.project.manage")));
    }

    private static bool HasPermission(ClaimsPrincipal user, string permission)
    {
        return user.HasClaim(NhPlatformClaimTypes.Permission, permission) || user.HasClaim("permission", permission);
    }

    protected override void MapEndpoints(WebApplication app)
    {
        app.MapControllers();
        // SPM-251: the public keys of the host's tokens, for first-party servers that validate them.
        app.MapNewHeapJwks();
    }

    /// <summary>
    /// SPM-251: asymmetric signing as the secrets file configures it: the algorithm and key id in the
    /// settings, the private key under the secrets prefix.
    /// </summary>
    private static Dictionary<string, string?> SigningSettings()
    {
        return new Dictionary<string, string?>
        {
            [NhJwtSigningKeys.AlgorithmKey] = NhJwtSigningAlgorithms.ES256,
            [NhJwtSigningKeys.KeyIdKey] = JwtSigningKeyId,
            [$"{NhConfigurationSecrets.Prefix}:{NhJwtSigningKeys.PrivateKeyKey}"] = JwtSigningPrivateKey
        };
    }

    private static string CreateSigningKey()
    {
        using var key = System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);
        return key.ExportPkcs8PrivateKeyPem();
    }

    protected override void ConfigureServices(IServiceCollection services)
    {
        // The application's clock, before the platform registers the system clock as its default.
        services.RemoveAll<TimeProvider>();
        services.AddSingleton<TimeProvider>(Clock);
        // As in the sample's appsettings, the application defaults to Dutch, so headless runs make
        // their proposals in Dutch and English readers depend on the per-culture presentations.
        services.PostConfigure<RequestLocalizationOptions>(options =>
            options.DefaultRequestCulture = new RequestCulture(CultureInfo.GetCultureInfo("nl-NL")));
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["NewHeap:PlatformAspNetCommon:Authorization:JWT:Token:Issuer"] = JwtIssuer,
                ["NewHeap:PlatformAspNetCommon:Authorization:JWT:Token:ValidAudience"] = JwtIssuer
            })
            // The host validates its own tokens with the public key of the same signing key.
            .AddInMemoryCollection(SigningSettings())
            .Build();
        var platformOptions = NewHeapAspNetCommonOptions
            .Builder(configuration)
            .ConfigureAutoMapper(options => options.AddMaps(typeof(AutomapperProfileConfiguration).Assembly))
            .Build();
        services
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
            // SPM-290: the built-in delegated read issuer creates tokens with the authentication service.
            .AddAuthentication<NhUserViewModel<NhDivisionViewModel>, NhDivisionViewModel, NhClaimViewModel>(_ => { })
            .WithIdentityEntityFramework(options => options.UseNewHeapPostgreSql(ConnectionString))
            .WithIdentity()
            .WithDbLogService(_ => { })
            .WithHangfire(
                options => options.UseStorage(_hangfireStorage),
                backgroundJobServerOptions: server =>
                {
                    server.ServerName = "sample-agent-runs-" + Guid.NewGuid().ToString("N");
                    server.WorkerCount = 2;
                    server.SchedulePollingInterval = TimeSpan.FromMilliseconds(25);
                })
            .WithBackgroundOperations(operations =>
            {
                operations.Options.DispatchInterval = TimeSpan.FromMilliseconds(50);
                operations.Options.LiveUpdatesEnabled = false;
                operations.Options.UserNotificationProjectionEnabled = false;
                operations.Options.CleanupEnabled = false;
                // SPM-326: the agent runs' own queue with its reserved slots, as in Program.cs.
                operations
                    .WithGlobalConcurrency(8)
                    .AddSampleAgentRuns();
            });
        // The platform defaults to JWT bearer and Identity cookies; the sample tests sign in with
        // a header.
        services.PostConfigure<AuthenticationOptions>(options =>
        {
            options.DefaultScheme = SampleTestAuthenticationHandler.Scheme;
            options.DefaultAuthenticateScheme = SampleTestAuthenticationHandler.Scheme;
            options.DefaultChallengeScheme = SampleTestAuthenticationHandler.Scheme;
            options.DefaultForbidScheme = SampleTestAuthenticationHandler.Scheme;
            options.DefaultSignInScheme = SampleTestAuthenticationHandler.Scheme;
        });
        services.AddScopedNhDbRepository<ProjectMember>();
        services.AddScoped<ProjectMemberService>();
        // ProjectService deletes projects for SPM-276; its events go nowhere in this host.
        services.AddScopedNhDbRepository<Project>();
        services.AddScoped<ProjectService>();
        // SPM-282: people tick tasks off by hand through the task service.
        services.AddScopedNhDbRepository<ProjectTask>();
        services.AddScoped<ProjectTaskService>();
        // SPM-284: the operator pauses, stops and resumes the closer through the maintenance page.
        services.AddScoped<SampleAgentMaintenanceService>();
        // SPM-326: the maintenance page finds the intake review an event started.
        services.AddScoped<SampleIntakeReviewLookup>();
        // SPM-282: the import that removes projects without the application's deletion, as in Program.cs.
        services.AddScoped<SampleProjectImport>();
        services.AddScoped<SampleAgentConfigurationService>();
        // SPM-268: approvers answer proposals with a messaging reply, delivered to POST approval-replies.
        services.AddScoped<SampleApprovalReplyChannel>();
        services.AddSingleton(Substitute.For<INhEventPublisher>());
        services.AddSingleton<SampleEventLog>();
        // SPM-290: the planner reads the project's tasks through the gateway over this host's own
        // HTTP pipeline, with a delegated read credential from the built-in issuer.
        // Only the API's project controllers: the bridge's resources and one controller outside it.
        services.AddControllers()
            .AddApplicationPart(typeof(ProjectController).Assembly)
            .ConfigureApplicationPartManager(manager =>
            {
                manager.FeatureProviders.Remove(manager.FeatureProviders.OfType<ControllerFeatureProvider>().Single());
                manager.FeatureProviders.Add(new SelectedControllers(
                    typeof(ProjectController),
                    typeof(ProjectTaskController),
                    typeof(ProjectMemberController),
                    typeof(ApprovalReplyController)));
            });
        services.AddSampleAiBridge();
        services.AddHttpClient(NhAiMvcBridgeDefaults.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => new SelfHttpHandler(this));
        services.AddNewHeapPlatformAIDelegatedReads();
        // SPM-302: a test that moves the clock past a reminder, a report deadline or an alert's delivery
        // runs a maintenance pass itself (RunMaintenanceAsync, INhAssistantMaintenance). The run
        // maintenance still runs every second instead of every minute for the work no test drives.
        services.AddNewHeapAssistant(assistant => assistant.WithLimits(limits => limits.MaintenanceInterval = TimeSpan.FromSeconds(1)));
        // SPM-251: agent notifications, such as a server a background run left out for want of the
        // person's consent, also reach the application's inbox (Inbox), which the base host turns on.
        base.ConfigureServices(services);
    }

    private sealed class SelectedControllers(params Type[] controllers) : ControllerFeatureProvider
    {
        protected override bool IsController(System.Reflection.TypeInfo typeInfo)
        {
            return controllers.Contains(typeInfo.AsType());
        }
    }

    /// <summary>Sends the bridge's self-HTTP calls to the port this host listens on.</summary>
    private sealed class SelfHttpHandler(AssistantAgentRunSampleHost host) : DelegatingHandler(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            request.RequestUri = new Uri(host.BaseAddress, request.RequestUri!.PathAndQuery);
            return base.SendAsync(request, cancellationToken);
        }
    }

    protected override void ConfigureAssistant(IServiceCollection services)
    {
        services.AddSingleton<IProjectReviewRequestService>(Reviews);
        services.AddSampleIntakeReviewer();
        // SPM-314: the order desk executes approved equipment orders, as in Program.cs.
        services.AddSampleEquipmentOrders();
        services.AddSampleStatusAdvisor();
        // SPM-343: the chat helper works in people's chats only, as in Program.cs.
        services.AddSampleChatHelper();
        // SPM-363: the project chat works in people's chats about one project, as in Program.cs.
        services.AddSampleProjectChat();
        services.AddSampleProjectOverview();
        // SPM-294: the closer answers to the technical account in configuration.
        services.AddSampleProjectCloser(TechnicalAccountId.ToString("D"));
        services.AddSampleProjectPlanner();
        services.AddSampleProjectPlannerVariant();
        services.AddSampleProjectStarterBlocks();
        // SPM-327: the approval digest and the whole application's people, as in Program.cs.
        services.AddSampleDecisionDigest();
        // SPM-318 and SPM-319: hand-offs and shadow variants as data, as in Program.cs.
        services.AddSampleAgentLinksAsData();
        // SPM-320: the planner's risk review takes its instructions from the sample's own text asset.
        services.AddSampleInstructionAssets();
        services.AddScoped<SampleInstructionAssetService>();
        // SPM-329 and SPM-330: agents read as in effect and changed from code, as in Program.cs.
        services.AddScoped<SampleAgentDefinitionService>();
        // SPM-278: every principal anything asks for is counted, and people are refused while a test
        // proves that consultations never rebuild a person's principal.
        SamplePrincipalWatch.Install(services, PrincipalWatch);
    }

    /// <summary>
    /// Starts the next test of a class that shares this host, once the host has settled. The tests of a
    /// class run one after the other on one host, in an order that differs from one checkout and build to
    /// the next, and the host works in the background: a test that ends leaves runs, proposal executions
    /// and turns behind that would otherwise go on during the next test, take its run slots and call the
    /// model it installs. From here on the host also tells the test's own turns from other work
    /// (<see cref="IsWorkOfRunningTest"/>). A class whose application starts turns for people outside a
    /// request, such as the messaging channel, calls <see cref="SettleAsync"/> alone: those turns carry no
    /// test, so the host would take them for other work.
    /// </summary>
    public override async Task BeginTestAsync()
    {
        await SettleAsync();
        await base.BeginTestAsync();
    }

    /// <summary>
    /// Waits until the work in the background has ended: a maintenance pass starts what fell due on the
    /// application's clock, such as an overdue report, and then no background operation is queued, running,
    /// due or about to try again and no conversation runs a turn, twice in a row. Work that is scheduled
    /// for later, such as a retry after a longer backoff or the turn that continues a chat two seconds
    /// after a report, stays scheduled; <see cref="IsWorkOfRunningTest"/> keeps it away from the model of
    /// the test it wakes up in.
    /// </summary>
    public async Task SettleAsync()
    {
        var started = DateTimeOffset.UtcNow;
        var deadline = started.Add(SettleTimeout);
        var unfinished = "nothing was read";
        var settledReads = 0;
        while (DateTimeOffset.UtcNow < deadline)
        {
            await RunMaintenanceAsync();
            var found = await FindUnfinishedWorkAsync();
            if (found is null)
            {
                settledReads++;
                if (settledReads == 2)
                {
                    return;
                }
            }
            else
            {
                settledReads = 0;
                unfinished = found;
            }

            await Task.Delay(PollInterval, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException(
            $"The host did not settle within {(DateTimeOffset.UtcNow - started).TotalSeconds.ToString("F1", CultureInfo.InvariantCulture)} s; work of an earlier test goes on: {unfinished}.");
    }

    /// <summary>
    /// What still works in the background, or <see langword="null"/> when nothing does: the background
    /// operations that are queued or running, or that the application's clock makes due now or within
    /// <see cref="ShortBackoff"/>, and the conversations that run a turn.
    /// </summary>
    private async Task<string?> FindUnfinishedWorkAsync()
    {
        await using var scope = Services.CreateAsyncScope();
        var soon = Clock.GetUtcNow().Add(ShortBackoff);
        var operations = await scope.ServiceProvider.GetRequiredService<SampleProjectManagementDbContext>()
            .Set<NhBackgroundOperation>()
            .AsNoTracking()
            .Where(item => item.Status == NhBackgroundOperationStatus.Queued
                || item.Status == NhBackgroundOperationStatus.Running
                || item.Status == NhBackgroundOperationStatus.CancelRequested
                || ((item.Status == NhBackgroundOperationStatus.PendingDispatch
                        || item.Status == NhBackgroundOperationStatus.RetryScheduled)
                    && (item.NextDispatchAt == null || item.NextDispatchAt <= soon)))
            .OrderBy(item => item.CreationDateTime)
            .Select(item => new { item.Id, item.OperationType, item.Status })
            .Take(5)
            .ToListAsync(TestContext.Current.CancellationToken);
        if (operations.Count > 0)
        {
            return "background operations " + string.Join(
                ", ",
                operations.Select(item => $"{item.OperationType} {item.Id:D} ({item.Status})"));
        }

        var turns = await scope.ServiceProvider.GetRequiredService<NhAssistantDbContext>()
            .Conversations
            .AsNoTracking()
            .Where(item => item.Status == NhAssistantConversationStatuses.Running)
            .OrderBy(item => item.Id)
            .Select(item => new { item.Id, item.Kind, item.AgentId })
            .Take(5)
            .ToListAsync(TestContext.Current.CancellationToken);
        return turns.Count == 0
            ? null
            : "conversations that run a turn " + string.Join(
                ", ",
                turns.Select(item => $"{item.Id:D} ({item.Kind} of {item.AgentId})"));
    }

    /// <summary>
    /// Whether the turn that calls the model is work of the running test. An agent's turn is, unless it is
    /// about a project that an earlier test created: its run, its follow-up or a schedule that takes every
    /// project along. A person's chat turn is when a request of one of the test's own clients started it;
    /// a turn nobody typed, which the report of an approved order starts two seconds later, is not. In a
    /// class that does not count its tests every turn is.
    /// </summary>
    private bool IsWorkOfRunningTest()
    {
        var runningTest = RunningTest;
        if (runningTest == 0)
        {
            return true;
        }

        if (NhAiAgentInvocationScopes.Current is { } agentTurn)
        {
            return !(Guid.TryParse(agentTurn.Subject.Subject.Id, out var projectId)
                && _projectTests.TryGetValue(projectId, out var createdIn)
                && createdIn != runningTest);
        }

        return IsRequestOfRunningTest();
    }

    /// <summary>
    /// Runs one pass of the assistant's run maintenance now through the public
    /// <see cref="INhAssistantMaintenance"/>, as a test does after it moved the host's clock: when it
    /// returns, the reminders, overdue reports and alert deliveries that fell due on that clock are done,
    /// so the test reads them without waiting for the maintenance interval.
    /// </summary>
    public Task RunMaintenanceAsync()
    {
        return Services.GetRequiredService<INhAssistantMaintenance>().RunOnceAsync(TestContext.Current.CancellationToken);
    }

    /// <summary>
    /// Moves the host's clock to the due time of a background operation that waits for it, such as
    /// a debounced follow-up run or the expiry of a run's wait for an inline proposal, instead of
    /// waiting it out.
    /// </summary>
    public async Task AdvanceToDueTimeAsync(Guid operationId)
    {
        Assert.Same(Clock, Services.GetRequiredService<TimeProvider>());
        DateTimeOffset? due;
        await using (var scope = Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<SampleProjectManagementDbContext>();
            due = await dbContext.Set<NhBackgroundOperation>()
                .AsNoTracking()
                .Where(item => item.Id == operationId
                    && (item.Status == NhBackgroundOperationStatus.PendingDispatch
                        || item.Status == NhBackgroundOperationStatus.WaitingForSignal))
                .Select(item => item.NextDispatchAt)
                .SingleOrDefaultAsync();
        }

        var remaining = due - Clock.GetUtcNow();
        if (remaining > TimeSpan.Zero)
        {
            Clock.Advance(remaining.Value);
        }
    }

    /// <summary>
    /// Moves the host's clock to the start of its next minute. A schedule ticks once per minute of
    /// the application's clock, so the next tick counts as a minute of its own without waiting for
    /// the wall clock to reach it.
    /// </summary>
    public void AdvanceToNextMinute()
    {
        Assert.Same(Clock, Services.GetRequiredService<TimeProvider>());
        var now = Clock.GetUtcNow();
        var nextMinute = new DateTimeOffset(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0, TimeSpan.Zero).AddMinutes(1);
        Clock.Advance(nextMinute - now);
    }

    /// <summary>
    /// The longest an agent run gives way before it tries again, as the run's operation bounds it.
    /// </summary>
    private static readonly TimeSpan MaxAgentRetryDelay = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Moves the host's clock to the next try of an agent run or a replay that waits on the
    /// application's clock. A run that finds every run slot of its agent in use gives way for 30
    /// seconds, doubling up to five minutes, and a replay tries again after five seconds while the
    /// variant's slots are in use. A test that waits for such work calls this between its polls, so it
    /// waits for the work itself instead of the backoff, however slow the machine is. Only a try at
    /// most five minutes ahead counts, so the clock never jumps to a proposal's expiry or another
    /// business deadline.
    /// </summary>
    public async Task AdvanceToNextAgentRetryAsync()
    {
        Assert.Same(Clock, Services.GetRequiredService<TimeProvider>());
        var now = Clock.GetUtcNow();
        var latest = now + MaxAgentRetryDelay;
        DateTimeOffset? next;
        await using (var scope = Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<SampleProjectManagementDbContext>();
            next = await dbContext.Set<NhBackgroundOperation>()
                .AsNoTracking()
                .Where(item => item.Status == NhBackgroundOperationStatus.RetryScheduled
                    && (item.OperationType == NhAssistantAgentRunOperationTypes.Run
                        || item.OperationType == NhAssistantAgentRunOperationTypes.Replay)
                    && item.NextDispatchAt > now
                    && item.NextDispatchAt <= latest)
                .MinAsync(item => item.NextDispatchAt);
        }

        var remaining = next - Clock.GetUtcNow();
        if (remaining > TimeSpan.Zero)
        {
            Clock.Advance(remaining.Value);
        }
    }

    public async Task WaitForOperationAsync(Guid operationId, NhBackgroundOperationStatus status)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(60);
        var current = NhBackgroundOperationStatus.PendingDispatch;
        while (DateTimeOffset.UtcNow < deadline)
        {
            await using (var scope = Services.CreateAsyncScope())
            {
                var dbContext = scope.ServiceProvider.GetRequiredService<SampleProjectManagementDbContext>();
                current = await dbContext.Set<NhBackgroundOperation>()
                    .AsNoTracking()
                    .Where(item => item.Id == operationId)
                    .Select(item => item.Status)
                    .SingleAsync();
            }

            if (current == status)
            {
                return;
            }

            await Task.Delay(PollInterval);
        }

        throw new TimeoutException($"Operation {operationId} stayed {current} instead of {status}.");
    }

    /// <summary>
    /// SPM-280: connects to the assistant hub as the person, as the management portal does, and
    /// returns once the hub put the connection in that person's group.
    /// </summary>
    public async Task<HubConnection> ConnectAssistantHubAsync(string user)
    {
        var connection = new HubConnectionBuilder()
            .WithUrl(new Uri(BaseAddress, "/hub/assistant"), options =>
            {
                options.Transports = HttpTransportType.LongPolling;
                options.Headers[SampleTestAuthenticationHandler.UserHeader] = user;
            })
            .Build();
        await connection.StartAsync();

        // The hub has no method "Ready". It answers a call only after it handled the connection, so
        // the refusal shows that live updates for the person reach this connection from now on.
        await Assert.ThrowsAsync<HubException>(() => connection.InvokeAsync("Ready"));
        return connection;
    }

    /// <summary>
    /// SPM-290: an active person of the division with the given permissions and a security stamp, so
    /// the NewHeap authentication service can issue their tokens.
    /// </summary>
    public async Task<Guid> CreatePersonAsync(params string[] permissions)
    {
        var id = Guid.NewGuid();
        await using (var scope = Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<SampleProjectManagementDbContext>();
            AddUser(dbContext, id, $"person-{id:N}@sample.localhost");
            await dbContext.SaveChangesAsync();
        }
        await using (var scope = Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<NhUser>>();
            var user = (await users.FindByIdAsync(id.ToString()))!;
            await users.UpdateSecurityStampAsync(user);
            foreach (var permission in permissions)
            {
                await users.AddClaimAsync(user, new Claim(NhPlatformClaimTypes.Permission, permission));
            }
        }
        return id;
    }

    /// <summary>Locks the person out for an hour, as an administrator blocks a user.</summary>
    public async Task LockOutAsync(Guid personId)
    {
        await using var scope = Services.CreateAsyncScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<NhUser>>();
        var user = (await users.FindByIdAsync(personId.ToString()))!;
        await users.SetLockoutEnabledAsync(user, true);
        await users.SetLockoutEndDateAsync(user, Clock.GetUtcNow().AddHours(1));
    }

    public async Task<Guid> CreateProjectAsync(
        string key,
        Guid ownerId,
        ProjectStatus status = ProjectStatus.Draft,
        DateTimeOffset? deadline = null,
        Guid? divisionId = null)
    {
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SampleProjectManagementDbContext>();
        var project = new Project
        {
            Id = Guid.NewGuid(),
            DivisionId = divisionId ?? DivisionId,
            OwnerUserId = ownerId,
            Key = key + "-" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant(),
            Name = key + " project",
            Status = status,
            Deadline = deadline
        };
        dbContext.Projects.Add(project);
        await dbContext.SaveChangesAsync();
        _projectTests[project.Id] = RunningTest;
        return project.Id;
    }

    public async Task<Guid> AddMemberAsync(Guid projectId, Guid userId, ProjectMemberRole role)
    {
        await using var scope = Services.CreateAsyncScope();
        var members = scope.ServiceProvider.GetRequiredService<ProjectMemberService>();
        var added = await members.CreateAsync(new ProjectMemberMutateModel
        {
            ProjectId = projectId,
            UserId = userId,
            Role = role
        });
        Assert.True(added.Success, string.Join("; ", added.AllErrorMessages.Select(error => error.ToString())));
        return added.Data!.Id;
    }

    public async Task RemoveMemberAsync(Guid membershipId)
    {
        await using var scope = Services.CreateAsyncScope();
        var members = scope.ServiceProvider.GetRequiredService<ProjectMemberService>();
        var removed = await members.DeleteAsync(membershipId);
        Assert.True(removed.Success);
    }

    /// <summary>
    /// Edits the project the way any update does: the modification time, and so the subject
    /// version, changes.
    /// </summary>
    public async Task TouchProjectAsync(Guid projectId)
    {
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SampleProjectManagementDbContext>();
        var project = await dbContext.Projects.SingleAsync(item => item.Id == projectId);
        project.Description = "Edited after the intake review.";
        project.LastModifiedDateTime = DateTimeOffset.UtcNow.AddSeconds(1);
        await dbContext.SaveChangesAsync();
    }

    public async Task<Guid> CreateTaskAsync(Guid projectId, string title)
    {
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SampleProjectManagementDbContext>();
        var task = new ProjectTask { Id = Guid.NewGuid(), ProjectId = projectId, Title = title };
        dbContext.ProjectTasks.Add(task);
        await dbContext.SaveChangesAsync();
        return task.Id;
    }

    /// <summary>
    /// Completes a task the way the task page does, and returns the event the task service handed to
    /// the outbox for CAP to deliver after the commit.
    /// </summary>
    public async Task<ProjectTaskUpdatedEvent> CompleteTaskByHandAsync(Guid taskId, Guid userId)
    {
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SampleProjectManagementDbContext>();
        var task = await dbContext.ProjectTasks.AsNoTracking().SingleAsync(item => item.Id == taskId);
        var updated = await scope.ServiceProvider.GetRequiredService<ProjectTaskService>().UpdateAsync(
            taskId,
            new ProjectTaskMutateModel { ProjectId = task.ProjectId, Title = task.Title, IsCompleted = true },
            committedByUserId: userId);
        Assert.True(updated.Success);
        return Published<ProjectTaskUpdatedEvent>(evt => evt.ProjectTaskId == taskId);
    }

    /// <summary>
    /// Sets a project's status the way the project page does, and returns the event for CAP.
    /// </summary>
    public async Task<ProjectStatusChangedEvent> SetStatusByHandAsync(Guid projectId, ProjectStatus status, Guid userId)
    {
        await using var scope = Services.CreateAsyncScope();
        var updated = await scope.ServiceProvider.GetRequiredService<ProjectService>().UpdateStatusAsync(
            projectId,
            new ProjectStatusMutateModel { Status = status },
            committedByUserId: userId);
        Assert.True(updated.Success);
        return Published<ProjectStatusChangedEvent>(evt => evt.ProjectId == projectId && evt.Status == status);
    }

    /// <summary>
    /// SPM-308: changes a project's status through the planner's status tool, as the shared invoker
    /// calls it inside an agent's turn: the invocation context names the agent's actor and the agent's
    /// invocation scope, which the platform makes ambient for the turn, the subject the agent works in.
    /// In an agent run both carry the run's id as <c>AgentRunId</c>, while <c>RunId</c> is the turn's.
    /// Returns the event the project service handed to the outbox.
    /// </summary>
    public async Task<ProjectStatusChangedEvent> ChangeStatusAsAgentAsync(Guid projectId, ProjectStatus status, string agentId, NhAiSubjectRef workingOn, Guid? agentRunId = null)
    {
        // The agent's actor, as NhAssistantAgentDefinition.ActorId names it.
        var agentActorId = "assistant-agent:" + agentId;
        var turnId = Guid.NewGuid().ToString();
        var turn = new NhAiAgentInvocationScope(
            agentId,
            agentActorId,
            1,
            new NhAiSubjectInfo(workingOn, NhAiSubjectInfo.CreateScopeKey(null, null)),
            OwnerId.ToString("D"),
            turnId,
            "project-assistance")
        {
            AgentRunId = agentRunId,
            CorrelationId = agentRunId?.ToString("N")
        };
        var context = new NhAiInvocationContext(
            agentActorId,
            "project-assistance",
            new Dictionary<string, string> { [ProjectAiTools.DivisionScopeKey] = DivisionId.ToString("D") })
        {
            ActorKind = NhAiActorKind.Agent,
            AgentId = agentId,
            RunId = turnId,
            CorrelationId = agentRunId?.ToString("N") ?? turnId,
            AgentRunId = agentRunId
        };

        // The tools change the project through the application's project service; this host otherwise
        // gives the assistant an in-memory project service.
        await using var scope = Services.CreateAsyncScope();
        var tools = new ProjectAiTools(
            scope.ServiceProvider.GetRequiredService<IProjectAiReadService>(),
            scope.ServiceProvider.GetRequiredService<ProjectService>(),
            scope.ServiceProvider.GetRequiredService<IProjectAiStatusReceiptService>());
        using (NhAiAgentInvocationScopes.Begin(turn))
        {
            var changed = await tools.ChangeStatusAsync(new SampleProjectManagement.Core.Models.AI.ProjectAiStatusChangeInput(projectId, status), context, CancellationToken.None);
            Assert.True(changed.Success);
        }
        return Published<ProjectStatusChangedEvent>(evt => evt.ProjectId == projectId && evt.Status == status);
    }

    /// <summary>
    /// SPM-308: fires the triggers of a status change and returns their receipts, as the sample's
    /// status consumer does without looking at them.
    /// </summary>
    public async Task<IReadOnlyList<NhAssistantTriggerReceipt>> PublishAsync(ProjectStatusChangedEvent evt)
    {
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INhAssistantAgentTriggers>().PublishAsync(evt);
    }

    /// <summary>
    /// Delivers a task update through the sample's consumer, as CAP does after the commit.
    /// </summary>
    public async Task DeliverAsync(ProjectTaskUpdatedEvent evt)
    {
        await using var scope = Services.CreateAsyncScope();
        var consumer = ActivatorUtilities.CreateInstance<ProjectTaskEventConsumer>(scope.ServiceProvider);
        await consumer.HandleAsync(evt, CancellationToken.None);
    }

    /// <summary>
    /// Delivers a status change through the sample's consumer, as CAP does after the commit.
    /// </summary>
    public async Task DeliverAsync(ProjectStatusChangedEvent evt)
    {
        await using var scope = Services.CreateAsyncScope();
        var consumer = ActivatorUtilities.CreateInstance<ProjectStatusEventConsumer>(scope.ServiceProvider);
        await consumer.HandleAsync(evt, CancellationToken.None);
    }

    private TEvent Published<TEvent>(Func<TEvent, bool> matches)
        where TEvent : class, INhEvent
    {
        return Services.GetRequiredService<INhEventPublisher>()
            .ReceivedCalls()
            .SelectMany(call => call.GetArguments())
            .OfType<TEvent>()
            .Last(matches);
    }

    public Task<IReadOnlyList<NhAssistantTriggerReceipt>> PublishProjectCreatedAsync(Guid projectId, Guid? createdBy)
    {
        return PublishAsync(new ProjectCreatedEvent
        {
            ProjectId = projectId,
            ProjectKey = "PRJ",
            CreatedByUserId = createdBy
        });
    }

    /// <summary>
    /// Fires the triggers of the event and returns their receipts, as the sample's CAP consumer
    /// does without looking at them.
    /// </summary>
    public async Task<IReadOnlyList<NhAssistantTriggerReceipt>> PublishAsync(ProjectCreatedEvent evt)
    {
        await using var scope = Services.CreateAsyncScope();
        var triggers = scope.ServiceProvider.GetRequiredService<INhAssistantAgentTriggers>();
        return await triggers.PublishAsync(evt);
    }

    /// <summary>
    /// Delivers the event the way CAP does after the project transaction committed: through the
    /// sample's own consumer, in a scope of its own.
    /// </summary>
    public async Task DeliverAsync(ProjectCreatedEvent evt)
    {
        await using var scope = Services.CreateAsyncScope();
        var consumer = ActivatorUtilities.CreateInstance<ProjectEventConsumer>(scope.ServiceProvider);
        await consumer.HandleAsync(evt, CancellationToken.None);
    }

    private void AddUser(SampleProjectManagementDbContext dbContext, Guid id, string email)
    {
        dbContext.Users.Add(new NhUser
        {
            Id = id,
            UserName = email,
            NormalizedUserName = email.ToUpperInvariant(),
            Email = email,
            NormalizedEmail = email.ToUpperInvariant(),
            // An active account: the identity requires a confirmed e-mail address to sign in, and
            // agents use the rights of people who may sign in only.
            EmailConfirmed = true,
            ActiveDivisionId = DivisionId
        });
        dbContext.Set<NhDivisionUser>().Add(new NhDivisionUser { Id = Guid.NewGuid(), UserId = id, DivisionId = DivisionId });
    }

    /// <summary>
    /// FB80: gives a person created later the division's project-manager role, so they may approve the
    /// intake reviewer's status changes as the tool's approve policy requires.
    /// </summary>
    public async Task GrantProjectManagementAsync(Guid userId)
    {
        await using var scope = Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<SampleProjectManagementDbContext>();
        var role = await dbContext.Set<NhDivisionRole>().FirstAsync(item => item.Name == "project-managers");
        var membership = await dbContext.Set<NhDivisionUser>()
            .SingleAsync(item => item.DivisionId == DivisionId && item.UserId == userId);
        dbContext.Set<NhDivisionUserRole>().Add(new NhDivisionUserRole { DivisionUserId = membership.Id, DivisionRoleId = role.Id });
        await dbContext.SaveChangesAsync();
    }

    /// <summary>
    /// SPM-314: gives the people the division permission to manage the host division's projects, as
    /// the sample's order desk requires of whoever approves an equipment order. Other members, such as
    /// the participant, hold no division permission.
    /// </summary>
    private async Task AddProjectManagersAsync(SampleProjectManagementDbContext dbContext, params Guid[] userIds)
    {
        var role = new NhDivisionRole { Id = Guid.NewGuid(), Name = "project-managers" };
        dbContext.Set<NhDivisionRole>().Add(role);
        dbContext.Set<NhDivisionRoleClaim>().Add(new NhDivisionRoleClaim
        {
            Id = Guid.NewGuid(),
            DivisionRoleId = role.Id,
            ClaimType = NhPlatformClaimTypes.DivisionPermission,
            ClaimValue = SampleEquipmentOrderExecutor.ManagePermission
        });
        var memberships = await dbContext.Set<NhDivisionUser>()
            .Where(membership => membership.DivisionId == DivisionId && userIds.Contains(membership.UserId))
            .Select(membership => membership.Id)
            .ToListAsync();
        Assert.Equal(userIds.Length, memberships.Count);
        foreach (var membership in memberships)
        {
            dbContext.Set<NhDivisionUserRole>().Add(new NhDivisionUserRole { DivisionUserId = membership, DivisionRoleId = role.Id });
        }
        await dbContext.SaveChangesAsync();
    }
}

/// <summary>
/// SPM-285: plays a script and reports a fixed number of tokens for every model call, as a model
/// with a large prompt would.
/// </summary>
public sealed class FixedTokenChatClient(NhAiScriptedChatClient script, int tokensPerCall) : IChatClient
{
    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        return script.GetResponseAsync(messages, options, cancellationToken);
    }

    public async IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await foreach (var update in script.GetStreamingResponseAsync(messages, options, cancellationToken))
        {
            foreach (var usage in update.Contents.OfType<UsageContent>())
            {
                usage.Details.InputTokenCount = tokensPerCall;
                usage.Details.OutputTokenCount = 0;
                usage.Details.TotalTokenCount = tokensPerCall;
            }

            yield return update;
        }
    }

    public object? GetService(Type serviceType, object? serviceKey = null)
    {
        return script.GetService(serviceType, serviceKey);
    }

    public void Dispose()
    {
        script.Dispose();
    }
}

/// <summary>
/// Plays scripted models on the shared host by request: the first route whose predicate matches
/// answers, everything else goes to the fallback. A consultation interrupts the asking turn, so one
/// script for both agents would interleave, and runs that earlier tests left behind must not take
/// a scripted answer.
/// </summary>
public sealed class RoutingChatClient(
    IChatClient fallback,
    params (Func<IReadOnlyList<ChatMessage>, ChatOptions?, bool> Matches, IChatClient Client)[] routes) : IChatClient
{
    public Task<ChatResponse> GetResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var list = messages.ToList();
        return Route(list, options).GetResponseAsync(list, options, cancellationToken);
    }

    public IAsyncEnumerable<ChatResponseUpdate> GetStreamingResponseAsync(
        IEnumerable<ChatMessage> messages,
        ChatOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var list = messages.ToList();
        return Route(list, options).GetStreamingResponseAsync(list, options, cancellationToken);
    }

    public object? GetService(Type serviceType, object? serviceKey = null)
    {
        return serviceKey is null && serviceType.IsInstanceOfType(this) ? this : null;
    }

    public void Dispose()
    {
    }

    /// <summary>
    /// Whether the instructions or any message of the request contain <paramref name="text"/>.
    /// </summary>
    public static bool Mentions(IReadOnlyList<ChatMessage> messages, ChatOptions? options, string text)
    {
        return (options?.Instructions?.Contains(text, StringComparison.Ordinal) ?? false)
            || messages.Any(message => message.Text.Contains(text, StringComparison.Ordinal));
    }

    private IChatClient Route(IReadOnlyList<ChatMessage> messages, ChatOptions? options)
    {
        foreach (var (matches, client) in routes)
        {
            if (matches(messages, options))
            {
                return client;
            }
        }

        return fallback;
    }
}

/// <summary>
/// Records review requests and fails them for chosen projects the way an unreachable review
/// board would: the call throws, so nobody knows whether the request arrived.
/// </summary>
/// <summary>
/// SPM-278: wraps the application's principal factory. It records whose principal is asked for and
/// refuses the people a test names with <see cref="Refuse"/>, as an application that never rebuilds a
/// person's principal for a subject's work outside that person's own request would. It still answers
/// for the whole application, which the assistant asks before it delivers a notification or a chat's
/// live update to someone (SPM-263, SPM-264): that question lends nobody's rights. Other tests on the
/// same host keep the application's factory, so a test watches people of its own.
/// </summary>
public sealed class SamplePrincipalWatch
{
    private readonly ConcurrentDictionary<string, byte> _refused = new(StringComparer.Ordinal);

    public ConcurrentQueue<string> Asked { get; } = new();

    public void Refuse(IEnumerable<string> actorIds)
    {
        foreach (var actorId in actorIds)
        {
            _refused[actorId] = 0;
        }
    }

    public void Allow(IEnumerable<string> actorIds)
    {
        foreach (var actorId in actorIds)
        {
            _refused.TryRemove(actorId, out _);
        }
    }

    public static void Install(IServiceCollection services, SamplePrincipalWatch watch)
    {
        var existing = services.Last(descriptor => descriptor.ServiceType == typeof(INhAiPrincipalFactory) && !descriptor.IsKeyedService);
        services.Remove(existing);
        services.Add(new ServiceDescriptor(
            typeof(INhAiPrincipalFactory),
            provider => new Watching(Create(provider, existing), watch),
            existing.Lifetime));
    }

    private static INhAiPrincipalFactory Create(IServiceProvider provider, ServiceDescriptor descriptor)
    {
        return descriptor.ImplementationInstance as INhAiPrincipalFactory
            ?? descriptor.ImplementationFactory?.Invoke(provider) as INhAiPrincipalFactory
            ?? (INhAiPrincipalFactory)ActivatorUtilities.CreateInstance(provider, descriptor.ImplementationType!);
    }

    private sealed class Watching(INhAiPrincipalFactory inner, SamplePrincipalWatch watch) : INhAiPrincipalFactory
    {
        public ValueTask<ClaimsPrincipal?> CreateAsync(string actorId, NhAiSubjectInfo subject, CancellationToken cancellationToken = default)
        {
            if (NhAiSystemSubjects.IsGlobal(subject.Subject))
            {
                return inner.CreateAsync(actorId, subject, cancellationToken);
            }

            watch.Asked.Enqueue(actorId);
            return watch._refused.ContainsKey(actorId)
                ? ValueTask.FromResult<ClaimsPrincipal?>(null)
                : inner.CreateAsync(actorId, subject, cancellationToken);
        }
    }
}

public sealed class FakeReviewRequests : IProjectReviewRequestService
{
    private readonly ConcurrentDictionary<Guid, int> _attempts = new();
    private readonly ConcurrentDictionary<Guid, byte> _failing = new();

    public void FailFor(Guid projectId)
    {
        _failing[projectId] = 0;
    }

    public int Attempts(Guid projectId)
    {
        return _attempts.GetValueOrDefault(projectId);
    }

    public Task<TaskResult<ProjectAiReviewRequestReceipt>> RequestReviewAsync(
        Guid divisionId,
        Guid projectId,
        CancellationToken cancellationToken = default)
    {
        _attempts.AddOrUpdate(projectId, 1, (_, count) => count + 1);
        if (_failing.ContainsKey(projectId))
        {
            throw new HttpRequestException("The review board did not answer.");
        }

        return Task.FromResult(TaskResult<ProjectAiReviewRequestReceipt>.Succeeded(
            new ProjectAiReviewRequestReceipt(projectId, Guid.NewGuid())));
    }
}

/// <summary>
/// SPM-251: the application's inbox in the tests, which records the in-app notifications it receives.
/// </summary>
public sealed class SampleInbox : INhUserNotificationSink
{
    public ConcurrentQueue<NhUserNotificationRequest> Requests { get; } = new();

    public Task<TaskResult<NhUserNotificationReceipt>> SendAsync(
        NhUserNotificationRequest request,
        CancellationToken cancellationToken = default)
    {
        Requests.Enqueue(request);
        return Task.FromResult(TaskResult<NhUserNotificationReceipt>.Succeeded(new NhUserNotificationReceipt(Guid.NewGuid())));
    }
}
