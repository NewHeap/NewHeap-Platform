using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NewHeap.Platform.AI.AspNet;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Runs;
using NewHeap.Platform.AI.Chat.Tests.Infrastructure;
using NewHeap.Platform.AI.Scripting;
using NewHeap.Platform.AI.Test;
using NewHeap.Platform.AspNet.Common.Models.View;
using NewHeap.Platform.AspNet.Common.Services.BackgroundOperations;
using NewHeap.Platform.Common.Models;
using NSubstitute;
using Xunit;

namespace NewHeap.Platform.AI.Chat.Tests;

/// <summary>
/// An agent as a step of the application's own flow (AO-11, lane FS): a typed start names a skill, a payload
/// for rules and an idempotency key, whose repeat answers with the first run; a skill declares a result
/// schema, in code or as data; a code rule, a rule script and a model end with a typed result that the run
/// checks against it and keeps, or fails with a code; a skill without a schema keeps none; and the end of
/// every run is signalled once per end to the application's handlers, with shadow work marked. The
/// persistence of results, schemas and end marks on both relational providers.
/// </summary>
public sealed class AssistantAgentStepTests(AssistantDatabaseFixture database) : IClassFixture<AssistantDatabaseFixture>
{
    private const string AgentId = "project-assistant";
    private const string Check = "delivery-check";
    private const string Judge = "delivery-judge";
    private const string Scripted = "delivery-script";
    private const string Notes = "notes";
    private const string Review = "delivery-review";
    private const string Admin = "admin-1";

    private static readonly NhAiSubjectRef Subject = NhAiSystemSubjects.Global;

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_typed_start_runs_its_skill_on_the_payload_and_a_repeated_key_answers_with_the_first_run(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider);
        var rules = host.Services.GetRequiredService<StepRules>();
        rules.Run = (context, _) =>
        {
            var order = context.Inputs.Single().GetPayload<OrderToCheck>()!;
            return Task.FromResult(NhAssistantRuleResult.Done("Order " + order.OrderNumber + " is late.")
                .WithResult(new DeliveryVerdict("late", order.Promised.AddDays(3))));
        };

        var start = new NhAssistantAgentStart(AgentId, Subject)
        {
            SkillId = Check,
            Payload = new OrderToCheck("PO-17", new DateOnly(2027, 1, 4)),
            IdempotencyKey = "order-flow-17:check",
            Message = "Check the delivery of PO-17."
        };
        var receipt = await StartAsync(host, start);
        Assert.Equal(NhAssistantTriggerIds.ApplicationStep, receipt.TriggerId);
        Assert.Equal(NhAssistantTriggerOutcomes.Started, receipt.Outcome);
        Assert.NotNull(receipt.InputId);

        // The same key answers with the first run, its thread and its input, whatever the repeat names.
        var repeated = await StartAsync(host, start with { SkillId = Notes, Payload = new OrderToCheck("PO-99", new DateOnly(2027, 2, 1)) });
        Assert.Equal(
            (NhAssistantTriggerOutcomes.Deduplicated, receipt.RunId, receipt.ConversationId, receipt.InputId),
            (repeated.Outcome, repeated.RunId, repeated.ConversationId, repeated.InputId));

        await ExecuteAsync(host, receipt.RunId!.Value);
        var context = Assert.Single(rules.Contexts);
        Assert.Equal((Check, NhAssistantTriggerIds.ApplicationStep), (context.SkillId, context.TriggerId));
        Assert.Equal("""{"orderNumber":"PO-17","promised":"2027-01-04"}""", context.Inputs.Single().PayloadJson);

        // The run kept the typed result, which the facts return with the skill and the step's key.
        var facts = (await FindRunAsync(host, receipt.RunId.Value))!;
        Assert.Equal((NhAssistantRunStatuses.Completed, NhAssistantTriggerKinds.Step, Check), (facts.Status, facts.TriggerKind, facts.SkillId));
        Assert.Equal(("order-flow-17:check", false), (facts.TriggerEventKey, facts.Shadow));
        Assert.Equal("""{"verdict":"late","newDate":"2027-01-07"}""", facts.ResultJson);
        Assert.Equal(new DeliveryVerdict("late", new DateOnly(2027, 1, 7)), facts.GetResult<DeliveryVerdict>());
        Assert.Contains("is late", facts.Result, StringComparison.Ordinal);

        // A skill the agent does not declare and a payload over the limit in effect are refused and queue nothing.
        var unknown = await StartAsync(host, new NhAssistantAgentStart(AgentId, Subject) { SkillId = "missing-skill" });
        Assert.Equal((NhAssistantTriggerOutcomes.Rejected, NhAssistantErrorCodes.SkillNotFound), (unknown.Outcome, unknown.ReasonCode));
        var large = await StartAsync(host, new NhAssistantAgentStart(AgentId, Subject)
        {
            SkillId = Check,
            Payload = new { notes = new string('x', NhAssistantLimitOptions.DefaultMaxInputPayloadCharacters) }
        });
        Assert.Equal((NhAssistantTriggerOutcomes.Rejected, NhAssistantErrorCodes.AgentStartPayloadTooLarge), (large.Outcome, large.ReasonCode));
        Assert.Single(host.Services.GetRequiredService<RecordingStepOperations>().Runs);
        Assert.Contains(host.Business.Events, evt => evt.Kind == NhAssistantAuditEventKind.AgentTriggerRejected && evt.ResultCode == NhAssistantErrorCodes.AgentStartPayloadTooLarge);

        // A start that names no agent, an empty initiator or a key that is too long is a programming error.
        await Assert.ThrowsAsync<ArgumentException>(() => StartAsync(host, new NhAssistantAgentStart(" ", Subject)));
        await Assert.ThrowsAsync<ArgumentException>(() => StartAsync(host, start with { InitiatorActorId = " " }));
        await Assert.ThrowsAsync<ArgumentException>(() => StartAsync(host, start with { IdempotencyKey = new string('k', NhAssistantAgentStart.MaxIdempotencyKeyLength + 1) }));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_result_that_does_not_fit_fails_the_run_and_a_skill_without_a_schema_keeps_none(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider);
        var rules = host.Services.GetRequiredService<StepRules>();

        // A property the type does not have fails the run with a code, and so does a missing result.
        rules.Run = (_, _) => Task.FromResult(NhAssistantRuleResult.Done("Checked.").WithResult(new { verdict = "late", carrier = "PostNL" }));
        var invalid = await RunAsync(host, new NhAssistantAgentStart(AgentId, Subject) { SkillId = Check });
        Assert.Equal((NhAssistantRunStatuses.Failed, NhAssistantErrorCodes.RunResultInvalid, NhAssistantRunFailureClasses.Validation), (invalid.Status, invalid.FailureCode, invalid.FailureClass));
        Assert.Null(invalid.ResultJson);
        // AO-16: the run keeps where the result does not fit, never its values.
        Assert.Equal("result.carrier: not a property of the result type.", invalid.ResultProblem);
        rules.Run = (_, _) => Task.FromResult(NhAssistantRuleResult.Done("Checked."));
        var missing = await RunAsync(host, new NhAssistantAgentStart(AgentId, Subject) { SkillId = Check });
        Assert.Equal((NhAssistantRunStatuses.Failed, NhAssistantErrorCodes.RunResultMissing), (missing.Status, missing.FailureCode));
        Assert.Equal("result: missing.", missing.ResultProblem);

