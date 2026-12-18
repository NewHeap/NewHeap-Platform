using System.Globalization;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NewHeap.Platform.AI.Chat;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Test;
using NewHeap.Platform.Common.Models;
using SampleProjectManagement.Api.Composition;
using SampleProjectManagement.Core.Services;
using SampleProjectManagement.DAL.Entities;
using Xunit;

namespace SampleProjectManagement.Core.Tests;

/// <summary>
/// SPM-418: an agent as a step of the application's own flow (AO-11). The sample's procurement flow starts the
/// planner's delivery estimate with typed input (<see cref="SampleProcurementFlow"/>), the platform signals the
/// run's end to the flow (<see cref="SampleProcurementFlowContinuation"/>), and the flow continues on the typed
/// result: an item in time is ordered, a late one goes to the project's owner. A retried start runs once, and a
/// repeated signal changes nothing. The planner's model reads a supplier's confirmation as the next step and
/// corrects a typed result that does not fit through <c>submit_result</c> (AO-16); a step whose result never fits
/// waits for a person with the place it did not fit. The library tests prove the persistence on SQL Server and
/// PostgreSQL.
/// </summary>
public sealed class AssistantProcurementFlowSamplesTests(AssistantProcurementFlowSampleHost host) : IClassFixture<AssistantProcurementFlowSampleHost>, IAsyncLifetime
{
    public async ValueTask InitializeAsync()
    {
        await host.BeginTestAsync();
    }

