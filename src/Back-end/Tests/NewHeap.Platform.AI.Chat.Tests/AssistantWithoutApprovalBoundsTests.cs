using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NewHeap.Platform.AI.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Governance;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Runs;
using NewHeap.Platform.AI.Chat.Runtime;
using NewHeap.Platform.AI.Chat.Tests.Infrastructure;
using NewHeap.Platform.AI.Scripting;
using NewHeap.Platform.AI.Test;
using NewHeap.Platform.AspNet.Common.Services.BackgroundOperations;
using NewHeap.Platform.Common.Models;
using NSubstitute;
using Xunit;

namespace NewHeap.Platform.AI.Chat.Tests;

/// <summary>
/// Running without approval within bounds (AO-1, AO-2, AO-3, AO-5): the application's setting caps every
/// switch and the administration refuses a step beyond it; a code rule and a rule script run a routine write
/// alone only when the agent opts in, and a new live rule script makes the switch read as shadow; a live
/// switch approves a proposal of a tool the application executes and hands it over with the switch as
/// evidence; the daily maximum turns the next call into a proposal and repeated failures return the switch
/// to shadow, audited and told to the administrator who put it live. Both relational providers.
/// </summary>
public sealed class AssistantWithoutApprovalBoundsTests(AssistantDatabaseFixture database) : IClassFixture<AssistantDatabaseFixture>
{
    private const string AgentId = "project-assistant";
    private const string ServiceAccount = "approver-1";
    private const string Administrator = "admin-1";
    private static readonly DateTimeOffset Start = new(2026, 12, 16, 8, 0, 0, TimeSpan.Zero);

