using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NewHeap.Platform.AI.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Tests.Infrastructure;
using NewHeap.Platform.AI.Scripting;
using NewHeap.Platform.AI.Test;
using NewHeap.Platform.Common.Models;
using Xunit;

namespace NewHeap.Platform.AI.Chat.Tests;

/// <summary>
/// AO-18: with <c>UseRuleScriptsAsData(scripts =&gt; scripts.ImportAsCandidate())</c> every path that applies an
/// agent package, the JSON import, a folder of files and the promotion of a package-linked shadow variant, saves a
/// new or changed rule script as the candidate in the importing administrator's name, in the import's own
/// transaction, while the live version keeps running; the preview says so per part, the package link counts the
/// candidate as the package's version, and without the option an import sets the rule script live as before. On
/// both relational providers.
/// </summary>
public sealed class AssistantRuleScriptImportAsCandidateTests(AssistantDatabaseFixture database) : IClassFixture<AssistantDatabaseFixture>
{
    private const string Intake = AssistantAgentPackageTests.Intake;
    private const string Kickoff = AssistantAgentPackageTests.Kickoff;
    private const string Trial = AssistantAgentPackageTests.Trial;
    private const string Admin = AssistantAgentPackageTests.Admin;
    private const string OtherAdmin = "admin-2";
    private const string Skill = "kickoff";
    private const string IntakeOne = "done('Intake one.');";
    private const string IntakeTwo = "done('Intake two.');";
    private const string KickoffOne = "done('Kickoff one.');";

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task An_import_saves_new_and_changed_rule_scripts_as_candidates_while_the_live_version_keeps_running(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider, importAsCandidate: true);

        // New agents: the preview names both rule scripts as candidates, the import saves them so and none is live.
        var first = WithRuleScripts(1, IntakeOne);
        var preview = (await PackagesAsync(host, packages => packages.PreviewImportAsync(first, AssistantAgentPackageTests.Options()))).Data!;
        Assert.True(preview.Importable);
        Assert.Equal(
            (NhAssistantPackagePartOutcomes.Created, true, (int?)null),
            (Part(preview.Parts, Intake, "ruleScript").Outcome, Part(preview.Parts, Intake, "ruleScript").AsCandidate, Part(preview.Parts, Intake, "ruleScript").CandidateVersion));
        Assert.Equal((NhAssistantPackagePartOutcomes.Created, true), (Part(preview.Parts, Kickoff, "ruleScript:" + Skill).Outcome, Part(preview.Parts, Kickoff, "ruleScript:" + Skill).AsCandidate));
        Assert.All(preview.Parts.Where(part => !part.Part.StartsWith("ruleScript", StringComparison.Ordinal)), part => Assert.Null(part.AsCandidate));
        var json = JsonSerializer.Serialize(preview, NhAssistantAgentPackageJsonSerializerContext.Default.NhAssistantAgentPackagePreviewDto);
        Assert.Contains("\"asCandidate\":true", json, StringComparison.Ordinal);
        Assert.Equal(2, CountOf(json, "\"asCandidate\""));

        var imported = await ImportAsync(host, first, Admin);
        Assert.Equal((true, (int?)1), (Part(imported.Parts, Intake, "ruleScript").AsCandidate, Part(imported.Parts, Intake, "ruleScript").CandidateVersion));
        var intake = await RuleScriptAsync(host, Intake, null);
        Assert.Equal(((int?)null, (int?)1, true), (intake.LiveVersion, intake.CandidateVersion, intake.Ceiling.ImportAsCandidate));
        var candidate = Assert.Single(intake.Versions);
        Assert.Equal((IntakeOne, NhAssistantRuleScriptStatuses.Candidate, Admin, (string?)null), (candidate.Script, candidate.Status, candidate.AuthorActorId, candidate.LiveBy));
        var kickoff = await RuleScriptAsync(host, Kickoff, Skill);
        Assert.Equal(((int?)null, (int?)1, Admin), (kickoff.LiveVersion, kickoff.CandidateVersion, kickoff.Versions[0].AuthorActorId));
        // The link holds the package's version, which waits as the candidate: no local change.
        Assert.False(LinkOf(await LinkAsync(host, Intake), "ruleScript").ChangedLocally);

        // An administrator sets the candidate live through the normal flow.
        Assert.True((await RuleScriptsAsync(host, scripts => scripts.SetLiveAsync(Intake, null, 1, new NhAssistantRuleScriptChangeRequest(intake.Revision), new NhAssistantRuleScriptAuthor(Admin)))).Success);
        Assert.False(LinkOf(await LinkAsync(host, Intake), "ruleScript").ChangedLocally);

