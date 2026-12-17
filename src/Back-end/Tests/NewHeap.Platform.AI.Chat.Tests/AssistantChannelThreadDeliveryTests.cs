using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NewHeap.Platform.AI.AspNet;
using NewHeap.Platform.AI.Chat.AspNet;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Tests.Infrastructure;
using NewHeap.Platform.AI.Test;
using NewHeap.Platform.AspNet.Common.Services.BackgroundOperations;
using NewHeap.Platform.Common.Models;
using NSubstitute;
using Xunit;

namespace NewHeap.Platform.AI.Chat.Tests;

/// <summary>
/// Conversation delivery of channel threads (EC-4 with EC-1, EC-6 and EC-7): a thread the application's channel
/// reaches (<c>UseChannelThreads</c>) is delivered once to the channel's audience, with one sequence, whoever wrote
/// in it: an author the application does not know, a person, or the agent's own run after a context message. The
/// content is what the thread shows the channel, without what a call returned with the agent's own rights. A
/// context message itself delivers nothing. On both relational providers.
/// </summary>
public sealed class AssistantChannelThreadDeliveryTests(AssistantDatabaseFixture database) : IClassFixture<AssistantDatabaseFixture>
{
    private const string AgentId = "project-assistant";
    private const string TeamChannel = "team-channel";
    private const string Member = "member-1";

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_channel_thread_is_delivered_once_to_the_channels_audience_whoever_writes_with_one_sequence(AssistantTestProvider provider)
    {
        var model = new NhAiScriptedChatClient()
            .RespondWithFunctionCall("projects_search_v1", new { input = new { query = "roadmap" } }, "call-search")
            .RespondWithText("The roadmap project exists.")
            .RespondWithText("Its owner decides about it.");
        await using var app = await StartAsync(provider, model);
        var subject = new NhAiSubjectRef("project", Guid.NewGuid().ToString());
        var guest = new NhAssistantExternalAuthor(TeamChannel, "guest-7", "Pat Guest");

        // The channel opens the thread for a guest: from now on it shows the thread to everyone in it.
        var threadId = (await OpenAsync(app, guest, subject)).Data!.ConversationId;
        var reached = Assert.Single(await ReadChannelsAsync(app, threadId));
        Assert.Equal((TeamChannel, AssistantConversationChannel.ChannelAudience), (reached.Channel, reached.ActorId));

        // An author the application does not know writes; the turn runs on the agent's own rights.
        Assert.Equal(NhAssistantTurnStatuses.Completed, (await SendAsync(app, guest, threadId, "@assistant Is there a roadmap project?")).Data!.Status);
        await DeliverAsync(app);
        var first = Recorder(app).Taken.ToArray();
        Assert.Equal([1L, 2L], first.Select(item => item.Sequence));
        Assert.Equal(
            [NhAssistantConversationDeliveryKinds.Message, NhAssistantConversationDeliveryKinds.TurnEnded],
            first.Select(item => item.Kind));
        Assert.All(first, item => Assert.Equal(
            (threadId, TeamChannel, (string?)null, NhAssistantConversationDeliveryAudiences.Channel, NhAssistantConversationKinds.Thread, false),
            (item.ConversationId, item.Channel, item.ReaderActorId, item.Audience, item.ConversationKind, item.Withheld)));
        Assert.Equal("The roadmap project exists.", TextOf(first[0].Message!));
        // What the search returned with the agent's own rights stays out of what the channel shows.
        var search = Assert.Single(first[0].Message!.Parts.OfType<NhAssistantToolCallPartDto>());
        Assert.True(search.Restricted);
        Assert.Null(search.ResultPreview);

        // A person writes in the same thread: the channel's audience gets it, with the next numbers.
        Assert.Equal(NhAssistantTurnStatuses.Completed, (await SendAsync(app, Person(Member), threadId, "@assistant Who decides about it?")).Data!.Status);
        await DeliverAsync(app);
        var second = Recorder(app).Taken.Skip(2).ToArray();
        Assert.Equal([3L, 4L], second.Select(item => item.Sequence));
        Assert.Equal("Its owner decides about it.", TextOf(second[0].Message!));
        Assert.All(second, item => Assert.Equal((string?)null, item.ReaderActorId));
        // One row for the channel: no person of the thread is reached on their own.
        Assert.Single(await ReadChannelsAsync(app, threadId));
    }