    [Fact]
    public void The_setting_in_effect_is_the_stricter_of_code_and_configuration_value_by_value()
    {
        var code = new NhAssistantWithoutApprovalOptions
        {
            Mode = NhAssistantWithoutApprovalSetting.ShadowOnly,
            MaxRunsPerDay = 20,
            FallbackAfterFailures = 3,
            FallbackPeriod = TimeSpan.FromDays(2)
        };
        var configured = new NhAssistantWithoutApprovalOptions
        {
            Mode = NhAssistantWithoutApprovalSetting.Allowed,
            MaxRunsPerDay = 5,
            FallbackAfterFailures = 10,
            FallbackPeriod = TimeSpan.FromDays(7)
        };

        // Configuration never raises what code allows; each value takes the stricter one.
        var inEffect = NhAssistantWithoutApprovalInEffect.Of(code, configured);
        Assert.Equal((NhAssistantWithoutApprovalSetting.ShadowOnly, 5, 3, TimeSpan.FromDays(7)), (inEffect.Mode, inEffect.MaxRunsPerDay, inEffect.FallbackAfterFailures, inEffect.FallbackPeriod));
        Assert.Equal(NhAiWithoutApprovalMode.Shadow, inEffect.Reads(NhAiWithoutApprovalMode.Live));
        Assert.False(inEffect.Permits(NhAiWithoutApprovalMode.Live));
        Assert.True(inEffect.Permits(NhAiWithoutApprovalMode.Shadow));
        Assert.Equal(2, inEffect.MaxRunsPerDayWith(2));
        Assert.Equal(5, inEffect.MaxRunsPerDayWith(8));

        // Without either: allowed, no maximum and no fallback, as before.
        var none = NhAssistantWithoutApprovalInEffect.Of(null, new NhAssistantWithoutApprovalOptions());
        Assert.Equal((NhAssistantWithoutApprovalSetting.Allowed, (int?)null, (int?)null), (none.Mode, none.MaxRunsPerDay, none.FallbackAfterFailures));
        // Off: nothing reads other than off, and only off is permitted.
        var off = NhAssistantWithoutApprovalInEffect.Of(null, new NhAssistantWithoutApprovalOptions { Mode = NhAssistantWithoutApprovalSetting.Off });
        Assert.Equal(NhAiWithoutApprovalMode.Off, off.Reads(NhAiWithoutApprovalMode.Shadow));
        Assert.False(off.Permits(NhAiWithoutApprovalMode.Shadow));
        Assert.True(off.Permits(NhAiWithoutApprovalMode.Off));
        // A configured value outside its range counts as its nearest bound; a value in code stops the host.
        var bounded = NhAssistantWithoutApprovalInEffect.Of(null, new NhAssistantWithoutApprovalOptions { MaxRunsPerDay = 0, FallbackPeriod = TimeSpan.FromMinutes(1) });
        Assert.Equal((1, TimeSpan.FromHours(1)), (bounded.MaxRunsPerDay, bounded.FallbackPeriod));
        Assert.Throws<InvalidOperationException>(() => new NhAssistantBuilder(new ServiceCollection(), new NhAssistantRegistrationState())
            .ConfigureWithoutApproval(options => options.MaxRunsPerDay = 0));
        Assert.Throws<InvalidOperationException>(() => new NhAssistantBuilder(new ServiceCollection(), new NhAssistantRegistrationState())
            .ConfigureWithoutApproval(options => options.FallbackPeriod = TimeSpan.FromDays(91)));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task The_setting_caps_every_switch_per_call_and_the_administration_refuses_a_step_beyond_it(AssistantTestProvider provider)
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["NewHeap:AI:Assistant:WithoutApproval:Mode"] = "ShadowOnly" })
            .Build();
        await using var host = await CreateHostAsync(provider, configuration: configuration);
        var recorder = host.Services.GetRequiredService<WithoutApprovalToolRecorder>();

        // Under shadow-only a switch goes to shadow, never live, with a code of its own.
        Assert.True((await SwitchAsync(host, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Shadow, 0)).Success);
        var refused = await SwitchAsync(host, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Live, 1);
        Assert.Equal(NhAssistantErrorCodes.WithoutApprovalSetting, CodeOf(refused));
        var listed = await ListAsync(host);
        Assert.Equal(NhAssistantWithoutApprovalSettings.ShadowOnly, listed.Setting.Mode);

        // A reloaded configuration applies to the next call: allowed, the switch goes live and the rule runs it.
        configuration["NewHeap:AI:Assistant:WithoutApproval:Mode"] = "Allowed";
        configuration.Reload();
        Assert.True((await SwitchAsync(host, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Live, 1)).Success);
        var live = await RunAsync(host, "tick:live");
        Assert.Equal(NhAssistantProposeOutcome.Ran, live.Outcome);

        // Shadow-only again: the stored live switch reads as shadow, and the call is a proposal again.
        configuration["NewHeap:AI:Assistant:WithoutApproval:Mode"] = "ShadowOnly";
        configuration.Reload();
        var shadow = await RunAsync(host, "tick:shadow");
        var shadowList = Assert.Single((await ListAsync(host)).Tools, tool => tool.ToolId == WithoutApprovalToolCatalog.Tick.Id);
        Assert.Equal(NhAssistantProposeOutcome.Created, shadow.Outcome);
        Assert.Equal((NhAssistantWithoutApprovalModes.Shadow, NhAssistantWithoutApprovalModes.Live), (shadowList.Mode, shadowList.SetMode));
        var marked = await ApprovalAsync(host, shadow.ApprovalId!.Value);
        Assert.Equal((2, NhAssistantWithoutApprovalMarks.Shadow), (marked.WithoutApprovalVersion, marked.WithoutApprovalMark));

        // Off: the switch reads as off, nothing is marked, and only switching off is allowed.
        configuration["NewHeap:AI:Assistant:WithoutApproval:Mode"] = "Off";
        configuration.Reload();
        var off = await RunAsync(host, "tick:off");
        var offApproval = await ApprovalAsync(host, off.ApprovalId!.Value);
        Assert.Null(offApproval.WithoutApprovalVersion);
        Assert.Equal(NhAssistantWithoutApprovalModes.Off, Assert.Single((await ListAsync(host)).Tools, tool => tool.ToolId == WithoutApprovalToolCatalog.Tick.Id).Mode);
        Assert.Equal(NhAssistantErrorCodes.WithoutApprovalSetting, CodeOf(await SwitchAsync(host, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Shadow, 2)));
        Assert.True((await SwitchAsync(host, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Off, 2)).Success);
        Assert.Equal(["live"], recorder.Ran.ToArray());
    }

    [Fact]
    public void A_source_of_the_applications_data_only_lowers_the_mode_and_the_layer_that_lowered_it_is_named()
    {
        // Code and configuration name themselves; when they agree, code names it.
        var allowed = NhAssistantWithoutApprovalInEffect.Of(null, null);
        Assert.Null(allowed.LoweredBy);
        var byCode = NhAssistantWithoutApprovalInEffect.Of(
            new NhAssistantWithoutApprovalOptions { Mode = NhAssistantWithoutApprovalSetting.ShadowOnly },
            new NhAssistantWithoutApprovalOptions { Mode = NhAssistantWithoutApprovalSetting.ShadowOnly });
        Assert.Equal(NhAssistantWithoutApprovalLayers.Code, byCode.LoweredBy);
        var byConfiguration = NhAssistantWithoutApprovalInEffect.Of(null, new NhAssistantWithoutApprovalOptions { Mode = NhAssistantWithoutApprovalSetting.ShadowOnly });
        Assert.Equal(NhAssistantWithoutApprovalLayers.Configuration, byConfiguration.LoweredBy);

        // A source lowers and is named; it never raises, and an equal mode keeps the layer above as the name.
        var bySource = allowed.LoweredTo(NhAssistantWithoutApprovalSetting.ShadowOnly, "installation-autonomy");
        Assert.Equal((NhAssistantWithoutApprovalSetting.ShadowOnly, "installation-autonomy"), (bySource.Mode, bySource.LoweredBy));
        var notRaised = byConfiguration.LoweredTo(NhAssistantWithoutApprovalSetting.Allowed, "installation-autonomy");
        Assert.Equal((NhAssistantWithoutApprovalSetting.ShadowOnly, NhAssistantWithoutApprovalLayers.Configuration), (notRaised.Mode, notRaised.LoweredBy));
        var equal = byConfiguration.LoweredTo(NhAssistantWithoutApprovalSetting.ShadowOnly, "installation-autonomy");
        Assert.Equal(NhAssistantWithoutApprovalLayers.Configuration, equal.LoweredBy);
        var undefined = allowed.LoweredTo((NhAssistantWithoutApprovalSetting)7, "installation-autonomy");
        Assert.Equal(NhAssistantWithoutApprovalSetting.Off, undefined.Mode);

        // A source names itself in dash-case, once, and never as one of the platform's layers.
        NhAssistantWithoutApprovalLayers.Validate([new FixedModeSource("installation-autonomy")]);
        Assert.Throws<InvalidOperationException>(() => NhAssistantWithoutApprovalLayers.Validate([new FixedModeSource("configuration")]));
        Assert.Throws<InvalidOperationException>(() => NhAssistantWithoutApprovalLayers.Validate([new FixedModeSource("Installation Autonomy")]));
        Assert.Throws<InvalidOperationException>(() => NhAssistantWithoutApprovalLayers.Validate([new FixedModeSource(new string('a', 65))]));
        Assert.Throws<InvalidOperationException>(() => NhAssistantWithoutApprovalLayers.Validate([new FixedModeSource("twice"), new FixedModeSource("twice")]));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_source_of_the_applications_data_lowers_every_switch_per_call_and_is_named_where_the_setting_is_reported(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider, configureAssistant: assistant => assistant.AddWithoutApprovalModeSource<TestAutonomySource>());
        var autonomy = host.Services.GetRequiredService<TestAutonomy>();
        var recorder = host.Services.GetRequiredService<WithoutApprovalToolRecorder>();
        await SwitchAsync(host, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Shadow, 0);
        await SwitchAsync(host, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Live, 1);
        Assert.Equal(NhAssistantProposeOutcome.Ran, (await RunAsync(host, "tick:allowed")).Outcome);
        Assert.Null((await ListAsync(host)).Setting.LoweredBy);

        // The application's own setting lowers the mode for the next call: the live switch reads as shadow.
        autonomy.Allowed = NhAssistantWithoutApprovalSetting.ShadowOnly;
        var lowered = await ListAsync(host);
        Assert.Equal((NhAssistantWithoutApprovalSettings.ShadowOnly, TestAutonomySource.SourceName), (lowered.Setting.Mode, lowered.Setting.LoweredBy));
        var tool = Assert.Single(lowered.Tools, item => item.ToolId == WithoutApprovalToolCatalog.Tick.Id);
        Assert.Equal((NhAssistantWithoutApprovalModes.Shadow, NhAssistantWithoutApprovalModes.Live), (tool.Mode, tool.SetMode));
        var shadow = await RunAsync(host, "tick:lowered");
        Assert.Equal(NhAssistantProposeOutcome.Created, shadow.Outcome);
        Assert.Equal(NhAssistantWithoutApprovalMarks.Shadow, (await ApprovalAsync(host, shadow.ApprovalId!.Value)).WithoutApprovalMark);
        // A step beyond it is refused, naming the source that lowered the setting.
        var refused = await SwitchAsync(host, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Live, 2, maxRunsPerDay: 5);
        Assert.Equal(NhAssistantErrorCodes.WithoutApprovalSetting, CodeOf(refused));
        Assert.Equal(["field:loweredBy"], refused.GetResultItems().Where(item => item.Name.StartsWith("field:", StringComparison.Ordinal)).Select(item => item.Name).ToArray());
        Assert.Equal(TestAutonomySource.SourceName, NhAssistantResults.FieldErrorsOf(refused)["loweredBy"].Single());
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var report = (await scope.ServiceProvider.GetRequiredService<INhAssistantWithoutApprovalReport>().GetAsync(new NhAssistantWithoutApprovalReportQuery())).Data!;
            Assert.Equal((NhAssistantWithoutApprovalSettings.ShadowOnly, TestAutonomySource.SourceName), (report.Setting.Mode, report.Setting.LoweredBy));
        }

        // A source that cannot be read lets nothing run alone: off, named after the source.
        autonomy.Fails = true;
        var failing = await ListAsync(host);
        Assert.Equal((NhAssistantWithoutApprovalSettings.Off, TestAutonomySource.SourceName), (failing.Setting.Mode, failing.Setting.LoweredBy));
        var off = await RunAsync(host, "tick:unreadable");
        Assert.Equal(NhAssistantProposeOutcome.Created, off.Outcome);
        Assert.Null((await ApprovalAsync(host, off.ApprovalId!.Value)).WithoutApprovalVersion);

        // Allowed again by the application: the stored live switch runs the next call, as before.
        autonomy.Fails = false;
        autonomy.Allowed = null;
        Assert.Equal(NhAssistantProposeOutcome.Ran, (await RunAsync(host, "tick:again")).Outcome);
        Assert.Equal(["allowed", "again"], recorder.Ran.ToArray());
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_code_rule_runs_a_routine_call_alone_only_when_its_registration_allows_it(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider);
        var recorder = host.Services.GetRequiredService<WithoutApprovalToolRecorder>();
        await SwitchAsync(host, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Shadow, 0);
        var shadow = await RunAsync(host, "tick:shadow");
        await SwitchAsync(host, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Live, 1);
        var live = await RunAsync(host, "tick:live");

        // In shadow the rule's call still becomes a proposal, marked as one that would have run.
        Assert.Equal(NhAssistantProposeOutcome.Created, shadow.Outcome);
        Assert.Equal(NhAssistantWithoutApprovalMarks.Shadow, (await ApprovalAsync(host, shadow.ApprovalId!.Value)).WithoutApprovalMark);
        // Live it ran without a proposal, and the rule reads the tool's result.
        Assert.Equal(NhAssistantProposeOutcome.Ran, live.Outcome);
        Assert.Null(live.ApprovalId);
        Assert.Null(live.Code);
        Assert.Equal("live", live.Result!.Value.GetProperty("data").GetProperty("task").GetString());
        Assert.Equal(["live"], recorder.Ran.ToArray());
        var run = Assert.Single(await RunsAsync(host));
        Assert.Equal(
            (NhAssistantWithoutApprovalSources.Rule, NhAssistantWithoutApprovalOutcomes.Succeeded, 2, 1, DateOnly.FromDateTime(Start.UtcDateTime)),
            (run.Source, run.Outcome, run.SwitchVersion, run.Number, run.Day));
        Assert.Contains(host.Business.Events, evt => evt.Kind == NhAssistantAuditEventKind.AgentToolRanWithoutApproval && evt.WithoutApprovalVersion == 2);

        // Without the registration the same live switch never applies to the agent's code rules.
        await using var without = await CreateHostAsync(provider, rulesWithoutApproval: false);
        await SwitchAsync(without, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Shadow, 0);
        await SwitchAsync(without, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Live, 1);
        var proposed = await RunAsync(without, "tick:proposed");
        Assert.Equal(NhAssistantProposeOutcome.Created, proposed.Outcome);
        Assert.Null((await ApprovalAsync(without, proposed.ApprovalId!.Value)).WithoutApprovalVersion);
        Assert.Empty(without.Services.GetRequiredService<WithoutApprovalToolRecorder>().Ran);
        Assert.Empty(await RunsAsync(without));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_rule_script_write_runs_alone_after_shadow_and_a_new_live_version_makes_the_switch_read_as_shadow(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider);
        var recorder = host.Services.GetRequiredService<WithoutApprovalToolRecorder>();
        var first = await SaveScriptAsync(host, "tick", revision: 0);
        await SwitchAsync(host, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Shadow, 0);
        var shadow = await RunAsync(host, "script");
        await SwitchAsync(host, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Live, 1);
        var live = await RunAsync(host, "script");

        // In shadow the script's write became a proposal; live it ran, as a write the version opted in to.
        var shadowProposal = Assert.Single(await RunApprovalsAsync(host, shadow.RunId));
        Assert.Equal((NhAssistantApprovalStatuses.Pending, NhAssistantWithoutApprovalMarks.Shadow), (shadowProposal.Status, shadowProposal.WithoutApprovalMark));
        Assert.Empty(await RunApprovalsAsync(host, live.RunId));
        Assert.Equal(["tick"], recorder.Ran.ToArray());
        var run = Assert.Single(await RunsAsync(host));
        Assert.Equal((NhAssistantWithoutApprovalSources.RuleScript, first.ScriptHash, 1), (run.Source, run.RuleScriptHash, run.RuleScriptVersion));
        // A dry run of the live version reports the write as one that would run without approval.
        DryRunWrite(await DryRunAsync(host, 1), NhAssistantRuleScriptWouldOutcomes.RunWithoutApproval);

        // A new live version: new code earns the trust again, the switch reads as shadow.
        await SaveScriptAsync(host, "tock", revision: 1);
        var changed = Assert.Single((await ListAsync(host)).Tools, tool => tool.ToolId == WithoutApprovalToolCatalog.Tick.Id);
        Assert.Equal((NhAssistantWithoutApprovalModes.Shadow, true, NhAssistantWithoutApprovalModes.Live), (changed.Mode, changed.ScriptChanged, changed.SetMode));
        var afterChange = await RunAsync(host, "script");
        Assert.Equal(NhAssistantWithoutApprovalMarks.Shadow, Assert.Single(await RunApprovalsAsync(host, afterChange.RunId)).WithoutApprovalMark);
        DryRunWrite(await DryRunAsync(host, 2), NhAssistantRuleScriptWouldOutcomes.Propose);
        Assert.Equal(["tick"], recorder.Ran.ToArray());

        // Live again from what reads as shadow; the switch remembers the new script.
        var again = await SwitchAsync(host, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Live, 2);
        Assert.True(again.Success);
        Assert.Equal((3, false), (again.Data!.Version, again.Data.ScriptChanged));
        await RunAsync(host, "script");
        Assert.Equal(["tick", "tock"], recorder.Ran.ToArray());

        // Without the ceiling's opt-in a live switch never applies to a rule script's write.
        await using var without = await CreateHostAsync(provider, ruleScriptsWithoutApproval: false);
        await SaveScriptAsync(without, "tick", revision: 0);
        await SwitchAsync(without, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Shadow, 0);
        await SwitchAsync(without, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Live, 1);
        var proposed = await RunAsync(without, "script");
        Assert.Equal(NhAssistantApprovalStatuses.Pending, Assert.Single(await RunApprovalsAsync(without, proposed.RunId)).Status);
        Assert.Empty(without.Services.GetRequiredService<WithoutApprovalToolRecorder>().Ran);
        Assert.False((await ListAsync(without)).RuleScripts);
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_live_switch_approves_a_tool_the_application_executes_and_hands_it_over_with_the_switch_as_evidence(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider);
        await SwitchAsync(host, WithoutApprovalToolCatalog.Order.Id, NhAssistantWithoutApprovalModes.Shadow, 0);
        var live = await SwitchAsync(host, WithoutApprovalToolCatalog.Order.Id, NhAssistantWithoutApprovalModes.Live, 1);
        Assert.True(live.Success);
        Assert.True(live.Data!.ExecutedByApplication);
        Assert.True(live.Data.Applies);

        var ran = await RunAsync(host, "order:chairs");

        // The switch approved the proposal in place of a person; nothing waits for anyone.
        Assert.Equal(NhAssistantProposeOutcome.Ran, ran.Outcome);
        var approval = await ApprovalAsync(host, ran.ApprovalId!.Value);
        Assert.Equal(
            (NhAssistantApprovalStatuses.Approved, NhAssistantWithoutApprovalMarks.Approved, 2, NhAssistantProposalInvalidation.SystemActorId, NhAssistantApprovalModes.Deferred),
            (approval.Status, approval.WithoutApprovalMark, approval.WithoutApprovalVersion, approval.DecidedByActorId, approval.Mode));
        Assert.Null(approval.NextReminderAt);
        var approvedEvent = Assert.Single(host.Business.Events, evt => evt.Kind == NhAssistantAuditEventKind.AgentProposalApprovedWithoutApproval && evt.ApprovalId == approval.Id);
        Assert.Equal(2, approvedEvent.WithoutApprovalVersion);
        // AO-21: the switch's decision names the run and the object, as a person's decision does.
        Assert.Equal(((Guid?)ran.RunId, ran.Subject.Type, ran.Subject.Id), (approvedEvent.RunId, approvedEvent.SubjectType, approvedEvent.SubjectId));
        // It is queued for execution as after a person's approval, and handed over with the switch as evidence.
        Assert.Contains(approval.Id, host.Services.GetRequiredService<RecordingOperations>().Executions);
        await ExecuteAsync(host, approval.Id);
        var handOff = Assert.Single(host.Services.GetRequiredService<TestApplicationExecutions>().HandOffs);
        Assert.Equal(NhAssistantProposalInvalidation.SystemActorId, handOff.DecidedByActorId);
        var evidence = handOff.WithoutApproval!;
        Assert.Equal(
            (2, Administrator, WithoutApprovalToolCatalog.Order.ContractHash, NhAssistantWithoutApprovalSources.Rule),
            (evidence.SwitchVersion, evidence.SwitchedBy, evidence.ContractHash, evidence.Source));

        // The report closes it as always, and its run without approval with it.
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var report = await scope.ServiceProvider.GetRequiredService<INhAssistantProposalExecutionReports>().ReportExecutionAsync(
                NhAssistantExecutionReport.For(handOff, NhAssistantExecutionOutcome.Completed, "ordered"));
            Assert.True(report.Success);
        }
        Assert.Equal(NhAssistantApprovalStatuses.Executed, (await ApprovalAsync(host, approval.Id)).Status);
        var run = Assert.Single(await RunsAsync(host));
        Assert.Equal((true, approval.Id, NhAssistantWithoutApprovalOutcomes.Succeeded), (run.ExecutedByApplication, run.ApprovalId, run.Outcome));
        // Such a decision counts in no approval number.
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var aggregates = await scope.ServiceProvider.GetRequiredService<NhAssistantDecisionNumbersStore>().GetKindAggregatesAsync(
                new NhAssistantProposalKindFilter(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1), AgentId, WithoutApprovalToolCatalog.Order.Id),
                100,
                CancellationToken.None);
            Assert.Empty(aggregates.Statuses);
        }

        // Without AllowWithoutApproval on its declaration a tool the application executes keeps waiting for people.
        await using var without = await CreateHostAsync(provider, orderWithoutApproval: false);
        await SwitchAsync(without, WithoutApprovalToolCatalog.Order.Id, NhAssistantWithoutApprovalModes.Shadow, 0);
        var stays = await SwitchAsync(without, WithoutApprovalToolCatalog.Order.Id, NhAssistantWithoutApprovalModes.Live, 1);
        Assert.False(stays.Data!.Applies);
        var proposed = await RunAsync(without, "order:desks");
        Assert.Equal(NhAssistantProposeOutcome.Created, proposed.Outcome);
        var waiting = await ApprovalAsync(without, proposed.ApprovalId!.Value);
        Assert.Equal((NhAssistantApprovalStatuses.Pending, (int?)null), (waiting.Status, waiting.WithoutApprovalVersion));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task The_daily_maximum_turns_the_next_call_into_a_proposal_and_repeated_failures_return_the_switch_to_shadow(AssistantTestProvider provider)
    {
        var clock = new AssistantTestClock(Start);
        await using var host = await CreateHostAsync(provider, clock: clock, bounds: options =>
        {
            options.MaxRunsPerDay = 2;
            options.FallbackAfterFailures = 2;
            options.FallbackPeriod = TimeSpan.FromDays(1);
        });
        var recorder = host.Services.GetRequiredService<WithoutApprovalToolRecorder>();
        await SwitchAsync(host, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Shadow, 0);
        await SwitchAsync(host, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Live, 1);

        // Two runs a day; the third call becomes the proposal it would have been, saying why.
        Assert.Equal(NhAssistantProposeOutcome.Ran, (await RunAsync(host, "tick:one")).Outcome);
        Assert.Equal(NhAssistantProposeOutcome.Ran, (await RunAsync(host, "tick:two")).Outcome);
        var held = await RunAsync(host, "tick:three");
        Assert.Equal(NhAssistantProposeOutcome.Created, held.Outcome);
        var heldApproval = await ApprovalAsync(host, held.ApprovalId!.Value);
        Assert.Equal((NhAssistantApprovalStatuses.Pending, 2, NhAssistantWithoutApprovalMarks.DailyMaximum), (heldApproval.Status, heldApproval.WithoutApprovalVersion, heldApproval.WithoutApprovalMark));
        var heldEvent = Assert.Single(host.Business.Events, evt => evt.Kind == NhAssistantAuditEventKind.AgentToolWithoutApprovalHeld);
        Assert.Equal((heldApproval.Id, NhAssistantErrorCodes.WithoutApprovalDailyMaximum), (heldEvent.ApprovalId!.Value, heldEvent.ResultCode));
        Assert.Equal(((Guid?)held.RunId, held.Subject.Type, held.Subject.Id), (heldEvent.RunId, heldEvent.SubjectType, heldEvent.SubjectId));
        // A switch's run without a proposal names its run and object too (AO-21).
        var ranEvents = host.Business.Events.Where(evt => evt.Kind == NhAssistantAuditEventKind.AgentToolRanWithoutApproval).ToArray();
        Assert.Equal(2, ranEvents.Length);
        Assert.All(ranEvents, evt => Assert.Equal(("project", true, true), (evt.SubjectType, evt.SubjectId is not null, evt.RunId is not null)));
        Assert.Equal(["one", "two"], recorder.Ran.ToArray());
        var today = Assert.Single((await ListAsync(host)).Tools, tool => tool.ToolId == WithoutApprovalToolCatalog.Tick.Id);
        Assert.Equal((2, 2), (today.RunsToday, today.MaxRunsPerDayInEffect!.Value));

        // An administrator may lower the maximum with the switch, never raise it above the application's.
        Assert.Contains(
            (await SwitchAsync(host, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Live, 2, maxRunsPerDay: 3)).GetResultItems(),
            item => item.Name == "field:maxRunsPerDay");
        var lowered = await SwitchAsync(host, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Live, 2, maxRunsPerDay: 1);
        Assert.Equal((3, 1, 1), (lowered.Data!.Version, lowered.Data.MaxRunsPerDay!.Value, lowered.Data.MaxRunsPerDayInEffect!.Value));
        clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(NhAssistantProposeOutcome.Ran, (await RunAsync(host, "tick:four")).Outcome);
        Assert.Equal(NhAssistantProposeOutcome.Created, (await RunAsync(host, "tick:five")).Outcome);
        // A change of the mode alone keeps the maximum; 0 removes it.
        Assert.Equal(1, (await SwitchAsync(host, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Shadow, 3)).Data!.MaxRunsPerDay);
        Assert.Null((await SwitchAsync(host, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Live, 4, maxRunsPerDay: 0)).Data!.MaxRunsPerDay);

        // Two failed runs of the live version within the period return it to shadow, by the platform.
        clock.Advance(TimeSpan.FromDays(1));
        recorder.Fail = true;
        var failedOnce = await RunAsync(host, "tick:six");
        var failedTwice = await RunAsync(host, "tick:seven");
        Assert.Equal((NhAssistantProposeOutcome.Ran, "task-failed"), (failedOnce.Outcome, failedOnce.Code));
        Assert.Equal(NhAssistantProposeOutcome.Ran, failedTwice.Outcome);
        var fellBack = Assert.Single((await ListAsync(host)).Tools, tool => tool.ToolId == WithoutApprovalToolCatalog.Tick.Id);
        Assert.Equal(
            (NhAssistantWithoutApprovalModes.Shadow, 6, NhAssistantProposalInvalidation.SystemActorId, NhAssistantWithoutApprovalReasons.RepeatedFailures),
            (fellBack.Mode, fellBack.Version, fellBack.ChangedBy, fellBack.ReasonCode));
        var audited = Assert.Single(host.Business.Events, evt => evt.Kind == NhAssistantAuditEventKind.AgentToolWithoutApprovalFellBack);
        Assert.Equal((NhAssistantProposalInvalidation.SystemActorId, 6, NhAssistantWithoutApprovalReasons.RepeatedFailures), (audited.ActorId, audited.WithoutApprovalVersion!.Value, audited.ResultCode));
        // AO-21: the fallback names the run whose outcome tipped it and that run's object.
        Assert.Equal(((Guid?)failedTwice.RunId, failedTwice.Subject.Type, failedTwice.Subject.Id), (audited.RunId, audited.SubjectType, audited.SubjectId));
        // The administrator who put it live is told through the agent notification channels.
        var told = Assert.Single(host.Services.GetRequiredService<RecordingChannel>().Deliveries, delivery => delivery.Context.Kind == NhAssistantAgentNotificationKind.WithoutApprovalFellBack);
        Assert.Equal([Administrator], told.Recipients);
        Assert.Equal((WithoutApprovalToolCatalog.Tick.Id, 6), (told.Context.ToolId, told.Context.WithoutApprovalVersion!.Value));
        // The next call is a proposal again.
        Assert.Equal(NhAssistantProposeOutcome.Created, (await RunAsync(host, "tick:eight")).Outcome);

        // What ran on its own, for the administration.
        await using var reading = host.Services.CreateAsyncScope();
        var report = (await reading.ServiceProvider.GetRequiredService<INhAssistantWithoutApprovalReport>().GetAsync(
            new NhAssistantWithoutApprovalReportQuery { AgentId = AgentId })).Data!;
        // Newest day first: two failed runs, one run, and the two runs of the first day.
        Assert.Equal([2, 1, 2], report.Days.Select(day => day.Runs).ToArray());
        Assert.Equal(2, report.Days[0].Failed);
        Assert.Equal(5, report.Runs.Count);
        Assert.Equal(2, report.Runs.Count(item => item.Outcome == NhAssistantWithoutApprovalOutcomes.Failed));
        var fallback = Assert.Single(report.Fallbacks);
        Assert.Equal((WithoutApprovalToolCatalog.Tick.Id, 6, 5, NhAssistantWithoutApprovalReasons.RepeatedFailures), (fallback.ToolId, fallback.Version, fallback.LiveVersion, fallback.ReasonCode));
        Assert.Equal(2, report.Setting.MaxRunsPerDay);
        var invalid = await reading.ServiceProvider.GetRequiredService<INhAssistantWithoutApprovalReport>().GetAsync(
            new NhAssistantWithoutApprovalReportQuery(new DateOnly(2026, 12, 20), new DateOnly(2026, 12, 10)));
        Assert.Contains(invalid.GetResultItems(), item => item.Name == "field:from");
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task The_report_lists_the_history_of_the_switches_in_its_period_from_which_mode_to_which_by_whom(AssistantTestProvider provider)
    {
        var clock = new AssistantTestClock(Start);
        await using var host = await CreateHostAsync(provider, clock: clock, bounds: options =>
        {
            options.FallbackAfterFailures = 1;
            options.FallbackPeriod = TimeSpan.FromDays(1);
        });
        var recorder = host.Services.GetRequiredService<WithoutApprovalToolRecorder>();
        await SwitchAsync(host, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Shadow, 0);
        clock.Advance(TimeSpan.FromDays(2));
        await SwitchAsync(host, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Live, 1);
        await SwitchAsync(host, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Live, 2, maxRunsPerDay: 3);
        recorder.Fail = true;
        Assert.Equal(NhAssistantProposeOutcome.Ran, (await RunAsync(host, "tick:fails")).Outcome);
        await SwitchAsync(host, WithoutApprovalToolCatalog.Tick.Id, NhAssistantWithoutApprovalModes.Off, 4);

        // The day of the last changes: newest first, each from the mode of the version before it, also when that
        // version lies before the period.
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        await using var reading = host.Services.CreateAsyncScope();
        var reports = reading.ServiceProvider.GetRequiredService<INhAssistantWithoutApprovalReport>();
        var report = (await reports.GetAsync(new NhAssistantWithoutApprovalReportQuery(today, today) { AgentId = AgentId })).Data!;
        Assert.Equal(
            [
                (5, NhAssistantWithoutApprovalChangeKinds.Lowered, NhAssistantWithoutApprovalModes.Shadow, NhAssistantWithoutApprovalModes.Off, Administrator),
                (4, NhAssistantWithoutApprovalChangeKinds.FellBack, NhAssistantWithoutApprovalModes.Live, NhAssistantWithoutApprovalModes.Shadow, NhAssistantProposalInvalidation.SystemActorId),
                (3, NhAssistantWithoutApprovalChangeKinds.Changed, NhAssistantWithoutApprovalModes.Live, NhAssistantWithoutApprovalModes.Live, Administrator),
                (2, NhAssistantWithoutApprovalChangeKinds.WentLive, NhAssistantWithoutApprovalModes.Shadow, NhAssistantWithoutApprovalModes.Live, Administrator)
            ],
            report.Changes.Select(change => (change.Version, change.Kind, change.FromMode, change.ToMode, change.ChangedBy)).ToArray());
        Assert.Equal(NhAssistantWithoutApprovalReasons.RepeatedFailures, report.Changes[1].ReasonCode);
        Assert.Equal(((int?)3, (int?)null), (report.Changes[2].MaxRunsPerDay, report.Changes[2].PreviousMaxRunsPerDay));
        Assert.All(report.Changes, change => Assert.Equal((AgentId, WithoutApprovalToolCatalog.Tick.Id, clock.GetUtcNow()), (change.AgentId, change.ToolId, change.ChangedAt)));
        Assert.False(report.ChangesTruncated);

        // A period that holds the first version shows it raised from off; another tool's history is empty.
        var whole = (await reports.GetAsync(new NhAssistantWithoutApprovalReportQuery(today.AddDays(-2), today))).Data!;
        var first = whole.Changes[^1];
        Assert.Equal((1, NhAssistantWithoutApprovalChangeKinds.RaisedToShadow, NhAssistantWithoutApprovalModes.Off, Start), (first.Version, first.Kind, first.FromMode, first.ChangedAt));
        Assert.Equal(5, whole.Changes.Count);
        var other = (await reports.GetAsync(new NhAssistantWithoutApprovalReportQuery(today.AddDays(-2), today) { ToolId = WithoutApprovalToolCatalog.Order.Id })).Data!;
        Assert.Empty(other.Changes);
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task Runs_taken_at_once_never_exceed_the_daily_maximum(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider);
        await using (var scope = host.Services.CreateAsyncScope())
        {
            // The agent's row, which every run belongs to.
            await scope.ServiceProvider.GetRequiredService<NhAssistantAgentCatalog>().FindAsync(AgentId, false, CancellationToken.None);
        }

        var day = DateOnly.FromDateTime(Start.UtcDateTime);
        var reserved = await Task.WhenAll(Enumerable.Range(0, 12).Select(async _ =>
        {
            await using var scope = host.Services.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<NhAssistantWithoutApprovalStore>().ReserveRunAsync(
                new AssistantWithoutApprovalRun
                {
                    Id = Guid.NewGuid(),
                    AgentId = AgentId,
                    ToolId = WithoutApprovalToolCatalog.Tick.Id,
                    Day = day,
                    SwitchVersion = 1,
                    ConversationId = Guid.NewGuid(),
                    InvocationId = Guid.NewGuid(),
                    RanAt = Start
                },
                5,
                CancellationToken.None);
        }));

        Assert.Equal(5, reserved.Count(item => item));
        var numbers = (await RunsAsync(host)).Select(run => run.Number).Order().ToArray();
        Assert.Equal(new[] { 1, 2, 3, 4, 5 }, numbers);
    }

    [Theory]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task Over_http_only_an_administrator_switches_and_a_step_beyond_the_setting_answers_409(AssistantTestProvider provider)
    {
        await using var app = await AssistantWebApplication.StartAsync(
            database,
            new NhAiScriptedChatClient(),
            configure: services =>
            {
                services.AddSingleton<WithoutApprovalToolRecorder>();
                services.AddNewHeapPlatformAI(ai => ai.AddGeneratedToolCatalog<WithoutApprovalToolCatalog>());
                services.Configure<NhAssistantOptions>(options => options.WithoutApproval.Mode = NhAssistantWithoutApprovalSetting.ShadowOnly);
            },
            assistantBuilder: assistant => assistant
                .ConfigureWithoutApproval(options => options.MaxRunsPerDay = 10)
                .ConfigureAgent(AgentId, agent => agent.ServiceAccount(ServiceAccount)),
            provider: provider);
        using var user = app.CreateClient();
        using var admin = app.CreateClient(admin: true);
        var route = $"/api/assistant/admin/agents/{AgentId}/tools/{WithoutApprovalToolCatalog.Tick.Id}/without-approval";

        // A person without the administration policy can set neither the mode nor the daily maximum.
        using var forbidden = await user.PutAsync(route, ServerSentEventReader.Json(new { mode = "shadow", expectedVersion = 0, maxRunsPerDay = 1 }));
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, forbidden.StatusCode);

        using var shadow = await admin.PutAsync(route, ServerSentEventReader.Json(new { mode = "shadow", expectedVersion = 0, maxRunsPerDay = 5 }));
        using var live = await admin.PutAsync(route, ServerSentEventReader.Json(new { mode = "live", expectedVersion = 1 }));
        using var tooHigh = await admin.PutAsync(route, ServerSentEventReader.Json(new { mode = "shadow", expectedVersion = 1, maxRunsPerDay = 11 }));
        var listed = await ReadJsonAsync(await admin.GetAsync($"/api/assistant/admin/agents/{AgentId}/without-approval"));
        var versions = await ReadJsonAsync(await admin.GetAsync(route + "/versions"));

        Assert.Equal(System.Net.HttpStatusCode.OK, shadow.StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Conflict, live.StatusCode);
        var liveRefusal = await ReadJsonAsync(live);
        Assert.Equal(NhAssistantErrorCodes.WithoutApprovalSetting, liveRefusal.GetProperty("code").GetString());
        // AO-24: the refusal names the layer that lowered the setting, here the installation's configuration.
        Assert.Equal(NhAssistantWithoutApprovalLayers.Configuration, liveRefusal.GetProperty("errors").GetProperty("loweredBy")[0].GetString());
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, tooHigh.StatusCode);
        var setting = listed.GetProperty("setting");
        Assert.Equal(("shadow-only", 10, "configuration"), (setting.GetProperty("mode").GetString(), setting.GetProperty("maxRunsPerDay").GetInt32(), setting.GetProperty("loweredBy").GetString()));
        var tool = Assert.Single(listed.GetProperty("tools").EnumerateArray(), item => item.GetProperty("toolId").GetString() == WithoutApprovalToolCatalog.Tick.Id);
        Assert.Equal(
            ("shadow", "shadow", 5, 5, 0),
            (tool.GetProperty("mode").GetString(), tool.GetProperty("setMode").GetString(), tool.GetProperty("maxRunsPerDay").GetInt32(), tool.GetProperty("maxRunsPerDayInEffect").GetInt32(), tool.GetProperty("runsToday").GetInt32()));
        Assert.Equal(5, Assert.Single(versions.EnumerateArray()).GetProperty("maxRunsPerDay").GetInt32());
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.Clone();
    }

    private static void DryRunWrite(NhAssistantRuleScriptRunRecordDto record, string would)
    {
        var subject = Assert.Single(record.Subjects);
        Assert.Equal(would, Assert.Single(subject.Writes).Outcome);
    }

    private static async Task<NhAssistantRuleScriptRunRecordDto> DryRunAsync(AssistantTestHost host, int version)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var result = await scope.ServiceProvider.GetRequiredService<INhAssistantRuleScripts>().DryRunAsync(
            AgentId,
            null,
            version,
            new NhAssistantRuleScriptDryRunRequest([new NhAssistantRuleScriptSubjectDto("project", Guid.NewGuid().ToString("D"))]),
            new NhAssistantRuleScriptAuthor(Administrator));
        Assert.True(result.Success, string.Join(",", result.GetResultItems().Select(item => item.Name)));
        return result.Data!;
    }

    private static async Task<NhAssistantRuleScriptVersionDto> SaveScriptAsync(AssistantTestHost host, string task, int revision)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var saved = await scope.ServiceProvider.GetRequiredService<INhAssistantRuleScripts>().SaveAsync(
            AgentId,
            null,
            new NhAssistantRuleScriptSaveRequest(
                $$"""
                // The project makes each run's write a proposal of its own, never the same open one.
                const ticked = await tools.projects_tick_task_v1({ task: "{{task}}", project: subject.id });
                done("Ticked " + ticked.success + ".");
                """,
                [WithoutApprovalToolCatalog.Tick.Id],
                revision,
                null,
                true,
                false),
            new NhAssistantRuleScriptAuthor(Administrator));
        Assert.True(saved.Success, string.Join(",", saved.GetResultItems().Select(item => item.Name)));
        return saved.Data!;
    }

    private static async Task<TaskResult<NhAssistantWithoutApprovalSwitchDto>> SwitchAsync(
        AssistantTestHost host,
        string toolId,
        string mode,
        int expectedVersion,
        int? maxRunsPerDay = null)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INhAssistantWithoutApprovalSwitches>().SetAsync(
            AgentId,
            toolId,
            new NhAssistantWithoutApprovalRequest(mode, expectedVersion) { MaxRunsPerDay = maxRunsPerDay },
            Administrator);
    }

    private static async Task<NhAssistantWithoutApprovalListDto> ListAsync(AssistantTestHost host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return (await scope.ServiceProvider.GetRequiredService<INhAssistantWithoutApprovalSwitches>().GetAsync(AgentId))!;
    }

    private static async Task<AssistantApproval> ApprovalAsync(AssistantTestHost host, Guid approvalId)
    {
        return (await host.Services.GetRequiredService<INhAssistantStore>().FindApprovalAsync(approvalId, CancellationToken.None))!;
    }

    private static async Task<IReadOnlyList<AssistantApproval>> RunApprovalsAsync(AssistantTestHost host, Guid runId)
    {
        return await host.Services.GetRequiredService<NhAssistantRunStore>().GetRunApprovalsAsync(runId, CancellationToken.None);
    }

    private static async Task<IReadOnlyList<AssistantWithoutApprovalRun>> RunsAsync(AssistantTestHost host)
    {
        await using var context = host.Services.GetRequiredService<NhAssistantDbContextFactory>().CreateDbContext();
        return await context.WithoutApprovalRuns.AsNoTracking().OrderBy(run => run.RanAt).ThenBy(run => run.Number).ToListAsync();
    }

    private static async Task ExecuteAsync(AssistantTestHost host, Guid approvalId)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var context = Substitute.For<INhBackgroundOperationContext>();
        context.OperationId.Returns(Guid.NewGuid());
        context.AttemptNumber.Returns(1);
        var result = await scope.ServiceProvider.GetRequiredService<NhAssistantProposalExecution>().ExecuteAsync(approvalId, context, fenced: false, CancellationToken.None);
        Assert.True(result.Success);
    }

    private static string? CodeOf(TaskResult result)
    {
        return result.GetResultItems().Select(item => item.Name).FirstOrDefault(name => name?.StartsWith("assistant-", StringComparison.Ordinal) == true);
    }

    /// <summary>
    /// A rule run of the agent in its live thread of a new project, with one input the rules read; returns
    /// what became of the rule's proposal, when the code rule made one.
    /// </summary>
    private static async Task<RuleRun> RunAsync(AssistantTestHost host, string input)
    {
        var log = host.Services.GetRequiredService<WithoutApprovalRuleLog>();
        var before = log.Proposals.Count;
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var subject = new NhAiSubjectRef("project", Guid.NewGuid().ToString());
        var info = (await services.GetRequiredService<NhAssistantSubjectAccessService>().DescribeAsync(subject, CancellationToken.None))!;
        var agent = (await services.GetRequiredService<NhAssistantAgentCatalog>().FindAsync(AgentId, false, CancellationToken.None))!;
        var thread = (await services.GetRequiredService<NhAssistantThreadService>().GetOrCreateAsync(agent, info, CancellationToken.None)).Data!;
        var run = new AssistantRun
        {
            Id = Guid.NewGuid(),
            ConversationId = thread.ConversationId,
            TriggerId = "project-created",
            AccountableOwnerId = thread.AccountableOwnerId,
            Status = NhAssistantRunStatuses.Queued,
            AgentVersion = agent.Definition.Version,
            CreatedAt = DateTimeOffset.UtcNow,
            ConcurrencyStamp = Guid.NewGuid()
        };
        await services.GetRequiredService<NhAssistantRunStore>().AddRunAsync(run, CancellationToken.None);
        var options = services.GetRequiredService<NhAssistantRegistrationState>().AgentRuns[AgentId];
        var agentTurn = new NhAssistantAgentTurnContext(thread, info, options, run.Id, run.TriggerId, null, thread.AccountableOwnerId, IsRequestTurn: false);
        var turn = await services.GetRequiredService<INhAssistantTurnRunner>().RunAgentTurnAsync(
            new NhAssistantAgentTurnRequest(agentTurn, [new NhAssistantAgentTurnInput(Guid.NewGuid(), null, run.TriggerId, input)]),
            CancellationToken.None);
        Assert.Equal(NhAssistantTurnStatuses.Completed, turn.Outcome);
        var proposal = log.Proposals.Count > before ? log.Proposals.Last() : null;
        return new RuleRun(run.Id, proposal?.Outcome, proposal?.ApprovalId, proposal?.Code, proposal?.Result) { ConversationId = thread.ConversationId, Subject = subject };
    }

    private sealed record RuleRun(Guid RunId, NhAssistantProposeOutcome? Outcome, Guid? ApprovalId, string? Code, JsonElement? Result)
    {
        public Guid ConversationId { get; init; }

        public NhAiSubjectRef Subject { get; init; } = NhAiSystemSubjects.Global;
    }

    private async Task<AssistantTestHost> CreateHostAsync(
        AssistantTestProvider provider,
        AssistantTestClock? clock = null,
        IConfiguration? configuration = null,
        Action<NhAssistantWithoutApprovalOptions>? bounds = null,
        bool rulesWithoutApproval = true,
        bool ruleScriptsWithoutApproval = true,
        bool orderWithoutApproval = true,
        Action<NhAssistantBuilder>? configureAssistant = null)
    {
        return await AssistantTestHost.CreateAsync(
            database,
            provider,
            new NhAiScriptedChatClient(),
            configure: services =>
            {
                services.AddSingleton<TimeProvider>(clock ?? new AssistantTestClock(Start));
                services.AddSingleton(new TestSubjects());
                services.AddSingleton<WithoutApprovalToolRecorder>();
                services.AddSingleton<WithoutApprovalRuleLog>();
                services.AddSingleton<RecordingOperations>();
                services.AddSingleton(provider => provider.GetRequiredService<RecordingOperations>().Service);
                services.AddSingleton<RecordingChannel>();
                services.AddSingleton<TestApplicationExecutions>();
                services.AddSingleton<TestAutonomy>();
                services.Replace(ServiceDescriptor.Singleton<INhAiPrincipalFactory, TestPrincipalFactory>());
                services.AddNewHeapPlatformAI(ai => ai.AddGeneratedToolCatalog<WithoutApprovalToolCatalog>());
                services.AddNewHeapPlatformAIScripting();
                if (configuration is not null)
                {
                    // The installation's configuration, which can only lower what code allows.
                    services.Configure<NhAssistantOptions>(configuration.GetSection(NhAssistantOptions.SectionName));
                }
            },
            assistantBuilder: assistant =>
            {
                assistant
                    .AddSubjectType<TestSubjectResolver>()
                    .AddAgentNotificationChannel<RecordingChannelAdapter>()
                    .AddApprovalPolicy("task-review", policy => policy
                        .Mode(NhAiApprovalMode.Deferred)
                        .Lifetime(TimeSpan.FromDays(3))
                        .Approvers(NhAiApprovers.SubjectRole(NhAiSubjectRole.Approver)))
                    .ConfigureAgent(AgentId, agent => agent
                        .ServiceAccount(ServiceAccount)
                        .ActWithAccountableRights()
                        .UseApprovalPolicy("task-review")
                        .UseRuleHandler<WithoutApprovalRules>()
                        .AllowRulesWithoutApproval(rulesWithoutApproval))
                    .UseRuleScriptsAsData(scripts => scripts.ForAgent(AgentId, ceiling => ceiling
                        .AllowWrites(WithoutApprovalToolCatalog.Tick.Id)
                        .AllowWithoutApproval(ruleScriptsWithoutApproval)))
                    .ExecuteInApplication(
                        WithoutApprovalToolCatalog.Order.Id,
                        TimeSpan.FromHours(4),
                        execution => execution.AllowWithoutApproval(orderWithoutApproval))
                    .UseProposalExecutor<TestApplicationExecutor>();
                if (bounds is not null)
                {
                    assistant.ConfigureWithoutApproval(bounds);
                }
                configureAssistant?.Invoke(assistant);
            });
    }
}

