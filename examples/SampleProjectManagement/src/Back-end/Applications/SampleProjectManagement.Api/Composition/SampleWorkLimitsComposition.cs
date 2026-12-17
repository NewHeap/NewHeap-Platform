using NewHeap.Platform.AI.Chat;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Scripting;
using SampleProjectManagement.Core.Services;

namespace SampleProjectManagement.Api.Composition;

/// <summary>
/// An import of documents into one project, as an application that imports a folder publishes it: the
/// names of every document of the import. A large import makes a payload of many thousands of characters.
/// </summary>
public sealed record ProjectDocumentsImported(Guid ProjectId, IReadOnlyList<string> DocumentNames);

/// <summary>
/// SPM-408: the limits of agent work at one place (AO-6). The sample raises them at setup with
/// <c>ConfigureLimits</c>, within the hard maxima the platform enforces: the document check's rule scripts
/// may be twice as long as today's 10,000 characters, a trigger may carry up to 16,000 characters of JSON to
/// the rules instead of 4,000, and a dry run may run on up to 50 subjects. A longer script needs the stored
/// arguments to hold it when every character is escaped, so the stored maximum rises along. What code sets
/// is the ceiling: <c>NewHeap:AI:Assistant:Limits</c> chooses within it per installation, from today's value
/// up to it, and a value outside that range counts as the nearest bound. A value beyond the hard maximum set
/// in code stops the host at startup.
/// <para>
/// The document check also starts on an import of documents (<see cref="ProjectDocumentsImported"/>): its
/// trigger stores the names of the imported documents as payload for the rules, which with today's limit
/// would be refused beyond 4,000 characters. The script <see cref="ImportAwareScript"/> reads them from
/// <c>inputs</c> and ends the run with their number; it is longer than today's limit because it carries the
/// notes for its reviewers. Call it after <c>AddSampleRuleScripts</c>, which registers the document check.
/// </para>
/// <para>
/// Today's values are the floor (AO-14): configuration cannot lower a limit below it, and the host logs a
/// warning once when it starts for a value that does not take effect as it reads. An import larger than the
/// payload limit in effect rejects the trigger with <c>assistant-trigger-payload-too-large</c> in the receipt
/// <c>PublishAsync</c> returns, so the application splits the import or raises the limit. A small
/// installation lowers its load with the agents' script limits, budgets, schedules and the daily maximum of
/// running without approval, not with these limits.
/// </para>
/// </summary>
public static class SampleWorkLimitsComposition
{
    public const string ImportTriggerId = "project-documents-imported";

    /// <summary>The longest rule script, raised from today's 10,000 characters.</summary>
    public const int MaxScriptLength = 20_000;

    /// <summary>The most characters of JSON a trigger stores for the rules, raised from today's 4,000.</summary>
    public const int MaxInputPayloadCharacters = 16_000;

    /// <summary>The most subjects of one dry run, raised from today's 20.</summary>
    public const int MaxDryRunSubjects = 50;

    /// <summary>
    /// The rule script of the document check that also handles an import: the notes for its reviewers, the
    /// import's documents from the payload of its inputs, and otherwise the check of SPM-393. It is longer
    /// than today's 10,000 characters and fits the raised limit.
    /// </summary>
    public static readonly string ImportAwareScript = ReviewerNotes() + """
        const imported = inputs.flatMap(input => Array.isArray(input.payload?.documentNames) ? input.payload.documentNames : []);
        if (imported.length > 0) {
          done("The import brought " + imported.length + " document(s); nothing to warn about.");
          return;
        }
        """ + "\n" + SampleRuleScriptsComposition.DocumentCheckScript;

    public static IServiceCollection AddSampleWorkLimits(this IServiceCollection services)
    {
        services.AddNewHeapAssistant(assistant => assistant
            // The ceiling of the limits of agent work; configuration may lower each value per installation.
            .ConfigureLimits(limits =>
            {
                limits.MaxScriptLength = MaxScriptLength;
                // A script of 20,000 characters fits the stored arguments with every character escaped.
                limits.MaxStoredJsonCharacters = 131_072;
                limits.MaxInputPayloadCharacters = MaxInputPayloadCharacters;
                limits.MaxDryRunSubjects = MaxDryRunSubjects;
            })
            .AddTrigger<ProjectDocumentsImported>(ImportTriggerId, trigger => trigger
                .StartAgent(SampleRuleScriptsComposition.AgentId)
                .Subject(ProjectSubjects.Type, evt => ProjectSubjects.IdOf(evt.ProjectId))
                .Message(evt => $"{evt.DocumentNames.Count} document(s) were imported into project {evt.ProjectId:D}.")
                // Runs keep no typed event; the rules read the names from their inputs, up to 16,000 characters.
                .Payload(evt => new { documentNames = evt.DocumentNames })
                .OnBusy(NhAssistantTriggerConflict.Coalesce, TimeSpan.Zero)));
        // The document check's rule scripts may use the raised length; the host checks it against the ceiling.
        services.AddNewHeapPlatformAIScripting(scripting => scripting
            .ConfigureRuleScripts(SampleRuleScriptsComposition.AgentId, limits => limits.MaxScriptLength = MaxScriptLength));
        return services;
    }

    /// <summary>
    /// The notes a reviewer reads before setting the script live, as comment lines: what each part does and
    /// what it may never do.
    /// </summary>
    private static string ReviewerNotes()
    {
        var notes = new System.Text.StringBuilder();
        notes.Append("// Document check, reviewed version.\n");
        notes.Append("// An import of documents ends the run with their number: the project keeps documents now.\n");
        notes.Append("// Otherwise the morning round checks a project due within three days, as SPM-393 describes.\n");
        for (var line = 1; line <= 120; line++)
        {
            notes.Append("// Review note ").Append(line.ToString("D3", System.Globalization.CultureInfo.InvariantCulture))
                .Append(": the script reads with the agent's grant and opts in only the review request as its write.\n");
        }

        return notes.ToString();
    }
}