        // An existing agent: the changed script waits as the candidate of the importing administrator, the live version runs.
        var second = WithRuleScripts(2, IntakeTwo);
        preview = (await PackagesAsync(host, packages => packages.PreviewImportAsync(second, AssistantAgentPackageTests.Options()))).Data!;
        Assert.Equal(
            (NhAssistantPackagePartOutcomes.Changed, false, true),
            (Part(preview.Parts, Intake, "ruleScript").Outcome, Part(preview.Parts, Intake, "ruleScript").ChangedLocally, Part(preview.Parts, Intake, "ruleScript").AsCandidate));
        // The kickoff desk's candidate already is the package's version: nothing is written and it stays the candidate.
        Assert.Equal(
            (NhAssistantPackagePartOutcomes.Unchanged, false, true),
            (Part(preview.Parts, Kickoff, "ruleScript:" + Skill).Outcome, Part(preview.Parts, Kickoff, "ruleScript:" + Skill).ChangedLocally, Part(preview.Parts, Kickoff, "ruleScript:" + Skill).AsCandidate));
        imported = await ImportAsync(host, second, OtherAdmin);
        Assert.Equal((int?)2, Part(imported.Parts, Intake, "ruleScript").CandidateVersion);
        intake = await RuleScriptAsync(host, Intake, null);
        Assert.Equal(((int?)1, (int?)2), (intake.LiveVersion, intake.CandidateVersion));
        Assert.Equal((IntakeOne, Admin), (intake.Versions.Single(version => version.Version == 1).Script, intake.Versions.Single(version => version.Version == 1).LiveBy));
        var waiting = intake.Versions.Single(version => version.Version == 2);
        Assert.Equal((IntakeTwo, NhAssistantRuleScriptStatuses.Candidate, OtherAdmin), (waiting.Script, waiting.Status, waiting.AuthorActorId));
        kickoff = await RuleScriptAsync(host, Kickoff, Skill);
        Assert.Equal(((int?)1, Admin), (kickoff.CandidateVersion, Assert.Single(kickoff.Versions).AuthorActorId));
        Assert.False(LinkOf(await LinkAsync(host, Intake), "ruleScript").ChangedLocally);

        // Imported again, the package's version is the candidate: nothing changes and nothing reads as a local change.
        preview = (await PackagesAsync(host, packages => packages.PreviewImportAsync(second with { Package = second.Package with { Version = 3 } }, AssistantAgentPackageTests.Options()))).Data!;
        Assert.Equal(
            (NhAssistantPackagePartOutcomes.Unchanged, false, true),
            (Part(preview.Parts, Intake, "ruleScript").Outcome, Part(preview.Parts, Intake, "ruleScript").ChangedLocally, Part(preview.Parts, Intake, "ruleScript").AsCandidate));

        // Set live by an administrator, the import's version runs and the link still reads as the package's.
        Assert.True((await RuleScriptsAsync(host, scripts => scripts.SetLiveAsync(Intake, null, 2, new NhAssistantRuleScriptChangeRequest(intake.Revision), new NhAssistantRuleScriptAuthor(Admin)))).Success);
        intake = await RuleScriptAsync(host, Intake, null);
        Assert.Equal(((int?)2, (int?)null), (intake.LiveVersion, intake.CandidateVersion));
        Assert.All((await LinkAsync(host, Intake)).Parts, part => Assert.False(part.ChangedLocally, part.Part));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_folder_of_files_and_a_promoted_variant_bring_their_rule_scripts_as_candidates(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider, importAsCandidate: true);
        await ImportAsync(host, WithRuleScripts(1, IntakeOne), Admin);
        var intake = await RuleScriptAsync(host, Intake, null);
        Assert.True((await RuleScriptsAsync(host, scripts => scripts.SetLiveAsync(Intake, null, 1, new NhAssistantRuleScriptChangeRequest(intake.Revision), new NhAssistantRuleScriptAuthor(Admin)))).Success);