        // A skill without a schema completes as before and keeps no result, whatever its rules give.
        rules.Run = (_, _) => Task.FromResult(NhAssistantRuleResult.Done("Noted.").WithResult(new { anything = true }));
        var notes = await RunAsync(host, new NhAssistantAgentStart(AgentId, Subject) { SkillId = Notes });
        Assert.Equal((NhAssistantRunStatuses.Completed, (string?)null, (string?)null), (notes.Status, notes.FailureCode, notes.ResultJson));

        // A rule may end with a result only when it ends the run, and only with an object.
        Assert.Throws<InvalidOperationException>(() => NhAssistantRuleResult.HandOver("Ask the model.").WithResult(new { verdict = "late" }));
        Assert.Throws<ArgumentException>(() => NhAssistantRuleResult.Done("Checked.").WithResult(new[] { 1, 2 }));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_model_is_asked_for_the_result_and_gives_it_as_the_json_its_final_answer_ends_with(AssistantTestProvider provider)
    {
        var model = new NhAiScriptedChatClient();
        model.RespondWithText("""
            The supplier confirmed a new date.

            ```json
            { "verdict": "late", "newDate": "2027-01-11" }
            ```
            """);
        model.RespondWithText("The supplier did not answer yet.");
        await using var host = await CreateHostAsync(provider, model);

        var answered = await RunAsync(host, new NhAssistantAgentStart(AgentId, Subject) { SkillId = Judge, Message = "Judge the delivery of PO-18." });
        Assert.Equal(NhAssistantRunStatuses.Completed, answered.Status);
        Assert.Equal("""{ "verdict": "late", "newDate": "2027-01-11" }""", answered.ResultJson);
        Assert.Equal(new DeliveryVerdict("late", new DateOnly(2027, 1, 11)), answered.GetResult<DeliveryVerdict>());
        Assert.Null(answered.ResultProblem);
        var asked = model.Requests[0].Messages.Last(message => message.Role == Microsoft.Extensions.AI.ChatRole.System).Text;
        Assert.Contains("typed result", asked, StringComparison.Ordinal);
        Assert.Contains("submit_result", asked, StringComparison.Ordinal);
        // AO-16: the model is offered submit_result, whose parameters are the skill's schema.
        Assert.Contains("\"verdict\"", SubmitResultTool(model.Requests[0]).JsonSchema.GetRawText(), StringComparison.Ordinal);

        // A final answer without the JSON object fails the run, and the run keeps that the result is missing.
        var unanswered = await RunAsync(host, new NhAssistantAgentStart(AgentId, Subject) { SkillId = Judge });
        Assert.Equal((NhAssistantRunStatuses.Failed, NhAssistantErrorCodes.RunResultMissing), (unanswered.Status, unanswered.FailureCode));
        Assert.Equal("result: missing.", unanswered.ResultProblem);

        // The answer's last fenced object counts; an answer that is one object counts as a whole.
        Assert.Equal("""{"b":2}""", NhAssistantRunTypedResults.FromAnswer("```json\n{\"a\":1}\n```\nthen\n```\n{\"b\":2}\n```"));
        Assert.Equal("""{"a":1}""", NhAssistantRunTypedResults.FromAnswer("""  {"a":1}  """));
        Assert.Null(NhAssistantRunTypedResults.FromAnswer("```json\n[1, 2]\n```"));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_model_corrects_a_result_that_does_not_fit_with_submit_result_in_the_same_turn(AssistantTestProvider provider)
    {
        // AO-16: the first result names no date the type reads; submit_result returns the place, and the second fits.
        var model = new NhAiScriptedChatClient()
            .RespondWithFunctionCall("submit_result", new { verdict = "late", newDate = "next week" }, "call-first", "The supplier confirmed a new date.")
            .RespondWithFunctionCall("submit_result", new { verdict = "late", newDate = "2027-01-11" }, "call-second");
        await using var host = await CreateHostAsync(provider, model);

        var run = await RunAsync(host, new NhAssistantAgentStart(AgentId, Subject) { SkillId = Judge, Message = "Judge the delivery of PO-18." });
        Assert.Equal((NhAssistantRunStatuses.Completed, (string?)null), (run.Status, run.FailureCode));
        Assert.Equal("""{"verdict":"late","newDate":"2027-01-11"}""", run.ResultJson);
        Assert.Null(run.ResultProblem);
        Assert.Contains("The supplier confirmed a new date.", run.Result, StringComparison.Ordinal);

        // The misfit reached the model with its code and place, never the value; the fitting result ended the turn.
        var misfit = JsonSerializer.SerializeToElement(model.FunctionResults[0].Result);
        Assert.False(misfit.GetProperty("success").GetBoolean());
        Assert.Equal(NhAssistantErrorCodes.RunResultInvalid, misfit.GetProperty("code").GetString());
        Assert.Equal("result.newDate", misfit.GetProperty("place").GetString());
        Assert.Contains("result.newDate: expected a date as yyyy-MM-dd.", misfit.GetProperty("message").GetString(), StringComparison.Ordinal);
        Assert.DoesNotContain("next week", misfit.GetRawText(), StringComparison.Ordinal);
        Assert.Equal(2, model.Requests.Count);
        Assert.Equal(0, model.RemainingSteps);
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_model_whose_results_never_fit_fails_the_run_with_the_place_and_its_answer_is_not_read(AssistantTestProvider provider)
    {
        // AO-16: three attempts without a verdict end the turn; the fenced block of its answer does not count.
        var model = new NhAiScriptedChatClient()
            .RespondWithFunctionCall("submit_result", new { newDate = "2027-01-11" }, "call-1")
            .RespondWithFunctionCall("submit_result", new { newDate = "2027-01-11" }, "call-2")
            .RespondWithFunctionCall("submit_result", new { newDate = "2027-01-11" }, "call-3", "```json\n{ \"verdict\": \"late\" }\n```");
        await using var host = await CreateHostAsync(provider, model);

        var run = await RunAsync(host, new NhAssistantAgentStart(AgentId, Subject) { SkillId = Judge, Message = "Judge the delivery of PO-19." });
        Assert.Equal((NhAssistantRunStatuses.Failed, NhAssistantErrorCodes.RunResultInvalid, NhAssistantRunFailureClasses.Validation), (run.Status, run.FailureCode, run.FailureClass));
        Assert.Null(run.ResultJson);
        Assert.Equal("result.verdict: required.", run.ResultProblem);
        Assert.Equal(3, model.Requests.Count);
        Assert.Contains("Correct it and call submit_result again", JsonSerializer.Serialize(model.FunctionResults[^1].Result), StringComparison.Ordinal);
        await using (var context = host.Services.GetRequiredService<NhAssistantDbContextFactory>().CreateDbContext())
        {
            // The last attempt ended the turn without another model call; its stored result says so.
            var last = await context.ToolInvocations.AsNoTracking().SingleAsync(call => call.CallId == "call-3" && call.ConversationId == run.ConversationId);
            Assert.Equal((NhAssistantToolCallStatuses.Failed, "assistant.submit-result"), (last.Status, last.ToolId));
            Assert.Contains("No attempts are left", last.ResultJson, StringComparison.Ordinal);
        }

        // The application's handler reads the same problem with the run's facts.
        var signalled = await SignalAsync(host, run.RunId);
        Assert.Equal((NhAssistantErrorCodes.RunResultInvalid, "result.verdict: required."), (signalled.FailureCode, signalled.ResultProblem));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_turn_at_its_tool_limit_keeps_a_call_free_for_the_result_and_its_closing_call_offers_only_submit_result(AssistantTestProvider provider)
    {
        // AO-16: of two tool calls, other tools get one; the second search stops the loop, and the closing call
        // must call submit_result.
        var model = new NhAiScriptedChatClient()
            .RespondWithFunctionCall("projects_search_v1", new { input = new { query = "PO-20" } }, "call-search-1")
            .RespondWithFunctionCall("projects_search_v1", new { input = new { query = "PO-20 supplier" } }, "call-search-2")
            .RespondWithFunctionCall("submit_result", new { verdict = "on-time" }, "call-result");
        await using var host = await CreateHostAsync(provider, model, limits: limits => limits.MaxToolCallsPerTurn = 2);

        var run = await RunAsync(host, new NhAssistantAgentStart(AgentId, Subject) { SkillId = Judge, Message = "Judge the delivery of PO-20." });
        Assert.Equal(NhAssistantRunStatuses.Completed, run.Status);
        Assert.Equal("""{"verdict":"on-time"}""", run.ResultJson);
        Assert.Contains(NhAssistantErrorCodes.ToolCallLimitReached, JsonSerializer.Serialize(model.FunctionResults[1].Result), StringComparison.Ordinal);

        var closing = model.Requests[2];
        var required = Assert.IsType<Microsoft.Extensions.AI.RequiredChatToolMode>(closing.Options!.ToolMode);
        Assert.Equal("submit_result", required.RequiredFunctionName);
        Assert.Contains("submit_result", closing.Messages[^1].Text, StringComparison.Ordinal);
        Assert.Contains("tool limit", closing.Messages[^1].Text, StringComparison.Ordinal);
        Assert.Equal(3, model.Requests.Count);
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_model_that_switches_into_a_skill_with_a_schema_is_asked_for_its_result_and_offered_its_schema(AssistantTestProvider provider)
    {
        // AO-16: a run that starts without a skill switches with use_skill; the turn then asks for the result of the
        // skill it is in, which the run checks when it ends.
        var model = new NhAiScriptedChatClient()
            .RespondWithFunctionCall("use_skill", new { skill = Judge, reason = "The delivery needs a verdict." }, "call-skill")
            .RespondWithFunctionCall("submit_result", new { verdict = "late" }, "call-result");
        await using var host = await CreateHostAsync(provider, model);

        var run = await RunAsync(host, new NhAssistantAgentStart(AgentId, Subject) { Message = "Look at the delivery of PO-21." });
        Assert.Equal((NhAssistantRunStatuses.Completed, Judge), (run.Status, run.SkillId));
        Assert.Equal("""{"verdict":"late"}""", run.ResultJson);

        // Before the switch the turn offered no submit_result; after it, the skill's schema and its instruction.
        Assert.DoesNotContain(model.Requests[0].Options!.Tools!, tool => tool.Name == "submit_result");
        Assert.Contains("\"verdict\"", SubmitResultTool(model.Requests[1]).JsonSchema.GetRawText(), StringComparison.Ordinal);
        var instruction = model.Requests[1].Messages.Last(message => message.Role == Microsoft.Extensions.AI.ChatRole.System).Text;
        Assert.Contains("skill '" + Judge + "'", instruction, StringComparison.Ordinal);
        Assert.Contains("submit_result", instruction, StringComparison.Ordinal);
    }

    [Fact]
    public void The_place_of_a_problem_and_the_result_of_submit_results_arguments()
    {
        // The places of the schema checks, also of property names a path must quote.
        Assert.Equal("result.items[1].unit", NhAssistantRunTypedResults.PlaceOf("result.items[1].unit: expected string, got number."));
        Assert.Equal("""result["unit: price"]""", NhAssistantRunTypedResults.PlaceOf("""result["unit: price"]: required."""));
        Assert.Equal("result", NhAssistantRunTypedResults.PlaceOf("no place"));
        Assert.Equal("""{"a":1,"b":"two","c":[true]}""", NhAssistantRunTypedResults.FromArguments(
        [
            new KeyValuePair<string, object?>("a", 1),
            new KeyValuePair<string, object?>("b", JsonSerializer.SerializeToElement("two")),
            new KeyValuePair<string, object?>("c", JsonSerializer.SerializeToElement(new[] { true }))
        ]));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_rule_script_ends_with_its_result_and_a_dry_run_records_what_a_live_run_would_make_of_it(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider);
        var saved = await RuleScriptsAsync(host, scripts => scripts.SaveAsync(
            AgentId,
            Scripted,
            new NhAssistantRuleScriptSaveRequest(
                """
                const order = inputs[0].payload;
                done("Checked " + order.orderNumber + ".", { verdict: "on-time" });
                """,
                [],
                0,
                null,
                true,
                false),
            new NhAssistantRuleScriptAuthor(Admin)));
        Assert.True(saved.Success, string.Join(",", saved.AllErrorMessages));

        var run = await RunAsync(host, new NhAssistantAgentStart(AgentId, Subject) { SkillId = Scripted, Payload = new OrderToCheck("PO-19", new DateOnly(2027, 1, 4)) });
        Assert.Equal((NhAssistantRunStatuses.Completed, NhAssistantRunKinds.Rule), (run.Status, run.Kind));
        Assert.Equal("""{"verdict":"on-time"}""", run.ResultJson);
        Assert.Contains("declare function done(summary: string, result?: object): void;", (await RuleScriptsAsync(host, scripts => scripts.GetCatalogAsync(AgentId, Scripted))).Data!.PlatformFunctions, StringComparison.Ordinal);

        // A version whose result does not fit: its dry run says what a live run would fail with, and a result
        // that is no object stops the script.
        Assert.True((await RuleScriptsAsync(host, scripts => scripts.SaveAsync(
            AgentId,
            Scripted,
            new NhAssistantRuleScriptSaveRequest("""done("Checked.", { verdict: "late", carrier: "PostNL" });""", [], 1, null, false, false),
            new NhAssistantRuleScriptAuthor(Admin)))).Success);
        var dryRun = await RuleScriptsAsync(host, scripts => scripts.DryRunAsync(
            AgentId,
            Scripted,
            2,
            new NhAssistantRuleScriptDryRunRequest([new NhAssistantRuleScriptSubjectDto(Subject.Type, Subject.Id)]),
            new NhAssistantRuleScriptAuthor(Admin)));
        Assert.True(dryRun.Success, string.Join(",", dryRun.AllErrorMessages));
        var end = Assert.Single(dryRun.Data!.Subjects).End!;
        Assert.Equal(("""{"verdict":"late","carrier":"PostNL"}""", NhAssistantErrorCodes.RunResultInvalid), (end.Result, end.ResultCode));
        Assert.Contains("carrier", end.ResultMessage, StringComparison.Ordinal);

        Assert.True((await RuleScriptsAsync(host, scripts => scripts.SaveAsync(
            AgentId,
            Scripted,
            new NhAssistantRuleScriptSaveRequest("""done("Checked.", "on-time");""", [], 2, null, false, false),
            new NhAssistantRuleScriptAuthor(Admin)))).Success);
        var stopped = await RuleScriptsAsync(host, scripts => scripts.DryRunAsync(
            AgentId,
            Scripted,
            3,
            new NhAssistantRuleScriptDryRunRequest([new NhAssistantRuleScriptSubjectDto(Subject.Type, Subject.Id)]),
            new NhAssistantRuleScriptAuthor(Admin)));
        var stoppedSubject = Assert.Single(stopped.Data!.Subjects);
        Assert.Equal("stopped", stoppedSubject.Status);
        Assert.Contains("done takes the run's result as an object", stoppedSubject.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_data_skill_holds_a_result_schema_that_its_shadow_run_is_checked_against(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider);
        var rules = host.Services.GetRequiredService<StepRules>();

        // A schema that is not JSON, describes no object or uses a keyword the platform does not enforce is refused.
        Assert.Equal(("resultSchema", NhAssistantFieldErrors.Invalid), FieldError(await SaveSkillAsync(host, "{ not json")));
        Assert.Equal(("resultSchema", NhAssistantFieldErrors.Invalid), FieldError(await SaveSkillAsync(host, """{"type":"array"}""")));
        var pattern = await SaveSkillAsync(host, """{"type":"object","properties":{"code":{"type":"string","pattern":"^[A-Z]+$"}}}""");
        Assert.Equal(("resultSchema", NhAssistantFieldErrors.Invalid), FieldError(pattern));
        Assert.Contains("result.code: the keyword \"pattern\" is not supported. A result schema uses", string.Join(" ", pattern.AllErrorMessages), StringComparison.Ordinal);
        var tooLong = "{\"type\":\"object\",\"description\":\"" + new string('x', NhAssistantAgentConfigurationLimits.MaxResultSchemaLength) + "\"}";
        Assert.Equal(("resultSchema", NhAssistantFieldErrors.TooLong), FieldError(await SaveSkillAsync(host, tooLong)));

        const string schema = """{"type":"object","properties":{"verdict":{"type":"string","enum":["on-time","late"]}},"required":["verdict"],"additionalProperties":false}""";
        var saved = await SaveSkillAsync(host, schema);
        Assert.True(saved.Success, string.Join(",", saved.AllErrorMessages));
        Assert.Equal(schema, saved.Data!.ResultSchema);
        Assert.Equal(schema, State(host).AgentRuns[AgentId].Skills[Review].ResultSchema);

        // A next version that leaves the schema out keeps it; an empty text removes it.
        var kept = await SaveSkillAsync(host, null, expectedVersion: 1);
        Assert.Equal((2, schema), (kept.Data!.Version, kept.Data.ResultSchema));

        // The data skill starts in shadow: its run is checked and kept there, and the signal says it is shadow work.
        rules.Run = (_, _) => Task.FromResult(NhAssistantRuleResult.Done("Reviewed.").WithResult(new { verdict = "on-time" }));
        var shadow = await RunAsync(host, new NhAssistantAgentStart(AgentId, Subject) { SkillId = Review, IdempotencyKey = "review-1" });
        Assert.Equal((NhAssistantRunStatuses.Completed, true, 2), (shadow.Status, shadow.Shadow, shadow.SkillVersion));
        Assert.Equal("""{"verdict":"on-time"}""", shadow.ResultJson);
        var signalled = await SignalAsync(host, shadow.RunId);
        Assert.Equal((shadow.RunId, true, """{"verdict":"on-time"}"""), (signalled.RunId, signalled.Shadow, signalled.ResultJson));
        rules.Run = (_, _) => Task.FromResult(NhAssistantRuleResult.Done("Reviewed.").WithResult(new { verdict = "unknown" }));
        var refused = await RunAsync(host, new NhAssistantAgentStart(AgentId, Subject) { SkillId = Review });
        Assert.Equal((NhAssistantRunStatuses.Failed, NhAssistantErrorCodes.RunResultInvalid), (refused.Status, refused.FailureCode));
        Assert.Equal("""result.verdict: expected one of "on-time", "late".""", refused.ResultProblem);

        var removed = await SaveSkillAsync(host, string.Empty, expectedVersion: 2);
        Assert.Equal((3, (string?)null), (removed.Data!.Version, removed.Data.ResultSchema));

        // An agent package carries the schema of the live version, and an import without it removes it.
        Assert.True((await SaveSkillAsync(host, schema, expectedVersion: 3)).Success);
        await using var context = host.Services.GetRequiredService<NhAssistantDbContextFactory>().CreateDbContext();
        var live = await context.AgentSkillDefinitions.AsNoTracking().SingleAsync(item => item.AgentId == AgentId && item.SkillId == Review && item.Version == 4);
        var part = NhAssistantAgentPackageParts.SkillOf(live);
        Assert.Equal(schema, part.ResultSchema);
        Assert.Equal(schema, NhAssistantAgentPackageParts.RequestOf(part, 4, false, "Import").ResultSchema);
        Assert.Equal(string.Empty, NhAssistantAgentPackageParts.RequestOf(part with { ResultSchema = null }, 4, false, "Import").ResultSchema);
        Assert.Null(NhAssistantAgentPackageParts.SkillOf(new Entities.AssistantAgentSkillDefinition { AgentId = AgentId, SkillId = Review, Description = "x" }).ResultSchema);
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task The_end_of_every_run_is_signalled_once_per_end_also_when_its_queuing_was_lost(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider);
        var operations = host.Services.GetRequiredService<RecordingStepOperations>();
        var signals = host.Services.GetRequiredService<StepSignals>();
        host.Services.GetRequiredService<StepRules>().Run = (_, _) =>
            Task.FromResult(NhAssistantRuleResult.Done("Checked.").WithResult(new DeliveryVerdict("on-time", null)));

        // The end of a completed run is queued at once, by the run's key and end, and the handler reads its facts.
        var run = await RunAsync(host, new NhAssistantAgentStart(AgentId, Subject) { SkillId = Check, IdempotencyKey = "flow-1:check" });
        var (request, options) = Assert.Single(operations.Signals);
        Assert.Equal((run.RunId, run.EndedAt), (request.RunId, request.EndedAt));
        Assert.Equal(NhAssistantRunEndedSignals.KeyOf(run.RunId, run.EndedAt!.Value), options.IdempotencyKey);
        var signalled = await SignalAsync(host, run.RunId);
        Assert.Equal(("flow-1:check", false, """{"verdict":"on-time","newDate":null}"""), (signalled.TriggerEventKey, signalled.Shadow, signalled.ResultJson));
        Assert.False(await EndSignalPendingAsync(host, run.RunId));

        // The maintenance has nothing left to queue for it.
        Assert.Equal(0, await QueuePendingAsync(host));

        // A run another path ends, such as a person's cancel of a queued run, is marked in its end and queued.
        var queued = await StartAsync(host, new NhAssistantAgentStart(AgentId, Subject) { SkillId = Check });
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var stored = (await scope.ServiceProvider.GetRequiredService<NhAssistantRunStore>().FindRunAsync(queued.RunId!.Value, CancellationToken.None))!;
            await scope.ServiceProvider.GetRequiredService<NhAssistantRunCancellation>().CancelAsync(
                stored,
                "owner-1",
                NhBackgroundOperationActor.ForAgent("agent:" + AgentId),
                CancellationToken.None);
        }
        Assert.Equal(2, operations.Signals.Count);
        Assert.Equal(NhAssistantRunStatuses.Cancelled, (await SignalAsync(host, queued.RunId!.Value)).Status);

        // An end whose queuing was lost stays marked; once it is older than the maintenance's delay, the
        // maintenance queues it, once.
        var lost = await StartAsync(host, new NhAssistantAgentStart(AgentId, Subject) { SkillId = Check });
        operations.FailSignals = true;
        await ExecuteAsync(host, lost.RunId!.Value);
        Assert.True(await EndSignalPendingAsync(host, lost.RunId.Value));
        Assert.Equal(0, await QueuePendingAsync(host));
        operations.FailSignals = false;
        await AgeEndAsync(host, lost.RunId.Value, NhAssistantRunEndedSignals.MaintenanceDelay + TimeSpan.FromMinutes(1));
        Assert.Equal(1, await QueuePendingAsync(host));
        Assert.Equal(0, await QueuePendingAsync(host));
        Assert.False(await EndSignalPendingAsync(host, lost.RunId.Value));
        Assert.Equal(lost.RunId, (await SignalAsync(host, lost.RunId.Value)).RunId);

        // A handler that throws fails the signal's attempt, so the operation calls the handlers again.
        signals.Fail = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => SignalAsync(host, run.RunId));
        signals.Fail = false;
        Assert.Equal(run.RunId, (await SignalAsync(host, run.RunId)).RunId);
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_withdrawn_step_drops_its_waiting_input_or_cancels_its_run_and_answers_what_happened(AssistantTestProvider provider)
    {
        // AO-22: a flow that is cancelled or times out withdraws its step by the step's key.
        await using var host = await CreateHostAsync(provider);
        var operations = host.Services.GetRequiredService<RecordingStepOperations>();
        host.Services.GetRequiredService<StepRules>().Run = (_, _) =>
            Task.FromResult(NhAssistantRuleResult.Done("Checked.").WithResult(new DeliveryVerdict("on-time")));

        // A queued step has not started: its input is dropped and its run ends unstarted, which is signalled.
        var queued = await StartAsync(host, new NhAssistantAgentStart(AgentId, Subject) { SkillId = Check, IdempotencyKey = "flow-21:check" });
        var withdrawn = await WithdrawAsync(host, AgentId, "flow-21:check");
        Assert.Equal(
            new NhAssistantStepWithdrawal(NhAssistantStepWithdrawalOutcomes.Withdrawn, queued.RunId, queued.ConversationId, queued.InputId),
            withdrawn);
        var cancelledRun = (await FindRunAsync(host, queued.RunId!.Value))!;
        Assert.Equal((NhAssistantRunStatuses.Cancelled, NhAssistantRunFailureClasses.Cancelled), (cancelledRun.Status, cancelledRun.FailureClass));
        Assert.Contains(operations.Signals, signal => signal.Request.RunId == queued.RunId);
        Assert.Equal(NhAssistantRunStatuses.Cancelled, (await SignalAsync(host, queued.RunId.Value)).Status);
        var dropped = (await LookupAsync(host, AgentId, "flow-21:check"))!;
        Assert.Equal((false, (Guid?)queued.RunId), (dropped.Waiting, dropped.RunId));
        var audited = Assert.Single(host.Business.Events, evt => evt.Kind == NhAssistantAuditEventKind.AgentStepWithdrawn);
        Assert.Equal(
            (NhAssistantStepWithdrawalOutcomes.Withdrawn, queued.RunId, NhAssistantTriggerIds.ApplicationStep, "application", Check),
            (audited.ResultCode, audited.RunId, audited.TriggerId, audited.ActorId, audited.SkillId));
        Assert.Equal((Subject.Type, Subject.Id, queued.ConversationId!.Value), (audited.SubjectType, audited.SubjectId, audited.ConversationId));

        // Withdrawn again, nothing changes and nothing is audited; the key stays used.
        Assert.Equal(NhAssistantStepWithdrawalOutcomes.AlreadyEnded, (await WithdrawAsync(host, AgentId, "flow-21:check")).Outcome);
        Assert.Single(host.Business.Events, evt => evt.Kind == NhAssistantAuditEventKind.AgentStepWithdrawn);
        Assert.Equal(
            NhAssistantTriggerOutcomes.Deduplicated,
            (await StartAsync(host, new NhAssistantAgentStart(AgentId, Subject) { SkillId = Check, IdempotencyKey = "flow-21:check" })).Outcome);

        // A step that waits while the agent is paused has no run: its input is dropped and the resume starts nothing.
        await ControlAsync(host, control => control.PauseAsync(AgentId, Admin));
        var waiting = await StartAsync(host, new NhAssistantAgentStart(AgentId, Subject) { SkillId = Check, IdempotencyKey = "flow-22:check" });
        Assert.Equal((NhAssistantTriggerOutcomes.Waiting, (Guid?)null), (waiting.Outcome, waiting.RunId));
        Assert.Equal(
            new NhAssistantStepWithdrawal(NhAssistantStepWithdrawalOutcomes.Withdrawn, null, waiting.ConversationId, waiting.InputId),
            await WithdrawAsync(host, AgentId, "flow-22:check"));
        var runsBefore = operations.Runs.Count;
        await ControlAsync(host, control => control.ResumeAsync(AgentId, Admin));
        Assert.Equal(runsBefore, operations.Runs.Count);

        // A started step's run is cancelled at its next safe point, in the run owner's name.
        var started = await StartAsync(host, new NhAssistantAgentStart(AgentId, Subject) { SkillId = Check, IdempotencyKey = "flow-23:check" });
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var store = scope.ServiceProvider.GetRequiredService<NhAssistantRunStore>();
            Assert.True(await store.TrySetRunStatusAsync(started.RunId!.Value, [NhAssistantRunStatuses.Queued], NhAssistantRunStatuses.Running, CancellationToken.None));
            Assert.Single(await store.ClaimQueuedInputsAsync(started.ConversationId!.Value, started.RunId.Value, CancellationToken.None, Check));
        }
        Assert.Equal(
            new NhAssistantStepWithdrawal(NhAssistantStepWithdrawalOutcomes.Cancelled, started.RunId, started.ConversationId, started.InputId),
            await WithdrawAsync(host, AgentId, "flow-23:check"));
        await using (var context = host.Services.GetRequiredService<NhAssistantDbContextFactory>().CreateDbContext())
        {
            var cancelling = await context.Runs.Where(run => run.Id == started.RunId).Select(run => new { run.Status, run.CancelledByActorId }).SingleAsync();
            Assert.Equal((NhAssistantRunStatuses.Running, "application"), (cancelling.Status, cancelling.CancelledByActorId));
        }
        Assert.Contains(host.Business.Events, evt => evt.Kind == NhAssistantAuditEventKind.AgentStepWithdrawn
            && evt.ResultCode == NhAssistantStepWithdrawalOutcomes.Cancelled
            && evt.RunId == started.RunId);

        // A step whose run ended before is left as it is; an unknown key, and another agent's, find nothing.
        var ended = await RunAsync(host, new NhAssistantAgentStart(AgentId, Subject) { SkillId = Check, IdempotencyKey = "flow-24:check" });
        Assert.Equal(
            (NhAssistantStepWithdrawalOutcomes.AlreadyEnded, (Guid?)ended.RunId),
            ((await WithdrawAsync(host, AgentId, "flow-24:check")).Outcome, (await WithdrawAsync(host, AgentId, "flow-24:check")).RunId));
        Assert.Equal(NhAssistantRunStatuses.Completed, (await FindRunAsync(host, ended.RunId))!.Status);
        Assert.Equal(
            new NhAssistantStepWithdrawal(NhAssistantStepWithdrawalOutcomes.NotFound, null, null, null),
            await WithdrawAsync(host, AgentId, "flow-99:check"));
        Assert.Equal(NhAssistantStepWithdrawalOutcomes.NotFound, (await WithdrawAsync(host, "other-agent", "flow-24:check")).Outcome);
        Assert.Equal(2, host.Business.Events.Count(evt => evt.Kind == NhAssistantAuditEventKind.AgentStepWithdrawn
            && evt.ResultCode == NhAssistantStepWithdrawalOutcomes.Withdrawn));

        // An empty key or agent, or a key that is too long, is a programming error.
        await Assert.ThrowsAsync<ArgumentException>(() => WithdrawAsync(host, AgentId, " "));
        await Assert.ThrowsAsync<ArgumentException>(() => WithdrawAsync(host, " ", "flow-21:check"));
        await Assert.ThrowsAsync<ArgumentException>(() => WithdrawAsync(host, AgentId, new string('k', NhAssistantAgentStart.MaxIdempotencyKeyLength + 1)));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_handler_with_a_filter_learns_only_of_the_runs_it_names_and_other_ends_queue_nothing(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider, filtered: true);
        var operations = host.Services.GetRequiredService<RecordingStepOperations>();
        var signals = host.Services.GetRequiredService<StepSignals>();
        host.Services.GetRequiredService<StepRules>().Run = (_, _) =>
            Task.FromResult(NhAssistantRuleResult.Done("Checked.").WithResult(new DeliveryVerdict("on-time")));

        // A person's start of the agent is no step: no handler wants its end, so it is not marked or queued.
        NhAssistantTriggerReceipt manual;
        await using (var scope = host.Services.CreateAsyncScope())
        {
            manual = await scope.ServiceProvider.GetRequiredService<INhAssistantAgentTriggers>().StartAsync(AgentId, Subject, "owner-1", "Check the deliveries.");
        }
        Assert.True(manual.RunId is not null, manual.Outcome + " " + manual.ReasonCode);
        await ExecuteAsync(host, manual.RunId!.Value);
        Assert.Equal(NhAssistantTriggerKinds.Manual, (await FindRunAsync(host, manual.RunId.Value))!.TriggerKind);
        Assert.False(await EndSignalPendingAsync(host, manual.RunId.Value));
        Assert.Empty(operations.Signals);
        Assert.Equal(0, await QueuePendingAsync(host));

        // A step is wanted by the step handler only; the handler of another agent's runs is not called.
        var step = await RunAsync(host, new NhAssistantAgentStart(AgentId, Subject) { SkillId = Check });
        Assert.Equal(step.RunId, Assert.Single(operations.Signals).Request.RunId);
        Assert.Equal(step.RunId, (await SignalAsync(host, step.RunId)).RunId);
        Assert.Empty(signals.Others);

        // A filter names one or more agents or dash-case trigger kinds, and a handler is registered once.
        Assert.Throws<ArgumentException>(() => new NhAssistantRunEndedFilterBuilder().ForAgents());
        Assert.Throws<ArgumentException>(() => new NhAssistantRunEndedFilterBuilder().ForTriggerKinds("Not a kind"));
        var services = new ServiceCollection();
        services.AddNewHeapAssistant(assistant => assistant.AddRunEndedHandler<StepSignalHandler>());
        Assert.Throws<InvalidOperationException>(() => services.AddNewHeapAssistant(assistant => assistant.AddRunEndedHandler<StepSignalHandler>()));
    }

    [Fact]
    public async Task Only_administrators_give_a_skill_a_result_schema_over_http()
    {
        await using var app = await AssistantWebApplication.StartAsync(
            database,
            new NhAiScriptedChatClient(),
            configure: services => services.Remove(services.Single(descriptor => descriptor.ImplementationType == typeof(NhAssistantStartupValidator))),
            assistantBuilder: assistant => assistant.ConfigureAgent(AgentId, run => run
                .Grant("projects.*")
                .Skill(Check, skill => skill.Description("Checks a delivery.").ResultSchema<DeliveryVerdict>())),
            provider: AssistantTestProvider.PostgreSql);
        using var admin = app.CreateClient(Admin, admin: true);
        using var reader = app.CreateClient("reader-1");
        const string schema = """{"type":"object","properties":{"verdict":{"type":"string"}},"required":["verdict"]}""";
        var path = $"/api/assistant/admin/agents/{AgentId}/skills/{Review}";

        // A person who does not administer neither saves nor reads it.
        using (var refused = await reader.PutAsJsonAsync(path, new { description = "Reviews a delivery.", resultSchema = schema }))
        {
            Assert.Equal(HttpStatusCode.Forbidden, refused.StatusCode);
        }
        using (var hidden = await reader.GetAsync($"/api/assistant/admin/agents/{AgentId}/configuration"))
        {
            Assert.Equal(HttpStatusCode.Forbidden, hidden.StatusCode);
        }

        // An administrator saves it and reads it with the read-only schema of the code skill.
        using (var invalid = await admin.PutAsJsonAsync(path, new { description = "Reviews a delivery.", resultSchema = """{"type":"string"}""" }))
        {
            Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
            var body = await invalid.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(NhAssistantAdminErrorCodes.ValidationFailed, body.GetProperty("code").GetString());
            Assert.True(body.GetProperty("errors").TryGetProperty("resultSchema", out _));
        }
        using (var saved = await admin.PutAsJsonAsync(path, new { description = "Reviews a delivery.", resultSchema = schema }))
        {
            Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
            Assert.Equal(schema, (await saved.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("resultSchema").GetString());
        }
        using var configuration = await admin.GetAsync($"/api/assistant/admin/agents/{AgentId}/configuration");
        var read = await configuration.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(schema, Assert.Single(read.GetProperty("dataSkills").EnumerateArray()).GetProperty("resultSchema").GetString());
        var code = Assert.Single(read.GetProperty("codeSkills").EnumerateArray(), skill => skill.GetProperty("skillId").GetString() == Check);
        Assert.Contains("\"verdict\"", code.GetProperty("resultSchema").GetString(), StringComparison.Ordinal);
    }

    /// <param name="filtered">The handlers declare filters: the step handler wants only the application's steps
    /// and another handler only the runs of another agent.</param>
    private async Task<AssistantTestHost> CreateHostAsync(
        AssistantTestProvider provider,
        NhAiScriptedChatClient? model = null,
        bool filtered = false,
        Action<NhAssistantLimits>? limits = null)
    {
        return await AssistantTestHost.CreateAsync(
            database,
            provider,
            model ?? new NhAiScriptedChatClient(),
            limits,
            configure: services =>
            {
                services.AddSingleton<AlertTestSubjects>();
                services.AddSingleton<StepRules>();
                services.AddSingleton<StepSignals>();
                services.AddSingleton<RecordingStepOperations>();
                services.AddSingleton(provider => provider.GetRequiredService<RecordingStepOperations>().Service);
                services.Replace(ServiceDescriptor.Singleton<INhAiPrincipalFactory, AlertPrincipalFactory>());
                services.AddNewHeapPlatformAIScripting();
            },
            assistantBuilder: assistant => assistant
                .AddSubjectType<AlertTestSubjectResolver>()
                .AddRuleHandler<StepTestRules>("delivery-review", "Reviews a delivery by rule.")
                .ConfigureAgent(AgentId, agent => agent
                    .WorksOnApplication()
                    .Grant("projects.*")
                    .Skill(Check, skill => skill
                        .Description("Checks a delivery by rule.")
                        .UseRuleHandler<StepTestRules>()
                        .ResultSchema<DeliveryVerdict>())
                    .Skill(Judge, skill => skill
                        .Description("Judges a delivery with its model.")
                        .ResultSchema<DeliveryVerdict>())
                    .Skill(Scripted, skill => skill
                        .Description("Checks a delivery by a rule script.")
                        .ResultSchema<DeliveryVerdict>())
                    .Skill(Notes, skill => skill
                        .Description("Writes notes by rule.")
                        .UseRuleHandler<StepTestRules>()))
                .UseRuleScriptsAsData(scripts => scripts.ForAgent(AgentId))
                .AddRunEndedHandler<StepSignalHandler>(filtered ? filter => filter.ForApplicationSteps() : null)
                .AddRunEndedHandler<OtherAgentSignalHandler>(filter => filter.ForAgents("other-agent")));
    }

    private static async Task<NhAssistantTriggerReceipt> StartAsync(AssistantTestHost host, NhAssistantAgentStart start)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INhAssistantAgentTriggers>().StartAsync(start);
    }

    /// <summary>
    /// Starts the step, runs it as its background operation does and reads its facts.
    /// </summary>
    private static async Task<NhAssistantAgentRunFacts> RunAsync(AssistantTestHost host, NhAssistantAgentStart start)
    {
        var receipt = await StartAsync(host, start);
        Assert.True(receipt.RunId is not null, receipt.Outcome + " " + receipt.ReasonCode);
        await ExecuteAsync(host, receipt.RunId!.Value);
        return (await FindRunAsync(host, receipt.RunId.Value))!;
    }

    private static async Task ExecuteAsync(AssistantTestHost host, Guid runId)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var operation = ActivatorUtilities.CreateInstance<NhAssistantAgentRunOperation>(scope.ServiceProvider);
        var context = Substitute.For<INhBackgroundOperationContext>();
        context.AttemptNumber.Returns(1);
        await operation.ExecuteAsync(new NhAssistantAgentRunRequest(runId), context, CancellationToken.None);
    }

    private static async Task<NhAssistantAgentRunFacts?> FindRunAsync(AssistantTestHost host, Guid runId)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INhAssistantAgentRunLookup>().FindRunAsync(runId);
    }

    /// <summary>
    /// Runs the signal of the run's end as its background operation does and returns what the handler read.
    /// </summary>
    private static async Task<NhAssistantAgentRunFacts> SignalAsync(AssistantTestHost host, Guid runId)
    {
        var signals = host.Services.GetRequiredService<StepSignals>();
        var before = signals.Handled.Count;
        await using var scope = host.Services.CreateAsyncScope();
        var operation = ActivatorUtilities.CreateInstance<NhAssistantRunEndedOperation>(scope.ServiceProvider);
        var facts = (await FindRunAsync(host, runId))!;
        var result = await operation.ExecuteAsync(
            new NhAssistantRunEndedRequest(runId, facts.EndedAt!.Value),
            Substitute.For<INhBackgroundOperationContext>(),
            CancellationToken.None);
        Assert.True(result.Success);
        Assert.Equal(before + 1, signals.Handled.Count);
        return signals.Handled.Last();
    }

    private static async Task<NhAssistantStepWithdrawal> WithdrawAsync(AssistantTestHost host, string agentId, string key)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INhAssistantAgentTriggers>().WithdrawStepAsync(agentId, key);
    }

