using NewHeap.Platform.AI.Chat.AspNet;
using SampleProjectManagement.Api.Services;

namespace SampleProjectManagement.Api.Composition;

/// <summary>
/// SPM-425: the messaging channel and the team channel receive what their conversations get (EC-4). The platform
/// records a chat once a person's turn reached it through <see cref="SampleAssistantMessagingChannel"/>, and a
/// project's channel thread once the team channel (<see cref="SampleTeamChannel"/>) opened it, wrote in it or kept
/// a message there. It writes what every later turn brings to an outbox in the transaction that ends the turn, and
/// hands it to <see cref="SampleAssistantChannelDeliveries"/> as a background operation of
/// <c>AddAssistantAgentRuns</c>, at least once: a chat numbered for its person, a channel thread once for everyone
/// in the channel, whoever wrote. The filter names both channels, so turns through the application's other
/// channels record nothing.
/// </summary>
public static class SampleAssistantChannelDeliveriesComposition
{
    public static IServiceCollection AddSampleAssistantChannelDeliveries(this IServiceCollection services)
    {
        // The messaging app's chats as the channel keeps them, and the provider it posts to; an application
        // keeps the first in its own tables and calls the second over HTTP.
        services.AddSingleton<SampleMessagingChats>();
        services.AddSingleton<SampleMessagingProvider>();
        services.AddNewHeapAssistant(assistant => assistant
            .AddConversationDeliveryHandler<SampleAssistantChannelDeliveries>(filter => filter
                .ForChannels(SampleAssistantMessagingChannel.Channel, SampleTeamChannelComposition.Channel)));
        return services;
    }
}