        // The folder of the export with the intake desk's rules.js edited by hand.
        var exported = await PackagesAsync(host, packages => packages.ExportAsync([Intake, Kickoff], new NhAssistantAgentPackageExportOptions(), Admin));
        Assert.True(exported.Success, string.Join(", ", exported.AllErrorMessages));
        var files = NhAssistantAgentPackageFiles.ToFiles(exported.Data!.Package).ToList();
        var rules = files.Single(file => file.Path == $"agents/{Intake}/rules.js");
        files[files.IndexOf(rules)] = rules with { Content = IntakeTwo + "\n" };
        var read = NhAssistantAgentPackageFiles.FromZip(NhAssistantAgentPackageFiles.ToZip(files));
        Assert.True(read.Success, string.Join(", ", read.AllErrorMessages));
        Assert.Contains(read.Data!.EditedParts, part => (part.AgentId, part.Part, part.Change) == (Intake, "ruleScript", NhAssistantPackageEditedPartChanges.Changed));

        var imported = await ImportAsync(host, read.Data.Package, OtherAdmin);
        Assert.Equal((NhAssistantPackagePartOutcomes.Changed, true, (int?)2), (Part(imported.Parts, Intake, "ruleScript").Outcome, Part(imported.Parts, Intake, "ruleScript").AsCandidate, Part(imported.Parts, Intake, "ruleScript").CandidateVersion));
        intake = await RuleScriptAsync(host, Intake, null);
        Assert.Equal(((int?)1, (int?)2), (intake.LiveVersion, intake.CandidateVersion));
        Assert.Equal(IntakeOne, intake.Versions.Single(version => version.Version == 1).Script);
        Assert.Equal((OtherAdmin, true), (intake.Versions.Single(version => version.Version == 2).AuthorActorId, intake.Versions.Single(version => version.Version == 2).Script.StartsWith(IntakeTwo, StringComparison.Ordinal)));

        // A shadow variant of the kickoff desk in a package of its own; its rule script goes live on the variant.
        await ImportAsync(host, TrialPackage(), Admin, new NhAssistantAgentPackageImportOptions());
        var trial = await RuleScriptAsync(host, Trial, Skill);
        Assert.Equal(((int?)null, (int?)1), (trial.LiveVersion, trial.CandidateVersion));
        Assert.True((await RuleScriptsAsync(host, scripts => scripts.SetLiveAsync(Trial, Skill, 1, new NhAssistantRuleScriptChangeRequest(trial.Revision), new NhAssistantRuleScriptAuthor(Admin)))).Success);

        // Promoted as the package's version, the variant's rule script waits as the candidate on the live agent.
        var live = (await DirectoryAsync(host, directory => directory.GetAsync(Kickoff)))!;
        var variant = (await DirectoryAsync(host, directory => directory.GetAsync(Trial)))!;
        var promoted = await DefinitionsAsync(host, definitions => definitions.PromoteShadowVariantAsync(
            Trial,
            new NhAssistantShadowVariantPromotionRequest(live.Version, ExpectedVariantVersion: variant.Version) { AsPackageVersion = true },
            OtherAdmin));
        Assert.True(promoted.Success, string.Join(", ", promoted.AllErrorMessages));
        var part = Part(promoted.Data!.Package!.Parts, Kickoff, "ruleScript:" + Skill);
        // The live agent has no live version of the skill's rule script, so the part is created, as the candidate.
        Assert.Equal((NhAssistantPackagePartOutcomes.Created, true, (int?)2), (part.Outcome, part.AsCandidate, part.CandidateVersion));
        var kickoff = await RuleScriptAsync(host, Kickoff, Skill);
        Assert.Equal(((int?)null, (int?)2), (kickoff.LiveVersion, kickoff.CandidateVersion));
        var promotedVersion = kickoff.Versions.Single(version => version.Version == 2);
        Assert.Equal(("done('Trial.');", OtherAdmin), (promotedVersion.Script, promotedVersion.AuthorActorId));
        // The candidate of the earlier import is replaced, as a save in the administration replaces it.
        Assert.Equal(NhAssistantRuleScriptStatuses.Discarded, kickoff.Versions.Single(version => version.Version == 1).Status);
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_part_that_fails_while_the_import_writes_leaves_no_candidate(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider, importAsCandidate: true);
        await ImportAsync(host, AssistantAgentPackageTests.Desks(), Admin);

        // While the import checks the rights, another administrator saves the kickoff desk's rule script, so the
        // import's last part meets a revision it did not plan for, after it wrote the intake desk's candidate.
        host.Services.GetRequiredService<InterleavedChange>().Arm(async () =>
        {
            var saved = await RuleScriptsAsync(host, scripts => scripts.SaveAsync(
                Kickoff,
                Skill,
                new NhAssistantRuleScriptSaveRequest("done('Local.');", [], 0),
                new NhAssistantRuleScriptAuthor(OtherAdmin)));
            Assert.True(saved.Success, string.Join(", ", saved.AllErrorMessages));
        });
        var imported = await PackagesAsync(host, packages => packages.ImportAsync(WithRuleScripts(2, IntakeOne), AssistantAgentPackageTests.Options(), Admin));