    [Theory]
    [InlineData(AssistantTestProvider.SqlServer)]
    [InlineData(AssistantTestProvider.PostgreSql)]
    public async Task A_context_message_delivers_nothing_and_the_run_that_answers_after_it_is_delivered(AssistantTestProvider provider)
    {
        var model = new NhAiScriptedChatClient().RespondWithText("The launch moved to Friday, so the review moves too.");
        await using var app = await StartAsync(provider, model);
        var subject = new NhAiSubjectRef("project", Guid.NewGuid().ToString());
        var threadId = (await OpenAsync(app, Person(Member), subject)).Data!.ConversationId;

        var kept = await PostContextAsync(app, new NhAssistantExternalAuthor(TeamChannel, "guest-9", "Sam Guest"), threadId, "The launch moved to Friday.");

        Assert.True(kept.Success);
        Assert.Empty(Operations(app).Requests);
        Assert.Empty(await ReadDeliveriesAsync(app, threadId));

        // The application's own event lets the agent join in: its run answers in the thread, and the channel gets it.
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var started = await scope.ServiceProvider.GetRequiredService<INhAssistantAgentTriggers>().StartAsync(
                new NhAssistantAgentStart(AgentId, subject) { Message = "Someone in the team channel wrote about the launch." });
            Assert.NotNull(started.RunId);
            var operation = ActivatorUtilities.CreateInstance<NhAssistantAgentRunOperation>(scope.ServiceProvider);
            var context = Substitute.For<INhBackgroundOperationContext>();
            context.AttemptNumber.Returns(1);
            await operation.ExecuteAsync(new NhAssistantAgentRunRequest(started.RunId!.Value), context, CancellationToken.None);
        }