    private static async Task<NhAssistantTriggerEventRun?> LookupAsync(AssistantTestHost host, string agentId, string key)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INhAssistantAgentRunLookup>().FindByEventAsync(agentId, NhAssistantTriggerIds.ApplicationStep, key);
    }

    private static async Task ControlAsync(AssistantTestHost host, Func<INhAssistantAgentControl, Task<TaskResult<NhAssistantAgentState>>> action)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var result = await action(scope.ServiceProvider.GetRequiredService<INhAssistantAgentControl>());
        Assert.True(result.Success, NhAssistantResults.CodeOf(result));
    }

    private static async Task<int> QueuePendingAsync(AssistantTestHost host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<NhAssistantRunEndedSignals>().QueuePendingAsync(100, CancellationToken.None);
    }

    private static async Task<bool> EndSignalPendingAsync(AssistantTestHost host, Guid runId)
    {
        await using var context = host.Services.GetRequiredService<NhAssistantDbContextFactory>().CreateDbContext();
        return await context.Runs.Where(run => run.Id == runId).Select(run => run.EndSignalPending).SingleAsync();
    }

    /// <summary>
    /// Moves the run's end back by <paramref name="age"/>, as if its end was that long ago.
    /// </summary>
    private static async Task AgeEndAsync(AssistantTestHost host, Guid runId, TimeSpan age)
    {
        await using var context = host.Services.GetRequiredService<NhAssistantDbContextFactory>().CreateDbContext();
        var endedAt = DateTimeOffset.UtcNow - age;
        await context.Runs.Where(run => run.Id == runId).ExecuteUpdateAsync(setters => setters.SetProperty(run => run.EndedAt, endedAt));
    }

    private static Task<TaskResult<NhAssistantDataSkillDto>> SaveSkillAsync(AssistantTestHost host, string? resultSchema, int? expectedVersion = null)
    {
        return ConfigureAsync(host, configuration => configuration.SaveSkillAsync(
            AgentId,
            Review,
            new NhAssistantDataSkillRequest("Reviews a delivery by rule.", RuleHandler: "delivery-review", ExpectedVersion: expectedVersion)
            {
                ResultSchema = resultSchema
            },
            Admin));
    }

    private static async Task<T> ConfigureAsync<T>(AssistantTestHost host, Func<INhAssistantAgentConfiguration, Task<T>> action)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<INhAssistantAgentConfiguration>());
    }

    private static async Task<T> RuleScriptsAsync<T>(AssistantTestHost host, Func<INhAssistantRuleScripts, Task<T>> action)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<INhAssistantRuleScripts>());
    }

    private static NhAssistantRegistrationState State(AssistantTestHost host)
    {
        return host.Services.GetRequiredService<NhAssistantRegistrationState>();
    }

    /// <summary>The <c>submit_result</c> the model was offered in <paramref name="request"/> (AO-16).</summary>
    private static Microsoft.Extensions.AI.AIFunction SubmitResultTool(NhAiRecordedChatRequest request)
    {
        return Assert.Single(request.Options!.Tools!.OfType<Microsoft.Extensions.AI.AIFunction>(), tool => tool.Name == "submit_result");
    }

    private static (string Field, string Error) FieldError(TaskResult result)
    {
        Assert.False(result.Success);
        Assert.Equal(NhAssistantAdminErrorCodes.ValidationFailed, NhAssistantResults.CodeOf(result));
        var (field, errors) = Assert.Single(NhAssistantResults.FieldErrorsOf(result));
        return (field, Assert.Single(errors));
    }

    /// <summary>The typed input of the delivery check: the order and the date its supplier promised.</summary>
    public sealed record OrderToCheck(string OrderNumber, DateOnly Promised);

    /// <summary>The typed result of the delivery check.</summary>
    public sealed record DeliveryVerdict(string Verdict, DateOnly? NewDate = null);
}