/// <summary>
/// The application's own setting of running without approval in the tests (AO-24): what an administrator chose
/// in the application, or a store that cannot be read.
/// </summary>
public sealed class TestAutonomy
{
    public NhAssistantWithoutApprovalSetting? Allowed { get; set; }

    public bool Fails { get; set; }
}

/// <summary>
/// A source of the application's data that lowers the setting of running without approval (AO-24).
/// </summary>
public sealed class TestAutonomySource(TestAutonomy autonomy) : INhAssistantWithoutApprovalModeSource
{
    public const string SourceName = "test-autonomy";

    public string Name => SourceName;

    public ValueTask<NhAssistantWithoutApprovalSetting?> ReadAsync(CancellationToken cancellationToken)
    {
        if (autonomy.Fails)
        {
            throw new InvalidOperationException("The application's setting could not be read.");
        }

        return ValueTask.FromResult(autonomy.Allowed);
    }
}

/// <summary>A source with a fixed name, for the checks of a source's name.</summary>
public sealed class FixedModeSource(string name) : INhAssistantWithoutApprovalModeSource
{
    public string Name => name;

    public ValueTask<NhAssistantWithoutApprovalSetting?> ReadAsync(CancellationToken cancellationToken)
    {
        return ValueTask.FromResult<NhAssistantWithoutApprovalSetting?>(null);
    }
}

