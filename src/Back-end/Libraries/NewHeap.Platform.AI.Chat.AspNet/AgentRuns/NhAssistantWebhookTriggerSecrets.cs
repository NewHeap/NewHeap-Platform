using System.Buffers.Text;
using System.Security.Cryptography;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.AI.Chat.Runs;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.AspNet.AgentRuns;

/// <summary>
/// The secrets of webhook triggers defined as data (AO-10) for administrators: a secret is generated with
/// the trigger and given out once, to the administrator who fetches it or who rotates it. Both calls are
/// audited without the secret (<see cref="NhAssistantAuditEventKind.AdminAgentWebhookSecretFetched"/>,
/// <see cref="NhAssistantAuditEventKind.AdminAgentWebhookSecretRotated"/>). The administration endpoints
/// <c>POST admin/agents/{id}/triggers/{triggerId}/webhook-secret</c> and <c>.../webhook-secret/rotate</c>
/// call it behind the administration policy; the agent builder never does.
/// </summary>
public interface INhAssistantWebhookTriggerSecrets
{
    /// <summary>
    /// Gives out the secret of the webhook trigger once: after the trigger was created or imported, until an
    /// administrator fetched it. Fails with <c>assistant-trigger-not-found</c> when the agent has no such
    /// webhook trigger, and with <c>assistant-webhook-secret-fetched</c> when the secret was given out before:
    /// rotate it for a new one.
    /// </summary>
    Task<TaskResult<NhAssistantWebhookSecretDto>> FetchAsync(
        string agentId,
        string triggerId,
        string actorId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces the secret of the webhook trigger with a new one, which the result gives out at once; the
    /// previous secret still verifies calls for the period the code chose
    /// (<see cref="NhAssistantWebhookTriggerCeiling.PreviousSecretValidFor"/>), so the calling system can
    /// switch without losing calls. Fails with <c>assistant-trigger-not-found</c> when the agent has no such
    /// webhook trigger, and with <c>assistant-version-conflict</c> when the secret changed in the meantime.
    /// </summary>
    Task<TaskResult<NhAssistantWebhookSecretDto>> RotateAsync(
        string agentId,
        string triggerId,
        string actorId,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Generates, protects and reads the secrets of webhook triggers defined as data with ASP.NET Data
/// Protection. A plain secret leaves this class only in the one response that gives it out and as the key
/// that verifies a call.
/// </summary>
internal sealed class NhAssistantWebhookSecretFactory(IDataProtectionProvider provider, IServiceProvider services)
{
    public const string Purpose = "NewHeap.AI.Assistant.WebhookTrigger.v1";

    private readonly IDataProtector _protector = provider.CreateProtector(Purpose);

    /// <summary>
    /// The application's clock (a registered <see cref="TimeProvider"/>, otherwise the system clock), on which
    /// the previous secret of a rotation stops verifying calls.
    /// </summary>
    public TimeProvider Clock => services.GetService<TimeProvider>() ?? TimeProvider.System;

    /// <summary>
    /// A new secret: 32 random bytes as 43 characters of base64url.
    /// </summary>
    public static string Generate()
    {
        return Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(32));
    }

    /// <summary>
    /// A new secret of a trigger, protected, which waits to be fetched.
    /// </summary>
    public AssistantAgentWebhookSecret Create(string actorId)
    {
        return new AssistantAgentWebhookSecret
        {
            ProtectedSecret = Protect(Generate()),
            CreatedAt = Clock.GetUtcNow(),
            CreatedBy = actorId
        };
    }

    public string Protect(string secret)
    {
        return _protector.Protect(secret);
    }

    /// <summary>
    /// The plain secret, or <see langword="null"/> when the key ring no longer has its key: the trigger then
    /// needs a rotation.
    /// </summary>
    public string? Unprotect(string? protectedSecret)
    {
        if (string.IsNullOrEmpty(protectedSecret))
        {
            return null;
        }

        try
        {
            return _protector.Unprotect(protectedSecret);
        }
        catch (CryptographicException)
        {
            return null;
        }
    }

    /// <summary>
    /// The address of a webhook trigger relative to the assistant's endpoints.
    /// </summary>
    public static string PathOf(string triggerId)
    {
        return "triggers/" + triggerId;
    }

    /// <summary>
    /// The full public address of a webhook trigger when the host has <see cref="NhAssistantOptions.PublicBaseUrl"/>
    /// (AO-25), read per call so a reloaded configuration applies; <see langword="null"/> otherwise.
    /// </summary>
    public string? AddressOf(string triggerId)
    {
        return NhAssistantPublicAddresses.WebhookAddressOf(
            services.GetService<IOptionsMonitor<NhAssistantOptions>>()?.CurrentValue.PublicBaseUrl,
            triggerId);
    }

    /// <summary>
    /// The address and the state of the secret of a webhook trigger, never the secret, with its full public
    /// <paramref name="address"/> when the host has one (AO-25).
    /// </summary>
    public static NhAssistantDataTriggerWebhookDto ToDto(string triggerId, AssistantAgentWebhookSecret? secret, string? address = null)
    {
        return new NhAssistantDataTriggerWebhookDto(
            PathOf(triggerId),
            secret is not null && secret.FetchedAt is null,
            secret?.CreatedAt,
            secret?.RotatedAt,
            secret?.PreviousProtectedSecret is null ? null : secret.PreviousValidUntil)
        {
            Address = address
        };
    }

    /// <summary>
    /// The ceiling of webhook triggers as data for the run catalog; <see langword="null"/> without one.
    /// </summary>
    public static NhAssistantWebhookTriggerCeilingDto? CeilingOf(NhAssistantWebhookTriggerCeiling? ceiling)
    {
        if (ceiling is null)
        {
            return null;
        }

        return new NhAssistantWebhookTriggerCeilingDto(
            ceiling.Agents.Order(StringComparer.Ordinal).ToArray(),
            ceiling.AgentsCreatedInAdministration,
            ceiling.MaxBodyBytes,
            ceiling.MaxCallsPerMinute,
            (int)ceiling.AllowedClockSkew.TotalSeconds,
            (int)ceiling.PreviousSecretValidFor.TotalSeconds);
    }
}

internal sealed class NhAssistantWebhookTriggerSecrets(
    NhAssistantRegistrationState registration,
    NhAssistantRunConfigurationStore store,
    NhAssistantWebhookSecretFactory secrets,
    NhAssistantAgentEvents events) : INhAssistantWebhookTriggerSecrets
{
    private const int MaxActorIdLength = 256;

    public async Task<TaskResult<NhAssistantWebhookSecretDto>> FetchAsync(
        string agentId,
        string triggerId,
        string actorId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(agentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(triggerId);
        if (InvalidActor(actorId) is { } invalid)
        {
            return TaskResult<NhAssistantWebhookSecretDto>.Failed(invalid);
        }

        var secret = await FindAsync(agentId, triggerId, cancellationToken);
        if (secret is null)
        {
            return TaskResult<NhAssistantWebhookSecretDto>.Failed(NhAssistantErrorCodes.TriggerNotFound, "The agent has no such webhook trigger.");
        }
        if (secret.FetchedAt is not null)
        {
            return TaskResult<NhAssistantWebhookSecretDto>.Failed(NhAssistantErrorCodes.WebhookSecretFetched, "The secret was given out already; rotate it for a new one.");
        }

        // A secret whose key the key ring lost can only be replaced.
        var plain = secrets.Unprotect(secret.ProtectedSecret);
        if (plain is null)
        {
            return TaskResult<NhAssistantWebhookSecretDto>.Failed(NhAssistantErrorCodes.WebhookSecretFetched, "The secret can no longer be read; rotate it for a new one.");
        }

        // Of two fetches at once, one gives the secret out.
        if (!await store.MarkWebhookSecretFetchedAsync(triggerId, secret.ConcurrencyStamp, actorId, secrets.Clock.GetUtcNow(), cancellationToken))
        {
            return TaskResult<NhAssistantWebhookSecretDto>.Failed(NhAssistantErrorCodes.WebhookSecretFetched, "The secret was given out already; rotate it for a new one.");
        }

        await events.WebhookSecretChangedAsync(agentId, triggerId, rotated: false, actorId, cancellationToken);
        return TaskResult<NhAssistantWebhookSecretDto>.Succeeded(new NhAssistantWebhookSecretDto(
            triggerId,
            plain,
            NhAssistantWebhookSecretFactory.PathOf(triggerId),
            secret.CreatedAt,
            secret.PreviousProtectedSecret is null ? null : secret.PreviousValidUntil)
        {
            Address = secrets.AddressOf(triggerId)
        });
    }

    public async Task<TaskResult<NhAssistantWebhookSecretDto>> RotateAsync(
        string agentId,
        string triggerId,
        string actorId,
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(agentId);
        ArgumentException.ThrowIfNullOrWhiteSpace(triggerId);
        if (InvalidActor(actorId) is { } invalid)
        {
            return TaskResult<NhAssistantWebhookSecretDto>.Failed(invalid);
        }

        var secret = await FindAsync(agentId, triggerId, cancellationToken);
        if (secret is null)
        {
            return TaskResult<NhAssistantWebhookSecretDto>.Failed(NhAssistantErrorCodes.TriggerNotFound, "The agent has no such webhook trigger.");
        }

        var plain = NhAssistantWebhookSecretFactory.Generate();
        var now = secrets.Clock.GetUtcNow();
        var keepFor = registration.WebhookTriggersAsData?.PreviousSecretValidFor ?? NhAssistantWebhookTriggerCeiling.DefaultPreviousSecretValidFor;
        var rotated = await store.RotateWebhookSecretAsync(
            triggerId,
            secret.ConcurrencyStamp,
            secrets.Protect(plain),
            now + keepFor,
            actorId,
            now,
            cancellationToken);
        if (rotated is null)
        {
            return TaskResult<NhAssistantWebhookSecretDto>.Failed(NhAssistantAdminErrorCodes.VersionConflict, "The secret changed in the meantime.");
        }

        await events.WebhookSecretChangedAsync(agentId, triggerId, rotated: true, actorId, cancellationToken);
        return TaskResult<NhAssistantWebhookSecretDto>.Succeeded(new NhAssistantWebhookSecretDto(
            triggerId,
            plain,
            NhAssistantWebhookSecretFactory.PathOf(triggerId),
            rotated.CreatedAt,
            rotated.PreviousValidUntil)
        {
            Address = secrets.AddressOf(triggerId)
        });
    }

    /// <summary>
    /// The secret of the agent's live webhook trigger, or <see langword="null"/> when the agent has no such
    /// trigger.
    /// </summary>
    private async Task<AssistantAgentWebhookSecret?> FindAsync(string agentId, string triggerId, CancellationToken cancellationToken)
    {
        var trigger = await store.FindTriggerAsync(triggerId, cancellationToken);
        if (trigger is null
            || !string.Equals(trigger.AgentId, agentId, StringComparison.Ordinal)
            || trigger.Source != NhAssistantDataTriggerSources.Webhook)
        {
            return null;
        }

        return await store.FindWebhookSecretAsync(triggerId, cancellationToken);
    }

    private static TaskResult? InvalidActor(string? actorId)
    {
        return string.IsNullOrWhiteSpace(actorId) || actorId.Length > MaxActorIdLength
            ? NhAssistantValidationErrors.Failed("actorId", NhAssistantFieldErrors.Invalid)
            : null;
    }
}
