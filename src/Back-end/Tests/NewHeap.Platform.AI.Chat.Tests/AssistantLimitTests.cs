using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NewHeap.Platform.AI.AspNet;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Runs;
using NewHeap.Platform.AI.Chat.Tests.Infrastructure;
using NewHeap.Platform.AI.Scripting;
using NewHeap.Platform.AI.Test;
using NewHeap.Platform.AspNet.Common.Services.BackgroundOperations;
using NewHeap.Platform.Common.Models;
using NSubstitute;
using Xunit;

namespace NewHeap.Platform.AI.Chat.Tests;

/// <summary>
/// The limits of agent work in effect on a host with a database (AO-6): a host whose limits are raised to
/// the hard maxima keeps a rule script, a trigger payload and a run result of the hard maximum on both
/// providers, because the columns are as wide as the hard maxima, and runs a dry run on more subjects; at
/// today's limits the same script and subjects are refused before anything is stored.
/// </summary>
public sealed class AssistantLimitTests(AssistantDatabaseFixture database) : IClassFixture<AssistantDatabaseFixture>
{
    private const string AgentId = "project-assistant";
    private const string Administrator = "admin-1";

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_host_with_raised_limits_keeps_a_rule_script_a_payload_and_a_run_result_of_the_hard_maximum(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider, raised: true);
        var script = Script(NhAssistantLimitOptions.HardMaxScriptLength);

        var saved = await SaveAsync(host, script);
        Assert.True(saved.Success, string.Join(",", saved.GetResultItems().Select(item => item.Name)));
        var ruleScript = await GetAsync(host);
        var dryRun = await DryRunAsync(host, NhAssistantLimitOptions.HardMaxDryRunSubjects);
        var (thread, input, run) = await StoreInputAndRunAsync(
            host,
            "{\"notes\":\"" + new string('n', NhAssistantLimitOptions.HardMaxInputPayloadCharacters - 12) + "\"}",
            new string('r', NhAssistantLimitOptions.HardMaxRunResultCharacters));