        Assert.False(imported.Success);
        Assert.Equal(NhAssistantAdminErrorCodes.VersionConflict, imported.GetResultItems().Select(item => item.Name).First(name => !string.IsNullOrWhiteSpace(name)));
        var intake = await RuleScriptAsync(host, Intake, null);
        Assert.Equal((0, (int?)null, (int?)null), (intake.Revision, intake.LiveVersion, intake.CandidateVersion));
        Assert.Empty(intake.Versions);
        var kickoff = await RuleScriptAsync(host, Kickoff, Skill);
        Assert.Equal(("done('Local.');", OtherAdmin), (Assert.Single(kickoff.Versions).Script, kickoff.Versions[0].AuthorActorId));
        Assert.Equal(1, (await PackagesAsync(host, packages => packages.GetPackageAsync(AssistantAgentPackageTests.PackageId)))!.Version);
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task Without_the_option_an_import_sets_the_rule_script_live_as_before(AssistantTestProvider provider)
    {
        await using var host = await CreateHostAsync(provider, importAsCandidate: false);

        var preview = (await PackagesAsync(host, packages => packages.PreviewImportAsync(WithRuleScripts(1, IntakeOne), AssistantAgentPackageTests.Options()))).Data!;
        Assert.All(preview.Parts, part => Assert.Null(part.AsCandidate));
        Assert.DoesNotContain("asCandidate", JsonSerializer.Serialize(preview, NhAssistantAgentPackageJsonSerializerContext.Default.NhAssistantAgentPackagePreviewDto), StringComparison.Ordinal);
        var imported = await ImportAsync(host, WithRuleScripts(1, IntakeOne), Admin);
        Assert.All(imported.Parts, part => Assert.Null(part.AsCandidate));

        var intake = await RuleScriptAsync(host, Intake, null);
        Assert.Equal(((int?)1, (int?)null, false), (intake.LiveVersion, intake.CandidateVersion, intake.Ceiling.ImportAsCandidate));
        Assert.Equal((NhAssistantRuleScriptStatuses.Live, Admin), (intake.Versions[0].Status, intake.Versions[0].LiveBy));
        await ImportAsync(host, WithRuleScripts(2, IntakeTwo), OtherAdmin);
        intake = await RuleScriptAsync(host, Intake, null);
        Assert.Equal(((int?)2, (int?)null, IntakeTwo), (intake.LiveVersion, intake.CandidateVersion, intake.Versions[0].Script));
        Assert.False(LinkOf(await LinkAsync(host, Intake), "ruleScript").ChangedLocally);
    }

    /// <summary>
    /// The desks of the package tests with a rule script of the intake desk's own rules and one of the kickoff
    /// desk's skill.
    /// </summary>
    private static NhAssistantAgentPackage WithRuleScripts(int version, string intakeScript)
    {
        return AssistantAgentPackageTests.Desks(
            version,
            intake: agent => agent with { RuleScripts = [new NhAssistantPackageRuleScript(intakeScript)] },
            kickoff: agent => agent with { RuleScripts = [new NhAssistantPackageRuleScript(KickoffOne, Skill)] });
    }

    /// <summary>
    /// A shadow variant of the kickoff desk in a package of its own, with a rule script of its skill.
    /// </summary>
    private static NhAssistantAgentPackage TrialPackage()
    {
        return new NhAssistantAgentPackage(
            NhAssistantAgentPackageFormat.Name,
            NhAssistantAgentPackageFormat.Version,
            new NhAssistantAgentPackageInfo("project-desks-trial", 1),
            [
                new NhAssistantPackageAgent(
                    Trial,
                    NhAssistantAgentSources.Admin,
                    new NhAssistantPackageAgentDefinition("Kickoff trial", "Starts projects carefully.", "Explain the plan first.", ToolSelectors: ["projects.*"], Autonomy: "execute", ShadowOf: Kickoff),
                    new NhAssistantPackageRunSettings(NhAssistantAccountabilities.Agent),
                    Skills: [new NhAssistantPackageSkill(Skill, "Starts a project that is ready.", "Start the project when the plan is approved.", Tools: ["projects.*"])])
                {
                    RuleScripts = [new NhAssistantPackageRuleScript("done('Trial.');", Skill)]
                }
            ]);
    }