/// <summary>
/// What the code rule of the tests proposed.
/// </summary>
public sealed class WithoutApprovalRuleLog
{
    public ConcurrentQueue<NhAssistantRuleProposal> Proposals { get; } = new();
}

/// <summary>
/// The code rule of the tests: <c>tick:&lt;task&gt;</c> proposes to tick off a task, <c>order:&lt;task&gt;</c>
/// to order for it, anything else proposes nothing.
/// </summary>
public sealed class WithoutApprovalRules(WithoutApprovalRuleLog log) : INhAssistantAgentRuleHandler
{
    public async Task<NhAssistantRuleResult> RunAsync(NhAssistantRuleContext context, CancellationToken cancellationToken)
    {
        var parts = context.Inputs[^1].Text.Split(':', 2);
        var toolId = parts[0] switch
        {
            "tick" => WithoutApprovalToolCatalog.Tick.Id,
            "order" => WithoutApprovalToolCatalog.Order.Id,
            _ => null
        };
        if (toolId is null)
        {
            return NhAssistantRuleResult.Done("Nothing to propose.");
        }

        var proposed = await context.ProposeAsync(toolId, new { task = parts[1] }, cancellationToken: cancellationToken);
        log.Proposals.Enqueue(proposed);
        return NhAssistantRuleResult.Done("The proposal is " + proposed.Outcome + ".");
    }
}

