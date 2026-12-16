using Microsoft.Extensions.DependencyInjection;
using NewHeap.Platform.AI.Chat.Runs;

namespace NewHeap.Platform.AI.Chat.Runtime;

/// <summary>
/// The working memory of rule scripts in rule turns (AO-7).
/// </summary>
internal sealed partial class NhAssistantTurnRunner
{
    /// <summary>
    /// The working memory of the turn's thread as its rules read it when they started, so a live rule script
    /// and its candidate in shadow read the same memory; read now, brought to the agent's schema, when the
    /// rules of the turn did not read it, as for a candidate in shadow of a skill without rules.
    /// </summary>
    private async Task<string?> RuleScriptMemoryAsync(NhAssistantTurnState state, CancellationToken cancellationToken)
    {
        if (state.RuleMemory is { } read)
        {
            return read.Json;
        }

        var agentTurn = state.AgentTurn!;
        if (!agentTurn.Options.HasMemory)
        {
            return null;
        }

        var memory = services.GetRequiredService<NhAssistantMemoryService>();
        await memory.PrepareAsync(agentTurn.Thread, agentTurn.Options, cancellationToken);
        var snapshot = await memory.GetAsync(agentTurn.Thread.ConversationId, cancellationToken);
        state.RuleMemory = new NhAssistantRuleMemorySnapshot(snapshot.Json);
        return snapshot.Json;
    }
}
