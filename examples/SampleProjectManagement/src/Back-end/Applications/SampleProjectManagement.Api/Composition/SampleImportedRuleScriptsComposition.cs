using NewHeap.Platform.AI.Chat;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using SampleProjectManagement.Core.Services;

namespace SampleProjectManagement.Api.Composition;

/// <summary>
/// SPM-428: rule scripts that an agent package brings arrive as candidates (AO-18). An installation without
/// four eyes on rule scripts, such as a small team where one administrator imports and sets live, turns on
/// <c>ImportAsCandidate()</c> in its rule script ceiling: every path that applies a package (the JSON import, a
/// folder of files and the promotion of a package-linked shadow variant) then saves a new or changed rule script
/// as the candidate in the importing administrator's name, in the import's own transaction, while the live
/// version keeps running until an administrator has read the candidate and sets it live. Without it an import
/// sets code that nobody on the installation reviewed live. The sample's own host requires four eyes
/// (<see cref="SampleRuleScriptsComposition"/>), under which an import makes candidates already; this composition
/// is the ceiling of an installation without four eyes, which the SPM-428 test host uses next to the agent run
/// host of Program.cs. The triage desk (<see cref="AgentId"/>) is an agent created in the administration of
/// another installation, which ships it as the package <see cref="PackageId"/>; its rules are a rule script.
/// </summary>
public static class SampleImportedRuleScriptsComposition
{
    /// <summary>The package another installation ships.</summary>
    public const string PackageId = "sample-project-triage";

    /// <summary>The triage desk, an agent created in the administration that works on projects by its rule script.</summary>
    public const string AgentId = "sample-project-triage-desk";

    /// <summary>The rules of the first version of the package.</summary>
    public const string FirstRules = """
        done("Triaged the project by the first rules.");
        """;

    /// <summary>The rules of the next version of the package, which wait as the candidate after its import.</summary>
    public const string NextRules = """
        done("Triaged the project by the next rules.");
        """;

    /// <summary>
    /// The ceiling of an installation without four eyes: agents created in the administration may have read-only
    /// rule scripts, and a rule script an agent package brings arrives as the candidate.
    /// </summary>
    public static IServiceCollection AddSampleImportedRuleScripts(this IServiceCollection services)
    {
        services.AddNewHeapAssistant(assistant => assistant
            .UseRuleScriptsAsData(scripts => scripts
                .ForAgentsCreatedInAdministration()
                .ImportAsCandidate()));
        return services;
    }

    /// <summary>
    /// The package as the other installation exports it: the triage desk with its run settings and its rule
    /// script, version <paramref name="version"/>.
    /// </summary>
    public static NhAssistantAgentPackage Package(int version, string rules)
    {
        var desk = new NhAssistantPackageAgent(
            AgentId,
            NhAssistantAgentSources.Admin,
            new NhAssistantPackageAgentDefinition(
                "Triage desk",
                "Triages projects by its rules.",
                "Triage the project.",
                ToolSelectors: [ProjectAiTools.ChangeStatusToolId],
                RequiredPolicy: SampleAssistantComposition.AccessPolicy,
                Autonomy: "propose",
                OfferedInChat: false,
                WorksOnSubjectTypes: [ProjectSubjects.Type],
                WorksOnAllSubjects: false,
                WorksOnApplication: false),
            new NhAssistantPackageRunSettings(NhAssistantAccountabilities.Agent, RetryCount: 0))
        {
            RuleScripts = [new NhAssistantPackageRuleScript(rules)]
        };
        return new NhAssistantAgentPackage(
            NhAssistantAgentPackageFormat.Name,
            NhAssistantAgentPackageFormat.Version,
            new NhAssistantAgentPackageInfo(PackageId, version, "The triage desk with its rules."),
            [desk]);
    }
}
