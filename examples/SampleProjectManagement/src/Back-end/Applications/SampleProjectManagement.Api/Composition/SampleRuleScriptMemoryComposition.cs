namespace SampleProjectManagement.Api.Composition;

/// <summary>
/// SPM-412: the working memory of a rule script (AO-7). The project round is an agent an administrator
/// creates in the administration: it works on projects and has no model. Its run settings hold a JSON Schema
/// of its working memory per project (<see cref="MemorySchema"/>, version <see cref="MemorySchemaVersion"/>),
/// which gives it the memory an agent in code gets from <c>Memory&lt;TMemory&gt;</c>. Its rules are the rule
/// script <see cref="RoundScript"/>: it reads the cursor it kept on the project's thread as <c>memory</c>,
/// resumes after the round it remembers and moves the cursor on with <c>await updateMemory(patch)</c>, a JSON
/// Merge Patch that is kept only when the result fits the schema. A dry run reads the same memory, records the
/// patch with what the memory would become and keeps nothing, so the cursor stays where the last live round
/// left it.
/// </summary>
/// <remarks>
/// Nothing is registered for it: <c>UseRuleScriptsAsData(scripts => scripts.ForAgentsCreatedInAdministration())</c>
/// of SPM-395 already lets agents created in the administration have read-only rule scripts. The constants
/// below are the data the administrator enters in the run settings form and the rule script editor, or the
/// agent builder enters for them.
/// </remarks>
public static class SampleRuleScriptMemoryComposition
{
    /// <summary>The project round, an agent an administrator creates in the administration.</summary>
    public const string AgentId = "sample-project-round";

    /// <summary>The version of <see cref="MemorySchema"/>; raised when the schema changes.</summary>
    public const int MemorySchemaVersion = 1;

    /// <summary>
    /// The schema of the round's working memory per project: how many rounds ran and when the last one ran.
    /// Nothing else fits, so a script that misspells a property is refused instead of keeping it.
    /// </summary>
    public const string MemorySchema = """
        {
          "type": "object",
          "properties": {
            "rounds": { "type": "integer", "minimum": 0, "description": "How many rounds ran on the project." },
            "lastRoundAt": { "type": "string", "format": "date-time", "description": "When the last round ran; the next one picks up after it." }
          },
          "required": ["rounds", "lastRoundAt"],
          "additionalProperties": false
        }
        """;

    /// <summary>
    /// The script an administrator saves as the round's rules (SPM-412). It is data, not code: it resumes from
    /// the cursor in <c>memory</c>, moves it on and ends with a summary. In a dry run the patch is recorded and
    /// not kept, so it says what it would have kept.
    /// </summary>
    public const string RoundScript = """
        const rounds = memory?.rounds ?? 0;
        const since = memory?.lastRoundAt ?? null;
        const saved = await updateMemory({ rounds: rounds + 1, lastRoundAt: run.now });
        if (!saved.updated && run.mode === "live") {
          handOver("The round could not keep its cursor (" + saved.code + ").");
          return;
        }
        done("Round " + (rounds + 1) + (since === null ? ", the first on this project." : ", picking up after " + since + "."));
        """;
}
