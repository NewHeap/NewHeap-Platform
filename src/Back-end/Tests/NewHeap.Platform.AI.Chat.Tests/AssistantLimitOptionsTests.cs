using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.RuleScripts;
using NewHeap.Platform.AI.Chat.Runs;
using NewHeap.Platform.AI.Chat.Runtime;
using NewHeap.Platform.AI.Chat.Tests.Infrastructure;
using Xunit;

namespace NewHeap.Platform.AI.Chat.Tests;

/// <summary>
/// The limits of agent work at one place (AO-6) without a database: today's values without
/// <c>ConfigureLimits</c>, a value set in code outside its range stops the host with a message that names
/// the limit, configuration chooses within the ceiling of code and counts as its nearest bound outside it, a
/// script always fits the stored arguments when every character is escaped, and what code declared
/// elsewhere must fit the ceiling when the host starts. A configured value that does not take effect as it
/// reads is logged with its key and the value in effect, and the limits in effect carry their floor (AO-14).
/// </summary>
public sealed class AssistantLimitOptionsTests
{
    [Fact]
    public void Without_ConfigureLimits_every_limit_is_todays_value()
    {
        using var provider = Services(configure: null).BuildServiceProvider();

        var limits = provider.GetRequiredService<NhAssistantLimitResolver>().Current;

        Assert.Equal(NhAssistantLimitValues.Defaults, limits);
        Assert.Equal(
            (64, 10_000, 16, 20, 20, 4_000, 65_536, 20_000),
            (limits.MaxToolSteps, limits.MaxScriptLength, limits.MaxRuleScriptWritesPerRun, limits.MaxDryRunSubjects,
                limits.MaxShadowRunsKept, limits.MaxInputPayloadCharacters, limits.MaxStoredJsonCharacters, limits.MaxRunResultCharacters));
        // The former constants are today's values.
        Assert.Equal(NhAssistantToolStepLimits.MaxSteps, limits.MaxToolSteps);
        Assert.Equal(NhAssistantRuleScriptLimits.MaxScriptLength, limits.MaxScriptLength);
        Assert.Equal(NhAssistantRuleScriptLimits.MaxWritesPerRun, limits.MaxRuleScriptWritesPerRun);
        Assert.Equal(NhAssistantRuleScriptLimits.MaxDryRunSubjects, limits.MaxDryRunSubjects);
        Assert.Equal(NhAssistantRuleScriptLimits.MaxShadowRunsKept, limits.MaxShadowRunsKept);
        Assert.Equal(NhAssistantLimits.MaxInputPayloadCharacters, limits.MaxInputPayloadCharacters);
        Assert.Equal(NhAssistantLimits.MaxStoredJsonCharacters, limits.MaxStoredJsonCharacters);
        Assert.Equal(NhAssistantLimits.MaxRunResultCharacters, limits.MaxRunResultCharacters);
    }

    [Fact]
    public void ConfigureLimits_raises_the_limits_up_to_the_hard_maxima()
    {
        using var provider = Services(Raised).BuildServiceProvider();

        var limits = provider.GetRequiredService<NhAssistantLimitResolver>().Current;

        Assert.Equal(
            NhAssistantLimitValues.Resolve(Ceiling(), null),
            limits);
        Assert.Equal(
            (NhAssistantLimitOptions.HardMaxToolSteps, NhAssistantLimitOptions.HardMaxScriptLength, NhAssistantLimitOptions.HardMaxRuleScriptWritesPerRun,
                NhAssistantLimitOptions.HardMaxDryRunSubjects, NhAssistantLimitOptions.HardMaxShadowRunsKept, NhAssistantLimitOptions.HardMaxInputPayloadCharacters,
                NhAssistantLimitOptions.HardMaxStoredJsonCharacters, NhAssistantLimitOptions.HardMaxRunResultCharacters),
            (limits.MaxToolSteps, limits.MaxScriptLength, limits.MaxRuleScriptWritesPerRun, limits.MaxDryRunSubjects,
                limits.MaxShadowRunsKept, limits.MaxInputPayloadCharacters, limits.MaxStoredJsonCharacters, limits.MaxRunResultCharacters));
    }

