using NewHeap.Platform.AI.Chat;
using NewHeap.Platform.AI.Chat.AspNet;
using SampleProjectManagement.Core.Services;

namespace SampleProjectManagement.Api.Composition;

/// <summary>
/// SPM-417: the gateway resources an administrator may compose subject sets over, without a developer. Code
/// declares which resource lists which objects and which field holds their id; an administrator chooses the
/// filters and order the gateway offers for it and the most projects a tick starts, and a data schedule names
/// the set as it names one in code. Every tick reads the set with the delegated gateway reads of the agent the
/// schedule starts, so the API lists only the projects the agent's technical account may read through the
/// resource, and an agent never starts on another.
/// </summary>
public static class SampleSubjectSetsComposition
{
    /// <summary>Every project the reading account may view.</summary>
    public const string ProjectSource = "project";

    /// <summary>The projects the reading account owns (<c>GET projects/mine</c>).</summary>
    public const string OwnProjectSource = "project-mine";

    /// <summary>The most projects a set over either source may start per tick.</summary>
    public const int MaxProjectsPerTick = 50;

    public static IServiceCollection AddSampleSubjectSets(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);
        // Call it after AddSampleAiBridge, whose gateway publishes the resources; startup checks them.
        services.AddNewHeapAssistant(assistant => assistant
            .AddGatewaySubjectSource(ProjectSource, ProjectSubjects.Type, "id", MaxProjectsPerTick)
            .AddGatewaySubjectSource(OwnProjectSource, ProjectSubjects.Type, "id", MaxProjectsPerTick));
        return services;
    }
}