        await DeliverAsync(app);
        var delivered = Recorder(app).Taken.ToArray();
        Assert.Equal([1L, 2L], delivered.Select(item => item.Sequence));
        Assert.Equal("The launch moved to Friday, so the review moves too.", TextOf(delivered[0].Message!));
        Assert.All(delivered, item => Assert.Equal(NhAssistantConversationDeliveryAudiences.Channel, item.Audience));
    }

    private Task<AssistantWebApplication> StartAsync(AssistantTestProvider provider, IChatClient model)
    {
        return AssistantWebApplication.StartAsync(
            database,
            model,
            provider: provider,
            configure: services =>
            {
                services.AddSingleton(new TestSubjects());
                services.AddSingleton<DeliveryRecorder>();
                services.AddSingleton<RecordingDeliveryOperations>();
                services.AddSingleton(serviceProvider => serviceProvider.GetRequiredService<RecordingDeliveryOperations>().Service);
                services.Replace(ServiceDescriptor.Singleton<INhAiPrincipalFactory, TestPrincipalFactory>());
                // Runs and deliveries are run by the test: the startup check would require their background operations.
                services.Remove(services.Single(descriptor => descriptor.ImplementationType == typeof(NhAssistantStartupValidator)));
            },
            assistantBuilder: assistant => assistant
                .AddSubjectType<TestSubjectResolver>()
                .ConfigureAgent(AgentId, run => run
                    .WorksOn("project")
                    .Grant("projects.*"))
                .UseChannelThreads(channels => channels
                    .ForAgent(AgentId, agent => agent
                        .AllowExternalAuthors(new NhAssistantChannelLimits(PerThreadPerDay: 5, MaxMessageChars: 500))
                        .AllowContextMessages(new NhAssistantChannelLimits(PerThreadPerDay: 5, MaxMessageChars: 500)))
                    .ForSubjectTypes("project")
                    .Channel(TeamChannel, "Team channel"))
                .AddConversationDeliveryHandler<RecordingDeliveryHandler>(filter => filter.ForChannels(TeamChannel)));
    }

    private static async Task<TaskResult<NhAssistantChannelThread>> OpenAsync(AssistantWebApplication app, NhAssistantExternalAuthor author, NhAiSubjectRef subject)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INhAssistantConversationTurns>()
            .OpenThreadAsync(author, AgentId, subject, new NhAssistantConversationTurnOptions(author.Channel));
    }

    private static async Task<TaskResult<NhAssistantChannelThread>> OpenAsync(AssistantWebApplication app, NhAssistantDecidingPerson person, NhAiSubjectRef subject)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INhAssistantConversationTurns>()
            .OpenThreadAsync(person, AgentId, subject, new NhAssistantConversationTurnOptions(TeamChannel));
    }

    private static async Task<TaskResult<NhAssistantConversationTurnResult>> SendAsync(AssistantWebApplication app, NhAssistantExternalAuthor author, Guid threadId, string text)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INhAssistantConversationTurns>()
            .SendAsync(author, threadId, new NhAssistantConversationMessage(text), new NhAssistantConversationTurnOptions(author.Channel));
    }

    private static async Task<TaskResult<NhAssistantConversationTurnResult>> SendAsync(AssistantWebApplication app, NhAssistantDecidingPerson person, Guid threadId, string text)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INhAssistantConversationTurns>()
            .SendAsync(person, threadId, new NhAssistantConversationMessage(text), new NhAssistantConversationTurnOptions(TeamChannel));
    }

    private static async Task<TaskResult<NhAssistantContextMessageReceipt>> PostContextAsync(AssistantWebApplication app, NhAssistantExternalAuthor author, Guid threadId, string text)
    {
        await using var scope = app.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<INhAssistantConversationTurns>()
            .PostContextAsync(author, threadId, new NhAssistantConversationMessage(text), new NhAssistantConversationTurnOptions(author.Channel));
    }

    /// <summary>
    /// Runs the deliveries queued since the last call as their background operation would, in order.
    /// </summary>
    private static async Task DeliverAsync(AssistantWebApplication app)
    {
        while (Operations(app).Pending.TryDequeue(out var request))
        {
            await using var scope = app.Services.CreateAsyncScope();
            var operation = ActivatorUtilities.CreateInstance<NhAssistantConversationDeliveryOperation>(scope.ServiceProvider);
            var context = Substitute.For<INhBackgroundOperationContext>();
            context.AttemptNumber.Returns(1);
            Assert.True((await operation.ExecuteAsync(request, context, CancellationToken.None)).Success);
        }
    }

    private static async Task<IReadOnlyList<AssistantConversationChannel>> ReadChannelsAsync(AssistantWebApplication app, Guid conversationId)
    {
        await using var context = app.Services.GetRequiredService<NhAssistantDbContextFactory>().CreateDbContext();
        return await context.ConversationChannels.AsNoTracking().Where(item => item.ConversationId == conversationId).ToListAsync();
    }

    private static async Task<IReadOnlyList<AssistantConversationDelivery>> ReadDeliveriesAsync(AssistantWebApplication app, Guid conversationId)
    {
        await using var context = app.Services.GetRequiredService<NhAssistantDbContextFactory>().CreateDbContext();
        return await context.ConversationDeliveries.AsNoTracking().Where(item => item.ConversationId == conversationId).ToListAsync();
    }

    private static DeliveryRecorder Recorder(AssistantWebApplication app)
    {
        return app.Services.GetRequiredService<DeliveryRecorder>();
    }

    private static RecordingDeliveryOperations Operations(AssistantWebApplication app)
    {
        return app.Services.GetRequiredService<RecordingDeliveryOperations>();
    }

    private static NhAssistantDecidingPerson Person(string user)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, user), new("permission", "assistant") };
        return new NhAssistantDecidingPerson(new ClaimsPrincipal(new ClaimsIdentity(claims, TeamChannel)), user, null);
    }

    private static string TextOf(NhAssistantMessageDto message)
    {
        return string.Concat(message.Parts.OfType<NhAssistantTextPartDto>().Select(part => part.Text));
    }
}