    public ValueTask DisposeAsync()
    {
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task SPM_418_the_procurement_flow_starts_a_skill_with_typed_input_and_continues_on_its_typed_result()
    {
        var project = await host.CreateProjectAsync("BUY", host.OwnerId, ProjectStatus.Active, host.Clock.GetUtcNow().AddDays(30));
        var today = DateOnly.FromDateTime(host.Clock.GetUtcNow().UtcDateTime);
        var flows = host.Services.GetRequiredService<SampleProcurementFlows>();

        // The supplier takes fourteen days and the project needs the laptops in ten: the estimate says late.
        var late = await StartAsync(project, new SampleDeliveryRequest("Laptop", 4, today.AddDays(10), SupplierLeadDays: 14));
        Assert.Equal(SampleProcurementSteps.Estimating, late.Step);
        Assert.NotNull(late.EstimateRunId);
        var lateEnd = await WaitAsync(flows, late.Id);
        Assert.Equal(SampleProcurementSteps.AskOwner, lateEnd.Step);
        Assert.Equal(new SampleDeliveryEstimate(today.AddDays(14), InTime: false, DaysLate: 4), lateEnd.Estimate);

        // The run kept the typed result with the step's key, and the facts give it to the application.
        await using var scope = host.Services.CreateAsyncScope();
        var facts = (await scope.ServiceProvider.GetRequiredService<INhAssistantAgentRunLookup>().FindRunAsync(lateEnd.EstimateRunId!.Value, cancellationToken: TestContext.Current.CancellationToken))!;
        Assert.Equal((NhAssistantRunStatuses.Completed, NhAssistantTriggerKinds.Step, SampleProcurementFlowComposition.EstimateSkillId), (facts.Status, facts.TriggerKind, facts.SkillId));
        Assert.Equal((late.EstimateKey, NhAssistantRunKinds.Rule, false), (facts.TriggerEventKey, facts.Kind, facts.Shadow));
        Assert.Equal(lateEnd.Estimate, facts.GetResult<SampleDeliveryEstimate>());
        Assert.Contains("4 days after", facts.Result, StringComparison.Ordinal);

        // A retried start of the same step answers with the first run and starts nothing.
        var repeated = await scope.ServiceProvider.GetRequiredService<INhAssistantAgentTriggers>().StartAsync(
            new NhAssistantAgentStart(SampleProcurementFlowComposition.AgentId, ProjectSubjects.For(project))
            {
                SkillId = SampleProcurementFlowComposition.EstimateSkillId,
                Payload = late.Request,
                IdempotencyKey = late.EstimateKey
            },
            TestContext.Current.CancellationToken);
        Assert.Equal((NhAssistantTriggerOutcomes.Deduplicated, lateEnd.EstimateRunId), (repeated.Outcome, repeated.RunId));

        // A repeated signal of the same end changes nothing: the flow handled that run.
        var continuation = new SampleProcurementFlowContinuation(flows, NullLogger<SampleProcurementFlowContinuation>.Instance);
        await continuation.HandleAsync(facts with { ResultJson = """{"expectedOn":"2030-01-01","inTime":true,"daysLate":0}""" }, TestContext.Current.CancellationToken);
        Assert.Equal(lateEnd, flows.Find(late.Id));

        // A supplier that delivers in three days is in time: the flow orders the item.
        var inTime = await StartAsync(project, new SampleDeliveryRequest("Monitor", 2, today.AddDays(10), SupplierLeadDays: 3));
        var inTimeEnd = await WaitAsync(flows, inTime.Id);
        Assert.Equal(SampleProcurementSteps.Ordering, inTimeEnd.Step);
        Assert.Equal(new SampleDeliveryEstimate(today.AddDays(3), InTime: true, DaysLate: 0), inTimeEnd.Estimate);
        Assert.NotEqual(lateEnd.EstimateRunId, inTimeEnd.EstimateRunId);
    }

    [Fact]
    public async Task SPM_418_the_planners_model_reads_a_suppliers_confirmation_and_corrects_a_typed_result_that_does_not_fit()
    {
        // AO-16: the planner's model gives its typed result with submit_result, which checks it against the type
        // at once and names the place of a mistake, so the model corrects it in the same turn.
        var project = await host.CreateProjectAsync("CONFIRM", host.OwnerId, ProjectStatus.Active, host.Clock.GetUtcNow().AddDays(30));
        var today = DateOnly.FromDateTime(host.Clock.GetUtcNow().UtcDateTime);
        var confirmedOn = today.AddDays(6).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        var flows = host.Services.GetRequiredService<SampleProcurementFlows>();
        var desks = await StartAsync(project, new SampleDeliveryRequest("Desk", 6, today.AddDays(10), SupplierLeadDays: 5));
        Assert.Equal(SampleProcurementSteps.Ordering, (await WaitAsync(flows, desks.Id)).Step);

        // The model first gives the days late as words, then corrects them after submit_result named the place.
        var model = new NhAiScriptedChatClient()
            .RespondWithFunctionCall(
                "submit_result",
                new { expectedOn = confirmedOn, inTime = true, daysLate = "none" },
                "call-confirm-1",
                "The supplier confirms the six desks for " + confirmedOn + ".")
            .RespondWithFunctionCall("submit_result", new { expectedOn = confirmedOn, inTime = true, daysLate = 0 }, "call-confirm-2");
        host.Model.Use(model);
        try
        {
            var confirming = await ConfirmAsync(desks.Id, "Dear customer, we deliver your six desks on " + confirmedOn + ".");
            Assert.Equal(SampleProcurementSteps.Confirming, confirming.Step);
            var confirmed = await WaitAsync(flows, desks.Id, SampleProcurementSteps.Confirming);
            Assert.Equal(SampleProcurementSteps.Confirmed, confirmed.Step);
            Assert.Equal(new SampleDeliveryEstimate(today.AddDays(6), InTime: true, DaysLate: 0), confirmed.Confirmation);

            // The misfit reached the model with its code and place; the run kept the corrected result.
            var misfit = JsonSerializer.SerializeToElement(Assert.Single(model.FunctionResults).Result);
            Assert.Equal((NhAssistantErrorCodes.RunResultInvalid, "result.daysLate"), (misfit.GetProperty("code").GetString(), misfit.GetProperty("place").GetString()));
            Assert.Contains("result.daysLate: expected integer, got string.", misfit.GetProperty("message").GetString(), StringComparison.Ordinal);
            var facts = await FindRunAsync(confirmed.ConfirmationRunId!.Value);
            Assert.Equal((NhAssistantRunStatuses.Completed, NhAssistantRunKinds.Model, SampleProcurementFlowComposition.ConfirmSkillId), (facts.Status, facts.Kind, facts.SkillId));
            Assert.Equal((confirmed.ConfirmationKey, (string?)null), (facts.TriggerEventKey, facts.ResultProblem));
            Assert.Equal(confirmed.Confirmation, facts.GetResult<SampleDeliveryEstimate>());

            // A model whose result never fits ends the step without one: the flow waits for a person and shows where.
            host.Model.Use(new NhAiScriptedChatClient()
                .RespondWithFunctionCall("submit_result", new { expectedOn = confirmedOn, inTime = true }, "call-chairs-1")
                .RespondWithFunctionCall("submit_result", new { expectedOn = confirmedOn, inTime = true }, "call-chairs-2")
                .RespondWithFunctionCall("submit_result", new { expectedOn = confirmedOn, inTime = true }, "call-chairs-3"));
            var chairs = await StartAsync(project, new SampleDeliveryRequest("Chair", 12, today.AddDays(10), SupplierLeadDays: 5));
            Assert.Equal(SampleProcurementSteps.Ordering, (await WaitAsync(flows, chairs.Id)).Step);
            await ConfirmAsync(chairs.Id, "The chairs are on their way.");
            var unclear = await WaitAsync(flows, chairs.Id, SampleProcurementSteps.Confirming);
            Assert.Equal(
                (SampleProcurementSteps.NeedsAPerson, NhAssistantErrorCodes.RunResultInvalid, "result.daysLate: required."),
                (unclear.Step, unclear.FailureCode, unclear.ResultProblem));
            Assert.Null(unclear.Confirmation);
        }
        finally
        {
            host.Model.Use(new SampleAssistantChatClient());
        }
    }

    [Fact]
    public async Task SPM_418_the_flow_reads_its_orders_status_without_a_person_and_reacts_when_nobody_decided_it_in_time()
    {
        // AO-20: the planner's order step proposes the order for the project's approvers, and the flow reads the
        // proposal's status by its id, without a person, as its own background job would.
        var project = await host.CreateProjectAsync("ORDER", host.OwnerId, ProjectStatus.Active, host.Clock.GetUtcNow().AddDays(30));
        var today = DateOnly.FromDateTime(host.Clock.GetUtcNow().UtcDateTime);
        var flows = host.Services.GetRequiredService<SampleProcurementFlows>();
        var flow = await StartAsync(project, new SampleDeliveryRequest("Docking station", 3, today.AddDays(10), SupplierLeadDays: 4));
        Assert.Equal(SampleProcurementSteps.Ordering, (await WaitAsync(flows, flow.Id)).Step);

        await WithFlowAsync(procurement => procurement.OrderAsync(flow.Id, TestContext.Current.CancellationToken));
        var awaiting = await WaitAsync(flows, flow.Id, SampleProcurementSteps.Ordering);
        Assert.Equal(SampleProcurementSteps.AwaitingApproval, awaiting.Step);
        var approvalId = awaiting.OrderApprovalId!.Value;

        // Pending: the flow waits, and the status names the tool, the planner, the project, the run and the policy.
        Assert.Equal(SampleProcurementSteps.AwaitingApproval, (await WithFlowAsync(procurement => procurement.CheckOrderAsync(flow.Id, TestContext.Current.CancellationToken))).Step);
        var pending = await StatusAsync(approvalId);
        Assert.Equal((NhAssistantApprovalStatuses.Pending, true), (pending.Status, pending.CanBeDecided));
        Assert.Equal(
            (ProjectAiEquipmentTools.OrderEquipmentToolId, SampleProcurementFlowComposition.AgentId, ProjectSubjects.For(project), awaiting.OrderRunId, SampleProcurementFlowComposition.OrderPolicyId),
            (pending.ToolId, pending.AgentId, pending.Subject, pending.RunId, pending.PolicyId));

        // Nobody decides within the order's lifetime: the maintenance withdraws it as expired, the audit records the
        // expiry with the project and the run, and the flow reads it and waits for a person.
        host.Clock.Advance(SampleProcurementFlowComposition.OrderLifetime + TimeSpan.FromMinutes(1));
        await host.RunMaintenanceAsync();
        var expired = await WithFlowAsync(procurement => procurement.CheckOrderAsync(flow.Id, TestContext.Current.CancellationToken));
        Assert.Equal((SampleProcurementSteps.OrderExpired, NhAssistantApprovalStatuses.Expired), (expired.Step, expired.OrderStatus));
        var audited = Assert.Single(
            host.Services.GetRequiredService<SampleAssistantAuditLog>().Events,
            evt => evt.Kind == NhAssistantAuditEventKind.AgentProposalExpired && evt.ApprovalId == approvalId);
        Assert.Equal(
            (NhAssistantProposalExpiryActions.Withdraw, ProjectSubjects.Type, ProjectSubjects.IdOf(project), awaiting.OrderRunId),
            (audited.ResultCode, audited.SubjectType, audited.SubjectId, audited.RunId));

        // An unknown proposal reads as not found, never as an exception.
        await using var scope = host.Services.CreateAsyncScope();
        var unknown = await scope.ServiceProvider.GetRequiredService<INhAssistantProposalStatus>().GetAsync(Guid.NewGuid(), cancellationToken: TestContext.Current.CancellationToken);
        Assert.Equal(NhAssistantErrorCodes.ApprovalNotFound, unknown.GetResultItems().Select(item => item.Name).First());
    }

    [Fact]
    public async Task SPM_418_a_cancelled_flow_withdraws_its_waiting_step_so_the_planner_never_runs_it()
    {
        // AO-22: while the planner is paused the step waits; the cancelled flow withdraws it by the step's key.
        var project = await host.CreateProjectAsync("CANCEL", host.OwnerId, ProjectStatus.Active, host.Clock.GetUtcNow().AddDays(30));
        var today = DateOnly.FromDateTime(host.Clock.GetUtcNow().UtcDateTime);
        var flows = host.Services.GetRequiredService<SampleProcurementFlows>();
        await ControlAsync(control => control.PauseAsync(SampleProcurementFlowComposition.AgentId, "spm-procurement-admin", "SPM-418 waits.", TestContext.Current.CancellationToken));
        SampleProcurementFlowState waiting;
        try
        {
            waiting = await StartAsync(project, new SampleDeliveryRequest("Projector", 1, today.AddDays(10), SupplierLeadDays: 2));
            Assert.Equal((SampleProcurementSteps.Estimating, (Guid?)null), (waiting.Step, waiting.EstimateRunId));

            var cancelled = await WithFlowAsync(procurement => procurement.CancelAsync(waiting.Id, TestContext.Current.CancellationToken));
            Assert.Equal((SampleProcurementSteps.Cancelled, NhAssistantStepWithdrawalOutcomes.Withdrawn), (cancelled.Step, cancelled.Withdrawal));
            Assert.Contains(host.Services.GetRequiredService<SampleAssistantAuditLog>().Events, evt => evt.Kind == NhAssistantAuditEventKind.AgentStepWithdrawn
                && evt.AgentId == SampleProcurementFlowComposition.AgentId
                && evt.SubjectId == ProjectSubjects.IdOf(project)
                && evt.ResultCode == NhAssistantStepWithdrawalOutcomes.Withdrawn);
        }
        finally
        {
            await ControlAsync(control => control.ResumeAsync(SampleProcurementFlowComposition.AgentId, "spm-procurement-admin", "SPM-418 goes on.", TestContext.Current.CancellationToken));
        }

        // Resumed, the planner runs nothing for the withdrawn step: its input no longer waits and no run took it.
        await host.SettleAsync();
        await using var scope = host.Services.CreateAsyncScope();
        var step = (await scope.ServiceProvider.GetRequiredService<INhAssistantAgentRunLookup>().FindByEventAsync(
            SampleProcurementFlowComposition.AgentId,
            NhAssistantTriggerIds.ApplicationStep,
            waiting.EstimateKey,
            cancellationToken: TestContext.Current.CancellationToken))!;
        Assert.Equal((false, (Guid?)null), (step.Waiting, step.RunId));

        // A flow whose step already ended withdraws nothing.
        var done = await StartAsync(project, new SampleDeliveryRequest("Speaker", 2, today.AddDays(10), SupplierLeadDays: 3));
        Assert.Equal(SampleProcurementSteps.Ordering, (await WaitAsync(flows, done.Id)).Step);
        var ended = await WithFlowAsync(procurement => procurement.CancelAsync(done.Id, TestContext.Current.CancellationToken));
        Assert.Equal((SampleProcurementSteps.Cancelled, NhAssistantStepWithdrawalOutcomes.AlreadyEnded), (ended.Step, ended.Withdrawal));
    }

    private async Task<SampleProcurementFlowState> WithFlowAsync(Func<SampleProcurementFlow, Task<SampleProcurementFlowState>> action)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<SampleProcurementFlow>());
    }

    private async Task<NhAssistantProposalStatusInfo> StatusAsync(Guid approvalId)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var status = await scope.ServiceProvider.GetRequiredService<INhAssistantProposalStatus>().GetAsync(approvalId, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(status.Success);
        return status.Data!;
    }

    private async Task ControlAsync(Func<INhAssistantAgentControl, Task<TaskResult<NhAssistantAgentState>>> action)
    {
        await using var scope = host.Services.CreateAsyncScope();
        Assert.True((await action(scope.ServiceProvider.GetRequiredService<INhAssistantAgentControl>())).Success);
    }

    private async Task<SampleProcurementFlowState> StartAsync(Guid projectId, SampleDeliveryRequest request)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<SampleProcurementFlow>().StartAsync(projectId, request, TestContext.Current.CancellationToken);
    }

    private async Task<SampleProcurementFlowState> ConfirmAsync(Guid flowId, string supplierMessage)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<SampleProcurementFlow>().ConfirmAsync(flowId, supplierMessage, TestContext.Current.CancellationToken);
    }

    private async Task<NhAssistantAgentRunFacts> FindRunAsync(Guid runId)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<INhAssistantAgentRunLookup>().FindRunAsync(runId, cancellationToken: TestContext.Current.CancellationToken))!;
    }

    /// <summary>
    /// Waits until the flow left <paramref name="step"/>: the platform signalled the run's end to the flow.
    /// </summary>
    private static async Task<SampleProcurementFlowState> WaitAsync(SampleProcurementFlows flows, Guid flowId, string step = SampleProcurementSteps.Estimating)
    {
        var deadline = DateTimeOffset.UtcNow.AddSeconds(90);
        while (DateTimeOffset.UtcNow < deadline)
        {
            if (flows.Find(flowId) is { } continued && continued.Step != step)
            {
                return continued;
            }

            await Task.Delay(AssistantAgentRunSampleHost.PollInterval, TestContext.Current.CancellationToken);
        }

        throw new TimeoutException($"Procurement flow {flowId} did not leave {step} within 90 s; it is at {flows.Find(flowId)?.Step}.");
    }
}

/// <summary>
/// The agent run sample host with the procurement flow of Program.cs (SPM-418).
/// </summary>
public class AssistantProcurementFlowSampleHost(SamplePostgreSqlServer postgreSql) : AssistantAgentRunSampleHost(postgreSql)
{
    protected override void ConfigureAssistant(IServiceCollection services)
    {
        base.ConfigureAssistant(services);
        services.AddSampleProcurementFlow();
    }
}
