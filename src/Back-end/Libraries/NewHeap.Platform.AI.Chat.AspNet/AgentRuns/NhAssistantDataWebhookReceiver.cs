using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;

namespace NewHeap.Platform.AI.Chat.AspNet.AgentRuns;

/// <summary>
/// Receives a call of a webhook trigger defined as data (AO-10) at <c>POST {prefix}/triggers/{triggerId}</c>.
/// The call carries no user. In order: the trigger has a secret (404), the body fits the ceiling (413), the
/// timestamp is within the allowed clock skew (401 <c>assistant-webhook-timestamp-invalid</c>), the secret
/// signed it, or the previous secret while a rotation keeps it valid (401
/// <c>assistant-webhook-signature-invalid</c>), the body is JSON (400) whose payload fits the limit of
/// rules (413), the trigger is in effect (404, or 403 when the code no longer allows it), the delivery id is
/// new (409 <c>assistant-webhook-replayed</c>) and the trigger is within its calls per minute (429). Then the
/// agent's state decides as for every trigger, the mapped field names the subject (400
/// <c>assistant-subject-invalid</c>), and the live version fires with its shadow variants and its candidate
/// next to it. A trigger starts in shadow like every data trigger.
/// </summary>
internal sealed class NhAssistantDataWebhookReceiver(
    NhAssistantRegistrationState registration,
    NhAssistantRunConfigurations configurations,
    NhAssistantRunConfigurationStore store,
    NhAssistantWebhookSecretFactory secrets,
    NhAssistantAgentTriggers triggers,
    IServiceProvider services,
    ILogger<NhAssistantDataWebhookReceiver> logger)
{
    public async Task<IResult> ReceiveAsync(string triggerId, HttpContext httpContext)
    {
        var cancellationToken = httpContext.RequestAborted;
        if (registration.WebhookTriggersAsData is not { } ceiling)
        {
            return Error(NhAssistantErrorCodes.TriggerNotFound);
        }
        if (httpContext.Request.ContentLength > ceiling.MaxBodyBytes)
        {
            return Error(NhAssistantErrorCodes.WebhookPayloadTooLarge);
        }

        var secret = await store.FindWebhookSecretAsync(triggerId, cancellationToken);
        if (secret is null)
        {
            return Error(NhAssistantErrorCodes.TriggerNotFound);
        }

        // The previous secret of a rotation verifies calls until the period the code chose ends, on the
        // application's clock.
        var current = secrets.Unprotect(secret.ProtectedSecret);
        var previous = secret.PreviousValidUntil > secrets.Clock.GetUtcNow() ? secrets.Unprotect(secret.PreviousProtectedSecret) : null;
        if (current is null && previous is null)
        {
            logger.LogWarning("Webhook trigger {TriggerId} has no readable secret; its calls are refused until it is rotated.", triggerId);
            return Error(NhAssistantErrorCodes.TriggerNotFound);
        }

        var body = await NhAssistantWebhookEndpoints.ReadBodyAsync(httpContext.Request, ceiling.MaxBodyBytes, cancellationToken);
        if (body is null)
        {
            return Error(NhAssistantErrorCodes.WebhookPayloadTooLarge);
        }

        var headers = httpContext.Request.Headers;
        var deliveryId = headers[NhAssistantWebhookEndpoints.DeliveryHeader].ToString();
        var check = NhAssistantWebhookEndpoints.Check(
            [current, previous],
            headers[NhAssistantWebhookEndpoints.TimestampHeader].ToString(),
            deliveryId,
            headers[NhAssistantWebhookEndpoints.SignatureHeader].ToString(),
            body,
            DateTimeOffset.UtcNow,
            ceiling.AllowedClockSkew);
        if (check != NhAssistantWebhookCheck.Valid)
        {
            logger.LogInformation("A call of webhook trigger {TriggerId} was refused ({Check}).", triggerId, check);
            return Error(check == NhAssistantWebhookCheck.TimestampInvalid
                ? NhAssistantErrorCodes.WebhookTimestampInvalid
                : NhAssistantErrorCodes.WebhookSignatureInvalid);
        }

        JsonElement root;
        try
        {
            using var document = JsonDocument.Parse(body);
            root = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return Error(NhAssistantErrorCodes.WebhookPayloadInvalid);
        }

        // The body reaches rules as the event's payload, compact, within the limit in effect (AO-6).
        var payload = JsonSerializer.Serialize(root);
        if (payload.Length > NhAssistantLimitResolver.CurrentOf(services).MaxInputPayloadCharacters)
        {
            return Error(NhAssistantErrorCodes.WebhookPayloadTooLarge);
        }

        await configurations.EnsureCurrentAsync(cancellationToken);
        var live = registration.Triggers.TryGetValue(triggerId, out var liveTrigger)
                   && liveTrigger.DataVersion is not null
                   && liveTrigger.Source == NhAssistantTriggerSource.Webhook
            ? liveTrigger
            : null;
        var candidate = registration.TriggerCandidates.TryGetValue(triggerId, out var candidateTrigger)
                        && candidateTrigger.Source == NhAssistantTriggerSource.Webhook
            ? candidateTrigger
            : null;
        if ((live ?? candidate) is not { } primary)
        {
            return Error(IsOutsideCeiling(triggerId) ? NhAssistantErrorCodes.WebhookTriggerNotAllowed : NhAssistantErrorCodes.TriggerNotFound);
        }

        var recorded = await store.RecordWebhookDeliveryAsync(
            triggerId,
            deliveryId,
            DateTimeOffset.UtcNow,
            ceiling.MaxCallsPerMinute,
            ceiling.DeliveryRetention,
            cancellationToken);
        if (recorded != NhAssistantWebhookDeliveryOutcome.Recorded)
        {
            logger.LogInformation("A call of webhook trigger {TriggerId} was refused ({Outcome}).", triggerId, recorded);
            return Error(recorded == NhAssistantWebhookDeliveryOutcome.Replayed
                ? NhAssistantErrorCodes.WebhookReplayed
                : NhAssistantErrorCodes.WebhookRateLimited);
        }

        // The agent's state decides before the subject is read, as for a webhook trigger in code.
        var delivery = new NhAssistantWebhookDelivery(deliveryId, root);
        var receipt = await triggers.RefuseEarlyAsync(primary, delivery, null, cancellationToken);
        NhAiSubjectRef? subject = null;
        if (receipt is null)
        {
            subject = primary.WebhookSubject?.Invoke(root);
            if (subject is null)
            {
                return Error(NhAssistantErrorCodes.SubjectInvalid);
            }

            receipt = await triggers.FireDataWebhookAsync(primary, delivery, subject, payload, cancellationToken);
        }

        if (live is not null)
        {
            // Shadow variants of the agent get the delivery too, and the candidate fires next to the live
            // version; the caller reads the live receipt.
            subject ??= live.WebhookSubject?.Invoke(root);
            if (subject is not null)
            {
                await triggers.MirrorDataWebhookAsync(live, delivery, subject, payload, cancellationToken);
            }
            if (candidate is not null)
            {
                await triggers.FireDataWebhookCandidateAsync(candidate, delivery, payload, cancellationToken);
            }
        }

        return TypedResults.Json(
            new NhAssistantTriggerReceiptDto(receipt.TriggerId, receipt.Outcome, receipt.RunId, receipt.ConversationId, receipt.ReasonCode),
            NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantTriggerReceiptDto,
            statusCode: StatusCodes.Status202Accepted);
    }

    /// <summary>
    /// Whether the trigger is out of effect because the code no longer allows it.
    /// </summary>
    private bool IsOutsideCeiling(string triggerId)
    {
        return registration.Snapshot?.Problems.Any(problem => problem.Id == triggerId
                                                              && problem.Kind is NhAssistantRunConfigurationProblems.TriggerKind
                                                                  or NhAssistantRunConfigurationProblems.TriggerCandidateKind
                                                              && problem.Code == NhAssistantRunConfigurationProblems.OutsideCeiling) == true;
    }

    private static IResult Error(string code)
    {
        return NhAssistantEndpointRouteBuilderExtensions.Error(code);
    }
}
