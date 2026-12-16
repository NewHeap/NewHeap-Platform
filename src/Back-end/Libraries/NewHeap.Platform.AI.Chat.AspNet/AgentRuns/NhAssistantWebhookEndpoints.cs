using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NewHeap.Platform.Common;

namespace NewHeap.Platform.AI.Chat.AspNet.AgentRuns;

/// <summary>
/// <c>POST {prefix}/triggers/{triggerId}</c>: an external system fires a webhook trigger. The call
/// carries no user; it is authenticated by an HMAC-SHA256 signature over
/// <c>{timestamp}.{deliveryId}.{body}</c> with the trigger's shared secret. Calls older or newer
/// than five minutes are refused, and a delivery id starts at most one run.
/// </summary>
internal static class NhAssistantWebhookEndpoints
{
    public const string TimestampHeader = "X-NH-Timestamp";
    public const string SignatureHeader = "X-NH-Signature";
    public const string DeliveryHeader = "X-NH-Delivery";
    internal const int MaxBodyBytes = 64 * 1024;
    internal const int MinimumSecretLength = 32;
    internal static readonly TimeSpan MaxClockSkew = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Whether a configured secret may verify webhook calls: at least <see cref="MinimumSecretLength"/>
    /// characters and no <c>${Secrets:…}</c> reference left as text, which means the secret is missing
    /// and whose text anyone can read in the application's settings.
    /// </summary>
    internal static bool IsUsableSecret([NotNullWhen(true)] string? secret)
    {
        return !string.IsNullOrEmpty(secret)
            && secret.Length >= MinimumSecretLength
            && !NhConfigurationSecrets.IsUnresolvedReference(secret);
    }