    [Theory]
    [InlineData(nameof(NhAssistantLimitOptions.MaxToolSteps), NhAssistantLimitOptions.HardMaxToolSteps + 1)]
    [InlineData(nameof(NhAssistantLimitOptions.MaxScriptLength), NhAssistantLimitOptions.HardMaxScriptLength + 1)]
    [InlineData(nameof(NhAssistantLimitOptions.MaxRuleScriptWritesPerRun), NhAssistantLimitOptions.HardMaxRuleScriptWritesPerRun + 1)]
    [InlineData(nameof(NhAssistantLimitOptions.MaxDryRunSubjects), NhAssistantLimitOptions.HardMaxDryRunSubjects + 1)]
    [InlineData(nameof(NhAssistantLimitOptions.MaxShadowRunsKept), NhAssistantLimitOptions.HardMaxShadowRunsKept + 1)]
    [InlineData(nameof(NhAssistantLimitOptions.MaxInputPayloadCharacters), NhAssistantLimitOptions.HardMaxInputPayloadCharacters + 1)]
    [InlineData(nameof(NhAssistantLimitOptions.MaxStoredJsonCharacters), NhAssistantLimitOptions.HardMaxStoredJsonCharacters + 1)]
    [InlineData(nameof(NhAssistantLimitOptions.MaxRunResultCharacters), NhAssistantLimitOptions.HardMaxRunResultCharacters + 1)]
    [InlineData(nameof(NhAssistantLimitOptions.MaxScriptLength), NhAssistantLimitOptions.DefaultMaxScriptLength - 1)]
    [InlineData(nameof(NhAssistantLimitOptions.MaxDryRunSubjects), 0)]
    public void A_value_set_in_code_outside_its_range_stops_the_host_with_a_message_that_names_it(string limit, int value)
    {
        var stopped = Assert.Throws<InvalidOperationException>(() => Services(limits =>
        {
            // A raised stored maximum keeps the script rule out of the way of the limit under test.
            limits.MaxStoredJsonCharacters = NhAssistantLimitOptions.HardMaxStoredJsonCharacters;
            typeof(NhAssistantLimitOptions).GetProperty(limit)!.SetValue(limits, value);
        }));

        Assert.StartsWith("ConfigureLimits: " + limit + " is from ", stopped.Message, StringComparison.Ordinal);
        Assert.Contains("HardMax" + limit[3..], stopped.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_longer_script_needs_stored_arguments_that_hold_it_with_every_character_escaped()
    {
        var stopped = Assert.Throws<InvalidOperationException>(() => Services(limits => limits.MaxScriptLength = 20_000));
        using var fits = Services(limits =>
        {
            limits.MaxScriptLength = 20_000;
            limits.MaxStoredJsonCharacters = NhAssistantLimitOptions.StoredArgumentsFor(20_000);
        }).BuildServiceProvider();

        Assert.Contains("MaxStoredJsonCharacters must hold a script", stopped.Message, StringComparison.Ordinal);
        Assert.Contains("120,013", stopped.Message, StringComparison.Ordinal);
        Assert.Equal(20_000, fits.GetRequiredService<NhAssistantLimitResolver>().Current.MaxScriptLength);
        // The hard maxima fit each other: a script of the longest length escaped fits the largest arguments.
        Assert.True(NhAssistantLimitOptions.StoredArgumentsFor(NhAssistantLimitOptions.HardMaxScriptLength) <= NhAssistantLimitOptions.HardMaxStoredJsonCharacters);
        // The longest script, every character escaped, is that long in the stored arguments.
        var escaped = JsonSerializer.Serialize(new Dictionary<string, string> { ["script"] = new('\u0001', 20_000) });
        Assert.Equal(NhAssistantLimitOptions.StoredArgumentsFor(20_000), escaped.Length);
    }

    [Fact]
    public void Configuration_chooses_within_the_ceiling_of_code_and_counts_outside_it_as_the_nearest_bound()
    {
        using var provider = Services(Raised, new Dictionary<string, string?>
        {
            // Within the ceiling: taken.
            ["NewHeap:AI:Assistant:Limits:MaxInputPayloadCharacters"] = "16000",
            // Above the ceiling of code: the ceiling.
            ["NewHeap:AI:Assistant:Limits:MaxDryRunSubjects"] = "500",
            // Below today's value: today's value.
            ["NewHeap:AI:Assistant:Limits:MaxShadowRunsKept"] = "1",
            // A stored maximum that a script of the configured length would not fit: the script is cut to it.
            ["NewHeap:AI:Assistant:Limits:MaxStoredJsonCharacters"] = "100000",
            ["NewHeap:AI:Assistant:Limits:MaxScriptLength"] = "30000"
        }).BuildServiceProvider();

        var limits = provider.GetRequiredService<NhAssistantLimitResolver>().Current;

        Assert.Equal(16_000, limits.MaxInputPayloadCharacters);
        Assert.Equal(NhAssistantLimitOptions.HardMaxDryRunSubjects, limits.MaxDryRunSubjects);
        Assert.Equal(NhAssistantLimitOptions.DefaultMaxShadowRunsKept, limits.MaxShadowRunsKept);
        Assert.Equal(100_000, limits.MaxStoredJsonCharacters);
        Assert.Equal((100_000 - 13) / 6, limits.MaxScriptLength);
        // What configuration does not name keeps the ceiling of code.
        Assert.Equal(NhAssistantLimitOptions.HardMaxRunResultCharacters, limits.MaxRunResultCharacters);
    }

    [Fact]
    public void Without_ConfigureLimits_configuration_cannot_raise_a_limit()
    {
        using var provider = Services(configure: null, new Dictionary<string, string?>
        {
            ["NewHeap:AI:Assistant:Limits:MaxInputPayloadCharacters"] = "16000",
            ["NewHeap:AI:Assistant:Limits:MaxScriptLength"] = "20000"
        }).BuildServiceProvider();

        Assert.Equal(NhAssistantLimitValues.Defaults, provider.GetRequiredService<NhAssistantLimitResolver>().Current);
    }

    [Fact]
    public void A_configured_value_that_does_not_take_effect_is_logged_with_its_key_its_value_and_the_value_in_effect()
    {
        using var provider = Services(Raised, new Dictionary<string, string?>
        {
            // Within the ceiling: no warning.
            ["NewHeap:AI:Assistant:Limits:MaxInputPayloadCharacters"] = "16000",
            // Below today's value, the floor.
            ["NewHeap:AI:Assistant:Limits:MaxShadowRunsKept"] = "5",
            // Above the ceiling of code.
            ["NewHeap:AI:Assistant:Limits:MaxDryRunSubjects"] = "500",
            // A script length the stored arguments do not hold when every character is escaped.
            ["NewHeap:AI:Assistant:Limits:MaxStoredJsonCharacters"] = "100000",
            ["NewHeap:AI:Assistant:Limits:MaxScriptLength"] = "30000"
        }).BuildServiceProvider();
        var ceiling = provider.GetRequiredService<NhAssistantRegistrationState>().LimitOptions;
        var configured = provider.GetRequiredService<IOptions<NhAssistantOptions>>().Value.Limits;
        var logs = new CapturingLoggerProvider();
        using var factory = LoggerFactory.Create(builder => builder.AddProvider(logs));

        var warnings = NhAssistantLimitChecks.ConfigurationWarningsOf(ceiling, configured);
        NhAssistantLimitChecks.LogConfigurationWarnings(ceiling, configured, factory.CreateLogger("startup"));

        Assert.Equal(
            [
                new NhAssistantLimitWarning("MaxScriptLength", 30_000, (100_000 - 13) / 6, NhAssistantLimitWarningReasons.StoredArgumentsTooSmall, 100_000),
                new NhAssistantLimitWarning("MaxDryRunSubjects", 500, NhAssistantLimitOptions.HardMaxDryRunSubjects, NhAssistantLimitWarningReasons.AboveCeiling, NhAssistantLimitOptions.HardMaxDryRunSubjects),
                new NhAssistantLimitWarning("MaxShadowRunsKept", 5, NhAssistantLimitOptions.DefaultMaxShadowRunsKept, NhAssistantLimitWarningReasons.BelowFloor, NhAssistantLimitOptions.DefaultMaxShadowRunsKept)
            ],
            warnings);
        // The value in effect each warning names is the one the limits read.
        var inEffect = provider.GetRequiredService<NhAssistantLimitResolver>().Current;
        Assert.Equal((inEffect.MaxScriptLength, inEffect.MaxDryRunSubjects, inEffect.MaxShadowRunsKept), (warnings[0].InEffect, warnings[1].InEffect, warnings[2].InEffect));
        var logged = logs.Entries.Where(entry => entry.Level == LogLevel.Warning).Select(entry => entry.Message).ToArray();
        Assert.Equal(3, logged.Length);
        Assert.Contains(logged, message => message.StartsWith("NewHeap:AI:Assistant:Limits:MaxShadowRunsKept is 5, below today's value 20", StringComparison.Ordinal)
            && message.Contains(": 20 is in effect.", StringComparison.Ordinal)
            && message.Contains("script limits, budgets, schedules and the daily maximum", StringComparison.Ordinal));
        Assert.Contains(logged, message => message.StartsWith("NewHeap:AI:Assistant:Limits:MaxDryRunSubjects is 500, above the 100", StringComparison.Ordinal)
            && message.Contains(": 100 is in effect.", StringComparison.Ordinal));
        Assert.Contains(logged, message => message.StartsWith("NewHeap:AI:Assistant:Limits:MaxScriptLength is 30000, but MaxStoredJsonCharacters of 100000", StringComparison.Ordinal)
            && message.Contains("at most 16664 characters", StringComparison.Ordinal));
        Assert.DoesNotContain(logged, message => message.Contains("MaxInputPayloadCharacters", StringComparison.Ordinal));
    }

    [Fact]
    public void Without_ConfigureLimits_a_raised_value_is_logged_above_the_ceiling_and_todays_values_log_nothing()
    {
        using var raisedInConfiguration = Services(configure: null, new Dictionary<string, string?>
        {
            ["NewHeap:AI:Assistant:Limits:MaxInputPayloadCharacters"] = "16000"
        }).BuildServiceProvider();
        using var untouched = Services(configure: null).BuildServiceProvider();

        var raised = NhAssistantLimitChecks.ConfigurationWarningsOf(
            raisedInConfiguration.GetRequiredService<NhAssistantRegistrationState>().LimitOptions,
            raisedInConfiguration.GetRequiredService<IOptions<NhAssistantOptions>>().Value.Limits);
        var none = NhAssistantLimitChecks.ConfigurationWarningsOf(
            untouched.GetRequiredService<NhAssistantRegistrationState>().LimitOptions,
            untouched.GetRequiredService<IOptions<NhAssistantOptions>>().Value.Limits);

        Assert.Equal(
            new NhAssistantLimitWarning("MaxInputPayloadCharacters", 16_000, 4_000, NhAssistantLimitWarningReasons.AboveCeiling, 4_000),
            Assert.Single(raised));
        Assert.Empty(none);
    }

    [Fact]
    public void The_limits_in_effect_carry_their_floor_todays_values()
    {
        var raised = NhAssistantLimitsInEffectDto.Of(NhAssistantLimitValues.Resolve(Ceiling(), null));

        var json = JsonSerializer.SerializeToElement(raised, JsonSerializerOptions.Web);

        Assert.Equal(
            new NhAssistantLimitFloorDto(64, 10_000, 16, 20, 20, 4_000, 65_536, 20_000),
            raised.Floor);
        Assert.Equal(NhAssistantLimitsInEffectDto.Of(NhAssistantLimitValues.Defaults).Floor, raised.Floor);
        Assert.Equal(NhAssistantLimitOptions.HardMaxShadowRunsKept, json.GetProperty("maxShadowRunsKept").GetInt32());
        Assert.Equal(NhAssistantLimitOptions.DefaultMaxShadowRunsKept, json.GetProperty("floor").GetProperty("maxShadowRunsKept").GetInt32());
        Assert.Equal(NhAssistantLimitOptions.DefaultMaxInputPayloadCharacters, json.GetProperty("floor").GetProperty("maxInputPayloadCharacters").GetInt32());
    }

    [Fact]
    public void A_composition_or_a_rule_script_ceiling_beyond_the_limits_stops_the_host_until_they_are_raised()
    {
        var composition = Services(configure: null, assistant: assistant => assistant.AddComposition<CompositionInput>("projects.many-steps", Steps(65)));
        var writes = Services(configure: null, assistant: assistant => assistant.UseRuleScriptsAsData(scripts => scripts
            .ForAgent("project-assistant", ceiling => ceiling.AllowWrites("projects.tag-risk").MaxWritesPerRun(32))));
        var raised = Services(
            limits =>
            {
                limits.MaxToolSteps = 65;
                limits.MaxRuleScriptWritesPerRun = 32;
            },
            assistant: assistant => assistant
                .AddComposition<CompositionInput>("projects.many-steps", Steps(65))
                .UseRuleScriptsAsData(scripts => scripts
                    .ForAgent("project-assistant", ceiling => ceiling.AllowWrites("projects.tag-risk").MaxWritesPerRun(32))));

        var tooManySteps = Assert.Throws<InvalidOperationException>(() => Validate(composition));
        var tooManyWrites = Assert.Throws<InvalidOperationException>(() => Validate(writes));
        Validate(raised);

        Assert.Contains("projects.many-steps", tooManySteps.Message, StringComparison.Ordinal);
        Assert.Contains("MaxToolSteps", tooManySteps.Message, StringComparison.Ordinal);
        Assert.Contains("project-assistant", tooManyWrites.Message, StringComparison.Ordinal);
        Assert.Contains("MaxRuleScriptWritesPerRun", tooManyWrites.Message, StringComparison.Ordinal);
        // The builder refuses only what is beyond the hard maxima.
        Assert.Throws<ArgumentOutOfRangeException>(() => Services(configure: null, assistant: assistant => assistant.UseRuleScriptsAsData(scripts => scripts
            .ForAgent("project-assistant", ceiling => ceiling.AllowWrites("projects.tag-risk").MaxWritesPerRun(NhAssistantLimitOptions.HardMaxRuleScriptWritesPerRun + 1)))));
        Assert.Throws<InvalidOperationException>(() => Services(configure: null, assistant: assistant => assistant.AddComposition<CompositionInput>(
            "projects.too-many-steps",
            Steps(NhAssistantLimitOptions.HardMaxToolSteps + 1))));
    }

    [Fact]
    public void A_rule_script_run_takes_the_steps_and_the_writes_of_the_limits_in_effect()
    {
        var ceiling = new NhAssistantRuleScriptCeiling();
        new NhAssistantRuleScriptCeilingBuilder(ceiling).ForAgent("project-assistant", agent => agent.AllowWrites("projects.tag-risk").MaxWritesPerRun(40));
        var agentCeiling = ceiling.Agents["project-assistant"];
        var version = new AssistantRuleScriptVersion { ScriptHash = new string('a', 64) };
        var writes = new HashSet<string>(["projects.tag-risk"], StringComparer.Ordinal);
        var raised = NhAssistantLimitValues.Resolve(new NhAssistantLimitOptions { MaxToolSteps = 128, MaxRuleScriptWritesPerRun = 64 }, null);

        var atDefaults = NhAssistantRuleScriptRuntime.StepRequestOf(version, writes, agentCeiling, NhAssistantLimitValues.Defaults);
        var whenRaised = NhAssistantRuleScriptRuntime.StepRequestOf(version, writes, agentCeiling, raised);

        // Today's limits cut the ceiling's 40 writes to 16; raised limits leave them.
        Assert.Equal((64, 16), (atDefaults.MaxSteps, atDefaults.MaxMutationSteps));
        Assert.Equal((128, 40), (whenRaised.MaxSteps, whenRaised.MaxMutationSteps));
        Assert.Equal(0, NhAssistantRuleScriptRuntime.MaxWritesOf(new HashSet<string>(StringComparer.Ordinal), agentCeiling, raised));
    }

    [Fact]
    public void Payloads_stored_results_and_run_results_follow_the_limits_they_are_given()
    {
        var payload = new { text = new string('p', 5_000) };
        var answer = new string('r', 30_000);
        var result = new { items = new string('x', 70_000) };

        // AO-14: a hand-off payload over the limit is a refusal of the hand-off, not an argument error.
        var handOffPayload = NhAssistantHandOffPayloads.Serialize(payload);
        Assert.False(NhAssistantHandOffPayloads.Fits(handOffPayload, NhAssistantLimits.MaxInputPayloadCharacters));
        Assert.True(NhAssistantHandOffPayloads.Fits(handOffPayload, NhAssistantLimitOptions.HardMaxInputPayloadCharacters));
        Assert.True(NhAssistantHandOffPayloads.Fits(NhAssistantHandOffPayloads.Serialize(null), NhAssistantLimits.MaxInputPayloadCharacters));
        var cut = NhAssistantRunResults.Append(null, false, answer, NhAssistantLimits.MaxRunResultCharacters);
        Assert.Equal((NhAssistantLimits.MaxRunResultCharacters, true), (cut.Result!.Length, cut.Truncated));
        Assert.Equal((answer, false), NhAssistantRunResults.Append(null, false, answer, NhAssistantLimitOptions.HardMaxRunResultCharacters));
        Assert.Equal(NhAssistantLimits.MaxStoredJsonCharacters, NhAssistantContent.SerializeResult(result, NhAssistantLimits.MaxStoredJsonCharacters)!.Length);
        Assert.Equal(JsonSerializer.Serialize(result, NhAssistantContent.JsonOptions), NhAssistantContent.SerializeResult(result, NhAssistantLimitOptions.HardMaxStoredJsonCharacters));
    }

    private static void Raised(NhAssistantLimitOptions limits)
    {
        var ceiling = Ceiling();
        limits.MaxToolSteps = ceiling.MaxToolSteps;
        limits.MaxScriptLength = ceiling.MaxScriptLength;
        limits.MaxRuleScriptWritesPerRun = ceiling.MaxRuleScriptWritesPerRun;
        limits.MaxDryRunSubjects = ceiling.MaxDryRunSubjects;
        limits.MaxShadowRunsKept = ceiling.MaxShadowRunsKept;
        limits.MaxInputPayloadCharacters = ceiling.MaxInputPayloadCharacters;
        limits.MaxStoredJsonCharacters = ceiling.MaxStoredJsonCharacters;
        limits.MaxRunResultCharacters = ceiling.MaxRunResultCharacters;
    }

    private static NhAssistantLimitOptions Ceiling()
    {
        return new NhAssistantLimitOptions
        {
            MaxToolSteps = NhAssistantLimitOptions.HardMaxToolSteps,
            MaxScriptLength = NhAssistantLimitOptions.HardMaxScriptLength,
            MaxRuleScriptWritesPerRun = NhAssistantLimitOptions.HardMaxRuleScriptWritesPerRun,
            MaxDryRunSubjects = NhAssistantLimitOptions.HardMaxDryRunSubjects,
            MaxShadowRunsKept = NhAssistantLimitOptions.HardMaxShadowRunsKept,
            MaxInputPayloadCharacters = NhAssistantLimitOptions.HardMaxInputPayloadCharacters,
            MaxStoredJsonCharacters = NhAssistantLimitOptions.HardMaxStoredJsonCharacters,
            MaxRunResultCharacters = NhAssistantLimitOptions.HardMaxRunResultCharacters
        };
    }

    private static Action<NhAssistantCompositionBuilder<CompositionInput>> Steps(int count)
    {
        return composition =>
        {
            composition.Describe("Reads the project once per step.");
            for (var step = 1; step <= count; step++)
            {
                composition.Step("step-" + step, "projects.get", context => new { projectId = context.Input.ProjectId });
            }

            composition.Returns(context => new { done = true });
        };
    }

    private static void Validate(IServiceCollection services)
    {
        using var provider = services.BuildServiceProvider();
        NhAssistantLimitChecks.Validate(
            provider.GetRequiredService<NhAssistantRegistrationState>(),
            provider.GetServices<INhAssistantLimitCheck>());
    }

    private static IServiceCollection Services(
        Action<NhAssistantLimitOptions>? configure,
        IReadOnlyDictionary<string, string?>? configuration = null,
        Action<NhAssistantBuilder>? assistant = null)
    {
        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(configuration ?? new Dictionary<string, string?>())
            .Build());
        services.AddNewHeapAssistant(builder =>
        {
            builder.UsePostgreSql("Host=localhost;Database=nh_assistant_limits", options => options.Schema = "nhai");
            if (configure is not null)
            {
                builder.ConfigureLimits(configure);
            }

            assistant?.Invoke(builder);
        });
        return services;
    }

    private sealed record CompositionInput(Guid ProjectId);
}
