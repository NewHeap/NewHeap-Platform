using NewHeap.Platform.AI.Chat.AspNet;
using SampleProjectManagement.Api.Services;

namespace SampleProjectManagement.Api.Composition;

/// <summary>
/// SPM-425: the messaging channel receives what its chats get (EC-4). The platform records a chat once a person's
/// turn reached it through <see cref="SampleAssistantMessagingChannel"/>, writes what every later turn brings to
/// an outbox in the transaction that ends the turn, and hands it to <see cref="SampleAssistantChannelDeliveries"/>
/// as a background operation of <c>AddAssistantAgentRuns</c>, at least once and numbered per chat and person.
/// The filter names the messaging channel, so turns through the application's other channels record nothing.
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
                .ForChannels(SampleAssistantMessagingChannel.Channel)));
        return services;
    }
}
