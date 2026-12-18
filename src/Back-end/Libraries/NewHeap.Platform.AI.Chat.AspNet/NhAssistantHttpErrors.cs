using System.Collections.Frozen;
using Microsoft.AspNetCore.Http;
using NewHeap.Platform.AI.Chat.AspNet.AgentRuns;
using NewHeap.Platform.AI.Chat.Persistence;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.AspNet;

/// <summary>
/// The one mapping of assistant failure codes to HTTP statuses, for every assistant endpoint: the
/// chat, the administration, agent runs, subjects, run histories, boards, MCP connections and OAuth.
/// Every code has exactly one status; an endpoint never chooses another status for a code. The
/// error body carries the code, its localization key and the field errors of the result. Applications
/// read the table through the public <see cref="NhAssistantHttpStatuses"/>, which the endpoints'
/// responses use too.
/// </summary>
internal static class NhAssistantHttpErrors
{
    private static readonly FrozenDictionary<string, int> Statuses = Build();

    /// <summary>
    /// The HTTP status of <paramref name="code"/>; <see cref="NhAssistantHttpStatuses.UnknownCodeStatus"/>
    /// for a code the table does not know, such as one an application's resolver returned.
    /// </summary>
    public static int StatusOf(string code)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        return Statuses.TryGetValue(code, out var status) ? status : NhAssistantHttpStatuses.UnknownCodeStatus;
    }

    /// <summary>
    /// Whether the table names <paramref name="code"/> explicitly; every code of the assistant does.
    /// </summary>
    public static bool IsClassified(string code)
    {
        return Statuses.ContainsKey(code);
    }

    /// <summary>
    /// The error response of a failed result: its code with the code's status, and its field errors.
    /// A result without a code but with field errors is <c>assistant-validation</c>.
    /// </summary>
    public static IResult Failure(TaskResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var fieldErrors = NhAssistantResults.FieldErrorsOf(result);
        var code = NhAssistantResults.CodeOf(result)
            ?? (fieldErrors.Count > 0 ? NhAssistantAdminErrorCodes.ValidationFailed : NhAssistantErrorCodes.TurnFailed);
        return Error(code, fieldErrors);
    }

    /// <summary>
    /// The error response of <paramref name="code"/> with its status.
    /// </summary>
    public static IResult Error(string code)
    {
        return Error(code, null);
    }

    /// <summary>
    /// The error response of <paramref name="code"/> with its status and field errors.
    /// </summary>
    public static IResult Error(string code, IReadOnlyDictionary<string, string[]>? fieldErrors)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        return TypedResults.Json(
            new NhAssistantErrorDto(code, NhAssistantErrorCodes.MessageKey(code), fieldErrors is { Count: > 0 } ? fieldErrors : null),
            NhAssistantJsonSerializerContext.Default.NhAssistantErrorDto,
            statusCode: NhAssistantHttpStatuses.Of(code));
    }

    private static FrozenDictionary<string, int> Build()
    {
        var statuses = new Dictionary<string, int>(StringComparer.Ordinal);
        Add(statuses, StatusCodes.Status400BadRequest,
            NhAssistantErrorCodes.MessageInvalid,
            NhAssistantErrorCodes.MessageTooLong,
            NhAssistantErrorCodes.TitleInvalid,
            NhAssistantErrorCodes.ApprovalDecisionInvalid,
            NhAssistantErrorCodes.ExecutionReportInvalid,
            NhAssistantErrorCodes.ApprovalExpired,
            NhAssistantErrorCodes.ApprovalInvalid,
            NhAssistantErrorCodes.BudgetExhausted,
            NhAssistantErrorCodes.ToolCallLimitReached,
            NhAssistantErrorCodes.TurnTimeout,
            NhAssistantErrorCodes.ModelUnavailable,
            NhAssistantErrorCodes.ClassificationNotPermitted,
            NhAssistantErrorCodes.ModelRegionDenied,
            NhAssistantErrorCodes.FileReferenceInvalid,
            NhAssistantErrorCodes.FileUploadInvalid,
            NhAssistantErrorCodes.FileTooManyPages,
            NhAssistantErrorCodes.FileCountLimit,
            NhAssistantErrorCodes.FileTokenLimit,
            NhAssistantErrorCodes.TurnFailed,
            NhAssistantErrorCodes.PushSubscriptionInvalid,
            NhAssistantErrorCodes.SubjectInvalid,
            NhAssistantErrorCodes.SubjectRequired,
            NhAssistantErrorCodes.RunTokenLimit,
            NhAssistantErrorCodes.ServiceAccountNotFound,
            NhAssistantErrorCodes.SkillVersionGone,
            NhAssistantErrorCodes.RunOperationCancelled,
            NhAssistantErrorCodes.RunOperationStalled,
            NhAssistantErrorCodes.RunOperationEnded,
            NhAssistantErrorCodes.SkillNotAvailable,
            NhAssistantErrorCodes.SkillSwitchLimit,
            NhAssistantErrorCodes.RunNotRetryable,
            NhAssistantErrorCodes.RunFilterInvalid,
            NhAssistantErrorCodes.BoardScopeInvalid,
            NhAssistantErrorCodes.ProposalAlreadyOpen,
            NhAssistantErrorCodes.ProposalRecentlyRejected,
            NhAssistantErrorCodes.ProposalSuperseded,
            NhAssistantErrorCodes.ProposalSubjectGone,
            NhAssistantErrorCodes.ProposalWithdrawnByAdministrator,
            NhAssistantErrorCodes.ProposalRefused,
            NhAssistantErrorCodes.ProposalPlaced,
            NhAssistantErrorCodes.ProposalNotPlaced,
            NhAssistantErrorCodes.ProposalNotNeeded,
            NhAssistantErrorCodes.MemoryNotConfigured,
            NhAssistantErrorCodes.MemoryInvalid,
            NhAssistantErrorCodes.ArtifactInvalid,
            NhAssistantErrorCodes.ArtifactOutsideTurn,
            NhAssistantErrorCodes.WebhookPayloadInvalid,
            NhAssistantErrorCodes.ConsultSubjectUnavailable,
            NhAssistantErrorCodes.ConsultAgentUnavailable,
            NhAssistantErrorCodes.ConsultDepthExceeded,
            NhAssistantErrorCodes.ConsultBudgetExhausted,
            NhAssistantErrorCodes.ConsultLimitReached,
            NhAssistantErrorCodes.ConsultTurnLimit,
            NhAssistantErrorCodes.ConsultTimeout,
            NhAssistantErrorCodes.ConsultFailed,
            NhAssistantErrorCodes.ConsultReadOnly,
            NhAssistantErrorCodes.ConsultToolNotSelected,
            NhAssistantErrorCodes.CompositionOff,
            NhAssistantErrorCodes.ScriptingOff,
            NhAssistantErrorCodes.ReplayNotShadow,
            NhAssistantErrorCodes.EvaluationNotVariant,
            NhAssistantErrorCodes.HandOffUnavailable,
            NhAssistantErrorCodes.HandOffNotAccepted,
            NhAssistantErrorCodes.HandOffSubjectUnavailable,
            NhAssistantErrorCodes.HandOffShadowToLive,
            NhAssistantErrorCodes.HandOffChainLimit,
            NhAssistantErrorCodes.HandOffLimitReached,
            NhAssistantErrorCodes.FeedbackInvalid,
            NhAssistantErrorCodes.QuestionInvalid,
            NhAssistantErrorCodes.QuestionAnswerInvalid,
            NhAssistantErrorCodes.ClientToolResultInvalid,
            NhAssistantErrorCodes.ElicitationAnswerInvalid,
            NhAssistantErrorCodes.McpApprovalStateInvalid,
            // A plan update the model's call breaks reaches only the model; never an HTTP response.
            NhAssistantErrorCodes.PlanInvalid,
            NhAssistantErrorCodes.PlanUpdateLimitReached,
            NhAssistantErrorCodes.TriggerFilterNotFound,
            NhAssistantAdminErrorCodes.ValidationFailed,
            NhAssistantAdminErrorCodes.McpHostBlocked,
            NhAssistantAdminErrorCodes.McpSchemaChanged,
            NhAssistantAdminErrorCodes.McpToolDisabled,
            NhAssistantAdminErrorCodes.McpContextBindingRequired,
            NhAssistantAdminErrorCodes.McpSecretReferenceInvalid,
            NhAssistantAdminErrorCodes.McpCertificateReferenceInvalid,
            NhAssistantAdminErrorCodes.McpScopeNotAllowed,
            NhAssistantAdminErrorCodes.McpAuthorizationFailed,
            NhAssistantAdminErrorCodes.McpAuthorizationExpired,
            NhAssistantAdminErrorCodes.McpAuthorizationInvalid,
            NhAssistantAdminErrorCodes.McpPkceUnsupported,
            NhAssistantAdminErrorCodes.McpClientRegistrationRequired,
            NhAssistantAdminErrorCodes.McpOAuthNotConfigured,
            NhAssistantAdminErrorCodes.InstructionsTooLong);
        Add(statuses, StatusCodes.Status401Unauthorized,
            NhAssistantErrorCodes.WebhookSignatureInvalid);
        Add(statuses, StatusCodes.Status403Forbidden,
            NhAssistantErrorCodes.AgentForbidden,
            NhAssistantErrorCodes.ContextUnavailable,
            NhAssistantErrorCodes.OwnerRequired,
            NhAssistantErrorCodes.ApprovalForbidden,
            NhAssistantErrorCodes.QuestionForbidden,
            NhAssistantErrorCodes.ClientToolForbidden,
            NhAssistantErrorCodes.ElicitationForbidden,
            NhAssistantErrorCodes.TurnForbidden,
            NhAssistantErrorCodes.SubjectAccessDenied,
            NhAssistantErrorCodes.ApprovalPolicyDenied,
            NhAssistantErrorCodes.FourEyesRequired,
            NhAssistantErrorCodes.FileForbidden,
            NhAssistantErrorCodes.ServiceAccountNotPermitted,
            NhAssistantErrorCodes.AgentRightsForbidden,
            NhAssistantErrorCodes.WithoutApprovalNotApprover,
            NhAssistantAdminErrorCodes.Forbidden,
            NhAssistantAdminErrorCodes.McpCredentialMismatch,
            NhAssistantAdminErrorCodes.McpInitiatorOnly);
        Add(statuses, StatusCodes.Status404NotFound,
            NhAssistantErrorCodes.Disabled,
            NhAssistantErrorCodes.BulkDecisionNotFound,
            NhAssistantErrorCodes.ConversationNotFound,
            NhAssistantErrorCodes.MessageNotFound,
            NhAssistantErrorCodes.AgentNotFound,
            NhAssistantErrorCodes.ApprovalNotFound,
            NhAssistantErrorCodes.QuestionNotFound,
            NhAssistantErrorCodes.ClientToolNotFound,
            NhAssistantErrorCodes.ElicitationNotFound,
            NhAssistantErrorCodes.ShareLinkInvalid,
            NhAssistantErrorCodes.ParticipantNotFound,
            NhAssistantErrorCodes.DirectoryUnavailable,
            NhAssistantErrorCodes.PushUnavailable,
            NhAssistantErrorCodes.SubjectNotFound,
            NhAssistantErrorCodes.SubjectTypeUnknown,
            NhAssistantErrorCodes.SkillNotFound,
            NhAssistantErrorCodes.AccountSearchUnavailable,
            NhAssistantErrorCodes.SubjectSearchUnavailable,
            NhAssistantErrorCodes.SkillCandidateNotFound,
            NhAssistantErrorCodes.RunNotFound,
            NhAssistantErrorCodes.BoardNotFound,
            NhAssistantErrorCodes.ArtifactNotFound,
            NhAssistantErrorCodes.TriggerNotFound,
            NhAssistantErrorCodes.TriggerCandidateNotFound,
            NhAssistantErrorCodes.ConsultationNotFound,
            NhAssistantErrorCodes.HandOffNotFound,
            NhAssistantAdminErrorCodes.MetadataEntryNotFound,
            NhAssistantErrorCodes.FilesUnavailable,
            NhAssistantErrorCodes.FileNotFound,
            NhAssistantAdminErrorCodes.NotFound,
            NhAssistantAdminErrorCodes.ContextNotFound,
            NhAssistantAdminErrorCodes.McpServerNotFound,
            NhAssistantAdminErrorCodes.McpToolNotFound);
        Add(statuses, StatusCodes.Status409Conflict,
            NhAssistantErrorCodes.ConversationBusy,
            NhAssistantErrorCodes.MessageDuplicate,
            NhAssistantErrorCodes.ApprovalNotPending,
            NhAssistantErrorCodes.ProposalHashMismatch,
            NhAssistantErrorCodes.IndividualDecisionRequired,
            NhAssistantErrorCodes.BulkDecisionExpired,
            NhAssistantErrorCodes.BulkDecisionInProgress,
            NhAssistantErrorCodes.ParticipantLimitReached,
            NhAssistantErrorCodes.NoAccountableOwner,
            NhAssistantErrorCodes.AgentDisabled,
            NhAssistantErrorCodes.AgentStopped,
            NhAssistantErrorCodes.AgentConfiguredOff,
            NhAssistantErrorCodes.AgentPaused,
            NhAssistantErrorCodes.SkillStopped,
            NhAssistantErrorCodes.SkillPaused,
            NhAssistantErrorCodes.AgentOff,
            NhAssistantErrorCodes.AgentWorkOff,
            NhAssistantErrorCodes.SkillOff,
            NhAssistantErrorCodes.AgentDoesNotWorkOn,
            NhAssistantErrorCodes.MovedToShadow,
            NhAssistantErrorCodes.ShadowVariant,
            NhAssistantErrorCodes.WithoutApprovalNotAllowed,
            NhAssistantErrorCodes.WithoutApprovalShadowFirst,
            NhAssistantErrorCodes.WithoutApprovalSetting,
            NhAssistantErrorCodes.WithoutApprovalDailyMaximum,
            NhAssistantErrorCodes.ProposalApprovedWithoutApproval,
            NhAssistantErrorCodes.NotShadowVariant,
            NhAssistantErrorCodes.ServiceAccountNotUsed,
            NhAssistantErrorCodes.ConsultRouteNotAllowed,
            NhAssistantErrorCodes.ConsultProposalRefused,
            NhAssistantErrorCodes.ConsultAskerDecides,
            NhAssistantErrorCodes.ConsultProposalMoved,
            NhAssistantErrorCodes.SkillInCode,
            NhAssistantErrorCodes.TriggerInCode,
            NhAssistantErrorCodes.SkillInUse,
            NhAssistantErrorCodes.ConfigurationLimit,
            NhAssistantErrorCodes.RunSettingsInCode,
            NhAssistantErrorCodes.RunSettingsInUse,
            NhAssistantErrorCodes.ConsultationInCode,
            NhAssistantErrorCodes.ConsultationsNotAllowed,
            NhAssistantErrorCodes.HandOffsNotAllowed,
            NhAssistantErrorCodes.HandOffInCode,
            NhAssistantErrorCodes.ShadowVariantsNotAllowed,
            NhAssistantErrorCodes.AgentNotConfigured,
            NhAssistantErrorCodes.ExecutionNotUncertain,
            NhAssistantErrorCodes.ExecutionReportNotAwaited,
            NhAssistantErrorCodes.ProposalStale,
            NhAssistantErrorCodes.MemoryConflict,
            NhAssistantErrorCodes.ReplayActive,
            NhAssistantErrorCodes.FeedbackNotAccepted,
            NhAssistantErrorCodes.MessageFeedbackNotAccepted,
            NhAssistantErrorCodes.QuestionNotPending,
            NhAssistantErrorCodes.QuestionExpired,
            NhAssistantErrorCodes.QuestionCancelled,
            NhAssistantErrorCodes.ClientToolNotPending,
            NhAssistantErrorCodes.ClientToolExpired,
            NhAssistantErrorCodes.ClientToolCancelled,
            NhAssistantErrorCodes.ClientToolUnavailable,
            NhAssistantErrorCodes.ClientToolDeclined,
            NhAssistantErrorCodes.ClientToolFailed,
            NhAssistantErrorCodes.ElicitationNotPending,
            NhAssistantErrorCodes.McpProposalRejected,
            NhAssistantErrorCodes.McpProposalClosed,
            NhAssistantErrorCodes.FilesNotAccepted,
            NhAssistantTriggerReasons.RateLimited,
            NhAssistantAdminErrorCodes.VersionConflict,
            NhAssistantAdminErrorCodes.AgentExists,
            NhAssistantAdminErrorCodes.CodeAgentNotDeletable,
            NhAssistantAdminErrorCodes.NotCodeAgent,
            NhAssistantAdminErrorCodes.MetadataReadOnly,
            NhAssistantAdminErrorCodes.McpServerExists,
            NhAssistantAdminErrorCodes.McpHeadlessNotAllowed,
            NhAssistantAdminErrorCodes.McpConsentRequired,
            NhAssistantAdminErrorCodes.McpConnectionRequired,
            NhAssistantAdminErrorCodes.McpReauthorizationRequired,
            NhAssistantAdminErrorCodes.McpIssuerChanged,
            NhAssistantAdminErrorCodes.McpAuthorizationNotConfirmed,
            NhAssistantAdminErrorCodes.McpConnectionNotSupported,
            NhAssistantAdminErrorCodes.McpSecretUnreadable);
        Add(statuses, StatusCodes.Status413PayloadTooLarge,
            NhAssistantErrorCodes.WebhookPayloadTooLarge,
            NhAssistantErrorCodes.FileTooLarge);
        // AO-11: a typed start's payload over the limit, and a run's typed result that is missing or does
        // not fit its skill's schema, which fails the run.
        Add(statuses, StatusCodes.Status413PayloadTooLarge,
            NhAssistantErrorCodes.AgentStartPayloadTooLarge);
        // AO-14: a published event's payload and a rule's hand-off payload over the limit in effect. Both
        // reach only the receipt the application's code or the rule reads, never an HTTP response.
        Add(statuses, StatusCodes.Status413PayloadTooLarge,
            NhAssistantErrorCodes.TriggerPayloadTooLarge,
            NhAssistantErrorCodes.HandOffPayloadTooLarge);
        Add(statuses, StatusCodes.Status422UnprocessableEntity,
            NhAssistantErrorCodes.RunResultMissing,
            NhAssistantErrorCodes.RunResultInvalid);
        Add(statuses, StatusCodes.Status415UnsupportedMediaType,
            NhAssistantErrorCodes.FileTypeNotSupported,
            NhAssistantErrorCodes.FileTypeNotAccepted);
        // The application's upload scanner or file source refused an upload it could read.
        Add(statuses, StatusCodes.Status422UnprocessableEntity,
            NhAssistantErrorCodes.FileUploadRefused,
            NhAssistantErrorCodes.FileScanRefused);
        Add(statuses, StatusCodes.Status429TooManyRequests,
            NhAssistantAdminErrorCodes.McpTooManyAuthorizations);
        // Channel threads (EC-1, EC-6, EC-7): a thread the channels do not reach, what the agent does not
        // take from a channel, and the day's limit of a thread.
        Add(statuses, StatusCodes.Status404NotFound,
            NhAssistantErrorCodes.ChannelThreadUnavailable);
        Add(statuses, StatusCodes.Status403Forbidden,
            NhAssistantErrorCodes.ExternalAuthorsNotAllowed,
            NhAssistantErrorCodes.ContextMessagesNotAllowed);
        Add(statuses, StatusCodes.Status429TooManyRequests,
            NhAssistantErrorCodes.ChannelLimitReached);
        // Two MCP tools that would share one function name in a turn.
        Add(statuses, StatusCodes.Status409Conflict,
            NhAssistantAdminErrorCodes.McpToolNameConflict);
        // Failures of a remote MCP or OAuth server.
        Add(statuses, StatusCodes.Status502BadGateway,
            NhAssistantAdminErrorCodes.McpUnreachable,
            NhAssistantAdminErrorCodes.McpUnauthorized,
            NhAssistantAdminErrorCodes.McpInsufficientScope,
            NhAssistantAdminErrorCodes.McpDelegatedTokenUnavailable,
            NhAssistantAdminErrorCodes.McpDiscoveryFailed,
            NhAssistantAdminErrorCodes.McpTokenRequestFailed,
            NhAssistantAdminErrorCodes.McpResponseTooLarge,
            NhAssistantAdminErrorCodes.McpToolListTooLarge);
        // A reading tool, of the application or an MCP server, that failed to turn a file into text.
        Add(statuses, StatusCodes.Status502BadGateway,
            NhAssistantErrorCodes.FileReaderFailed);
        Add(statuses, StatusCodes.Status503ServiceUnavailable,
            NhAssistantErrorCodes.ProposalCheckFailed,
            NhAssistantErrorCodes.FileUnavailable,
            NhAssistantErrorCodes.FileUploadFailed,
            NhAssistantRunStore.OrphanedRunCode,
            NhAssistantAdminErrorCodes.McpSecretUnavailable);
        // Instructions from the application's text assets (UseTextAssetSource): an asset the source does
        // not have, an agent whose asset does not resolve, and a source that failed.
        Add(statuses, StatusCodes.Status404NotFound,
            NhAssistantAdminErrorCodes.InstructionsAssetNotFound);
        Add(statuses, StatusCodes.Status409Conflict,
            NhAssistantErrorCodes.AgentInstructionsUnavailable);
        Add(statuses, StatusCodes.Status503ServiceUnavailable,
            NhAssistantAdminErrorCodes.InstructionsAssetUnavailable);
        // Agent packages (S7-2): a format this host does not read, a package that is too large, a
        // package whose check refused a part, a locked part, an agent or part without a link and a
        // package the host never imported.
        Add(statuses, StatusCodes.Status400BadRequest,
            NhAssistantErrorCodes.PackageFormatUnsupported);
        // Agent packages as a folder of files (AO-13): a folder or ZIP that cannot be read.
        Add(statuses, StatusCodes.Status400BadRequest,
            NhAssistantErrorCodes.PackageFilesInvalid);
        Add(statuses, StatusCodes.Status413PayloadTooLarge,
            NhAssistantErrorCodes.PackageTooLarge);
        Add(statuses, StatusCodes.Status409Conflict,
            NhAssistantErrorCodes.PackageRefused,
            NhAssistantErrorCodes.PackageLocked);
        Add(statuses, StatusCodes.Status404NotFound,
            NhAssistantErrorCodes.PackageNotLinked,
            NhAssistantErrorCodes.PackageNotFound);
        // An impersonation session grants nothing in the person's name that outlives it.
        Add(statuses, StatusCodes.Status403Forbidden,
            NhAssistantErrorCodes.NotAllowedWhileImpersonating);
        // The application's approval policy selector (FB19): a policy it did not register, and a selector
        // that threw or did not answer in time, which refuse the proposal.
        Add(statuses, StatusCodes.Status409Conflict,
            NhAssistantErrorCodes.ApprovalPolicyUnknown);
        Add(statuses, StatusCodes.Status503ServiceUnavailable,
            NhAssistantErrorCodes.ApprovalPolicySelectorFailed,
            NhAssistantErrorCodes.ApprovalPolicySelectorTimedOut);
        // A proposal the application records for a person (FB21): a presentation it prepared that breaks
        // a limit, and an idempotency key that already recorded another proposal.
        Add(statuses, StatusCodes.Status400BadRequest,
            NhAssistantErrorCodes.ProposalPresentationInvalid);
        Add(statuses, StatusCodes.Status409Conflict,
            NhAssistantErrorCodes.ProposalIdempotencyConflict);
        // A person's alerts (FB87): an alert the caller has no delivery of or may no longer read, and a
        // malformed filter of the alert list.
        Add(statuses, StatusCodes.Status404NotFound,
            NhAssistantAlertCodes.NotFound);
        Add(statuses, StatusCodes.Status400BadRequest,
            NhAssistantAlertCodes.FilterInvalid);
        // Dismissing with a mute of the subject (FB87-11): a kind that cannot be muted and a number of days
        // out of bounds.
        Add(statuses, StatusCodes.Status400BadRequest,
            NhAssistantAlertCodes.SubjectMuteNotAllowed,
            NhAssistantAlertCodes.SubjectMuteDaysInvalid);
        // A person's notification preferences (FB87-6): an alert kind that is not registered, a change the
        // kind does not allow and a digest time that is no time of day.
        Add(statuses, StatusCodes.Status400BadRequest,
            NhAssistantErrorCodes.NotificationKindUnknown,
            NhAssistantErrorCodes.NotificationMuteNotAllowed,
            NhAssistantErrorCodes.NotificationDigestTimeNotAllowed,
            NhAssistantErrorCodes.NotificationChannelsNotAllowed,
            NhAssistantErrorCodes.NotificationDigestTimeInvalid,
            NhAssistantErrorCodes.NotificationQuietHoursNotAllowed,
            NhAssistantErrorCodes.NotificationQuietHoursInvalid);
        // The administration of alert kinds (FB87 phase 2): a kind that is not registered, a change its code
        // does not allow and a malformed delivery.
        Add(statuses, StatusCodes.Status404NotFound,
            NhAssistantAlertCodes.KindUnknown);
        Add(statuses, StatusCodes.Status400BadRequest,
            NhAssistantAdminErrorCodes.AlertKindSwitchOffNotAllowed,
            NhAssistantAdminErrorCodes.AlertKindDeliveryNotAllowed,
            NhAssistantAdminErrorCodes.AlertKindDeliveryInvalid);
        // The switches of the model tool of alerts (FB87-9): a kind the agent's model cannot raise, and live
        // before shadow.
        Add(statuses, StatusCodes.Status409Conflict,
            NhAssistantAdminErrorCodes.AlertModelNotAllowed,
            NhAssistantAdminErrorCodes.AlertModelShadowFirst);
        // Rule scripts (RB-1 to RB-6): an agent the ceiling leaves out, a write outside it, an unknown
        // version, a change of a version that is no candidate, four eyes and the subjects of a dry run. A
        // write without effects only ever reaches the script.
        Add(statuses, StatusCodes.Status409Conflict,
            NhAssistantRuleScriptCodes.NotAllowed,
            NhAssistantRuleScriptCodes.NotCandidate,
            NhAssistantRuleScriptCodes.FourEyes,
            NhAssistantRuleScriptCodes.DryRunWrite);
        Add(statuses, StatusCodes.Status400BadRequest,
            NhAssistantRuleScriptCodes.WriteNotAllowed,
            NhAssistantRuleScriptCodes.SubjectsInvalid);
        Add(statuses, StatusCodes.Status404NotFound,
            NhAssistantRuleScriptCodes.VersionNotFound);
        // HTTP connections (AO-8): an unknown or taken name, an address the host rules refuse, and what the
        // tools refuse before or after a request, which reaches an endpoint only through a connection's test.
        Add(statuses, StatusCodes.Status404NotFound,
            Http.NhAssistantHttpCodes.ConnectionNotFound);
        Add(statuses, StatusCodes.Status409Conflict,
            Http.NhAssistantHttpCodes.ConnectionExists,
            Http.NhAssistantHttpCodes.ConnectionDisabled,
            Http.NhAssistantHttpCodes.AuthModeNotAllowed,
            Http.NhAssistantHttpCodes.SendToolUnavailable);
        Add(statuses, StatusCodes.Status400BadRequest,
            Http.NhAssistantHttpCodes.HostBlocked,
            Http.NhAssistantHttpCodes.PrivateNetworkBlocked,
            Http.NhAssistantHttpCodes.PathInvalid,
            Http.NhAssistantHttpCodes.QueryInvalid,
            Http.NhAssistantHttpCodes.MethodInvalid);
        Add(statuses, StatusCodes.Status413PayloadTooLarge,
            Http.NhAssistantHttpCodes.BodyTooLarge);
        Add(statuses, StatusCodes.Status502BadGateway,
            Http.NhAssistantHttpCodes.RedirectRefused,
            Http.NhAssistantHttpCodes.ResponseTooLarge,
            Http.NhAssistantHttpCodes.ContentTypeRefused,
            Http.NhAssistantHttpCodes.Unreachable,
            Http.NhAssistantHttpCodes.Timeout,
            Http.NhAssistantHttpCodes.ErrorStatus);
        // Webhook triggers defined as data (AO-10): a stale call, a replay, too many calls, a trigger the
        // code no longer allows, a save the code does not allow and a secret that was given out already.
        Add(statuses, StatusCodes.Status401Unauthorized,
            NhAssistantErrorCodes.WebhookTimestampInvalid);
        Add(statuses, StatusCodes.Status409Conflict,
            NhAssistantErrorCodes.WebhookReplayed,
            NhAssistantErrorCodes.WebhookTriggersNotAllowed,
            NhAssistantErrorCodes.WebhookSecretFetched);
        Add(statuses, StatusCodes.Status429TooManyRequests,
            NhAssistantErrorCodes.WebhookRateLimited);
        Add(statuses, StatusCodes.Status403Forbidden,
            NhAssistantErrorCodes.WebhookTriggerNotAllowed);
        // Subject sets as data (AO-9): an unknown set, a name of a set in code, a set a trigger names, a
        // source or field the gateway does not offer, an agent that cannot read a set, and a package's set
        // that differs from the host's set of the same name.
        Add(statuses, StatusCodes.Status404NotFound,
            NhAssistantErrorCodes.SubjectSetNotFound);
        Add(statuses, StatusCodes.Status409Conflict,
            NhAssistantErrorCodes.SubjectSetInCode,
            NhAssistantErrorCodes.SubjectSetInUse,
            NhAssistantErrorCodes.SubjectSetUnreadable,
            NhAssistantErrorCodes.SubjectSetConflict);
        Add(statuses, StatusCodes.Status400BadRequest,
            NhAssistantErrorCodes.SubjectSourceNotFound,
            NhAssistantErrorCodes.SubjectSetFieldInvalid);
        return statuses.ToFrozenDictionary(StringComparer.Ordinal);
    }

    private static void Add(Dictionary<string, int> statuses, int status, params string[] codes)
    {
        foreach (var code in codes)
        {
            // A code listed twice would have two statuses; the table refuses that at startup.
            if (!statuses.TryAdd(code, status))
            {
                throw new InvalidOperationException($"The assistant error code '{code}' has more than one HTTP status.");
            }
        }
    }
}