/// <summary>
/// Records which task the tick tool ticked off, and fails it on request.
/// </summary>
public sealed class WithoutApprovalToolRecorder
{
    public ConcurrentQueue<string> Ran { get; } = new();

    /// <summary>Whether the tool fails, as a broken dependency would.</summary>
    public bool Fail { get; set; }
}

/// <summary>
/// Two reversible task tools that need approval and allow running without it: ticking off a task, which
/// the platform runs, and ordering for one, which the application executes; and a read.
/// </summary>
public sealed class WithoutApprovalToolCatalog : INhAiToolCatalog
{
    public static readonly NhAiToolDescriptor Tick = Descriptor("projects.tick-task", NhAiToolEffect.IdempotentMutation, 'k');

    public static readonly NhAiToolDescriptor Order = Descriptor("projects.order-task", NhAiToolEffect.Mutation, 'm');

    public NhAiToolCatalogGovernance Governance => NhAiToolCatalogGovernance.SharedInvoker;

    public IReadOnlyList<NhAiToolDescriptor> Descriptors { get; } = [Tick, Order];

    public NhAiToolCatalogManifest Manifest { get; } = new(
        "project-ticks",
        1,
        new string('n', 64),
        [
            new NhAiToolManifestEntry(Tick.Id, 1, Tick.SchemaHash, Tick.ContractHash) { ExportName = Tick.ExportName },
            new NhAiToolManifestEntry(Order.Id, 1, Order.SchemaHash, Order.ContractHash) { ExportName = Order.ExportName }
        ]);