    private async Task<AssistantTestHost> CreateHostAsync(AssistantTestProvider provider, bool importAsCandidate)
    {
        return await AssistantTestHost.CreateAsync(
            database,
            provider,
            new NhAiScriptedChatClient(),
            configure: services =>
            {
                services.AddSingleton(new TestSubjects());
                services.Replace(ServiceDescriptor.Singleton<INhAiPrincipalFactory, PackagePrincipalFactory>());
                services.AddNewHeapPlatformAIScripting();
                services.AddSingleton<InterleavedChange>();
                services.Replace(ServiceDescriptor.Scoped<INhAssistantAgentRightsGate, InterleavingRightsGate>());
            },
            assistantBuilder: assistant =>
            {
                AssistantAgentPackageTests.Configure(assistant);
                assistant.UseRuleScriptsAsData(scripts => scripts
                    .ForAgentsCreatedInAdministration()
                    .ImportAsCandidate(importAsCandidate));
            });
    }

    private static async Task<NhAssistantAgentPackageImportDto> ImportAsync(
        AssistantTestHost host,
        NhAssistantAgentPackage package,
        string actorId,
        NhAssistantAgentPackageImportOptions? options = null)
    {
        var imported = await PackagesAsync(host, packages => packages.ImportAsync(package, options ?? AssistantAgentPackageTests.Options(), actorId));
        Assert.True(imported.Success, string.Join(", ", imported.AllErrorMessages));
        return imported.Data!;
    }

    private static async Task<NhAssistantRuleScriptDto> RuleScriptAsync(AssistantTestHost host, string agentId, string? skillId)
    {
        return (await RuleScriptsAsync(host, scripts => scripts.GetAsync(agentId, skillId)))!;
    }

    private static async Task<NhAssistantAgentPackageLinkDto> LinkAsync(AssistantTestHost host, string agentId)
    {
        return (await PackagesAsync(host, packages => packages.GetLinkAsync(agentId)))!;
    }

    private static NhAssistantPackagePartLinkDto LinkOf(NhAssistantAgentPackageLinkDto link, string part)
    {
        return link.Parts.Single(item => item.Part == part);
    }

    private static NhAssistantAgentPackagePartDto Part(IEnumerable<NhAssistantAgentPackagePartDto> parts, string agentId, string part)
    {
        return parts.Single(item => item.AgentId == agentId && item.Part == part);
    }

    private static int CountOf(string text, string value)
    {
        var count = 0;
        for (var index = text.IndexOf(value, StringComparison.Ordinal); index >= 0; index = text.IndexOf(value, index + value.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    private static Task<T> PackagesAsync<T>(AssistantTestHost host, Func<INhAssistantAgentPackages, Task<T>> action)
    {
        return AssistantAgentPackageTests.PackagesAsync(host, action);
    }

    private static async Task<T> RuleScriptsAsync<T>(AssistantTestHost host, Func<INhAssistantRuleScripts, Task<T>> action)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<INhAssistantRuleScripts>());
    }

    private static async Task<T> DefinitionsAsync<T>(AssistantTestHost host, Func<INhAssistantAgentDefinitions, Task<T>> action)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<INhAssistantAgentDefinitions>());
    }

    private static async Task<T> DirectoryAsync<T>(AssistantTestHost host, Func<INhAssistantAgentDirectory, Task<T>> action)
    {
        await using var scope = host.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<INhAssistantAgentDirectory>());
    }
}

/// <summary>
/// A change another administrator makes once, at the moment an import checks its rights: between its plan and
/// its one transaction.
/// </summary>
internal sealed class InterleavedChange
{
    private Func<Task>? _next;

    public void Arm(Func<Task> change)
    {
        _next = change;
    }

    public Func<Task>? Take()
    {
        return Interlocked.Exchange(ref _next, null);
    }
}

/// <summary>
/// The rights gate of an application without <c>UseAgentRightsPolicy</c>, which lets the armed change happen first.
/// </summary>
internal sealed class InterleavingRightsGate(InterleavedChange change) : INhAssistantAgentRightsGate
{
    public bool Enabled => false;

    public async ValueTask<TaskResult?> CheckAsync(
        string objectId,
        IReadOnlyCollection<string> changes,
        string actorId,
        CancellationToken cancellationToken)
    {
        if (change.Take() is { } next)
        {
            await next();
        }

        return null;
    }
}