        Assert.Equal(NhAssistantLimitOptions.HardMaxScriptLength, Assert.Single(ruleScript!.Versions).Script.Length);
        Assert.Equal(NhAssistantLimitOptions.HardMaxScriptLength, ruleScript.Limits!.MaxScriptLength);
        Assert.Equal(NhAssistantLimitOptions.HardMaxRuleScriptWritesPerRun, ruleScript.Limits.MaxRuleScriptWritesPerRun);
        Assert.True(dryRun.Success, string.Join(",", dryRun.GetResultItems().Select(item => item.Name)));
        Assert.Equal(NhAssistantLimitOptions.HardMaxDryRunSubjects, dryRun.Data!.SubjectCount);
        Assert.Equal(NhAssistantLimitOptions.HardMaxInputPayloadCharacters, input.PayloadJson!.Length);
        Assert.Equal(thread.ConversationId, input.ConversationId);
        Assert.Equal((NhAssistantLimitOptions.HardMaxRunResultCharacters, false), (run.Result!.Length, run.ResultTruncated));
    }

    [Fact]
    public async Task At_todays_limits_a_longer_rule_script_and_more_dry_run_subjects_are_refused()
    {
        await using var host = await CreateHostAsync(AssistantTestProvider.PostgreSql, raised: false);

        var tooLong = await SaveAsync(host, Script(NhAssistantLimitOptions.DefaultMaxScriptLength + 1));
        var saved = await SaveAsync(host, Script(NhAssistantLimitOptions.DefaultMaxScriptLength));
        var tooMany = await DryRunAsync(host, NhAssistantLimitOptions.DefaultMaxDryRunSubjects + 1);
        var ruleScript = await GetAsync(host);

        Assert.False(tooLong.Success);
        Assert.Contains(tooLong.GetResultItems(), item => item.Name == "field:script" && item.ErrorMessages.Any(message => message.ToString() == "too-long"));
        Assert.True(saved.Success, string.Join(",", saved.GetResultItems().Select(item => item.Name)));
        Assert.Equal(NhAssistantRuleScriptCodes.SubjectsInvalid, tooMany.GetResultItems().Select(item => item.Name).First(name => name?.StartsWith("assistant-", StringComparison.Ordinal) == true));
        Assert.Equal(NhAssistantLimitsInEffectDto.Of(NhAssistantLimitValues.Defaults), ruleScript!.Limits);
        // The ceiling's writes per run are cut to today's limit.
        Assert.Equal(NhAssistantLimitOptions.DefaultMaxRuleScriptWritesPerRun, ruleScript.Ceiling.MaxWritesPerRun);
    }

    /// <summary>
    /// A valid rule script of exactly <paramref name="length"/> characters: a comment and the end of the run.
    /// </summary>
    private static string Script(int length)
    {
        const string end = "\ndone(\"ok\");";
        return "// " + new string('x', length - 3 - end.Length) + end;
    }

    private static async Task<TaskResult<NhAssistantRuleScriptVersionDto>> SaveAsync(AssistantTestHost host, string script)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var ruleScripts = scope.ServiceProvider.GetRequiredService<INhAssistantRuleScripts>();
        var current = await ruleScripts.GetAsync(AgentId, null);
        return await ruleScripts.SaveAsync(
            AgentId,
            null,
            new NhAssistantRuleScriptSaveRequest(script, [], current?.Revision ?? 0, null, Live: false),
            new NhAssistantRuleScriptAuthor(Administrator));
    }

    private static async Task<NhAssistantRuleScriptDto?> GetAsync(AssistantTestHost host)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INhAssistantRuleScripts>().GetAsync(AgentId, null);
    }

    private static async Task<TaskResult<NhAssistantRuleScriptRunRecordDto>> DryRunAsync(AssistantTestHost host, int subjects)
    {
        await using var scope = host.Services.CreateAsyncScope();
        // Subjects of a type the application does not know: each is recorded as not found, so the dry run
        // stays quick.
        var request = new NhAssistantRuleScriptDryRunRequest(Enumerable.Range(1, subjects)
            .Select(index => new NhAssistantRuleScriptSubjectDto("unknown-type", "subject-" + index))
            .ToArray());
        return await scope.ServiceProvider.GetRequiredService<INhAssistantRuleScripts>().DryRunAsync(
            AgentId,
            null,
            1,
            request,
            new NhAssistantRuleScriptAuthor(Administrator));
    }

    private static async Task<(AssistantThread Thread, AssistantQueuedInput Input, AssistantRun Run)> StoreInputAndRunAsync(
        AssistantTestHost host,
        string payloadJson,
        string result)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var services = scope.ServiceProvider;
        var info = (await services.GetRequiredService<NhAssistantSubjectAccessService>()
            .DescribeAsync(new NhAiSubjectRef("task", Guid.NewGuid().ToString("D")), CancellationToken.None))!;
        var agent = (await services.GetRequiredService<NhAssistantAgentCatalog>().FindAsync(AgentId, includeDisabled: true, CancellationToken.None))!;
        var thread = (await services.GetRequiredService<NhAssistantThreadService>().GetOrCreateAsync(agent, info, CancellationToken.None)).Data!;
        var runs = services.GetRequiredService<NhAssistantRunStore>();
        var input = new AssistantQueuedInput
        {
            Id = Guid.NewGuid(),
            ConversationId = thread.ConversationId,
            Kind = NhAssistantQueuedInputKinds.Event,
            TriggerId = "round",
            Text = "A large event.",
            PayloadJson = payloadJson,
            CreatedAt = DateTimeOffset.UtcNow
        };
        await runs.AddQueuedInputAsync(input, CancellationToken.None);
        var run = new AssistantRun
        {
            Id = Guid.NewGuid(),
            ConversationId = thread.ConversationId,
            TriggerId = "round",
            AccountableOwnerId = thread.AccountableOwnerId,
            Status = NhAssistantRunStatuses.Queued,
            AgentVersion = agent.Definition.Version,
            CreatedAt = DateTimeOffset.UtcNow,
            ConcurrencyStamp = Guid.NewGuid()
        };
        await runs.AddRunAsync(run, CancellationToken.None);
        await runs.SetRunResultAsync(run.Id, result, false, null, CancellationToken.None);

        var storedInput = (await runs.FindInputWithThreadAsync(input.Id, CancellationToken.None))!.Value.Input;
        var storedRun = (await runs.FindRunAsync(run.Id, CancellationToken.None))!;
        return (thread, storedInput, storedRun);
    }

    private async Task<AssistantTestHost> CreateHostAsync(AssistantTestProvider provider, bool raised)
    {
        return await AssistantTestHost.CreateAsync(
            database,
            provider,
            new NhAiScriptedChatClient(),
            configure: services =>
            {
                services.AddSingleton<AlertTestSubjects>();
                services.AddSingleton<AlertRuleScript>();
                services.AddSingleton<TestRiskToolRecorder>();
                services.AddSingleton(Substitute.For<INhBackgroundOperationService>());
                services.Replace(ServiceDescriptor.Singleton<INhAiPrincipalFactory, AlertPrincipalFactory>());
                services.AddNewHeapPlatformAI(ai => ai.AddGeneratedToolCatalog<TestRiskToolCatalog>());
                // The rule scripts of a raised host may be as long as the platform allows.
                services.AddNewHeapPlatformAIScripting(scripting => scripting.ConfigureRuleScripts(limits =>
                    limits.MaxScriptLength = raised ? NhAssistantLimitOptions.HardMaxScriptLength : NhAssistantLimitOptions.DefaultMaxScriptLength));
            },
            assistantBuilder: assistant =>
            {
                assistant
                    .AddSubjectType<AlertTestSubjectResolver>()
                    .ConfigureAgent(AgentId, agent => agent
                        .WorksOnAllObjects()
                        .Grant("projects.*")
                        .ServiceAccount("service-1")
                        .UseRuleHandler<AlertTestRules>())
                    .UseRuleScriptsAsData(scripts => scripts
                        .ForAgent(AgentId, ceiling => ceiling
                            .AllowWrites(TestRiskToolCatalog.TagRisk.Id)
                            .MaxWritesPerRun(raised ? NhAssistantLimitOptions.HardMaxRuleScriptWritesPerRun : NhAssistantLimitOptions.DefaultMaxRuleScriptWritesPerRun)));
                if (raised)
                {
                    assistant.ConfigureLimits(limits =>
                    {
                        limits.MaxToolSteps = NhAssistantLimitOptions.HardMaxToolSteps;
                        limits.MaxScriptLength = NhAssistantLimitOptions.HardMaxScriptLength;
                        limits.MaxRuleScriptWritesPerRun = NhAssistantLimitOptions.HardMaxRuleScriptWritesPerRun;
                        limits.MaxDryRunSubjects = NhAssistantLimitOptions.HardMaxDryRunSubjects;
                        limits.MaxShadowRunsKept = NhAssistantLimitOptions.HardMaxShadowRunsKept;
                        limits.MaxInputPayloadCharacters = NhAssistantLimitOptions.HardMaxInputPayloadCharacters;
                        limits.MaxStoredJsonCharacters = NhAssistantLimitOptions.HardMaxStoredJsonCharacters;
                        limits.MaxRunResultCharacters = NhAssistantLimitOptions.HardMaxRunResultCharacters;
                    });
                }
            });
    }
}