    public static void Map(RouteGroupBuilder group)
    {
        group.MapPost("triggers/{triggerId}", ReceiveAsync)
            .AllowAnonymous()
            .WithName("NhAssistantFireWebhookTrigger")
            .WithSummary("Fire a webhook trigger")
            .WithDescription("Starts the trigger's agent for the subject the signed body names. Sign `{timestamp}.{deliveryId}.{body}` with HMAC-SHA256 and the shared secret, and send X-NH-Timestamp (Unix seconds), X-NH-Delivery and X-NH-Signature (sha256= plus the lowercase hex digest). A webhook trigger defined as data (UseWebhookTriggersAsData) verifies with the secret the platform gave out, or the previous one for a while after a rotation, within the limits of its ceiling: a stale timestamp answers 401 assistant-webhook-timestamp-invalid, a repeated delivery id 409 assistant-webhook-replayed, too many calls per minute 429 assistant-webhook-rate-limited, a body larger than the ceiling or than the payload limit 413, and a trigger the code no longer allows 403 assistant-webhook-trigger-not-allowed.")
            .Produces<NhAssistantTriggerReceiptDto>(StatusCodes.Status202Accepted)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status400BadRequest)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status401Unauthorized)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status403Forbidden)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status404NotFound)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status409Conflict)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status413PayloadTooLarge)
            .Produces<NhAssistantErrorDto>(StatusCodes.Status429TooManyRequests);
    }

    private static async Task<IResult> ReceiveAsync(
        string triggerId,
        HttpContext httpContext,
        NhAssistantRegistrationState registration)
    {
        var services = httpContext.RequestServices;
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(typeof(NhAssistantWebhookEndpoints));
        if (!registration.CodeTriggers.ContainsKey(triggerId) && registration.WebhookTriggersAsData is not null)
        {
            // A webhook trigger defined as data (AO-10) has its secret in the store and limits of its own.
            return await services.GetRequiredService<NhAssistantDataWebhookReceiver>().ReceiveAsync(triggerId, httpContext);
        }
        if (!registration.Triggers.TryGetValue(triggerId, out var trigger)
            || trigger.Source != NhAssistantTriggerSource.Webhook
            || trigger.WebhookSecret is null
            || trigger.WebhookSubject is null)
        {
            return NhAssistantEndpointRouteBuilderExtensions.Error(NhAssistantErrorCodes.TriggerNotFound);
        }

        var secret = trigger.WebhookSecret(services);
        if (!IsUsableSecret(secret))
        {
            logger.LogWarning("Webhook trigger {TriggerId} has no usable secret; its calls are refused.", triggerId);
            return NhAssistantEndpointRouteBuilderExtensions.Error(NhAssistantErrorCodes.TriggerNotFound);
        }

        if (httpContext.Request.ContentLength > MaxBodyBytes)
        {
            return NhAssistantEndpointRouteBuilderExtensions.Error(NhAssistantErrorCodes.WebhookPayloadTooLarge);
        }

        var body = await ReadBodyAsync(httpContext.Request, MaxBodyBytes, httpContext.RequestAborted);
        if (body is null)
        {
            return NhAssistantEndpointRouteBuilderExtensions.Error(NhAssistantErrorCodes.WebhookPayloadTooLarge);
        }

        var headers = httpContext.Request.Headers;
        var deliveryId = headers[DeliveryHeader].ToString();
        if (!Verify(
                secret,
                headers[TimestampHeader].ToString(),
                deliveryId,
                headers[SignatureHeader].ToString(),
                body,
                DateTimeOffset.UtcNow))
        {
            logger.LogInformation("A call of webhook trigger {TriggerId} was refused: missing, stale or wrong signature.", triggerId);
            return NhAssistantEndpointRouteBuilderExtensions.Error(NhAssistantErrorCodes.WebhookSignatureInvalid);
        }

        JsonElement root;
        try
        {
            using var document = JsonDocument.Parse(body);
            root = document.RootElement.Clone();
        }
        catch (JsonException)
        {
            return NhAssistantEndpointRouteBuilderExtensions.Error(NhAssistantErrorCodes.WebhookPayloadInvalid);
        }

        // The agent's state and the trigger's When filter decide before the subject is read.
        var triggers = services.GetRequiredService<NhAssistantAgentTriggers>();
        var delivery = new NhAssistantWebhookDelivery(deliveryId, root);
        var receipt = await triggers.RefuseEarlyAsync(trigger, delivery, null, httpContext.RequestAborted);
        if (receipt is null)
        {
            if (trigger.WebhookSubject(root) is null)
            {
                return NhAssistantEndpointRouteBuilderExtensions.Error(NhAssistantErrorCodes.SubjectInvalid);
            }

            receipt = await triggers.FireWebhookAsync(trigger, delivery, httpContext.RequestAborted);
        }

        // Shadow variants of the agent get the delivery too; the caller reads the live receipt.
        await triggers.MirrorWebhookAsync(trigger, delivery, httpContext.RequestAborted);

        return TypedResults.Json(
            new NhAssistantTriggerReceiptDto(receipt.TriggerId, receipt.Outcome, receipt.RunId, receipt.ConversationId, receipt.ReasonCode),
            NhAssistantAgentRunJsonSerializerContext.Default.NhAssistantTriggerReceiptDto,
            statusCode: StatusCodes.Status202Accepted);
    }

    /// <summary>
    /// Checks the timestamp window, the delivery id and the signature in constant time.
    /// </summary>
    internal static bool Verify(
        string secret,
        string timestamp,
        string deliveryId,
        string signature,
        byte[] body,
        DateTimeOffset now)
    {
        return Check([secret], timestamp, deliveryId, signature, body, now, MaxClockSkew) == NhAssistantWebhookCheck.Valid;
    }

    /// <summary>
    /// Checks the timestamp window first, then the delivery id and the signature against each of
    /// <paramref name="secrets"/> in constant time; a <see langword="null"/> secret is skipped. The same
    /// signing serves webhook triggers in code and as data, which also accept the previous secret of a
    /// rotation for a while.
    /// </summary>
    internal static NhAssistantWebhookCheck Check(
        IReadOnlyList<string?> secrets,
        string timestamp,
        string deliveryId,
        string signature,
        byte[] body,
        DateTimeOffset now,
        TimeSpan maxClockSkew)
    {
        if (!long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out var seconds))
        {
            return NhAssistantWebhookCheck.TimestampInvalid;
        }

        DateTimeOffset sentAt;
        try
        {
            sentAt = DateTimeOffset.FromUnixTimeSeconds(seconds);
        }
        catch (ArgumentOutOfRangeException)
        {
            return NhAssistantWebhookCheck.TimestampInvalid;
        }

        if ((now - sentAt).Duration() > maxClockSkew)
        {
            return NhAssistantWebhookCheck.TimestampInvalid;
        }
        if (!IsValidDeliveryId(deliveryId) || !signature.StartsWith("sha256=", StringComparison.Ordinal))
        {
            return NhAssistantWebhookCheck.SignatureInvalid;
        }

        var actual = Encoding.ASCII.GetBytes(signature["sha256=".Length..]);
        var valid = false;
        foreach (var secret in secrets)
        {
            if (secret is null)
            {
                continue;
            }

            var expected = Encoding.ASCII.GetBytes(Sign(secret, timestamp, deliveryId, body));
            // Every secret is compared, so the time does not tell which one matched.
            valid |= CryptographicOperations.FixedTimeEquals(expected, actual);
        }

        return valid ? NhAssistantWebhookCheck.Valid : NhAssistantWebhookCheck.SignatureInvalid;
    }

    /// <summary>
    /// The lowercase hex HMAC-SHA256 of <c>{timestamp}.{deliveryId}.{body}</c>.
    /// </summary>
    internal static string Sign(string secret, string timestamp, string deliveryId, byte[] body)
    {
        var prefix = Encoding.UTF8.GetBytes(timestamp + "." + deliveryId + ".");
        var material = new byte[prefix.Length + body.Length];
        prefix.CopyTo(material, 0);
        body.CopyTo(material, prefix.Length);
        return Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), material));
    }

    private static bool IsValidDeliveryId(string deliveryId)
    {
        return deliveryId.Length is > 0 and <= 100
               && deliveryId.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_' or '.' or ':');
    }

    /// <summary>
    /// The body, or <see langword="null"/> when it is larger than <paramref name="maxBytes"/>.
    /// </summary>
    internal static async Task<byte[]?> ReadBodyAsync(HttpRequest request, int maxBytes, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[8192];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > maxBytes)
            {
                return null;
            }

            buffer.Write(chunk, 0, read);
        }

        return buffer.ToArray();
    }
}

/// <summary>
/// What the check of a webhook call's timestamp and signature found.
/// </summary>
internal enum NhAssistantWebhookCheck
{
    Valid = 0,

    /// <summary>The timestamp is missing, malformed or outside the allowed clock skew.</summary>
    TimestampInvalid = 1,

    /// <summary>The delivery id or the signature is missing or malformed, or no secret signed the call.</summary>
    SignatureInvalid = 2
}