    public IReadOnlyList<AIFunction> CreateFunctions(IServiceProvider services)
    {
        var invoker = services.GetRequiredService<INhAiToolInvoker>();
        var recorder = services.GetRequiredService<WithoutApprovalToolRecorder>();
        return Descriptors
            .Select(descriptor =>
            {
                Func<JsonElement, CancellationToken, Task<TaskResult<JsonElement?>>> invoke =
                    (input, cancellationToken) => invoker.InvokeAsync(
                        descriptor,
                        input,
                        (_, _) =>
                        {
                            if (recorder.Fail)
                            {
                                return Task.FromResult(TaskResult<JsonElement?>.Failed("task-failed", "The task service is down."));
                            }

                            var task = input.GetProperty("task").GetString()!;
                            recorder.Ran.Enqueue(task);
                            return Task.FromResult(TaskResult<JsonElement?>.Succeeded(JsonSerializer.SerializeToElement(new { task, done = true })));
                        },
                        cancellationToken);
                return NhAiGovernedAIFunction.Create(
                    descriptor,
                    AIFunctionFactory.Create(invoke, new AIFunctionFactoryOptions
                    {
                        Name = descriptor.ExportName,
                        Description = descriptor.Description,
                        ExcludeResultSchema = true,
                        MarshalResult = NhAiToolResult.CreateMarshaller<JsonElement?>()
                    }),
                    services);
            })
            .ToArray();
    }

    private static NhAiToolDescriptor Descriptor(string id, NhAiToolEffect effect, char hash)
    {
        return new NhAiToolDescriptor(
            id,
            1,
            "Test tool " + id + ".",
            typeof(JsonElement),
            typeof(JsonElement),
            effect,
            NhAiToolExposure.Local | NhAiToolExposure.Agent,
            true,
            [TestProjectToolCatalog.ManagePolicy])
        {
            ExportName = id.Replace('.', '_').Replace('-', '_') + "_v1",
            CatalogId = "project-ticks",
            ContractHash = new string(hash, 64),
            SchemaHash = new string(hash, 64),
            Approval = NhAiApprovalRequirement.Required,
            Idempotency = NhAiIdempotencySupport.Required,
            AllowWithoutApproval = true
        };
    }
}