public sealed class StepRules
{
    public ConcurrentQueue<NhAssistantRuleContext> Contexts { get; } = new();

    public Func<NhAssistantRuleContext, CancellationToken, Task<NhAssistantRuleResult>> Run { get; set; } =
        (_, _) => Task.FromResult(NhAssistantRuleResult.Done("Nothing to do."));
}

public sealed class StepTestRules(StepRules rules) : INhAssistantAgentRuleHandler
{
    public Task<NhAssistantRuleResult> RunAsync(NhAssistantRuleContext context, CancellationToken cancellationToken)
    {
        rules.Contexts.Enqueue(context);
        return rules.Run(context, cancellationToken);
    }
}

/// <summary>
/// What the application's run-ended handler of the step tests read, in order.
/// </summary>
public sealed class StepSignals
{
    /// <summary>What the handler that wants only another agent's runs read.</summary>
    public ConcurrentQueue<NhAssistantAgentRunFacts> Others { get; } = new();

    public ConcurrentQueue<NhAssistantAgentRunFacts> Handled { get; } = new();

    public bool Fail { get; set; }
}

public sealed class StepSignalHandler(StepSignals signals) : INhAssistantAgentRunEndedHandler
{
    public Task HandleAsync(NhAssistantAgentRunFacts run, CancellationToken cancellationToken)
    {
        if (signals.Fail)
        {
            throw new InvalidOperationException("The application's flow is not reachable.");
        }

        signals.Handled.Enqueue(run);
        return Task.CompletedTask;
    }
}

