using System.Text.RegularExpressions;
using NewHeap.Platform.AI.Chat;

namespace SampleProjectManagement.Api.Composition;

/// <summary>
/// SPM-321 and AO-28: the queue on this installation in which an agent's escalations land, data that names
/// something of one installation only: another installation of the sample has queues of its own. The sample
/// registers it as an entry of agent metadata with <c>HostOwn()</c>, so an agent package export leaves an agent's
/// queue out, as JSON and as a folder of files, and names it in its warnings (<c>host-own-metadata</c>), while an
/// import never writes, links or removes the importing installation's own queue. Without the flag every
/// application had to strip its own entries from an export by hand.
/// </summary>
public static partial class SampleAgentEscalationQueueComposition
{
    /// <summary>
    /// The entry's name.
    /// </summary>
    public const string Entry = "escalation-queue";

    /// <summary>
    /// Registers the escalation queue: at most 256 bytes, a lowercase dash-case queue name
    /// (<c>value.queue: unknown-queue</c> otherwise), kept on this host. Register it once per host.
    /// </summary>
    public static NhAssistantBuilder AddSampleAgentEscalationQueue(this NhAssistantBuilder assistant)
    {
        ArgumentNullException.ThrowIfNull(assistant);
        return assistant.AddAgentMetadata<SampleAgentEscalationQueue>(Entry, entry => entry
            .MaxBytes(256)
            .Validate((value, errors) =>
            {
                if (value.Queue is null || !QueueName().IsMatch(value.Queue))
                {
                    errors.Add("queue", "unknown-queue");
                }
            })
            .HostOwn());
    }

    [GeneratedRegex("^[a-z][a-z0-9]*(-[a-z0-9]+)*$", RegexOptions.CultureInvariant)]
    private static partial Regex QueueName();
}

/// <summary>
/// The queue on this installation in which an agent's escalations land, such as <c>escalations-north</c>.
/// </summary>
public sealed record SampleAgentEscalationQueue(string Queue);