/// <summary>
/// The background operations of the step tests: runs and the signals of their ends are recorded, and the
/// queuing of a signal can be made to fail as a lost one would.
/// </summary>
public sealed class RecordingStepOperations
{
    public RecordingStepOperations()
    {
        Service = Substitute.For<INhBackgroundOperationService>();
        Service.EnqueueAsync(Arg.Any<NhAssistantAgentRunRequest>(), Arg.Any<NhBackgroundOperationEnqueueOptions>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                Runs.Enqueue(call.ArgAt<NhAssistantAgentRunRequest>(0).RunId);
                return Task.FromResult(TaskResult<NhBackgroundOperationViewModel>.Succeeded(new NhBackgroundOperationViewModel { Id = Guid.NewGuid() }));
            });
        Service.EnqueueAsync(Arg.Any<NhAssistantRunEndedRequest>(), Arg.Any<NhBackgroundOperationEnqueueOptions>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                if (FailSignals)
                {
                    return Task.FromResult(TaskResult<NhBackgroundOperationViewModel>.Failed("unavailable", "The store is unavailable."));
                }

                Signals.Enqueue((call.ArgAt<NhAssistantRunEndedRequest>(0), call.ArgAt<NhBackgroundOperationEnqueueOptions>(1)));
                return Task.FromResult(TaskResult<NhBackgroundOperationViewModel>.Succeeded(new NhBackgroundOperationViewModel { Id = Guid.NewGuid() }));
            });
        Service.RequestCancellationForActorAsync(Arg.Any<Guid>(), Arg.Any<NhBackgroundOperationActor>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(TaskResult<NhBackgroundOperationViewModel>.Succeeded(new NhBackgroundOperationViewModel())));
    }

    public INhBackgroundOperationService Service { get; }

    public ConcurrentQueue<Guid> Runs { get; } = new();

    public ConcurrentQueue<(NhAssistantRunEndedRequest Request, NhBackgroundOperationEnqueueOptions Options)> Signals { get; } = new();

    public bool FailSignals { get; set; }
}

/// <summary>
/// A run-ended handler that wants only the runs of another agent; it records what it is called for.
/// </summary>
public sealed class OtherAgentSignalHandler(StepSignals signals) : INhAssistantAgentRunEndedHandler
{
    public Task HandleAsync(NhAssistantAgentRunFacts run, CancellationToken cancellationToken)
    {
        signals.Others.Enqueue(run);
        return Task.CompletedTask;
    }
}
