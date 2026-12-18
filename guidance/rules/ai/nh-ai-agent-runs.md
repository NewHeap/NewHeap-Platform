---
id: nh-ai-agent-runs
title: "Run assistant agents on their own from events, with subject threads, deferred proposals, consultations, proposal feedback, revalidation and rule runs"
area: backend
reference: ai-agent-runs
summary: "Start agents from committed application events or from people, run them headless as background operations, keep one thread per agent and subject whose access follows the application's own roles, let people decide the agent's proposals later under a named approval policy, also through the application's own channels, let other assistants consult an agent with the asking person's rights, learn from why people reject its proposals, close proposals that people overtook by hand, run agents by fixed rules without a model, never pile up the same proposal, pause, stop, switch off and resume agents from code and the administration, deploy agents and skills that start off, brief agents about their subject within a token ceiling per run, let one agent act as a role with skills, let agents hand work to each other, evaluate shadow variants against the live agent, put an agent or a skill in shadow and change its technical account at runtime, add skills and triggers to an agent as data without a deploy, let agents created in the administration run with the rights of the account they answer to, say what every agent works on, run agents for the whole application, app-wide or per division, place a run's proposals at the objects they concern, keep every run's result with a history that follows the access of what it is about, group agents on boards that show their latest results and what is new, keep the application's own typed data about agents as metadata, let the application execute approved proposals of its own tools and report how they went, take the instructions of data skills and agents created in the administration from the application's own text assets, let administrators connect agents with hand-offs and try shadow variants as data within ceilings in code and promote a variant onto its live agent, change agent definitions from code and read agents as they are in effect, move agents between hosts as versioned agent packages whose locked parts every save keeps, also as a folder of files an application keeps in its repository, and group the approval inbox by the parent of each proposal's subject with what is new since the last visit, counted and filtered per kind of action, and decide a whole filter of it at once after an overview."
sample-cases: ["SPM-268", "SPM-269", "SPM-270", "SPM-271", "SPM-272", "SPM-273", "SPM-274", "SPM-275", "SPM-276", "SPM-277", "SPM-278", "SPM-279", "SPM-280", "SPM-282", "SPM-283", "SPM-284", "SPM-285", "SPM-286", "SPM-287", "SPM-288", "SPM-290", "SPM-291", "SPM-292", "SPM-293", "SPM-294", "SPM-295", "SPM-296", "SPM-297", "SPM-298", "SPM-301", "SPM-302", "SPM-303", "SPM-304", "SPM-306", "SPM-307", "SPM-308", "SPM-310", "SPM-311", "SPM-313", "SPM-314", "SPM-316", "SPM-317", "SPM-318", "SPM-319", "SPM-320", "SPM-321", "SPM-324", "SPM-326", "SPM-327", "SPM-328", "SPM-329", "SPM-330", "SPM-331", "SPM-333", "SPM-339", "SPM-343", "SPM-344", "SPM-348", "SPM-349", "SPM-351", "SPM-352", "SPM-353", "SPM-356", "SPM-357", "SPM-360", "SPM-361", "SPM-364", "SPM-365", "SPM-366", "SPM-378", "SPM-379", "SPM-387", "SPM-391", "SPM-395", "SPM-408", "SPM-409", "SPM-410", "SPM-411", "SPM-412", "SPM-413", "SPM-416", "SPM-417", "SPM-418", "SPM-419", "SPM-420", "SPM-428", "SPM-437"]
public-symbols: ["ConfigureAgent", "NhAssistantAgentRunBuilder", "NhAssistantAgentRunOptions", "NhAssistantAgentBudget", "AddApprovalPolicy", "NhAiApprovalPolicyBuilder", "NhAiApprovalPolicy", "NhAiApprovalMode", "NhAiApprovalExpiryAction", "NhAiApprovalBinding", "NhAiApprovers", "NhAiApproverRule", "AddSubjectType", "INhAiSubjectAccessResolver", "INhAiSubjectAccess", "NhAiSubjectRef", "NhAiSubjectInfo", "NhAiSubjectAccess", "NhAiSubjectMember", "NhAiSubjectRole", "AddTrigger", "NhAssistantTriggerBuilder", "NhAssistantTriggerConflict", "NhAssistantTriggerIds", "INhAssistantAgentTriggers", "NhAssistantTriggerReceipt", "NhAssistantTriggerOutcomes", "NhAssistantTriggerReasons", "AddAssistantAgentRuns", "NhAssistantAgentRunOperationsBuilder", "INhAssistantAgentRunLookup", "NhAssistantTriggerEventRun", "NhAssistantAgentRunFacts", "FindRunAsync", "NhAiAgentAccountability", "NhAiGrantSource", "NhAiAgentGrant", "NhAiElevatedReads", "NhAiAgentInvocationScope", "NhAiAgentInvocationScope.IsAgentWork", "NhAiInvocationContext.IsAgentWork", "NhAiAgentInvocationScopes", "NhAiAgentFailureCodes", "INhAiAgentToolAuthorizer", "INhAiProposalPrecondition", "NhAiProposalPreconditionContext", "NhAiPreconditionResult", "INhAiPrincipalFactory", "NhAiSubjectAuthorizationResource", "NhAssistantRunStatuses", "NhAssistantApprovalModes", "NhAssistantApprovalStatuses", "AddScheduledTrigger", "NhAssistantScheduleBuilder", "NhAssistantScheduledTick", "AddWebhookTrigger", "NhAssistantWebhookBuilder", "NhAssistantWebhookDelivery", "NhAssistantKillSwitchDto", "NhAssistantKillSwitchRequest", "INhAssistantAgentNotificationPolicy", "INhAssistantAgentNotificationChannel", "NhAssistantAgentNotificationContext", "NhAssistantAgentNotificationKind", "NhAssistantAgentNotificationObject", "NhAssistantDefaultAgentNotificationPolicy", "UseAgentNotificationPolicy", "AddAgentNotificationChannel", "INhAssistantAgentMemoryMigrator", "UseAgentMemoryMigrator", "MaxRunSummaries", "MaxArtifactBytes", "INhAiArtifacts", "NhAiArtifact", "NhAiArtifactInfo", "INhAiSubjectRetention", "ForgetSubjectAsync", "NhAssistantThreadMemoryDto", "NhAssistantArtifactDto", "NhAssistantProposalDto", "INhAssistantToolPresenter", "NhAssistantConversationThreadDto", "NhAssistantThreadDecisionDto", "NhAssistantConversationKinds", "NhAssistantMessageAuthorKinds", "AllowConsultation", "NhAssistantConsultationBuilder", "NhAssistantConsultationOptions", "NhAssistantConsultationTools", "NhAssistantConsultationAnswer", "NhAssistantAgentRequestReceipt", "NhAssistantConsultationStatuses", "NhAssistantConsultationDto", "NhAssistantConsultationListDto", "NhAssistantConsultationProposalBuilder", "NhAssistantConsultationRights", "NhAssistantConsultationRoutes", "NhAssistantConsultationRefusalReasons", "NhAssistantConsultationDecisions", "NhAssistantConsultationRouteOverrides", "SetConsultationRoutesAsync", "NhAssistantConsultationRoutesState", "NhAssistantConsultationRouteState", "NhAssistantConsultationRoutesRequest", "NhAssistantRouteSwitches", "NhAssistantApprovalConsultationDto", "MaxOpenConsultationProposalsPerAsker", "MaxConsultationDepth", "MaxConsultationsPerActorPerDay", "RequireApprovalForEffects", "NhAssistantProposalFeedbackCategories", "NhAssistantProposalFeedbackGroups", "NhAssistantFeedbackTargetKinds", "INhAssistantProposalFeedbackSink", "NhAssistantProposalFeedback", "AddProposalFeedbackSink", "MaxRejectionsInContext", "RejectionContextWindow", "MaxFeedbackCharacters", "NhAssistantProposalFeedbackRequest", "NhAssistantBulkProposalFeedbackRequest", "NhAssistantProposalFeedbackDto", "NhAssistantBulkProposalFeedbackDto", "NhAssistantFeedbackOutcomeDto", "NhAssistantFeedbackSummaryDto", "NhAssistantFeedbackSummaryRowDto", "NhAssistantFeedbackCategoryCountDto", "NhAssistantFeedbackListDto", "NhAssistantFeedbackItemDto", "NhAssistantFeedbackExportRecord", "NhAssistantDecisionTimeDto", "NhAssistantProposalKindsDto", "NhAssistantProposalKindDto", "NhAssistantProposalKindNumbersDto", "NhAssistantRoutineCandidateDto", "NhAssistantRoutineCandidateThresholdsDto", "NhAssistantRoutineCandidateOptions", "NhAssistantRoutineCandidateReasons", "ConfigureRoutineCandidates", "INhAssistantWithoutApprovalSwitches", "NhAssistantWithoutApprovalRequest", "NhAssistantWithoutApprovalSwitchDto", "NhAssistantWithoutApprovalListDto", "NhAssistantWithoutApprovalVersionDto", "NhAssistantWithoutApprovalModes", "AssistantAgentToolSwitch", "NhAssistantAuditEventKind.AdminAgentToolWithoutApprovalChanged", "NhAssistantAuditEventKind.AgentProposalWouldRunWithoutApproval", "NhAssistantAuditEventKind.AgentToolRanWithoutApproval", "NhAssistantAuditEvent.WithoutApprovalVersion", "NhAssistantLiveAgentWorkDto", "NhAssistantToolCallStatuses", "INhAssistantSubjectWork", "NhAssistantSubjectWorkExtensions", "NhAssistantSubjectWorkDto", "NhAssistantSubjectAgentDto", "NhAssistantSubjectProposalDto", "NhAssistantSubjectSummaryRequest", "NhAssistantSubjectSummaryDto", "NhAssistantSubjectSummaryListDto", "NhAssistantOpenThreadRequest", "INhAiProposalGuard", "NhAiProposalGuardContext", "NhAiProposalKey", "NhAiProposalGuardStages", "NhAiStaleKind", "AddProposalGuard", "AddProposalRevalidation", "NhAssistantRevalidationBuilder", "INhAssistantProposalRevalidation", "NhAssistantRevalidationResult", "NhAssistantInvalidatedProposal", "NhAssistantStaleKinds", "NhAssistantInvalidationStages", "NhAssistantRevalidateProposalsRequest", "NhAssistantInvalidationCountDto", "INhAssistantAgentRuleHandler", "NhAssistantRuleContext", "NhAssistantRuleResult", "NhAssistantRuleInput", "NhAssistantRuleProposal", "NhAssistantRuleDecision", "NhAssistantProposeOutcome", "UseRuleHandler", "UseModel", "NhAssistantRunKinds", "NhAssistantRunDto", "NhAiDuplicateProposals", "RejectionCooldown", "MaxRejectionCooldown", "MaxInputPayloadCharacters", "NhAssistantProposalObjectDto", "NhAssistantProposalLookupRequest", "NhAssistantProposalLookupDto", "INhAssistantProposalDecisionService", "NhAssistantDecidingPerson", "NhAssistantProposalDecision", "NhAssistantProposalDecisionFacts", "NhAssistantProposalDecisionResult", "NhAssistantDecisionChannels", "INhAssistantAgentControl", "NhAssistantAgentState", "NhAssistantOptions.AgentWork", "NhAssistantAgentStateRequest", "NhAssistantAgentRunStates", "MaxStateReasonCharacters", "INhAssistantSubjectBriefingProvider", "NhAssistantBriefingContext", "NhAssistantBriefingPurposes", "NhAssistantSubjectBriefing", "NhAssistantBriefingSection", "AddSubjectBriefing", "MaxBriefingCharacters", "BriefingTimeout", "MaxTokensPerRun", "Skill", "NhAssistantSkillBuilder", "NhAssistantSkillOptions", "Triage", "NhAssistantTriageBuilder", "NhAssistantSkillChoosers", "UseSkill", "PauseSkillAsync", "StopSkillAsync", "ResumeSkillAsync", "SwitchOffAsync", "SwitchOffSkillAsync", "SetKillSwitchAsync", "StartsOff", "NhAssistantDataClassificationNames", "NhAssistantConfigurationWarnings", "NhAssistantSkillState", "AcceptHandOffs", "NhAssistantHandOffBuilder", "NhAssistantHandOffOptions", "NhAssistantHandOffTools", "HandOffAsync", "NhAssistantHandOffReceipt", "NhAssistantHandOffOutcomes", "NhAssistantHandOffResult", "MaxHandOffDepth", "ShadowOf", "NhAssistantEvaluationDto", "NhAssistantEvaluationRunsDto", "NhAssistantEvaluationToolDto", "NhAssistantEvaluationDecisionsDto", "NhAssistantEvaluationCostDto", "NhAssistantEvaluationRoutingDto", "NhAssistantEvaluationDifferenceDto", "NhAssistantEvaluationDifferenceKinds", "NhAssistantEvaluationExportRecord", "NhAssistantReplayRequest", "NhAssistantReplayDto", "NhAssistantReplayStatuses", "NhAssistantEvaluationLimits", "INhAiAgentInvocationContextFactory", "AllowGatewayReads", "SetShadowAsync", "SetSkillShadowAsync", "SetServiceAccountAsync", "NhAssistantShadowState", "NhAssistantServiceAccountState", "NhAssistantShadowRequest", "NhAssistantServiceAccountRequest", "NhAssistantShadowChoices", "AddTriggerEvent", "NhAssistantTriggerEventBuilder", "NhAssistantTriggerFilterContext", "AddSubjectSet", "AddRuleHandler", "INhAssistantAgentConfiguration", "NhAssistantRunCatalogDto", "NhAssistantRunBlockDto", "NhAssistantAgentConfigurationDto", "NhAssistantCodeSkillDto", "NhAssistantCodeTriggerDto", "NhAssistantCodeRunSettingsDto", "NhAssistantDataSkillDto", "NhAssistantDataSkillVersionDto", "NhAssistantDataTriggerDto", "NhAssistantDataSkillRequest", "NhAssistantDataTriggerRequest", "NhAssistantRunConfigurationProblem", "NhAssistantRunConfigurationProblems", "NhAssistantTriggerConflictNames", "NhAssistantAgentConfigurationLimits", "NhAssistantSkillDefinitionStatuses", "NhAssistantDataTriggerSources", "ActWithAccountableRights", "NhAssistantAgentRunSettingsDto", "NhAssistantAgentRunSettingsRequest", "NhAssistantElevatedReadNames", "NhAssistantSkillApplyModes", "NhAssistantSkillCandidateRequest", "NhAssistantSkillComparisonDto", "NhAssistantSkillVersionStatsDto", "NhAssistantSkillComparisonToolDto", "PromoteSkillCandidateAsync", "DiscardSkillCandidateAsync", "CompareSkillCandidateAsync", "GetTriggerVersionsAsync", "PromoteTriggerCandidateAsync", "DiscardTriggerCandidateAsync", "CompareTriggerCandidateAsync", "NhAssistantDataTriggerVersionDto", "NhAssistantTriggerComparisonDto", "HideFromChat", "CreateAgentAsync", "NhAssistantAgentRequest", "NhAssistantApprovalPolicySummaryDto", "NhAssistantApproverSummaryDto", "NhAssistantAccountDto", "NhAssistantSubjectTypeBuilder", "INhAiSubjectSearch", "NhAiSubjectSearchRequest", "NhAssistantSubjectTypeDto", "NhAssistantSubjectSearchDto", "NhAssistantSubjectSearchResultDto", "NhAssistantAgentWorksOn", "WorksOn", "WorksOnAllObjects", "WorksOnApplication", "PerDivision", "RunPolicy", "ViewPolicy", "AddAgentPolicy", "NhAiSubjectRef.SystemType", "NhAssistantAdminAgentInputDto", "NhAssistantAdminAgentDto", "NhAiSystemSubjects", "UseSystemSubject", "NhAssistantSystemSubjectBuilder", "NhAssistantObjectAgentsDto", "NhAssistantObjectAgentDto", "NhAssistantLatestRunDto", "NhAiSubjectAttribute", "NhAiToolSubject", "MaxPlacedProposalsPerRun", "NhAssistantPlacementReasons", "NhAssistantProposalOriginDto", "MaxRunResultCharacters", "NhAssistantRunHistoryDto", "NhAssistantRunHistoryListDto", "NhAssistantRunResultDto", "AddAgentGroup", "NhAssistantAgentGroupBuilder", "InGroup", "INhAssistantAgentGroups", "NhAssistantAgentGroupDto", "NhAssistantAgentGroupMembershipDto", "NhAssistantAgentGroupsRequest", "NhAssistantBoardListDto", "NhAssistantBoardSummaryDto", "NhAssistantBoardDto", "NhAssistantBoardAgentDto", "NhAssistantBoardWorksOnDto", "NhAssistantBoardSubjectTypeDto", "NhAssistantBoardVisitDto", "NhAssistantLiveWatchDto", "NhAiSubjectParent", "NhAssistantProposalParentDto", "NhAssistantInboxDto", "NhAssistantInboxGroupDto", "NhAssistantInboxSubjectGroupDto", "NhAssistantInboxVisitDto", "UseConsultationsAsData", "ConsultableAsData", "NhAssistantConsultationCeiling", "NhAssistantConsultationCeilingBuilder", "NhAssistantConsultationSources", "NhAssistantSubjectRoleNames", "SaveConsultationAsync", "RemoveConsultationAsync", "NhAssistantDataConsultationRequest", "NhAssistantDataConsultationDto", "NhAssistantCodeConsultationDto", "NhAssistantConsultationCeilingDto", "SetConsultationStateAsync", "NhAssistantConsultationStateRequest", "NhAssistantConsultationStates", "StartsInShadow", "NhAssistantTriggerKinds", "UseSingleTenant", "AddAgentMetadata", "NhAssistantAgentMetadataBuilder", "NhAssistantAgentMetadataErrors", "NhAssistantAgentMetadataLimits", "NhAssistantAgentMetadataSources", "INhAssistantAgentMetadata", "NhAssistantAgentWithMetadata", "NhAssistantAgentMetadataValue", "NhAssistantAgentMetadataEntryDto", "NhAssistantAgentMetadataDto", "NhAssistantAgentMetadataRequest", "GetMetadataAsync", "SaveMetadataAsync", "RemoveMetadataAsync", "ExecuteInApplication", "UseProposalExecutor", "INhAssistantProposalExecutor", "NhAssistantProposalHandOff", "INhAssistantProposalExecutionReports", "NhAssistantExecutionReport", "NhAssistantExecutionOutcome", "NhAssistantExecutionReportReceipt", "DecisionCulture", "NhAssistantApplicationExecutionCodes", "UseTextAssetSource", "INhAiTextAssetSource", "NhAssistantInstructionAssetReference", "NhAssistantInstructionAssetListDto", "NhAssistantInstructionAssetDto", "NhAssistantInstructionAssetTextDto", "UseHandOffsAsData", "NhAssistantHandOffCeiling", "NhAssistantHandOffCeilingRule", "NhAssistantHandOffCeilingBuilder", "NhAssistantHandOffCeilingRuleBuilder", "NhAssistantHandOffSources", "NhAssistantDataHandOffLimits", "INhAssistantDataHandOffs", "NhAssistantAgentHandOffsDto", "NhAssistantCodeHandOffDto", "NhAssistantDataHandOffDto", "NhAssistantHandOffCeilingDto", "NhAssistantHandOffAllowanceDto", "NhAssistantDataHandOffRequest", "UseShadowVariantsAsData", "NhAssistantShadowVariantCeiling", "NhAssistantShadowVariantCeilingBuilder", "NhAssistantShadowVariantSources", "NhAssistantShadowVariantsDto", "NhAssistantShadowVariantDto", "INhAssistantAgentPackages", "NhAssistantAgentPackage", "NhAssistantAgentPackageInfo", "NhAssistantPackageAgent", "NhAssistantPackageAgentDefinition", "NhAssistantPackageRunSettings", "NhAssistantPackageSkill", "NhAssistantPackageTrigger", "NhAssistantPackageConsultation", "NhAssistantPackageHandOff", "NhAssistantAgentPackageFormat", "NhAssistantAgentPackageFormatJsonSerializerContext", "NhAssistantAgentPackageJsonSerializerContext", "NhAssistantAgentPackageExportOptions", "NhAssistantAgentPackageExportDto", "NhAssistantAgentPackageWarningDto", "NhAssistantAgentPackageWarnings", "NhAssistantAgentPackageImportOptions", "NhAssistantPackagePartReference", "NhAssistantAgentPackagePartDto", "NhAssistantPackagePartOutcomes", "NhAssistantAgentPackagePreviewDto", "NhAssistantAgentPackageImportDto", "NhAssistantAgentPackageUnlinkDto", "NhAssistantPackagePartLinkDto", "NhAssistantAgentPackageLinkDto", "NhAssistantAgentPackageExportRequest", "NhAssistantAgentPackageImportRequest", "NhAssistantAgentPackageUnlinkRequest", "NhAssistantAgentPackageRoutes", "NhAssistantPackagePartKinds", "NhAssistantPackageLockFields", "INhAssistantInstructionAssetUsage", "NhAssistantInstructionAssetUsageDto", "NhAssistantInstructionAssetSkillUseDto", "NhAssistantInstructionAssetAgentUseDto", "GetPackageAsync", "NhAssistantInstalledAgentPackageDto", "NhAssistantPackageAgentLinksDto", "NhAssistantApplicationExecutionBuilder", "AlsoInline", "ContinueChatAfterReport", "INhAssistantSystemMembers", "Members", "NhAssistantInboxStatuses", "INhAssistantProposalCounts", "MaxConsultationsPerTurn", "INhAssistantAgentDefinitions", "NhAssistantAgentDefinitionRequest", "PromoteShadowVariantAsync", "NhAssistantShadowVariantPromotionRequest", "NhAssistantShadowVariantPromotionDto", "NhAssistantShadowVariantPromotionInputDto", "NhAssistantShadowVariantPromotedDto", "INhAssistantAgentDirectory", "NhAssistantAgentDirectoryFilter", "NhAssistantAgentInEffectDto", "IndexByEach", "NhAssistantResolveExecutionRequest", "NhAssistantApprovalPartDto", "SkillsInChat", "NhAssistantMessageDto", "ChatOnly", "NhAssistantShadowVariantPromotions", "ProposeCandidatesAsync", "NhAssistantInstructionAssetCandidatesDto", "NhAssistantInstructionAssetCandidateDto", "NhAssistantInstructionAssetCandidateOutcomes", "NhAssistantUncarriedParts", "UncarriedParts", "KeptLinked", "NhAssistantAgentPackageReadRequest", "NhAssistantAgentPackageReadDto", "INhAssistantApprovalPolicySelector", "NhAssistantApprovalPolicySelection", "NhAssistantApprovalPolicySource", "UseApprovalPolicySelector", "INhAssistantApproverDirectory", "NhAssistantApproverList", "NhAssistantApprover", "NhAssistantApproverCount", "INhAssistantApproverCandidates", "NhAssistantApproverCandidateQuery", "NhAssistantApproverCandidateList", "NhAssistantApproverCandidate", "UseApproverCandidates", "NhAssistantRequestAnswerRoute", "RequestsOnly", "AnswerRequests", "INhAssistantProposals", "ProposeForAsync", "NhAssistantProposalRequest", "NhAssistantProposalResult", "ChatsAbout", "NhAssistantInboxSummaryDto", "NhAssistantInboxAgentCountDto", "NhAssistantInboxToolCountDto", "NhAssistantInboxSubjectTypeCountDto", "NhAssistantInboxSorts", "NhAssistantBulkDecisionOverviewRequest", "NhAssistantBulkDecisionOverviewDto", "NhAssistantBulkDecisionKindDto", "NhAssistantBulkDecisionExclusionDto", "NhAssistantBulkDecisionSetRequest", "NhAssistantBulkDecisionResultDto", "NhAssistantBulkDecisionItemDto", "NhAssistantBulkDecisionOutcomes", "NhAssistantBulkDecisionRequest", "MaxBulkDecisionProposals", "BulkDecisionLifetime", "RequireIndividualDecision", "NhAssistantAuditEvent.BatchId", "INhAssistantTurnToolResults", "NhAssistantToolResultSearch", "NhAssistantToolResultMatch", "NhAssistantToolResultCodes", "KeepPlan", "KeepsPlan", "NhAssistantPlanLimits", "NhAssistantPlanStepStatuses", "NhAssistantPlanDto", "NhAssistantPlanStepDto", "NhAssistantPlanPartDto", "NhAssistantPlanUpdatedDto", "ConfigureLimits", "NhAssistantLimitOptions", "NhAssistantLimitsInEffectDto", "NhAssistantLimitFloorDto", "ConfigureWithoutApproval", "NhAssistantWithoutApprovalOptions", "NhAssistantWithoutApprovalSetting", "NhAssistantWithoutApprovalSettings", "NhAssistantWithoutApprovalMarks", "NhAssistantWithoutApprovalSources", "NhAssistantWithoutApprovalOutcomes", "NhAssistantWithoutApprovalReasons", "NhAssistantWithoutApprovalSettingDto", "AssistantWithoutApprovalRun", "INhAssistantWithoutApprovalReport", "NhAssistantWithoutApprovalReportQuery", "NhAssistantWithoutApprovalReportDto", "NhAssistantWithoutApprovalDayDto", "NhAssistantWithoutApprovalRunDto", "NhAssistantWithoutApprovalReportSwitchDto", "NhAssistantWithoutApprovalFallbackDto", "NhAssistantWithoutApprovalEvidence", "AllowRulesWithoutApproval", "WithoutApprovalSetting", "WithoutApprovalSettingMode", "WithoutApprovalReasonCode", "NH_ASSISTANT_WITHOUT_APPROVAL_MAX_RUNS_PER_DAY", "NhAssistantMockWithoutApprovalSetup", "NhAssistantMockWithoutApprovalSwitch", "NhAssistantAdminWithoutApprovalReportComponent", "NhAssistantWithoutApprovalSwitchTarget", "NhAssistantWithoutApprovalKindRow", "NhAssistantWithoutApprovalReportPeriod", "WithoutApprovalReport", "WithoutApprovalReportFilter", "WithoutApprovalReportDay", "WithoutApprovalReportRun", "WithoutApprovalReportSwitch", "WithoutApprovalFallback", "WithoutApprovalOutcome", "WithoutApprovalSource", "NH_ASSISTANT_WITHOUT_APPROVAL_REPORT_MAX_RUNS", "NhAssistantMockWithoutApprovalReport", "UseWebhookTriggersAsData", "NhAssistantWebhookTriggerCeiling", "NhAssistantWebhookTriggerCeilingBuilder", "NhAssistantWebhookSubjectFields", "INhAssistantWebhookTriggerSecrets", "NhAssistantWebhookSecretDto", "NhAssistantDataTriggerWebhookDto", "NhAssistantWebhookTriggerCeilingDto", "NhAssistantAgentStart", "ApplicationStep", "INhAssistantAgentRunEndedHandler", "NhAssistantRunEndedHandlerExtensions", "AddRunEndedHandler", "NhAssistantRunEndedRequest", "NhAssistantRunEndedFilterBuilder", "ForApplicationSteps", "MaxResultSchemaLength", "NH_ASSISTANT_MAX_RESULT_SCHEMA_LENGTH", "INhAssistantScheduleReport", "NhAssistantScheduleReportQuery", "NhAssistantScheduleReportDto", "NhAssistantScheduleTriggerDto", "NhAssistantScheduleRunDto", "NhAssistantScheduleBlocks", "NhAssistantScheduleShadowReasons", "NhAssistantAgentPackageFiles", "NhAssistantAgentPackageFile", "NhAssistantAgentPackageFromFiles", "NhAssistantPackageEditedPart", "NhAssistantPackageEditedPartChanges", "NhAssistantAgentPackageFilesReadDto", "AddGatewaySubjectSource", "NhAssistantSubjectSetLimits", "NhAssistantSubjectSetFilter", "NhAssistantSubjectSetOrder", "NhAssistantSubjectSetDirections", "INhAssistantSubjectSets", "NhAssistantSubjectSetsDto", "NhAssistantSubjectSourceDto", "NhAssistantSubjectSourceFieldDto", "NhAssistantSubjectSetDto", "NhAssistantSubjectSetUseDto", "NhAssistantSubjectSetVersionDto", "NhAssistantSubjectSetRequest", "NhAssistantSubjectSetPreviewDto", "NhAssistantSubjectSetPreviewSubjectDto", "AssistantSubjectSetDefinition", "NhAssistantAuditEventKind.AdminSubjectSetDefinitionChanged", "NhAssistantAuditEventKind.AgentSubjectSetRefused", "NhAssistantPackageSubjectSet", "NhAssistantPackageSubjectSetFilter", "NhAssistantPackageSubjectSetOrder", "INhAssistantProposalStatus", "NhAssistantProposalStatusInfo", "NhAssistantProposalExpiryActions", "NhAssistantAuditEventKind.AgentProposalExpired", "NhAssistantAuditEventKind.AgentProposalEscalated", "NhAssistantAuditEventKind.AgentProposalWithdrawnAfterEscalation", "WithdrawStepAsync", "NhAssistantStepWithdrawal", "NhAssistantStepWithdrawalOutcomes", "NhAssistantAuditEventKind.AgentStepWithdrawn", "NhAssistantExecutionContext", "NhAssistantTriggerCause", "NhAssistantTriggerCauseSources", "INhAssistantWithoutApprovalModeSource", "AddWithoutApprovalModeSource", "NhAssistantWithoutApprovalLayers", "WithoutApprovalSettingLayer", "NhAssistantWithoutApprovalSwitchChangeDto", "NhAssistantWithoutApprovalChangeKinds", "WithoutApprovalSwitchChange", "WithoutApprovalChangeKind", "NH_ASSISTANT_WITHOUT_APPROVAL_REPORT_MAX_CHANGES", "NhAssistantOptions.PublicBaseUrl"]
skills: ["newheap-backend-development", "newheap-background-processing"]
providers: ["sql-server", "postgresql"]
risk: high
---
## Chat and thread file downloads

Files saved through `INhAiArtifacts` also appear in ordinary chats (SPM-276).
Both the thread routes and the conversation artifact routes retain the original download
filename, including its extension; the version stays in the metadata and card. The shared
`NhAssistantArtifactsComponent` in the root Angular entry point serves both contexts;
the existing `NhAssistantAgentArtifactsComponent` export and selector remain supported.
See `nh-ai-assistant` and `nh-ai-assistant-ui` for the conversation routes and usage.

## Preferred approach

Register the agent with `AddAgent` as for chat, then describe how it runs on its
own with `ConfigureAgent`. The agent answers for its runs itself by default
(`NhAiAgentAccountability.Agent`); choose `SubjectResponsible` or
`ServiceAccount(actorId)` when a person or technical account must answer
instead. Grant tools beyond the rights of the person the agent works for only
with two keys: the tool opts in with `NhAiToolAttribute.AllowAgentGrant` (and
carries an authorization policy), and the registration grants it with `Grant`.
Use `TriggerOnly()` for grants that must not apply while a person chats in the
thread, and `DelegateFromInitiator()` only when the agent may also use what its
initiator may use. A turn that answers another person's message, such as one typed while the run
worked that the run claimed, does not delegate: only the agent's own grants and accountable rights
serve it, so a person never directs calls with someone else's rights. Keep `NhAiElevatedReads.Restricted` unless the results of
granted reads may be shown to everyone who sees the thread.

Give every agent action that changes state a named approval policy with
`AddApprovalPolicy` and `UseApprovalPolicy`. `NhAiApprovalMode.Deferred`
records the proposal, gives the model a synthetic "recorded" result and lets the
run end; people decide in the thread or in `GET approvals/inbox` later.
`NhAiApprovalMode.Inline` suspends the headless run until the decision. Approvers
are subject roles (`NhAiApprovers.SubjectRole`), the initiator or a policy;
`FourEyes()` keeps the initiator out, `RequireUnchangedSubject()` closes a
proposal as stale when the subject changed before execution, and refuses an approval of
a changed subject with `assistant-proposal-stale` at the decision, closing it the same
way (SPM-271), and every approver must also satisfy the tool's approval policy. Approved proposals execute as their
own background operation; a non-idempotent tool runs at most once, and an
execution whose outcome is unknown waits for a person in `resolve`. A proposal waits
for its policy's `Lifetime` on the application's clock (a registered `TimeProvider`,
otherwise the system clock): its expiry, reminders and escalation, every decision's
`DecidedAt`, the rejection cooldown and every check whether it expired (the inbox,
the thread, the decision, the maintenance job and the invoker's validation) read
that clock, and an inline run's wait expires on it too. `CreatedAt`, which proposal
guards receive as `ProposedAt`, executions and audit events keep the system clock.
A test lets a proposal expire by moving its clock past the lifetime instead of
shortening it or waiting.

When the policy of a proposal depends on the proposal itself, for example four eyes only while a
second person may approve, register an `INhAssistantApprovalPolicySelector` with
`UseApprovalPolicySelector<TSelector>()` (SPM-356) instead of weakening a policy. Code resolves the
policy first (trigger, skill, tool, agent, default); the selector then gets an
`NhAssistantApprovalPolicySelection` with the agent, tool, subject, the arguments as the proposal
records them, `ResolvedPolicyId`, `Source` (`NhAssistantApprovalPolicySource`: `Run`, `Request`,
`Consultation`, `Application`), skill, trigger, initiator, tenant, run and, for a step of a composition or
script, `Origin`, and returns the id of a registered policy or `null` to keep the resolved one. It is asked
for every proposal of the governed path: runs and rule runs, a person's messages in an agent's thread,
consultations (also the proposal an asker leaves for the subject's approvers), the steps of
compositions and scripts in those turns and the proposals the application records for a person
(`Application`); a person's own chat, which has no approval policy, does not ask it. The proposal keeps the choice in its policy copy (`PolicyId`, `PolicyJson`), so the decision,
`GetDecisionFactsAsync`, reminders, expiry, escalation and the approver directory check the chosen
policy, and a later change of the selector or of the people never changes a waiting proposal. The
route still adapts the chosen policy: a person typing decides inline, a consultation's proposal at the
subject waits deferred, one that executes with the consulted agent's rights is four-eyes. A selector
reads and changes nothing, and answers within its time limit
(`NhAssistantApprovalPolicySelection.DefaultTimeLimit`, two seconds, at most `MaxTimeLimit`, thirty, with
`UseApprovalPolicySelector<TSelector>(timeLimit)`, on the system clock). It fails closed: an id that is
not registered refuses the proposal with `assistant-approval-policy-unknown`, a selector that throws with
`assistant-approval-policy-selector-failed` and one past its time limit, also one that ignores its token,
with `assistant-approval-policy-selector-timed-out`. Nothing is recorded; the call reads `not-executed`
with that code, the model, rules or step read it, the content-free audit records `ToolInvoked` with it,
and the log names only the selector's and the exception's type. Return `null` whenever the answer is not
certain, so the stricter policy code resolved stays.

Ask who may approve with `INhAssistantApproverDirectory` (SPM-357), a server API without an endpoint
because it lists people. `ListAsync(policyId, subject, tenantId, excludeActorId, limit)` and `CountAsync`
answer for a registered policy or a default (`trigger-default`, `chat-default`) at a subject, without the
excluded person, such as the initiator a selector asks about; `ListForProposalAsync(approvalId, tenantId,
limit)` answers for a proposal under its own policy copy, with its initiator first, without the initiator
under four eyes, without anyone the tool's approve policies refuse and, for a consultation the asker
decides, only the asker. The candidates are the subject's members as its resolver lists them now and the
initiator; each is checked as a decision checks them: roles and named roles through the resolver, a
policy rule against the principal `INhAiPrincipalFactory` rebuilds, the agent's view policy of the whole
application, never an agent. `NhAssistantApproverList(Approvers, Complete)` (`NhAssistantApprover` with
`Role`, `DisplayName` and `Initiator`; `NhAssistantApproverCount(Count, Complete)` for a count) says
`Complete: false` at the limit while candidates remain, beyond `MaxCandidates` members, for a policy rule,
which admits people outside the members, and for the whole application, which lists none. A resolver that
gives roles to people it does not list makes the list incomplete without the directory knowing. Pass the
caller's tenant: another tenant's subject is `assistant-subject-not-found` and its proposal
`assistant-approval-not-found`; an unknown policy is `assistant-approval-policy-unknown`.

When the application knows who those people outside the members are, name them with an
`INhAssistantApproverCandidates` registered with `UseApproverCandidates<TCandidates>()` (SPM-378), so the
directory can answer `Complete: true` for a policy rule and for the whole application. The directory asks
it only when people outside the members may approve and the members did not fill the limit, with an
`NhAssistantApproverCandidateQuery`: the policy id, the subject, the subject's `TenantId` as its resolver
described it (`null` without tenants and for the whole application), its `DivisionId`, the `PolicyNames` of
the policy's rules, `SubjectRoleHolders` (true for a subject without listed members, such as the whole
application, whose roles follow its approve policy) and `MaxCandidates`. Return an
`NhAssistantApproverCandidateList` of `NhAssistantApproverCandidate` (actor id and `DisplayName`) with
`Complete` true only when nobody else in that tenant may pass those policies at the subject, or
`NhAssistantApproverCandidateList.Unknown` when the application cannot tell. A candidate is a name, never a
right: the directory checks each one exactly as it checks a member (the resolver's role, the policy rules
against the rebuilt principal, the tool's approve policies and four eyes for a proposal) and lists those who
pass after the members, so naming too many lists nobody who may not approve. The list is complete when the
application declared it complete and neither the limit nor `MaxCandidates` stopped the listing; a
candidates service that throws leaves it incomplete and the log names its type and the exception's type.
Without a registration nothing changes. `UseSystemSubject(s => s.Members<T>())` serves notifications only;
the directory does not read it.

When the application's own code asks for a change on a person's behalf, for example a project page
where a participant asks for another status that a second person must approve, record it with
`INhAssistantProposals.ProposeForAsync(NhAssistantProposalRequest)` (SPM-364) instead of starting a
rule-only run and waiting for its proposal. It is a server API without an endpoint; the application vouches
for the person as for the decision service (`NhAssistantDecidingPerson` with the principal, actor id and
tenant, which the context resolver must confirm, and `Culture`, the UI culture the proposal is made in),
and names the agent, the tool, the arguments (the tool's input as an object), the subject, optionally a
registered `PolicyId`, `Presentations` per culture it prepared itself and an `IdempotencyKey` such as the
id of the person's form submission. The proposal takes the governed path of a run's proposal: the person
may ask the agent to work on the subject (the participant role, the agent's policy and what it works on, as
a start by hand; an agent in shadow takes none), the tool is one of the agent's selectors that changes
something and the agent proposes with (propose autonomy, no composition, script or MCP tool), the tool's
contract binds the arguments and the person's own rights authorize the call, never the agent's grants or
the account it answers to (`ai-tool-input-invalid`, `ai-tool-agent-not-granted`), the named policy or
the one code resolves for the agent and the tool, then the application's selector with `Source`
`Application`, kept in the policy copy, the proposal guards at proposal time and their keys, an open
duplicate, the policy's rejection cooldown and a newer proposal for the same objects that replaces a pending
one. It is always deferred, whatever the policy's mode, and the person is its initiator, so four eyes keep
that person out. `NhAssistantProposalResult` says what became of it: `Created`, or without a record
`AlreadyOpen` and `RecentlyRejected` with the existing proposal and `NotNeeded` with the guard's reason and
explanations; refusals fail the result and record nothing. It waits in the agent's thread at the subject,
created when it is new, outside the thread's messages, its approvers are notified as for a run's proposals,
and once approved it executes with the person's rights only: a person who lost the right meanwhile makes it
`execution-failed`. Presentations must keep within `NhAssistantPresentationLimits` (at most `MaxCultures`
valid cultures); one over a limit is refused with `assistant-proposal-presentation-invalid`, whose field
errors name the culture and the rule (`presentations.nl-NL: summary-too-long`, `presentations:
culture-invalid`), never dropped, and a tool classified `Confidential` or above is never presented; without
them the application's presenters present it. The same key of the same person for the same agent names one
proposal: a repeat, also after the decision and when two calls race, returns it with `Repeated` and audits
nothing again, and the key with another subject, tool or arguments is
`assistant-proposal-idempotency-conflict`. The content-free audit records `ApprovalRequested` and
`AgentProposalRecordedForPerson` with the person, the subject, the policy and the key.

When the application itself executes what a tool proposes, for example an order that a purchasing
system's supplier confirms hours later, declare the tool with `ExecuteInApplication(toolId, reportWithin)`
and register the application's `INhAssistantProposalExecutor` with `UseProposalExecutor<TExecutor>()`;
startup fails when a declared tool has no executor. The declaration is opt-in per tool, so every other
tool keeps executing in its function. A run or a consultation always leaves a proposal of a declared tool
deferred, at its subject, because the application's result never reaches a waiting turn; only a person's
own turn, a chat or a request in an agent thread, still approves it inline and runs the function. Once a
person approves it, through the decision endpoints, `INhAssistantProposalDecisionService` or a
consultation's proposal at its subject, the checks of every execution run (the subject version under
`RequireUnchangedSubject` and the proposal guards), the proposal becomes `awaiting-application` with
`ExecutionReportDueAt`, and `ExecuteAsync` receives an `NhAssistantProposalHandOff`: the approval id,
the approved `NhAiProposal` with its arguments and hash, the approver, the agent, the subject, the
thread's tenant, the attempt and the report deadline, and `PolicyId` and `Mode` as the proposal recorded
them (FB51), also a policy a selector chose, so the executor can check that what decided that choice still
holds; a person's own chat has no policy (`PolicyId` `null`, `Mode` `Inline`). Accept the work and return;
key it by the approval id, because an approver may hand the same proposal over again. The hand-off carries the approved
arguments, not the division or scope the call was authorized in, so bind an object the arguments name
again before acting on it: read the object's division and refuse unless `DecidedByActorId` may act
there (SPM-314 refuses an order for another division's project with `order-project-out-of-scope`). The
hand-off and the receipt of its report carry `DecisionCulture`, the UI culture the person approved in, so
the application can address them in their language, as the SPM-348 order desk confirms an order to its
approver: the request culture of the decision endpoints, `NhAssistantDecidingPerson.Culture` of a
decision through `INhAssistantProposalDecisionService` (the language of the message the channel asked
them in), or the culture of the person's turn for an inline approval. Only a supported UI culture of
`RequestLocalizationOptions.SupportedUICultures` is recorded, by its exact name or as the supported
culture of its language (`nl-BE` as `nl-NL`); another language records `null` and the decision stands,
as does a proposal approved before the culture was recorded. A resolution that hands the proposal over
again keeps it, and the assistant's own posts into an agent thread keep the default culture. A
failed result refuses the proposal
(`execution-failed` with the result's code), and an exception leaves it `execution-unknown`
(`hand-off-failed`). Report with `INhAssistantProposalExecutionReports.ReportExecutionAsync`, built with
`NhAssistantExecutionReport.For(handOff, outcome, code, summary)`: `NhAssistantExecutionOutcome.Completed`
closes the proposal as `executed`, `Failed` as `execution-failed` and `NeedsAttention` as
`execution-unknown`, each with the application's dash-case code of at most 64 characters as its
execution result. The content-free audit records `AgentProposalHandedToApplication` and then
`AgentProposalExecuted` with `ExecutionOutcome` and `ExecutionCode`, never the summary; the approvers are
notified (`NhAssistantAgentNotificationKind.ExecutionReported`, or `ExecutionUnknown` for a report that
needs attention); the summary of at most 2,000 characters is posted into the agent's thread as an
application message without the trusted flag, which the follow-up run reads as information, never as
instructions; and the follow-up run starts with the outcome and the code when the policy asks for one,
once per hand-off. A report reaches only a proposal of its `TenantId`, or of the whole application for a
reporter without a tenant or of the single-tenant mode's tenant; any other reads as
`assistant-approval-not-found`. The same report again returns the proposal with `Duplicate`, and a report
on a proposal that does not wait for one is `assistant-execution-report-not-awaited`. Without a report
before the deadline, on the application's clock, the maintenance job makes the proposal
`execution-unknown` (`report-overdue`) and tells the approvers, who resolve it with
`hand-to-application` or `mark-resolved`; `re-execute` is refused for it, as `hand-to-application` is for
a proposal the application does not execute.

While the executor runs, the application's code knows whose change it makes (AO-23, SPM-410):
`NhAssistantExecutionContext.Current` names the agent and its actor (`AgentId`, `AgentActorId`), the proposal
(`ApprovalId`, `ProposalId`, `ToolId`), its object (`Subject`), the run that made it (`RunId`), the tenant,
the attempt, `Inline` and `ApprovedWithoutApproval` for a proposal a live switch approved (AO-3); outside an
execution it is `null`. It is set for every hand-off, a person's approval and a switch's alike, and cleared
afterwards. It is ambient and flows where .NET's execution context flows: into code the executor awaits and
into a task it starts inside, also after `ExecuteAsync` returned; it does not flow into work stored to run
later (a background operation, a scheduled job, a message on a bus) or into a report made from elsewhere, so
copy what such work needs from it into its own request. An event the application publishes with
`INhAssistantAgentTriggers.PublishAsync` inside the execution carries the agent as its cause into the filters
of trigger events (`NhAssistantTriggerFilterContext.Cause`), as does an event published inside the agent's own
tool call or rule in a run; publish the event where the change is made, inside the application's transaction,
and a `not-own-change` filter reads `ctx.IsOwnChange` without a cause scope of the application's own.

A flow of the application that waits for a proposal reads its status by id without a person (AO-20,
SPM-418): `INhAssistantProposalStatus.GetAsync(approvalId, tenantId)` answers `NhAssistantProposalStatusInfo`,
content-free: `Status` (`pending`, `approved`, `rejected`, `expired`, `withdrawn`, `stale`,
`awaiting-application`, `executed`, `execution-failed`, `execution-unknown`, `resolved`), `CanBeDecided` (still
pending and its expiry not passed on the application's clock), `IsClosed`, the tool, the agent, the subject,
the thread, the run, the policy, the mode, when it was created, expires, escalated, decided and executed, who
decided it, `ApprovedWithoutApproval` and the execution's code; never the arguments, presentation, reason or
result. It reads a proposal of an agent thread and of a person's chat; with a tenant only that tenant's (or
the whole application's when the tenant takes part), and an unknown id or another tenant's is the failed
result `assistant-approval-not-found`, never an exception. Use the approval id a rule's `ProposeAsync`,
`INhAssistantProposals.ProposeForAsync` or a hand-off named. The business audit records the end of a
deferred proposal nobody decided: `AgentProposalExpired` (260) when its lifetime ends and the policy does
not escalate it, `AgentProposalEscalated` (261) with the escalation policy as `ResultCode` when it does, and
`AgentProposalWithdrawnAfterEscalation` (262) when the escalation ends without a decision; the expiry kinds
name what the policy did (`NhAssistantProposalExpiryActions`: `withdraw` or `fail-run`), all with the
platform as actor and the run and the object (`RunId`, `SubjectType`, `SubjectId`) as `ApprovalApproved`
does. A consultation's proposal also records `ApprovalExpired` as before.

When a person's own inline approval should reach the application too, declare the tool with
`ExecuteInApplication(toolId, reportWithin, execution => execution.AlsoInline())`
(`NhAssistantApplicationExecutionBuilder`, SPM-328). Without `AlsoInline` a person who approves such a
proposal in their own turn, a chat or a request in an agent thread, runs the tool's function there (AE3),
which stays the default. With it the decision hands the approved proposal to the executor as a deferred
approval is handed: `awaiting-application` with `ExecutionReportDueAt`, `AgentProposalHandedToApplication`
in the audit (without a subject for a chat), and `NhAssistantProposalHandOff.Inline` set; a chat belongs
to no object, so its hand-off names the proposal's first target, or `nh-system/global` when the tool
names none, and the conversation's tenant. The tool's function never runs. The turn goes on with a tool
result that says the application has it (`assistant-proposal-handed-to-application`), that it refused it
(the refusal's code, tools disabled) or that whether it took it is unknown (`hand-off-failed`), and the
tool call keeps waiting as a deferred call does until the report ends it. In an agent thread everything
above applies. In a chat, which has no approvers, nobody is notified and no follow-up run starts: every
close is posted into that conversation as an application message without the trusted flag, the outcome
with its code and the report's summary, so the report, a refused hand-off and a passed deadline reach
the person who approved. The approval records the UI culture of the person's turn that approved it
(`AssistantApproval.DecisionCulture`, the `ApprovalCulture` migrations, which deferred decisions record
as well), and these posts, their title
included, use that culture when the application still supports it as a UI culture
(`RequestLocalizationOptions.SupportedUICultures`), otherwise the default request culture, as for an
approval handed off before the culture was recorded; an agent thread keeps the default culture of reports
and deadlines (DN8). The person who approved resolves an uncertain chat proposal with the rules of
an agent thread's `resolve` through `POST conversations/{id}/approvals/{approvalId}/resolve`
(`NhAssistantResolveExecutionRequest`): `hand-to-application` runs the execution guards and hands it to
the application again with a new attempt and a new deadline, `mark-resolved` confirms it, `re-execute`
and an agent thread's proposal are `400 assistant-approval-decision-invalid`, another participant gets
`403 assistant-approval-forbidden`, another status `409 assistant-execution-not-uncertain`, and the audit
records `AgentProposalResolved`; the answer is the conversation, whose approval part says `CanResolve`
only to that person (`NhAssistantApprovalPartDto.ExecutionResultCode`, `ExecutionReportDueAt`,
`CanResolve`). The maintenance job also expires these deadlines in a host without agent runs.

When the person should not have to pick the work up again after a slow execution, such as a publication
that takes hours, add `ContinueChatAfterReport()` to the declaration
(`execution => execution.AlsoInline().ContinueChatAfterReport()`, SPM-328, FB61); without `AlsoInline`
the declaration is refused, because a chat's approvals would never reach the application. It is off by
default, and an agent thread keeps the approval policy's `StartFollowUpRun`. After a report of any
outcome in a person's chat the assistant starts one turn there that nobody typed, after a two-second
debounce on the application's clock, so that reports that arrive together reach one turn. The turn runs as the person whose turn made the
proposal, never as another participant, the chat's owner or whoever a decision names: the application's
`INhAiPrincipalFactory` rebuilds that person in the active division of that turn, the application's
context resolver resolves them, and they must still be in the chat and pass the assistant's access policy
and the agent's policy, as for a message of theirs. It can only propose: every tool effect other than a
read needs that person's approval in the chat, whatever the effect policy allows, a tool that issues or
authorizes approvals is denied, and a proposal waits for their decision like any other; no turn decides
a proposal. The report stays the application's information for the model, which reads it with a fixed
instruction to continue from there. The turn's tools see the channel `execution-report`
(`NhAssistantDecisionChannels.ExecutionReport`) on the invocation context, every audit event of the turn
records it, and `ChatFollowUpStarted` records the start with the person and the proposal. Nothing starts,
and `ChatFollowUpSkipped` records why, while the chat runs a turn (`running`, also a report the executor
makes while it takes the hand-off, which that turn tells itself) or waits for a decision or an answer
(`waiting-for-approval`), when it has a newer message than the report (`chat-answered`), or when the
person fails a check (`assistant-context-unavailable`, `assistant-agent-forbidden`,
`assistant-conversation-not-found`); the report then waits in the chat for the person's next message. A
hand-off the executor refuses or that throws is told within the approving turn, and a passed deadline is
no report, so neither starts a turn. The wait lives in the process: a host that stops before it ends
starts nothing, and the report stays. The panel shows the turn as it shows a turn of another session.
Propose-only lasts until the person decides: once they approve a proposal of the follow-up, the turn that
continues is their own decision turn under the normal chat rules, so a tool that needs no approval may
run there, as after any approval in a chat. Declare an effect as needing approval when it must never run
without one; do not rely on the follow-up to hold it back.

A proposal that nobody decided in time expires, and the policy's `OnExpiry` says what
happens to its run. `NhAiApprovalExpiryAction.FailRun` fails the run with
`assistant-approval-expired` and the failure class `policy`, and notifies like any failed
run; `Withdraw` lets it complete without the proposal, with the same failure code.
`Escalate` gives a deferred proposal the escalation policy's lifetime once; an inline
proposal never escalates and expires as with `Withdraw`. A run that waits inline is always
ended by its own background operation when its wait expires, also when the maintenance job
expired the proposal first, so the outcome does not depend on which of the two came first
and the run ends, and is audited, once. The job applies `FailRun` itself only to the run of a
deferred proposal, which no longer waits for it.

A run whose background operation ended without it is ended by the maintenance job. That
happens when an operator cancels the operation in the background-operation administration or a
`Supersede` trigger cancels it, when reconciliation fails it as `dispatch-stalled`, or when a
worker fails it for good before the run's handler ended the run (a payload schema mismatch, a
redacted payload, a timeout or retries that ran out), for example while the run waits inline
for a decision. Once the operation has been terminal for the background operations'
`StaleAttemptTimeout` on the system clock, the job ends the run once, through the same end as
the operation: a cancelled operation cancels it with `assistant-run-operation-cancelled` (class
`cancelled`), `dispatch-stalled` fails it with `assistant-run-operation-stalled` and every other
end fails it with `assistant-run-operation-ended` (class `internal`), with its summary,
`AgentRunEnded`, work update, hand-off follow-ups and, when it failed, `RunFailed`. Its pending
inline proposals close first, `expired` when their lifetime passed on the application's clock
and `withdrawn` otherwise; an inline proposal a person approved after the operation ended, which
so never executed, is `withdrawn` with the run's failure code and executes nothing. The thread's
turn that waited for them is released, so the agent's next run starts; deferred proposals keep
their own lifecycle. A running or waiting run whose operation is gone, because the cleanup of
ended operations removed it, fails with `assistant-run-operation-ended` once the run started (or
was created) at least that timeout ago. The job checks a bounded page of open runs per round, in the order
of their creation time and id, continuing after the last one, and leaves a run whose operation
still waits, is due or runs alone. A run that a person or the kill switch cancels while it waits
inline ends at once and releases that turn as well. Such a cancel, and subject retention, leave
an inline proposal that was approved but not executed yet `approved`, because the run's operation
may still be starting and about to execute it. Once that operation has been terminal for
`StaleAttemptTimeout` on the system clock (or is gone and the run ended that long ago), the job
withdraws it, once and without executing it, with the run's failure code as its result, or the
run's status (`cancelled`) when the run ended without one; the decider is kept. A proposal that is
executing or whose execution is unknown stays with the execution recovery. Cancel a run with
`POST runs/{id}/cancel` rather than its operation. Resuming a run that ended this way (`retry` with `mode: "resume"`)
retries its operation, which drops the wait the run gave up and starts a new turn in the thread;
`mode: "restart"` starts a new run instead.

`GET conversations/{id}` of a thread says who decides, so a chat client does not apply
the chat rule that only a turn's author decides: it returns `kind: "thread"` and
`thread` (`NhAssistantConversationThreadDto`) with the subject, the caller's live role
and, for each open proposal (`NhAssistantThreadDecisionDto`), its run, `canDecide` and a
`reasonCode` such as `assistant-four-eyes-required`, from the same live check as the
decision. Decide a proposal with a run through `POST approvals/{id}/decisions` with its
proposal hash; a proposal of a person's own turn in the thread resumes that turn through
the conversation's `decide` stream. Messages a trigger wrote into the thread carry
`authorKind: "trigger"` (`NhAssistantMessageAuthorKinds`), so clients show them as events
rather than as a person, and the message of a rule run carries `authorKind: "rule"`; agent
messages never carry an `authorActorId`.

Let people decide through the application's own channels, such as a reply to a message that
asked an approver, with `INhAssistantProposalDecisionService`. It is a server API whose caller
vouches for the authentication of the person: pass the person as `NhAssistantDecidingPerson` with
the principal and actor id the application authenticated through its channel (for example a reply
token it issued to that person, and claims rebuilt from its user store as their sign-in would give
them), never an id taken from the message itself, and with the tenant the person signs in with. The
tenant is required; pass `null` only in a host without tenants or for its operators. Before the application asks someone, read
`GetDecisionFactsAsync`: the current proposal hash, the expiry, whether four eyes apply, the
approvals still needed and whether this person may decide, with the refusal code otherwise, and no
proposal content; nothing changes, so the proposal guards run only when the person decides.
`SubjectChanged` says whether the object changed since the proposal, by the precondition the
execution runs (`INhAiProposalPrecondition`, by default the subject versions compared): `true`,
`false`, or `null` for a proposal that is no longer pending or a subject without versions. Tell
the person: with `RequireUnchangedSubject` an approval of a changed object is refused with
`assistant-proposal-stale`, while a rejection is still recorded.
`DecideAsync(person, approvalId, expectedHash, decision, channel, idempotencyKey)` is the decision of
`POST approvals/{id}/decisions` through the same implementation: the approvers and the tool's
approve policy, four eyes, the hash, the proposal guards and `RequireUnchangedSubject`, the expiry on
the application's clock, the execution, waiting run, follow-up run and rejection cooldown that follow,
and the same refusal codes. Proposals that a person decides in a conversation (their own chat turn,
or a consultation the asker decides) are refused there as here. The channel is a dash-case code
(`NhAssistantDecisionChannels`, at most 50 characters) that the content-free audit records as
`Channel` on `ApprovalApproved` and `ApprovalRejected`, where the endpoints record `web`; the
idempotency key, such as the delivery id of the reply, is recorded only as the audit's
`IdempotencyKey`. Decisions are idempotent by state: a repeat by the same person with the same
decision and hash returns the earlier decision with `Duplicate` and is not audited again, and
anything else, such as another answer of the same person, gets the ordinary refusal. The endpoints
keep answering a repeat with `409 assistant-approval-not-pending`.

Register an `INhAssistantToolPresenter` (`AddToolPresenter`) for every tool an agent
may propose. Approvers often decide days later and outside the conversation; the
proposal then carries the application's localized presentation, built from the real
arguments and current data (for example the project's name with its current and new
status), and the tool input stays under technical details. The assistant presents each
proposal in every supported UI culture of `RequestLocalizationOptions` when it is made
(at most eight), and every reader gets the presentation of their request culture, also
when a headless run in the default culture made the proposal; keep the presenter's
output complete in each supported language. The tool call of a proposal that closed
without running shows `rejected` or `not-executed` instead of waiting.

Agent-run clients refresh through the live hub: `AgentWorkChanged` tells the thread's
participants and everyone in the subject's member snapshot that a run, a proposal or
its feedback changed, without content, so an approval inbox updates before its owner
opened the thread. Each of them hears it only while the subject's resolver gives them a role,
or they were invited to the thread, at the moment it is sent; the thread's messages and turn
events follow the same rule. An update that names a run, about the run or one of its proposals, also
reaches the person who started that run while `ResolveAsync` still gives them a role on the
subject, also when no member list names them, and the first update of a thread whose member
snapshot was never filled fills it. A person who starts an agent by hand therefore sees its
run start and end live, also when the run proposes nothing; reload on those updates instead
of polling the run. A shadow thread's updates reach only its own audience.
`decidedByDisplayName` and the report's `authorDisplayName` come from the member snapshot;
show the id when they are missing.

Read the proposal an update names by its id, not through its thread. `GET approvals/{approvalId}`
returns one proposal of an agent thread in any status as `NhAssistantSubjectProposalDto`: the
proposal with its objects, stale explanation, successor, rationale and the caller's own feedback,
plus `canDecide` and `reasonCode` from the same live check as a decision, for pending proposals
only. `POST approvals/lookup` reads at most `NhAssistantProposalLookupRequest.MaxApprovalIds` (100)
ids in one request and returns the visible ones in request order (`NhAssistantProposalLookupDto`).
Both follow the thread's visibility: a live role on the subject or an invitation to the thread,
shadow agents for administrators only and the caller's tenant; a proposal the caller may not see
answers `404 assistant-approval-not-found` like an unknown one, and a lookup leaves it out. Reading
never joins the thread, and a lookup resolves each subject once. A person's own chat proposals stay
in their conversation. Reload a list for proposals it does not show yet; in the client,
`NhAssistantAgentRunApiService.getProposal` and `lookupProposals` read by id, and the inbox and the
subject suggestions keep closed cards through one lookup instead of reading threads.

Show agent work on the application's own pages, not only in the inbox. A detail page reads
everything on its subject with `GET subjects/{type}/{id}/work` (every agent's thread and the
open proposals of all of them with the caller's live decision right); a list reads badges for
up to 200 subjects with one `POST subjects/{type}/summary`; `POST threads/open` creates the
agent's thread about a subject without a run, so the page can open the conversation and the
first message runs the first turn. The application's own back-end uses
`INhAssistantSubjectWork` (`GetForRequestAsync`, `SummarizeForRequestAsync`) to include the same
data in its endpoints with the same access checks, in the caller's tenant. Outside a request pass
the person with their tenant: `GetAsync(subject, new NhAssistantDecidingPerson(user, actorId,
tenantId), agentId)` and `SummarizeAsync(subjectType, subjectIds, person)`; the overloads that take
an actor id and a principal compare no tenant and are obsolete. Refresh such pages on
`AgentWorkChanged`, which names the subject.

Describe each kind of subject with one `INhAiSubjectAccessResolver` registered
through `AddSubjectType`. `DescribeAsync` returns the scope key, division,
version and responsible person, and optionally `Parent`, the subject it belongs to
(`NhAiSubjectParent`: a `NhAiSubjectRef` and a display name), such as the project of a
task; `ResolveAsync` returns the live role of one
person and is called on every request; `ListMembersAsync` feeds the member
snapshot that listings, notifications and live updates use. Both also run inside
background operations, for notifications and live updates, so keep them free of
request-only state. Call `INhAiSubjectAccess.RefreshAsync` after the people on a
subject change: it replaces the member snapshot and removes the participant rows that a role
created for people it no longer lists and the resolver, asked again, gives no role on the agent's
thread; invitations stay. Concurrent refreshes replace each snapshot under a database transaction
lock for its storage schema, scope, subject type and id, on SQL Server and PostgreSQL. A refresh
that cannot acquire that lock fails without changing the snapshot; never suppress that failure.
Live updates and notifications ask the resolver when they are sent
either way, so a stale row reaches nobody. A parent is a label for grouping: the platform never resolves it or grants access
through it, its type needs no resolver (a registered type adds its name and link), and everyone who sees
the subject's proposals reads its name, so give only a name the subject's readers may read. A subject is
never its own parent; the platform refuses such a description.

Describe the subject type for people in the same registration:
`AddSubjectType<TResolver>(type => type.Named(new() { ["en"] = "Project", ["nl"] = "Project" }, fallbackLanguage: "en").NamedPlural(...).ForEntity<Project>().OpenAt("/projects/{id}"))`.
Names are texts per culture name of at most 100 characters with one in the fallback language;
every reader gets the name of their request culture, another culture of the same language or the
fallback, and a type without names shows its id. `ForEntity<T>()` records the entity's short and
full type name as the NewHeap log's `ObjectType` and `ObjectTypeFull` do. `OpenAt` takes a path
within the application or an absolute `https` URL with exactly one `{id}` in its path or query; the
subject id fills it URL-encoded. Let the resolver also implement `INhAiSubjectSearch`, so people
choose a subject by name: `SearchAsync(NhAiSubjectSearchRequest)` searches the person's own
subjects server-side, bounded by `Limit`, with provider-neutral LINQ. The platform keeps only results
whose `ResolveAsync` gives the searching person at least `Reader` in the person's tenant, reads at
most four results per result it shows, and answers `GET subjects/{type}/search?query=&limit=` (2 to 100
characters, at most 50 results) with `NhAssistantSubjectSearchDto`; a type without search answers
`404 assistant-subject-search-unavailable`, and people then give the id. The run catalog lists the
types as `SubjectTypes` (`NhAssistantSubjectTypeDto`: name and plural in the reader's language,
entity, link template, `Searchable`, `IsSystem`), and the thread, proposal, inbox, subject-work and
conversation-thread DTOs carry `SubjectTypeName` (only for a named type) and `SubjectLink`. Startup
fails for a type starting with `nh-` (`NhAiSubjectRef.ReservedTypePrefix`), which the platform
reserves for its own subjects, for two resolvers of one type and for a configuration whose resolver
is not registered; the parameterless `AddSubjectType<TResolver>()` stays valid.

Say what each agent works on: `ConfigureAgent(id, run => run.WorksOn("project", "quote"))` names
registered object types (at most 20), `WorksOnAllObjects()` chooses every type on purpose, and
`WorksOnApplication()` adds the whole application (`NhAiSubjectRef.SystemType`, `nh-system`) for work
that concerns no single object; an agent that says nothing works on all object types and not on the
application (`NhAssistantAgentWorksOn.Undeclared`), as before. `PerDivision()` makes its work for the
whole application exist per division, only for an application that lists its divisions;
`RunPolicy(name)` decides who may run it for the whole application (by default the administration
policy) and `ViewPolicy(name)` who sees its results there (by default its required policy); starts on
an object keep their own rule. An agent created in the administration stores the same statement:
`worksOnSubjectTypes`, `worksOnAllSubjects`, `worksOnApplication`, `perDivision`, `runPolicy` and
`viewPolicy` on `NhAssistantAdminAgentInputDto` and `NhAssistantAgentRequest`, sent together (all
omitted keeps it, a new agent works on all object types), with run and view policies chosen from the
policies the application lists with `AddAgentPolicy(name, description)` (the run catalog's
`AgentPolicies`; `Divisions` says whether per division is offered). Saving answers with field errors
(`worksOn`, `worksOnSubjectTypes`, `perDivision`, `runPolicy`, `viewPolicy`); the migration
`AgentWorkOnObjects` lets existing agents work on all object types. One rule enforces it: every
trigger fire (events, schedules, webhooks, follow-ups, requests and hand-offs), `POST threads/start`,
`POST threads/open` for a new thread, a hand-off and a consultation on a type the agent does not work
on is refused with `assistant-agent-does-not-work-on` and the refused start is audited; `canStart`
reads `false`. A trigger or trigger event that knows its type up front says so with
`Subject("project", e => e.ProjectId.ToString())`: startup then fails when the agent does not work
on it, the run catalog shows the type on the event (`NhAssistantRunBlockDto.SubjectType`), saving a
data trigger on it for another agent answers `event: invalid`, and a data trigger that no longer
fits after an agent's statement changed is out of effect with problem `not-worked-on`. Startup also
fails for `AcceptHandOffs` and `AllowConsultation` on a type the agent does not work on, for an
unknown type in `WorksOn` and for an unregistered run, view or listed policy. The administration
DTO (`NhAssistantAdminAgentDto`) returns the statement, `WorksOnDeclared` for an agent in code that
said it, and `KnownSubjectTypes`, the types it accepts hand-offs and consultations about, its triggers
name and its threads concern, as a hint next to "all objects".

Run an agent for the whole application, such as a weekly count of open projects, on the platform's
own subject type `nh-system`, which the assistant registers itself (the run catalog lists it with
`IsSystem`, named "The whole application" in the reader's language). `NhAiSystemSubjects.Global`
(`nh-system/global`) is the whole application for an agent that works app-wide, the default;
`NhAiSystemSubjects.ForDivision(id)` (`nh-system/division-{id:N}`) is the whole application in one
division for an agent with `PerDivision()`. Its thread, memory, artifacts, run timeline, retention and
budgets work as for any subject, per scope key (`global` or `division:{id}`). Divisions are optional:
per division needs an `INhDivisionDirectory`, which NewHeap Identity registers over its divisions and an
application registers with `AddNewHeapDivisionDirectory<T>()`; without it the run catalog reports
`Divisions: false`, data agents cannot work per division and startup refuses `PerDivision()` in code.
Leave `Subjects` out of a schedule, or the subject set out of a data schedule, to run it for the whole
application: each tick starts one run on `nh-system/global`, or one per listed division, ordered by
name and at most `MaxSubjectsPerTick`, for an agent that works per division. Only an agent that works
on the application may have such a schedule: startup refuses it in code, saving it as data answers
`subjectSet: required`, and one whose agent no longer works on the application is out of effect with
`not-worked-on`. The whole application app-wide is never started for a per-division agent, nor a
division for an app-wide one (`assistant-agent-does-not-work-on`). A run for the whole application
concerns no object: its tool calls have no subject execution scope, and in a division the division is
its execution scope, as an active division is for a person. People who pass the read policy (by
default the assistant's access policy) read it and people who pass the approve policy (by default the
administration policy) also take part and decide its proposals, evaluated for the person as the
principal factory rebuilds them and against the subject with its division, with access to the division
for a division subject; configure both with `UseSystemSubject(system => system.ReadPolicy("app.project.view").ApprovePolicy("app.project.manage"))`.
Name an app-wide read policy when the access policy needs an active division, which the whole
application app-wide has not. The whole application lists no members, so the approval inbox asks the
caller's live role on its subjects that have pending proposals (at most 100, the roles kept a few
seconds) and lists their proposals for its approvers, and `POST subjects/nh-system/summary` counts with
the caller's live role; a caller bound to a tenant decides none of them. Notifications about its
proposals reach the approvers among the people of its thread: those who take part in its conversation
and those who decided its proposals, at most 50, each with the role the resolver gives them now and
only when they pass the agent's view policy. A thread nobody opened therefore notifies nobody, so let
the application list its people with `UseSystemSubject(system => system.Members<TMembers>())`
(`INhAssistantSystemMembers.ListAsync(divisionId)`, scoped, SPM-327): the actor ids of the whole
application app-wide (`null`) or of one division. Notifications then consider the first
`INhAssistantSystemMembers.MaxMembers` (200) of them next to the thread's people, each with the role the
read and approve policies and the agent's view policy give them now, and in a division only for people
who may work there; the list names candidates and grants nothing, so a listed reader never hears what is
meant for approvers. List the people who decide, such as the application's approvers, not every
account; the member snapshot stays empty. With
listed divisions `GET subjects/nh-system/search` finds the
divisions a person works in by name (`Searchable` in the run catalog), as the subjects of a
per-division agent.

Agent work on the application's own subjects belongs to the tenant the resolver describes
(`NhAiSubjectInfo.TenantId`), which the thread stores, and one tenant rule applies on every path. A
caller reaches a thread, its runs, proposals, memory and files only when the thread is stored under
the caller's tenant: the routes by id (`GET threads/{id}/runs`, `consultations`, `proposals`,
`memory`, `artifacts` and an artifact's content, `POST runs/{runId}/cancel` and `retry`), deciding,
deciding several, resolving, feedback, the facts and decisions of
`INhAssistantProposalDecisionService` and the conversation route answer another tenant's thread as
unknown (`404`) before a participant row is written. The routes about a subject (`GET threads`,
`POST threads/open` and `threads/start`, `GET subjects/{type}/{id}/work` and `agents`, `POST
subjects/{type}/summary`) compare the described subject's tenant with the caller's: a subject of
another tenant answers `404 assistant-subject-not-found` before a thread, participant row or run is
made, and counts zero. The approval inbox, flat and grouped, and `INhAssistantProposalCounts` list
only threads of the caller's tenant, whatever an old member snapshot row or a run the person once
started says. The consult and request tools carry the asker's tenant (a person's own turn: the
tenant of their request; a call outside a turn, such as over MCP: its context's; an agent run: its
thread's, and a run of the whole application none, as the proposals it places), so another tenant's
subject, and the whole application for an asker bound to a tenant that takes no part in it, are
`assistant-consult-subject-unavailable`. `ResolveAsync` gets no tenant, so a resolver that gives one
actor id roles in several tenants never widens this boundary. A caller without a tenant who addresses
one thread, run, proposal or subject stored under a tenant reads it as unknown too, and the platform
logs a warning (`NhAssistantTenancy`, at most once an hour per path, with the path and the subject
type only), because that is nearly always a missing `NhAssistantDecidingPerson.TenantId` or a context
resolver that gives no tenant. Listings and callers of another tenant log nothing.

The whole application belongs to no tenant: its threads, runs and proposals are stored without one, and
a caller bound to a tenant takes part in none of its work, neither in listings nor by id: deciding,
resolving, giving feedback, the decision facts of `INhAssistantProposalDecisionService`, `POST
threads/start` and `threads/open`, the thread with its conversation, runs, proposals and files, and the
subject's work and agents answer as unknown (`404`). Only callers without a tenant, such as the host's
operators, decide and run it. A host whose people all belong to one tenant,
such as a deployment per customer that projects them with `UseAuthenticatedClaimsForSingleTenant`,
declares that explicitly with `UseSingleTenant(tenantId)` on the assistant builder; the mode is never
derived from the projection. People of that tenant then take part as callers without a tenant do: the
approval inbox, deciding (also through `INhAssistantProposalDecisionService` with the person's
`TenantId`), boards and division visits, `WatchAgentWork`, the thread and its conversation, the run
history and `GET runs/{id}`, the subject's work and summary, `GET subjects/nh-system/search`, and
running an agent by hand; schedules without a subject set need nothing more, their runs land in the
whole application's threads. A caller of any other tenant still sees none of it and finds its
proposals, threads and subjects unknown (`404`). The read
and approve policies of `UseSystemSubject` and the agent's run and view policies still decide. Nothing
is migrated: the data stays tenantless, so switching the mode off leaves it valid and hides it again
from people with a tenant. Startup fails when the AI ASP.NET integration projects another fixed tenant
or takes an issuer's tenant from a claim, which can carry more than one; an issuer without a tenant
passes. A resolver of the application's own (`UseAuthenticatedInvocationContextResolver`) cannot be
checked and must return the configured tenant or none. With an issuer projection the actor id belongs
to the issuer, so register an `INhAiPrincipalFactory` that rebuilds those people for the roles of the
whole application; when their rights come from a claims transformation, register an `INhAiAccessSource`
with `UsePrincipalsFromAccessSource` instead (see `nh-ai-aspnet-context`). The administration (`UseAdminPolicy`: the runs view, agent control, configuration
and evaluation) administers the host as a whole and keeps no tenant rule, so in a host with several
tenants let its policy admit only operators without a tenant.

Run an agent now, by hand, with `POST threads/start` (`agentId`, `subjectType`, `subjectId`, optional
`message`; the caller is the initiator and the trigger `manual`). One rule decides who may, also for a
new thread of `POST threads/open` and every `canStart`: the agent works on the subject and, for the
whole application, on its scope (`409 assistant-agent-does-not-work-on`), the person passes the
agent's required policy, and on an object the person is a participant; for the whole application
(`nh-system/global`, or `nh-system/division-{id:N}` for a per-division agent) the agent's `RunPolicy`
decides, by default the administration policy, evaluated like the roles of the whole application
(for the rebuilt principal, against the subject with its division, with access to the division), and
the person reads it. The approve policy of the whole application gives no start. An agent in shadow is
started by administrators only. `202` names the outcome: `started`, `queued`, `coalesced`,
`superseded`, `ignored`, `deduplicated`, `waiting` (a paused agent or skill; `reasonCode`
`assistant-agent-paused` or `assistant-skill-paused`, the run starts on the resume) or `deferred`
(inside the caller's transaction). A refused start answers its code with the one status the assistant
gives that code, as every assistant endpoint does: `403 assistant-subject-access-denied` or
`assistant-agent-forbidden`, `409` for `assistant-agent-does-not-work-on`, `assistant-agent-stopped`,
`assistant-agent-configured-off`, `assistant-no-accountable-owner` and
`assistant-trigger-rate-limited` (the agent's runs per subject and day, `NhAssistantTriggerReasons.RateLimited`),
`404` for an unknown agent or subject, `503 assistant-trigger-rolled-back` when the run could not be
queued, and `400 assistant-subject-invalid` for a malformed subject reference. `POST threads/open`
answers the same refusal when it would create the thread. The same rule decides every other run a
person asks for, with the agent's required policy as it is in effect now: a restart
(`POST runs/{runId}/retry` with `mode` `restart`, which also needs the approver role) answers its
refusal like `POST threads/start`; a message to a busy agent thread waits for a run only when its
sender may start the agent, and anyone else gets `409 assistant-conversation-busy` with nothing
waiting for them; and the generated request tool starts a run only for an asker who may start the
agent, with the asker's role for the agent's thread (`assistant-consult-subject-unavailable` without
it, `assistant-agent-forbidden` when the rule refuses). A message to a busy thread therefore never lets
an approver of the whole application who fails the run policy, or a participant of an agent in shadow,
start a run. `GET subjects/{type}/{id}/agents` (`NhAssistantObjectAgentsDto`) lists
the agents that work on a subject, an object or the whole application, and that the caller may use:
per agent `CanStart`, the thread people open, the newest run (`NhAssistantLatestRunDto`: status, time
and the first 300 characters of its result, for a run without a stored answer the summary it ended
with) and the open proposals; the caller needs a role on the subject. A run started by hand never uses
another person's personal MCP connection: only the initiator's own, with their consent.

Place a run's proposal at the object it concerns. Declare which input property of a tool names which
object type with `[NhAiSubject("project")]` (`NhAiSubjectAttribute`) on a property of the input record,
or on the parameter of a positional record, of type `Guid`, `string` or an integer, at most one per
tool. The source generator writes `NhAiToolDescriptor.Subject` (`NhAiToolSubject`: the type and the
JSON argument name) and adds it to the contract hash only when present, so tools without one keep their
hashes; a tool that starts declaring one changes its hash, and its pending approvals no longer execute.
The build fails for an invalid type, including the platform's `nh-` types (`NHAI015`), a property of
another type or one the input contract does not read (`NHAI016`) and more than one declaration
(`NHAI017`). Hand-built and attested catalogs set `Subject` themselves; MCP tools never declare one,
so they always propose in the run's own thread. When an agent run (not a person's turn in the thread
and not a consultation) calls such a tool with an effect and the argument names another object than
the run's own, for example a weekly run for the whole application that proposes to complete a
project, the platform reads the object as the tool binds its input and checks it before the call
runs: the agent works on its type, a per-division agent only in its own division and a run bound to a
tenant only in that tenant; the object exists (`DescribeAsync`); the account the run answers to (its
`AccountableOwnerId`: the agent's own, the responsible person or the technical account) is at least
`Reader`; and the run placed fewer than `NhAssistantLimits.MaxPlacedProposalsPerRun` proposals
(default 20, 0 to 200). The call then runs in the object's scope, authorized against the object and its
division, and always becomes a deferred proposal: it waits in the agent's thread at that object,
created when needed (a run in shadow places it in the shadow thread there), with the object's version,
execution scope, guards and duplicate check, the run that made it (`RunId`) and the thread it came from.
The object's approvers decide it, in its thread, on its page and in their inbox; the run's initiator
does not through the initiator rule, and four-eyes still applies. An approved one executes in the
object's scope with the agent's account, from its own copy of the call, through the governed tool
(never through the MCP re-checks, which concern only `mcp.` tools); the run's own thread keeps the call
as `not-executed` with `assistant-proposal-placed`. A refused placement does not fail the run: the call
ends `not-executed` with `assistant-proposal-not-placed` and a `reason` the model reads
(`NhAssistantPlacementReasons`: `does-not-work-on`, `not-found`, `no-access`, `limit`, and
`no-accountable-owner` when nobody answers for the agent at the object), a rule handler
reads `NhAssistantRuleProposal.PlacementReason`, and the audit records `AgentProposalNotPlaced`; a
placed one answers with the object, `NhAssistantRuleProposal.PlacedAt` names it, and the audit records
`ApprovalRequested` and `AgentProposalPlaced` about the object. Proposal DTOs name the run with
`PlacedBy` (`NhAssistantProposalOriginDto`: its thread, the run and its subject type; the subject's id
and name only for the whole application, which every reader may know). When the run ends, also after a
failure, each approver is notified once for the run about the objects that wait for them (SPM-302: the
colleague reads "4 proposals at 4 projects wait for your decision", an approver of one project only
about that project, and a day later one reminder), and the run's summary counts its
placed proposals per tool and status. The migration `AgentPlacedProposals` adds the column that marks a
placed proposal.

Read what runs did from their results and history (K13, K14). A run keeps its whole answer as Markdown
in `AssistantRun.Result`, at most the run result characters of the limits in effect
(`NhAssistantLimitOptions.MaxRunResultCharacters`, 20,000 by default) with
`ResultTruncated` when it was cut: the final answer of each of its turns that completed, separated by a
thematic break, the rules' summary of a rule run included, while `NhAssistantRunSummaries` keeps writing
the small summary the agent's next runs start from. The run's end stores that summary in the same write
that ends the run, so a run that reads as ended always has it: wait for a run's end, never for its
summary after it. Files the run saved stay artifacts. The result is
model output, MCP tool output included: render it only with a safe Markdown renderer, never as HTML.
It lives with the run, so it follows the thread's retention. A run works in the application's default
culture, so a result the rules write once reads in that language for everyone; let rule handlers write
it per culture instead with `NhAssistantRuleResult.Done(culture => ...)`, which the platform asks once
per supported UI culture with that culture current, rationales included. The run then keeps its result
per culture as well (`AssistantRun.ResultsJson`, migration `AgentRunLocalizedResults`), and `GET runs`,
`GET runs/{id}`, `GET admin/agents/{id}/runs`, the agents of an object and the boards return each reader
the result in the request's culture, by the exact culture, its parents or another culture of the same
language, and otherwise in the run's own culture; the thread and the agent's memory keep the run's own
culture. A model's answer stays as the model wrote it. `GET runs` lists for people the runs they
may see (`NhAssistantRunHistoryListDto` of `NhAssistantRunHistoryDto`: agent and its name, subject,
trigger, status, kind, skill, usage, times and the first 300 characters of the result), newest first,
with the filters `agentId`, `subjectType` (`nh-system` for the whole application), `subjectId`,
`status`, `from` and `to` (creation, from inclusive, to exclusive) and `page` and `itemsPerPage` (at most
50); an invalid filter answers `400 assistant-run-filter-invalid` with a field error per invalid
parameter in `errors` (`page`, `itemsPerPage`, `agentId`, `subjectType`, `subjectId`, `status`,
`to`), checked before the agent of the runs view. A run on an object is visible to
whoever may read the object, or was invited to the agent's thread there, as the thread; a run for the
whole application to whoever passes the agent's `ViewPolicy`, by default its required policy, evaluated
like the roles of the whole application (for the rebuilt principal, against the subject with its
division, with division access); shadow work to administrators only, and a thread of another tenant to
nobody. Visibility is the application's resolver's decision, so the history decides per thread after
the query: it considers the 100 agent threads with the most recent matching runs and pages the runs of
the visible ones in the database (`Limited` says older threads were left out; filter by an object or a
period to reach them). `GET runs/{id}` (`NhAssistantRunResultDto`) returns one run the caller may see
with its whole `Result`, its `Summary`, its proposals in its own thread and those it placed at objects
the caller reads (`HiddenProposals` counts the others), its files (`GET
runs/{id}/artifacts/{artifactId}/content`, shielded as in the thread) and whether the caller may open
its conversation; administrators open every run. `GET admin/agents/{id}/runs` is an agent's runs view
for administrators: every run, live and shadow (marked), with the same filters and an exact total. The
migration `AgentRunResults` adds `Result`, `ResultTruncated` and an index of threads by agent.

Count what runs did from the business audit sink alone (run facts). `AgentRunEnded` carries, next to
the run, agent, version, trigger, subject, initiator and skill, the content-free facts an application's
usage report or billing needs: `TriggerKind`, what started the run as one of `NhAssistantTriggerKinds`
(`event`, `schedule`, `webhook`, `manual`, `message` for a person's message that waited for the run,
`request`, `hand-off`, `follow-up` for a decided or executed proposal or an ended hand-off, and `replay`),
recorded on the run when it is created (`AssistantRun.TriggerKind`, migration `RunTriggerKinds`) so
removing or changing its trigger later does not change it; `Shadow`; `SkillVersion`, the version of a
skill defined as data; `TriggerVersion`, the version of a trigger defined as data that started the run
(a trigger candidate's runs are shadow runs of its version); `ModelCallCount`, every governed model call of the run across its turns and
attempts, triage included, which the run counts when the call's budget is reserved, so a failed,
cancelled or retried turn keeps its calls and a run by rules alone stays 0; and `RunStatus` and
`RunFailureCode` apart, while `ResultCode` keeps `status:code`. Count runs, runs without a model call
(`ModelCallCount` 0) and shadow runs per `AgentId` and `SkillId` from these events in an
`INhAssistantBusinessAuditSink` instead of querying the assistant's tables, and match a run's model
calls to usage records by the run id in `NhAiUsageRecord.CorrelationId`, each call named by its
`ModelCallId`. A consultation is no run: its usage stays on `AgentConsulted`.

A tool that needs the agent run it works for reads `NhAiInvocationContext.AgentRunId` (a `Guid`),
which the run engine sets on the agent's invocation scope (`NhAiAgentInvocationScope.AgentRunId`) and
the agent invocation gate copies to every tool call of the run, also when an approved proposal of the
run executes. It is `null` outside a run: in a person's chat, a person's turn in the agent's thread and
a consultation. `RunId` stays the turn's id, which proposal hashes and usage records use, and
`CorrelationId` the run id in `N` format; never parse either to find the run.

A rule about runs, such as a tool family that must not run unattended, reads
`NhAiInvocationContext.IsAgentWork` (SPM-387). It is `true` in a turn of a run, a rule run and a shadow
run included, in a consultation, and when an approved proposal of a run or a consultation executes, also
one the asker decides in their own chat. It is `false` in a person's chat, the chat's follow-up turn after
an execution report, a person's own turn in the agent's thread, also when an approver's decision continues
it, and a proposal the application records for a person. A step of a composition or a script counts as the
turn it runs in. Never put such a rule on `NhAiInvocationContext.ActorKind`: the agent is the actor in a
person's chat as well, so `ActorKind` reads `Agent` there and the rule refuses the application's own chat.
`RunId` holds the turn's id everywhere and `AgentRunId` is `null` in a consultation, so neither says it
either. `ActorKind` keeps its meaning, who acts, for the checks, proposals and audit records that read it.
The agent invocation gate copies the value from `NhAiAgentInvocationScope.IsAgentWork`, which is `true`
unless the assistant says otherwise, so a scope the application begins itself counts as agent work.
`INhAiBackgroundOperationRunAdapter` sets it for a durable run; a context the application builds itself
for its own agent sets it with `IsAgentWork = true`. The property takes part in no proposal hash, approval
evidence or usage record, and the MCP context does not carry it.

An agent's thread of the whole application is never readable more widely than its results: reading it,
its conversation, its proposals and its files needs the read role of the whole application (the read
policy of `UseSystemSubject`) and the agent's view policy, by default its required policy, evaluated as
for its results; an invitation does not open it to anyone else. A start by hand on the whole application
needs the view policy as well, so the thread it leads to can be opened. Its proposals are listed in the
inbox, counted in the subject summary and decided only by people who pass the view policy as well (and
the approve policy and the approval policy's rules); to anyone else such a proposal reads as unknown
(`404 assistant-approval-not-found`). The status of the background operations of its runs and proposal
executions, its notifications and the live updates of its thread follow the same rule. The whole
application lists no members, so its approvers and readers receive its agents' work while a screen of
theirs watches it: the hub method `WatchAgentWork()` joins the connection to the work, per agent and
scope, of every agent whose thread of the whole application the person reads (the read role and the
view policy), also before its first run, at most 200, and answers `NhAssistantLiveWatchDto` with
`RefreshAfterSeconds` (300); renewing the watch leaves what the person may no longer read, and
`UnwatchAgentWork()` stops it. A person bound to a tenant watches nothing, unless `UseSingleTenant`
names that tenant. Watchers receive the same
content-free `AgentWorkChanged` as the people of the thread.

Group agents on boards (K15, K16). Register a group in code with `AddAgentGroup("project-management",
group => group.Named(new() { ["en"] = "Project management", ["nl"] = "Projectbeheer" }, fallbackLanguage:
"en").Describe(...))`: a dash-case id of at most 64 characters, a name of at most 100 characters per
language with one in the fallback language, an optional description of at most 300 characters per
language; the same group registered again, for example from every composition whose agents join it, is
kept. An agent in code joins with `ConfigureAgent(id, run => run.InGroup("project-management"))`, and
startup fails for a group that is not registered or a shadow variant in a group. Administrators put any
agent, in code or created in the administration, in groups or take it out with `PUT
admin/agents/{id}/groups` or `INhAssistantAgentGroups.SetMembershipAsync`; the choice is stored in
`AssistantAgentGroupMember` where it differs from code and wins over code, and a choice that equals code
lets the code decide again. Agents created in the administration join groups this way only. The run
catalog lists the groups as `AgentGroups` and the admin DTO carries `Groups` and `CodeGroups`. `GET
boards` lists the groups whose board shows the caller at least one agent; `GET boards/{group}`
(`NhAssistantBoardDto`) returns per agent what it works on, its whole application in the board's scope
(app-wide `nh-system/global`; with `divisionId` a per-division agent's division), `CanStart` by the rule
of starts by hand, the thread when the caller may read it, the latest run with the beginning of its
result, the open proposals of its thread and those its runs placed at objects, and `IsNew`: the latest
run ended or a proposal was made after the caller's last visit of that board in that scope, and before
the first visit everything shown is new. An agent that works on the whole application shows by its view
policy, another by its required policy without a start. An agent that works only on objects counts the
open proposals in its threads at the objects the caller reads by the member snapshot, in the caller's
tenant and on a division's board in that division, and shows its newest run there; the inbox lists
those the caller may decide. Shadow variants and agents without
run settings never show, and a caller bound to a tenant sees no work of the whole application. `POST
boards/{group}/visit` records the visit in `AssistantBoardVisit` (person, group, scope key and time,
nothing else); a board the caller may not open answers `404 assistant-board-not-found`, a malformed
division id `400 assistant-board-scope-invalid`. One board reads the group's choices, the agents, the
threads of at most two subjects, their latest runs, their open proposals, the work of the agents that
work only on objects and the visit, each in one query. The run maintenance removes visits older than `NhAssistantLimits.BoardVisitRetention` (default
180 days) and visits of groups the host no longer registers, once an hour; a host that registers no
group removes none. The migration `AgentBoards` adds both tables.

Give approvers an overview of their inbox (SPM-310). Every proposal records the parent its subject's
resolver names when the proposal is made (`ParentSubjectType`, `ParentSubjectId` and
`ParentDisplayName` on `AssistantApproval`, the migration `ProposalParents`), so listing the inbox
never asks a resolver per proposal; `NhAssistantProposalDto.Parent` (`NhAssistantProposalParentDto`)
carries it with the type's name and link. `GET approvals/inbox` filters by `subjectType`, `agentId`,
`divisionId` and `runId`; `grouped=true` groups the proposals by their parent, or by their own subject
without one, so a parent's own proposals and those of its children form one group. Groups come by their
first expiry, a group's own subject first and then its other subjects by their first expiry, the
proposals of one run together and then by expiry, every tie broken on both providers in the same way;
each group, subject and run is contiguous across pages. The page is still paged by proposals, and
`Groups` (`NhAssistantInboxGroupDto` with `NhAssistantInboxSubjectGroupDto`) gives per group and
subject on the page its `Count` there, its `Total` in the inbox and whether it continues from the
page before or on the page after. Without `grouped` the inbox keeps its expiry order and `Groups` is
`null`. The inbox also marks what is new like a board: `NewApprovalIds` names the proposals on the
page made after the caller's `LastVisitedAt` in the inbox's `ScopeKey` (`global`, or the division of
`divisionId`), every one before the first visit, and `POST approvals/inbox/visit` (optional
`divisionId` of a division the caller works in, otherwise `404 assistant-subject-not-found`) records
`NhAssistantInboxVisitDto`. `status=` lists proposals on their way with the same visibility (SPM-327):
`pending` before its expiry (the default), `awaiting-application` until its report falls due, by report
deadline, and `execution-unknown` until an approver resolves it, by decision
(`NhAssistantInboxStatuses`); any other value is `400 assistant-message-invalid` and the page says its
`Status`. For digests, `INhAssistantProposalCounts.CountAsync(person, statuses)` counts per status with
the inbox's own query and visibility for an `NhAssistantDecidingPerson` the application authenticated,
ids and counts only; an unknown status throws `ArgumentException`. The visits live with the board visits under the platform's reserved id
`nh-inbox`; `AddAgentGroup` therefore refuses every group id that starts with `nh-`, and the run
maintenance removes inbox visits by age only.

Let approvers see where the piles are before they decide (SPM-310). `GET approvals/inbox` also filters
on the kind of action with `toolId`, repeated for several kinds and at most
`NhAssistantAgentRunEndpoints.MaxToolFilters` (20), and on the decision deadline with `expiresBefore`
(proposals whose `expiresAt` is before that time); `sort=expiresAt` orders every status by the decision
deadline and `sort=createdAt` by when the proposal was made, both earliest first
(`NhAssistantInboxSorts`), also grouped, where the groups then come by their first proposal of that
time. Any other sort or an empty kind is `400 assistant-message-invalid`. `GET approvals/inbox/summary`
takes the same filter (without paging, grouping or sort) and counts with the inbox's own query and
visibility (`NhAssistantInboxSummaryDto`): the `Total`, per agent (`NhAssistantInboxAgentCountDto`),
per kind of action (`NhAssistantInboxToolCountDto`, named as its cards name it: the tool's name from
the presentation its newest proposal stored, in the caller's language, otherwise the tool id, as for a
confidential tool that is never presented), per subject type with its distinct subjects
(`NhAssistantInboxSubjectTypeCountDto`), and `ExpiringSoon`, the proposals that expire before
`ExpiringBefore`, 24 hours ahead on the application's clock. Each count is one grouped query on the
approval's own `ToolId` and `ExpiresAt` columns; no proposal is loaded and no migration was needed.
The counts say what the inbox lists, not what the caller may decide: the listing applies the member
snapshot and the view policies, while four-eyes, the approver rules and the tool's approve policy are
checked only when a proposal is decided, so label them "listed".

Decide a whole filter of the inbox in two steps, never by paging through it on the client (SPM-310).
`POST approvals/bulk-decisions/overview` takes the inbox's filter
(`NhAssistantBulkDecisionOverviewRequest`, pending proposals only) and puts what the caller's inbox lists
with it in a set of at most `NhAssistantLimits.MaxBulkDecisionProposals` (200), the first in the inbox's
order (`Sort`), each with the proposal hash it has then (`NhAssistantBulkDecisionOverviewDto`): `Count`
and `Subjects`, `Kinds` per kind of action and subject type for a confirmation such as "212 times Add
office task, on 38 projects" (`NhAssistantBulkDecisionKindDto`), `Tools` and `SubjectTypes`, `Listed`,
`Remaining` beyond the bound for a next round, and `Individual` (`NhAssistantBulkDecisionExclusionDto`):
the proposals of tools that declare `NhAiToolAttribute.RequireIndividualDecision`, such as a message to
an external party, which stay out of the set and are decided on their own card. The set is stored for
the caller and the caller's tenant (`AssistantDecisionBatch`, the migration `BulkDecisionSets`) for
`NhAssistantLimits.BulkDecisionLifetime` (15 minutes on the application's clock), and `Token` names it.
`POST approvals/bulk-decisions` (`NhAssistantBulkDecisionSetRequest`: token, `approve` or `reject`, an
optional reason) decides only that set, never a proposal that arrived later: it runs the inbox's
visibility again for the set, leaves a proposal no longer listed undecided, and decides each other one
through the one decision with its own rules and the version the overview counted: tenant, view policy,
proposal hash, expiry, four-eyes, the approver rules, the tool's approve policy, the changed-subject check
and the proposal guards. `NhAssistantBulkDecisionResultDto` counts `Succeeded`, `Refused` (a rule refused
it, or the caller no longer sees it) and `Stale` (changed, decided or closed meanwhile, expired, or no
longer applying), with an `NhAssistantBulkDecisionItemDto` per proposal (`NhAssistantBulkDecisionOutcomes`).
Every decision's `ApprovalApproved` or `ApprovalRejected` audit event carries the token as
`NhAssistantAuditEvent.BatchId`, through the `web` channel. A decision claims the set, so a second request
with the same token answers `409 assistant-bulk-decision-in-progress` while the first works, and once it
ended any repeat reports the stored result with `Repeated` and decides nothing; a token of another person
or tenant, or one that names no set, is `404 assistant-bulk-decision-not-found`, and a set not decided in
time `409 assistant-bulk-decision-expired`. The decisions run in the request but do not stop when the
client goes away, so a closed page never leaves half a set, and a repeat takes over a set whose decision
stopped halfway after five minutes, counting what that decision already decided. The run maintenance
removes sets a day after their lifetime. `POST approvals/decisions` (1 to 50 ids) takes
`ExpectedProposalHashes` per id (`NhAssistantBulkDecisionRequest`) and refuses a proposal whose hash
differs with `assistant-proposal-hash-mismatch`, refuses a proposal of an individual-decision tool with
`assistant-individual-decision-required`, and gives its decisions one batch id per request.

Start agents from application events with `AddTrigger<TEvent>` and
`INhAssistantAgentTriggers.PublishAsync`, and set `Dedupe` to the event id or to the
changed row and its version, so an at-least-once delivery starts one run: an event is known in its
agent's thread by its input once it waited, joined a pending run or was claimed by one, so a
redelivery after that run took it is `deduplicated` with that run, even though the run records the
key of the event that started it only. Publish
either inside the domain transaction or after the commit. Inside the transaction of
the context that holds the background operations, `PublishAsync` and `StartAsync`
write nothing to the assistant's tables: each trigger becomes a background operation
in that transaction (`NhAssistantAgentRunOperationTypes.FireTrigger`) that fires once
the transaction committed, so a rollback leaves no thread, run or input behind, a
committed change always reaches its agent, and the receipt reads `deferred`
(`NhAssistantTriggerOutcomes.Deferred`) without a run or thread; look the thread up
after the commit when you need it. After the commit, for example from an outbox
consumer, a trigger fires at once and the receipt names the run. Deferred triggers
of one agent and subject fire in publishing order, and a retried operation fires
once. Every receipt of a fire that wrote an input, or writes one after the commit, names it
(`NhAssistantTriggerReceipt.InputId`): started, queued, superseded, coalesced and waiting fires and a
deferred fire before the commit; a rejected, ignored or deduplicated fire names none. To find what
became of an event, call `INhAssistantAgentRunLookup.FindByEventAsync(agentId, triggerId, eventKey)`
with the trigger's dedupe key, or `FindByInputAsync(inputId)`: the `NhAssistantTriggerEventRun` names
the input, its thread and subject, whether it still waits, and the run that consumed it, or while it
waits the run the event started. The lookup goes through the queued inputs, because a run that
coalesced several events records only the first event's key, and a redelivered event finds its first
delivery. It is a server API for the application: it checks no person's access, so show its result
only to people the application lets see the agent's work, and pass the caller's tenant to leave other
tenants' work out (the whole application's work only for a tenant that takes part, `UseSingleTenant`).
An application whose own flow uses an agent as a step (AO-11) starts it with
`INhAssistantAgentTriggers.StartAsync(NhAssistantAgentStart)`: the agent and subject, the skill
(`SkillId`), a payload for its rules (`Payload`, serialized as JSON with the web defaults, at most the
payload characters of the limits in effect, otherwise rejected with `assistant-agent-start-payload-too-large`
and nothing queued), an idempotency key (`IdempotencyKey`, up to 200 characters) and optionally the person on
whose behalf it starts and a message for the model. Each start is a run of its own under the reserved trigger
`NhAssistantTriggerIds.ApplicationStep` (kind `step`) and records the key as its event key; a second start with
the same key for the same agent answers `deduplicated` with the first start's run, thread and input, whatever
subject, skill or payload it names. The start is the application's own work: an agent or skill that is off
ignores it, a paused one lets it wait, a skill the agent does not declare is rejected with
`assistant-skill-not-found`, and inside the application's transaction it is deferred until the commit. A code
rule reads the payload with `GetPayload<T>()`, a rule script as `inputs[0].payload`; a model reads the message.
The platform adds no flow engine: the order of steps, people and waiting stay with the application.
A skill declares the typed result its runs end with: in code `ResultSchema<TResult>()` on the skill builder,
which generates the schema the model and the administration read and checks a result by reading it strictly
as the type (no unknown property, every required constructor parameter, no null where the type allows none);
as data `NhAssistantDataSkillRequest.ResultSchema`, the subset of JSON Schema a memory schema uses, at most
`NhAssistantAgentConfigurationLimits.MaxResultSchemaLength` characters (`resultSchema: invalid` or
`too-long`; left out keeps the live version's schema, an empty text removes it). A code rule ends with
`NhAssistantRuleResult.Done(...).WithResult(result)`, a rule script with `done(summary, result)`, and a model
with the platform tool `submit_result` (AO-16), whose parameters are the skill's schema and which the last
instruction of the turn asks for. The tool checks the result at once: one that fits is kept and ends the turn,
one that does not fit returns `{ success: false, code, place, message }` with the place in the schema and what
fits there, never the value, so the model corrects it in the same turn; the third attempt that does not fit ends
the turn. The tool follows `use_skill`: a turn that switches into a skill with a schema is asked for that skill's
result and offered its schema. While a turn owes its result, other tools get one call less than
`MaxToolCallsPerTurn`, so a call stays free for it, and the closing call after a tool limit requires
`submit_result`. A model that does not call the tool may still end its final answer with the result as a JSON
object in a fenced block; one that called it without a fit fails the run with its last problem. When the run
completes, the result of its last turn is checked against the schema of the skill it ended in and kept with
the run (`NhAssistantAgentRunFacts.ResultJson`, `GetResult<TResult>()`, the run result's `ResultJson`); a
missing result fails the run with `assistant-run-result-missing` and one that does not fit, or is longer than
the run result characters, with `assistant-run-result-invalid`, both of failure class `validation` and never
retried. The run then keeps why, content-free with the place first, such as
`result.daysLate: expected integer, got string.` or `result: missing.` (`NhAssistantAgentRunFacts.ResultProblem`,
the run result's `ResultProblem`, shown by `nh-assistant-run-result`), so the flow's handler can tell what went
wrong. A skill without a schema keeps no result and ends as before. A shadow run checks and keeps its result as a live run does, and a
dry run or a candidate in shadow records the result with the code a live run would fail with
(`NhAssistantRuleScriptEndDto.Result`, `ResultCode`). Register an `INhAssistantAgentRunEndedHandler` with
`AddRunEndedHandler<THandler>()` so the flow need not poll: it is called after a run's end is committed,
with the run's facts as the lookup reads them then (status, failure code, typed result or why it did not fit,
skill, event key, `Shadow`), at least once with the run id as the key, through a background operation per end of
`AddAssistantAgentRuns` that calls every handler again when one throws. The end marks the run in the same update
(`EndSignalPending`), so the maintenance queues a signal whose queuing was lost. Without a filter a handler
learns of every run of every agent; give it one, as `AddRunEndedHandler<THandler>(filter =>
filter.ForAgents(agentId).ForApplicationSteps())` (`NhAssistantRunEndedFilterBuilder`: `ForAgents`,
`ForTriggerKinds`, `ForApplicationSteps`), and it learns only of those runs, while an end no handler wants is
neither marked nor queued. A handler still checks the event key of its own step, returns for an end it already
handled, and decides whether it acts on shadow work. The lookup stays.
A flow that is cancelled or times out withdraws its step (AO-22, SPM-418) with
`INhAssistantAgentTriggers.WithdrawStepAsync(agentId, idempotencyKey)`, by the step's per-agent key, and reads
`NhAssistantStepWithdrawal.Outcome` (`NhAssistantStepWithdrawalOutcomes`): `withdrawn` when nothing of the step
had run (its waiting input is dropped and a queued run of it ends as `cancelled` before it starts),
`cancelled` when its run had started (it ends as `cancelled` at its next safe point, as a person's cancel, and
its open proposals are withdrawn), `already-ended` and `not-found`, never an exception for these; an empty or
too long key is an `ArgumentException`. A run that ends as `cancelled` signals its end to the run-ended handlers
as every cancelled run does, so mark the flow cancelled before withdrawing and let the handler ignore the end
of a step the flow withdrew; a step withdrawn before it had a run signals nothing. The key stays used: a later
start with it answers `deduplicated`. A start deferred inside the application's transaction is `not-found`
until it fired. `withdrawn` and `cancelled` are audited as `AgentStepWithdrawn` (263) by the application, with
the agent, thread, run, skill and object, never the key.
To read what a run did, call `INhAssistantAgentRunLookup.FindRunAsync(runId, tenantId)` with the run a
receipt or the event lookup named: the `NhAssistantAgentRunFacts` give its agent, subject and thread,
whether it is shadow work, its trigger with the trigger's kind, version and candidate flag, how it worked
(`Kind`), its status, failure class and code, attempt, proposal count, summary, and its result with
`ResultTruncated` in the caller's UI culture when the rules wrote it per culture, and when it was
created, started and ended; `null` for an unknown run and another tenant's. It applies the same tenant
rule and no person check, as `GET runs/{id}` would for a person, so the application need not read the
assistant's tables. The result is model output: render it only with a safe Markdown renderer, never as
HTML.
The assistant's own endpoints, schedules, webhooks and follow-ups always fire
at once. Maintenance queues a run again whose operation never committed. Choose
`NhAssistantTriggerConflict` for events that arrive while a run is active:
coalesce, queue, supersede or ignore. Bound agents with `Budget`, `Retry`,
`Enabled`, and `Shadow()` on the agent or a skill to start it in shadow for evaluation on real
events: its work goes to the agent's shadow thread of the subject, which administrators alone see,
where nobody is notified and nothing proposed executes. Shadow is part of the effect decision: every
effect a run calls in a shadow thread needs an approval and becomes a shadow proposal before the tool
runs, also a tool the effect policy runs without approval, an agent request (`assistant.request.*`)
and an imported MCP tool, and a tool that issues or authorizes its own approval is refused there.
Reads still run; the consult tool, which reads, refuses a shadow run itself (below). `Retry` (0 to 10, 3 by default, in code
or in the run settings) alone decides how often a run is retried after a transient failure: the
run's background operation allows the most an agent can configure, and the run fails once its
failed attempts exceed the agent's value, so `Retry(0)` never retries and `Retry(5)` gives six
attempts. `Retry` counts attempts that failed only:
a run whose thread a person's turn holds, or whose agent already has `maxConcurrentRuns` runs
going, gives way without spending a retry and tries again 15 or 30 seconds later on the
application's clock, twice as long after every attempt that gave way, at most five minutes. Call
`AddAssistantAgentRuns()` inside `WithBackgroundOperations`. Host start demands it, with
`Agents configured with ConfigureAgent need background operations`, for every agent in code that can
run: one a trigger or schedule starts, and one that works on the whole application, on a named object
type, or on all object types, as an agent that does not say does, of a host that registers at least
one. Such an agent is started by hand on an object's page and by a person's message in its thread, and
the approved proposals in its threads execute as background operations. An agent that works on nothing
the host registers never runs: a chat-only agent, and an agent without a statement on a host without
object types. Its chat settings, such as `AllowQuestions` and `KeepPlan`, work in people's chats,
which answer a question and decide an inline proposal in their own requests, so an assistant used for
chats only, for example behind an AG-UI endpoint, starts without background operations. Say so with
`ChatOnly()` once the host registers object types.

Give agent runs capacity of their own when other background work can fill the global limit.
`AddAssistantAgentRuns(runs => runs.Queue("agent-runs").MaxConcurrency(4))` places every operation of
the assistant (runs, proposal executions, revalidations, deferred trigger fires and replays) on that
queue, which the process's Hangfire server serves on its own, and gives the queue that concurrency
limit; `MaxConcurrency` needs a queue of their own and refuses to change a limit the queue already has.
Reserve slots of the global limit for the queue with `WithReservedQueueConcurrency("agent-runs", 2)`:
other work then never takes them, and the queue limit keeps agent work from taking every shared slot
in turn. Operations queued before the queue changed keep their old queue, so keep serving it until
they ended. The agents' own `maxConcurrentRuns` still applies per agent.

Other sources start agents too. `AddScheduledTrigger` runs a Hangfire recurring job on
a cron schedule and fires the trigger for each subject its `Subjects` query returns,
at most `MaxSubjectsPerTick`; a repeated job in the same minute starts nothing twice.
Hangfire fires the cron on real time, but the minute a tick belongs to comes from the
application's clock (a registered `TimeProvider`, otherwise the system clock): a test moves
its clock to the next minute to tick again instead of waiting, and with a clock that stands
still every later tick counts as the same minute and starts nothing.
A host that runs the schedules registers the recurring jobs of the schedules in code when it starts and
keeps those of data schedules in line with its snapshot, which removes the jobs of schedules its snapshot
does not know. Set `NewHeap:AI:Assistant:RunSchedules` (`NhAssistantOptions.RunSchedules`, true by
default) to `false` on every other host that shares the database, such as an API host next to the worker
that runs Hangfire, or a host without a Hangfire server: it registers, changes and removes no recurring
job and needs no `IRecurringJobManager`, while its triggers, runs, administration and the following of
data changes work as usual and a tick that reaches it still fires. Keep it `true` on the hosts whose
Hangfire servers run the schedules, and give them the agents and schedules the other hosts have.
`AddWebhookTrigger` exposes `POST {prefix}/triggers/{id}` to an external system without
a user: the caller signs `{timestamp}.{deliveryId}.{body}` with HMAC-SHA256 and a shared
secret of at least 32 characters read for every call, calls more than five minutes off
are refused, and a delivery id starts at most one run. Treat the body as untrusted and
take only identifiers and known values from it. A follow-up run after a decided or
executed proposal is opt-in per approval policy (`StartFollowUpRun`) and waits 30 seconds,
so decisions made together reach one run. Debounces, this one included, run on the
application's clock (a registered `TimeProvider`, otherwise the system clock): a test moves
its clock past them instead of waiting. The follow-up continues in the skill of
the run that made the proposal (`skillChosenBy` `follow-up`) while the agent declares that skill:
a paused skill lets it wait and a stopped one refuses it. It also keeps that run's initiator, or
none for trigger work and for a proposal the run placed at another object: the person who decided
stays in the approval and its audit, never becomes the follow-up's initiator and lends it no rights,
so four eyes keeps the requester out of what the follow-up proposes.

Filter events that do not concern the agent with `When` on `AddTrigger` and
`AddWebhookTrigger`: it runs before every other lambda of the trigger, and a refused event
starts nothing, is not audited and reads `ignored` with reason `filtered`. Keep it cheap and
free of I/O.

Control an agent with `INhAssistantAgentControl` from the application's own code, with
`POST admin/agents/{id}/state` or from the administration, each with an optional reason of
at most 500 characters. **Pause** an agent around an import or a migration: no new runs
start, events, webhooks, manual starts and requests wait per thread (outcome `waiting`,
deduplicated by their dedupe key), schedules skip their ticks, running runs finish, approved
proposals execute and people keep chatting. **Resume** starts one run per thread with
waiting events, which sees them all. **Stop** an agent that works wrongly: its active runs
are cancelled and their pending proposals withdrawn, waiting events end, triggers and chat
are refused with `assistant-agent-stopped`, and approved proposals wait until it leaves the
stopped state. **Switch off** an agent (`SwitchOffAsync`, state `off`) that should not work on
its own for a while, for weeks if needed: its events (data triggers included), schedule ticks
(data schedules included), webhooks, hand-offs and follow-up runs are ignored before any of their
lambdas runs, read `ignored` with reason `agent-off` like a `When` filter, are not audited and
nothing waits; a hand-off to it is refused with `assistant-agent-off`. Running runs finish, open
proposals stay decidable and executable, and people keep chatting with it and starting it by hand
(`POST threads/start`, a message in its thread, a request through another assistant) as their
policies allow. Inputs that waited from an earlier pause end, so switching it on again with
`ResumeAsync` starts no run for anything that happened meanwhile. A skill switches off on its own
(`SwitchOffSkillAsync`): triggers that name it are ignored with `skill-off`, rules that route to it
end their run with `assistant-skill-off`, and triage and `use_skill` do not offer it. The kill switch
(`SetKillSwitchAsync`, `POST admin/agents/{id}/kill-switch` `{ engaged }`) stops an agent without a
reason when engaged; releasing it never switches on an agent that was off: one that was off when it
stopped goes back off, one that is off stays off, and every other agent resumes, a paused one included.
While an agent is stopped, `NhAssistantAgentState.OffBeforeStop` (`offBeforeStop` on the state and on
`NhAssistantAdminAgentDto`) says whether releasing switches it back off, and the agents
administration shows it on a stopped agent; an explicit `ResumeAsync` switches it on either way.
Skills keep their own states through it. A state change never
changes the agent's definition or version; editing and resetting never change the state, and
`isEnabled` in the definition is ignored. An agent disabled in code with `Enabled(false)` reads
`configured-off` and cannot be switched on at runtime; with `NewHeap:AI:Assistant:Enabled` off,
triggers, schedules, runs and execution queuing stop as well. A stopped, switched-off or
code-disabled agent's triggers evaluate no lambda.

Switch agent work off on a host with `NewHeap:AI:Assistant:AgentWork` (`NhAssistantOptions.AgentWork`,
true by default, counting only while `Enabled` is on) when no agent should work there but the
endpoints, the administration and people's chats should keep serving, such as during an incident or
while a service the agents depend on is down (SPM-365); `Enabled` off takes every endpoint away. It is
read for every piece of work, so a reloaded configuration applies to the next one. While it is off,
events, schedules, webhooks, starts by hand (`canStart` is false), requests, replays, hand-offs and
follow-ups start no run and read `rejected` with `assistant-agent-work-off` (409) before any of their
lambdas runs, not audited per event as with the assistant disabled; a run queued before ends with that
code without claiming its inputs, and a run that works finishes its turn but takes no further turn;
consultations and the application's messages (`INhAssistantConversationMessages.PostAsync`, which
includes a request's answer in the asking chat) are refused with it; approved proposals of agent
threads are held as for a stopped agent, and the first maintenance pass once agent work is on queues
their execution, as it queues a run that lost its operation. `INhAssistantProposals.ProposeForAsync`
still records a proposal for a person, because the application acts for that person as in their chat,
and its execution once approved waits likewise. Resuming a paused agent or a paused skill
of an active agent is refused with it too, because the events that waited would start no run; pausing,
stopping, switching off and resuming a stopped or switched-off agent serve as usual. People keep
chatting, in a chat and in an agent's thread, decide proposals, are reminded of them, and open
proposals are still revalidated; the assistant's own report of an execution the application made is
still posted. `GET status` reports `agentWork`, and `NhAssistantAgentState.AgentWork` and
`NhAssistantAdminAgentDto.AgentWork` say it for every agent, whose `Active` is false meanwhile.

Deploy an agent or a skill that should wait for an administrator with `StartsOff()` on
`ConfigureAgent` or on `Skill(...)`, not with `Enabled(false)`: it is off the first time the
application sees it, an administrator switches it on at runtime, and from then on its stored state
wins, so a new host start or a later deploy never switches it off again. The skills in code are
recorded at the first start on this version; a skill that was deployed before and gets `StartsOff()`
in that same deploy therefore starts off once. An agent created in the administration
(`startsOff` on `POST admin/agents` and `NhAssistantAgentRequest`) and a new data skill (`startsOff`
on `NhAssistantDataSkillRequest`) start off only when asked to; the administration's create forms
offer it as "Switch on now", on by default. An agent created at runtime starts in shadow only when
asked to (`StartsInShadow` on `NhAssistantAgentRequest`, `startsInShadow` on `POST admin/agents`): it
is stored as the agent's shadow override from its first row and audited as `AdminAgentShadowChanged`
(`shadow`), so it takes effect as soon as the agent has run settings, also when they and its triggers
are saved right after in the same request, and no event reaches it live first. Put it live with
`SetShadowAsync`; the agent editor offers "Start in shadow" for a new agent that runs, off by default. The run configuration reports `startsOff` for an agent
and its skills in code.

The shadow mode and the technical account are runtime overrides of the code, changed the same way
(`INhAssistantAgentControl`, `POST admin/agents/{id}/shadow`, `POST
admin/agents/{id}/skills/{skillId}/shadow`, `POST admin/agents/{id}/service-account` or the
administration) and audited without their reason. `SetShadowAsync(agentId, true | false | null)`
puts an agent in shadow, live or back to its mode in code (mode `shadow`, `live` or `code`);
`SetSkillShadowAsync` does so for one skill, which works in shadow whenever its agent does. Shadow
work goes to the agent's shadow thread of each subject: an agent has at most one live and one
shadow thread per subject, with separate memory. A trigger that names a skill in shadow fires
there, a live run that rules or triage route to one ends with `assistant-moved-to-shadow` and a run
in the shadow thread takes its events, and `use_skill` in a live thread does not offer it. Runs
that started finish in the mode they started in; a run still queued when the mode changes starts in
the new one, and waiting events move along when they resume. The live thread, its open proposals
and people's chat in it stay as they are, but only administrators start an agent in shadow by
hand, and consultations and requests are refused. Shadow work never reaches a live agent, as a
hand-off to a live agent is refused: a run in a shadow thread that calls a consult tool is refused with
`assistant-consult-agent-unavailable`, and its call of a request tool, an effect, becomes a shadow
proposal that never executes before the tool runs (the request tool refuses a shadow run itself as
well). The other agent records no consultation, gets no thread, input or run, leaves no proposal for
the subject's approvers and notifies nobody. A shadow variant always works in shadow
(`assistant-shadow-variant`). `SetServiceAccountAsync(agentId, actorId | null)` lets another
technical account answer for an agent that answers to one in code (`ServiceAccount(actorId)`
stays the default; `assistant-service-account-not-used` otherwise). The account must exist and be
allowed to sign in according to `INhAiPrincipalFactory` (`assistant-service-account-not-found`); with
`UsePrincipalsFromAccessSource` the access source must return a fresh context for it.
New runs and the agent's threads answer to it; runs that started and the proposals they made keep
the account they were made with. The account lends its rights to gateway reads: choose one with
no more rights than the agent needs. Only a person who may act for the account binds it, here, in
an agent's run settings and in a package import: the account is that person, the agent's account in
code, the person may act as any user (the platform permission `nh.platform.auth.impersonate.allowed`),
or the person holds the account's rights to the agent's tools as well, that is every authorization
policy of the agent's tools that the account passes, evaluated against the agent without a division,
so a right the account holds only in a division is not compared. Otherwise the change is refused
with `403 assistant-service-account-not-permitted`
and nothing changes; saving an account that is already bound again checks only that it still exists.
The person is the request's user when they sent the request, otherwise the principal
`INhAiPrincipalFactory` rebuilds; application code that binds with a technical actor id, which the
factory knows as no person, decides on its own.
More tools on an agent that answers to a technical account lend its rights as well, so the same rule holds for the
tools they add, in the administration, through the agent builder, on the promotion of a shadow variant and through
an agent package: a tool the account may use and the person may not is refused with the same code. Tools the agent
already has are not compared, so a person can add what they hold to an agent someone with more rights set up. The
account in code gets no exception here, because its developers chose it for the tools in code; a reset to those tools
only checks an account an administrator bound. An agent that answers to a subject's responsible person has no such
check, because who that is differs per subject and is the application's to decide; use `UseAgentRightsPolicy` to say
who may give such an agent more tools.

Add skills and triggers to an agent configured in code as data, without a deploy, when an
application manages them in screens or imports them from packages. Code registers the building
blocks under dash-case names joined by dots: `AddTriggerEvent<TEvent>(name, ...)` for an event a
data trigger can start a skill on (its `Subject`, `Message`, `Initiator`, `Dedupe`, `Payload` and
`When` are what every trigger on it receives; one published event serves code and data triggers
alike), `AddSubjectSet(name, description, subjects)` for the subjects a data schedule starts a
skill for, and `AddRuleHandler<THandler>(name, description)` for rules a data skill works by.
Several skills may name the same rule handler: it reads the skill it runs for from
`NhAssistantRuleContext.SkillId`, `SkillVersion` (the data version, `null` for a skill in code) and
`SkillCandidate` (`true` in the run of a candidate version); all three are `null` for the agent's own
rules outside a skill. Approval policies, model profiles and subject types are named by their ids as in code.
`INhAssistantAgentConfiguration`, or `PUT admin/agents/{id}/skills/{skillId}` and `PUT
admin/agents/{id}/triggers/{triggerId}`, stores a data skill (description, instructions with their
hash, tools within the agent's own selectors, profile, rule handler, ceiling, budget and approval
policy) and a data trigger (an event or a schedule with cron, time zone, subject set and message,
the skill, conflict and debounce). Saving checks the data as startup checks code and answers with
field errors; a skill or trigger in code cannot change (`assistant-skill-in-code`,
`assistant-trigger-in-code`), and grants never become data, with the one exception of running a kind
of action without approval below. A new skill and a new trigger start in
shadow: put the skill live with `SetSkillShadowAsync` and the trigger with `SetTriggerShadowAsync`
or `POST admin/agents/{id}/triggers/{triggerId}/shadow`. A changed skill is the next version
(`expectedVersion`, otherwise `assistant-version-conflict`) and the change chooses how it takes
effect: `apply: live` puts it live at once; `apply: shadow` makes it the skill's candidate, which
takes every event of the triggers that name the skill as a second run in the agent's shadow thread,
next to the live version's run, until an administrator promotes it
(`PromoteSkillCandidateAsync`, `POST .../candidate/promote`) or discards it
(`DiscardSkillCandidateAsync`, `POST .../candidate/discard`). Routing by rules or triage reaches
the live version only; a candidate lets nothing wait while the agent or skill is paused, and a
queued run of a candidate that was discarded ends with `assistant-skill-version-gone`. Runs record
`skillVersion` and `skillCandidate`; `CompareSkillCandidateAsync` (`GET .../candidate/comparison`)
counts the runs, outcomes, usage and proposals per tool of both versions, what people decided about
the live version's proposals and the events both handled. Versions stay as history
(`GET admin/agents/{id}/skills/{skillId}/versions`). Remove a trigger before the
skill it names (`assistant-skill-in-use`). Every change is audited (`AdminAgentSkillDefinitionChanged`,
`AdminAgentTriggerDefinitionChanged`) and reaches every host: the snapshot of code and data that
every reader uses reloads when a stamp changes, checked before every fire and run start at most
once per second and every half minute in the background, and data schedules get recurring jobs of
their own. Data that no longer fits the code after a deploy, such as a removed event, is left out
and shown as a problem in `GET admin/agents/{id}/configuration` instead of failing startup. The same
response says what an administration's overview of the agent needs without another request: each
trigger in code names the subject type it runs for up front (`NhAssistantCodeTriggerDto.SubjectType`,
`nh-system` for a schedule for the whole application, `null` when only the fire knows it), and an agent
in code reports whom it answers to, whether it delegates from the initiator, its approval policy and
whether it works by rules (`CodeRunSettings`, `NhAssistantCodeRunSettingsDto`), and, read only for the
administration's guardrails, what else its code sets: `SkillsInChat`, `AllowQuestions`, `KeepsPlan`, `UsesMemory`,
`TriageProfile`, `RetryCount`, `MaxConcurrentRuns`, `MaxRunsPerSubjectPerDay`, `DailyToolCalls`,
`DailyTokens`, `MaxTokensPerRun`, `MaxConsultationsPerTurn`, `ElevatedReads` and `AllowGatewayReads`,
with the platform's defaults for what it leaves out (SPM-298). `GET admin/tools`
names the object type a tool declares with `[NhAiSubject]` (`SubjectType`), so a screen can say that
a run's proposal of it waits at that object; MCP tools never declare one.

Try a change of a data trigger in shadow before it replaces the live one, as for a skill. Triggers
defined as data have append-only versions: a change is the next version (`expectedVersion` is the
live version, otherwise `assistant-version-conflict`), and `Apply` of `NhAssistantDataTriggerRequest`
chooses how it takes effect. `live` (default) replaces the live version at once, in the mode the
trigger has. `shadow` makes it the trigger's candidate next to the live version, which keeps working
unchanged: the candidate fires on every event and schedule its own definition selects, for the
trigger's own agent and always into the agent's shadow thread of the subject, with its own filters,
subject, dedupe, conflict, debounce and daily limit, so it never refuses, queues or deduplicates the
live version's work, nor the live version its work; an event may start either, both or neither. A
publisher's receipts are the live triggers'; a candidate adds none. A deferred fire keeps it, a data
schedule's candidate gets a recurring job of its own, a candidate lets nothing wait while the agent or
skill is paused, and its runs use the live version of the skill it names. A new trigger has no live
version to compare with (`apply: invalid`), and a later change discards an earlier candidate. The
administrator promotes it (`PromoteTriggerCandidateAsync`, `POST
admin/agents/{id}/triggers/{triggerId}/candidate/promote` with its `version`), which makes it the live
version in the trigger's mode, or discards it (`DiscardTriggerCandidateAsync`, `POST
.../candidate/discard`); another version answers `assistant-version-conflict` and none
`404 assistant-trigger-candidate-not-found`. Runs record `TriggerVersion` and `TriggerCandidate`
(`NhAssistantRunDto`); `CompareTriggerCandidateAsync` (`GET .../candidate/comparison`,
`NhAssistantTriggerComparisonDto`) counts the runs, outcomes, usage and proposals per tool of both
versions since the candidate was saved, what people decided about the live version's proposals, and
the events both, only the live version or only the candidate started a run for. Every version stays
as history with its status (`live`, `candidate`, `superseded`, `discarded`), definition, author and
reason (`GetTriggerVersionsAsync`, `GET .../triggers/{triggerId}/versions`,
`NhAssistantDataTriggerVersionDto`), also after the trigger is removed. `SetTriggerShadowAsync`
changes the live version's mode only. A candidate that no longer fits the code is a problem of kind
`trigger-candidate` and fires no more, while the live version keeps working. Triggers saved before
keep their version as the live one (migration `TriggerVersions`). Every saved, promoted and discarded
version is audited as `AdminAgentTriggerDefinitionChanged`. The administration's run configuration
shows a trigger's candidate with what it changes, the comparison, promote, discard and the history,
and the trigger form asks how a change of a saved trigger takes effect.

Let administrators connect an external system to an agent without a deploy with webhook triggers as data
(AO-10, SPM-416), when code allows it: `UseWebhookTriggersAsData(webhooks => webhooks.ForAgent(id))` (or
`ForAgentsCreatedInAdministration()`) names the agents, and `MaxBodyBytes` (65,536 by default, 1,024 to
262,144), `MaxCallsPerMinute` per trigger (60, up to 6,000), `AllowedClockSkew` (five minutes, 30 seconds to
15 minutes) and `PreviousSecretValidFor` (24 hours, up to seven days) are the limits of every call
(`NhAssistantWebhookTriggerCeiling`, `webhookTriggers` of the run catalog). There is no configuration key:
the code decides. A data trigger with the source `webhook` (`NhAssistantDataTriggerSources.Webhook`) then has
a stable address, `POST {prefix}/triggers/{triggerId}`, signed exactly as a webhook trigger in code
(`X-NH-Timestamp`, `X-NH-Delivery`, `X-NH-Signature` with HMAC-SHA256 over `{timestamp}.{deliveryId}.{body}`),
a message every run receives (required), and a subject: `SubjectType` of an object type the agent works on
with `SubjectField`, the dotted path of the payload's field that holds the id (a string or an integer, such as
`project.id`), or neither for the whole application app-wide, which only an agent that works on the
application and not per division may have (`subjectType: required`). The body never becomes the message: it
reaches the agent's rules as the event's payload, compact JSON within `MaxInputPayloadCharacters` of the
limits in effect (AO-6). It starts in shadow, has versions and a candidate like every data trigger, debounces
and coalesces like an event, and keeps its source: a trigger becomes a webhook or stops being one only by
removing it and adding a new one (`source: invalid`). An agent the code does not allow is refused with
`409 assistant-webhook-triggers-not-allowed`. The platform generates the secret (32 random bytes, 43
characters of base64url), stores it protected with ASP.NET Data Protection (`AssistantAgentWebhookSecret`)
and gives it out once: an administrator fetches it after the trigger was created or imported
(`INhAssistantWebhookTriggerSecrets.FetchAsync`, `POST admin/agents/{id}/triggers/{triggerId}/webhook-secret`,
then `409 assistant-webhook-secret-fetched`), or reads a new one from a rotation (`RotateAsync`, `POST
.../webhook-secret/rotate`), after which the previous secret still verifies calls for `PreviousSecretValidFor`
on the application's clock. Both are audited without the secret (`AdminAgentWebhookSecretFetched`,
`AdminAgentWebhookSecretRotated`); the trigger's DTO shows only its `Webhook` address and whether a secret
waits to be fetched, when it was rotated and until when the previous one is valid. A call is refused, in this
order and starting nothing: an unknown or removed trigger (`404 assistant-trigger-not-found`), a body beyond
`MaxBodyBytes` (`413 assistant-webhook-payload-too-large`), a timestamp off by more than the clock skew (`401
assistant-webhook-timestamp-invalid`), a wrong signature (`401 assistant-webhook-signature-invalid`), a body
that is no JSON (`400`) or whose payload is too large (`413`), a trigger the code no longer allows (`403
assistant-webhook-trigger-not-allowed`), a delivery id the trigger accepted before (`409
assistant-webhook-replayed`), more verified calls in the last minute than allowed, counted over every host
that shares the database (`429 assistant-webhook-rate-limited`), and a payload whose field names no subject
(`400 assistant-subject-invalid`). Then the agent's state decides as for every trigger: an agent that is off
answers `202` with `ignored` and `agent-off`. The `WebhookTriggersAsData` migrations add the table of secrets,
the table of recent deliveries and the trigger's subject columns. Agent packages carry the trigger with
`subjectType` and `subjectField`, never its secret; an import that creates one gives it a new secret and says
so (`NhAssistantAgentPackagePartDto.WebhookSecretToFetch`). The agent builder may create such a trigger after
the administrator's approval with `builder_save_trigger`, but never sees or returns a secret. The
administration's trigger form offers the source only where the catalog allows it, shows the address, the
signing and the limits, shows a secret once after creating the trigger or rotating it, and lets an
administrator fetch a secret that waits.

Name the public address of the assistant's endpoints when the API lives elsewhere than the administration, or
behind a proxy that rewrites its path (AO-25, SPM-419): `NewHeap:AI:Assistant:PublicBaseUrl` (`NhAssistantOptions.PublicBaseUrl`)
is the absolute URL that `MapNewHeapAssistant` serves at for callers outside the application, route prefix included,
such as `https://api.example.com/api/assistant`. The platform then reports the full address of every webhook trigger,
`{PublicBaseUrl}/triggers/{triggerId}`, next to the path relative to its endpoints: `Address` of
`NhAssistantDataTriggerWebhookDto` (the run configuration) and of `NhAssistantWebhookSecretDto` (the secret's one
response and a rotation), `WebhookAddress` of `NhAssistantScheduleTriggerDto` (the view "Schedule", code webhooks
included) and of `NhAssistantAgentPackagePartDto` (a webhook trigger part of a preview and an import), read per
request. It is an absolute https URL without a query, a fragment or user information, or http on a loopback host
outside Production; any other value stops the host at startup. The administration shows the server's address when
it has one and otherwise keeps building it from its own API base; without the key nothing changes. The mock API takes
`admin.publicBaseUrl`.

Let administrators choose which objects a data schedule works on without a developer with subject sets
composed in the administration (AO-9, SPM-417), over sources code declares: `AddGatewaySubjectSource(resource,
subjectType, idField = "id", maxSubjectsPerTick = 100)` names a resource of the API bridge gateway that lists
objects of a registered subject type, the result field that holds their id (a dotted path is allowed) and the
most objects a set over it may start per tick (1 to `NhAssistantSubjectSetLimits.HardMaxSubjectsPerTick`, 500).
Call it after the bridge is registered; a startup check refuses a source whose subject type is unknown, whose
gateway does not publish the resource or whose id field is not among the resource's result fields. There is
no configuration key: the code decides the sources and their maximum. An administrator then composes a set in
`admin/subject-sets` (`INhAssistantSubjectSets`): a name of lowercase letters, digits, dots and dashes that is
no set in code (`409 assistant-subject-set-in-code`), a source (`400 assistant-subject-source-not-found`),
at most ten filters on fields the gateway's query shape offers with their operators and enum values, at most
three order fields the shape offers, and a required maximum per tick within the source's; anything else is
refused with `400 assistant-subject-set-field-invalid` and a field error such as `filters[0].operator`. A set
has append-only versions (`expectedVersion`, `GET admin/subject-sets/{name}/versions`), each audited as
`AdminSubjectSetDefinitionChanged`; removing it is refused while a live or candidate trigger names it (`409
assistant-subject-set-in-use`). A data schedule names it as `subjectSet` exactly as a set of `AddSubjectSet`;
the run catalog lists it with `DefinedAsData` and the subject type of its source, so the trigger form offers it
only to an agent that works on those objects (`subjectSet: invalid` otherwise). A change takes effect when the
run configuration reloads, at the next tick. Every tick reads the set through the gateway's own `query` in the
agent's invocation scope with `AllowGatewayReads`, as the technical account the agent answers to
(`ServiceAccount`): the delegated gateway read lists only what that account may read through the resource, so
the agent never starts on an object the account's rights do not list, and nothing reads it with a person's
or the platform's rights. An agent without gateway reads or without a technical account cannot use a set:
saving its trigger is refused with `409 assistant-subject-set-unreadable`, and a tick whose read fails starts
nothing and answers `rejected` with the code, audited as `AgentSubjectSetRefused`. `POST
admin/subject-sets/preview` reads a definition with the administrator's own rights through the same resource
and returns the count and at most 20 objects with their display names (`MaxPreviewSubjects`). The
`SubjectSetDefinitions` migrations add the table `AssistantSubjectSetDefinition`. The agent builder may compose
and save a set after the administrator's approval with `builder_save_subject_set`, and lists the sources in
its catalog's `subjectSources`. An agent package carries the sets as data that the agent's live triggers name,
as the part `subjectSet:{name}` (`NhAssistantPackageAgent.SubjectSets`, `NhAssistantPackageSubjectSet` with
`NhAssistantPackageSubjectSetFilter` and `NhAssistantPackageSubjectSetOrder`): the name, description, source
name, filters, order and maximum, never the objects the set lists; as a folder of files it is
`agents/{agentId}/subject-sets/{name}.json`. The import checks a set as a save checks it on the importing host
and creates it before the triggers that name it, keeps a set the host has with the same definition and links
it, and changes one only when the agent's link says an earlier version of the package brought it or the import
relinks the part. A set whose source the host does not declare is refused with `400
assistant-subject-source-not-found` (`source: not-found`), and a set the host has with another definition that
the package did not bring with `409 assistant-subject-set-conflict`, never overwritten; the trigger that names a
refused set is refused with it, and nothing of the package is imported. A set is the application's, so every
agent whose triggers name it carries it, with the same definition, and the import writes it once. A package locks
its `description`, `source`, `filters`, `orderBy` and `maxSubjectsPerTick`; every save of the set, by an
administrator, the agent builder or another import, keeps a locked field, and a locked set cannot be removed
(`409 assistant-package-locked`) until an administrator unlinks it from every agent that carries it.

Keep instructions that the application owns, such as texts it ships with its code, reviews in its own
process or keeps in its own store, in the application and let a data skill or an agent created in the
administration name them instead of copying them into the administration. Implement
`INhAiTextAssetSource` (`GetAsync(id, version)` returns an `NhAiTextAsset` created with
`NhAiTextAssetFactory`, `null` when there is none; `ListAsync` returns the manifests administrators may
choose, empty to let them type the id and version) and register it with `UseTextAssetSource<TSource>()`;
the run catalog then reports `instructionAssets`. A skill version (`InstructionsAsset` of
`NhAssistantDataSkillRequest`, `PUT admin/agents/{id}/skills/{skillId}`) and an agent created in the
administration (`InstructionsAsset` of `NhAssistantAgentRequest` and `POST`/`PUT admin/agents`) store
an `NhAssistantInstructionAssetReference`: the asset's id, its exact version and the SHA-256 of its
content, never the text; inline instructions next to it are refused (`instructions: not-allowed`) and
an agent in code keeps its instructions in code (`instructionsAsset: not-allowed`). A save asks the
source and refuses a reference without a source (`instructionsAsset: not-allowed`), a malformed one or
an asset that is not trusted system instructions of the application, is blank or longer than inline
instructions may be (`invalid`), a missing asset (`not-found`) and another hash
(`instructionsAsset.hash: invalid`); a source that throws answers `503
assistant-instructions-asset-unavailable` and nothing is saved. `GET admin/instruction-assets` lists
the trusted system instructions the source offers, without content, and `GET
admin/instruction-assets/{id}/versions/{version}` reads one read-only with the hash a reference stores;
both are behind the administration policy. Every load of the run configuration asks the source again
for every asset the data names and compares the hash; the verified text is kept per asset id and
version between loads, and an agent's read resolves a reference it has not resolved yet. A missing
asset, another hash, an asset that cannot be instructions, a source that is no longer registered or
one that throws for a text never verified are the problems `asset-missing`, `asset-changed`,
`asset-invalid`, `no-asset-source` and `asset-unavailable`: the skill version or candidate is out of
effect, and the agent is not runnable, its run settings are out of effect with the problem of kind
`agent` and it starts no model turn (`assistant-agent-instructions-unavailable` for a message, a
decision that continues its turn, a run and a consultation), while its approved proposals still
execute and the administration shows the problem (`InstructionsProblem` of
`NhAssistantAdminAgentDto`). A source that fails keeps a text it verified before in effect and is asked
again after half a minute. A new version of the asset never takes effect on its own: an administrator
saves it as the skill's next version or the agent's next version, and the history keeps which version
each one used. `INhAssistantInstructionAssetUsage.ListAsync(assetId)` answers which data skills and
agents created in the administration name an asset (`NhAssistantInstructionAssetUsageDto`): every skill
version with its agent, skill id, version, status (`live`, `candidate`, or `superseded` and `discarded`
as history) and the asset version and hash it names, and every agent with its version and the asset
version and hash, ordered ordinal; an id that is not lowercase dash-case of at most 128 characters fails
with `assetId: invalid`. It only reads, so an application that publishes a new version finds what to
save as each one's next version; nothing follows it by itself (SPM-331). To put a published version on
trial, call `ProposeCandidatesAsync(assetId, assetVersion, actorId, reason)` (SPM-351): every live data
skill that names an older version gets a candidate in shadow through its own save (apply `shadow` on its
live version), with the live version's other fields, the new version and the hash the application's
source gives, and the reason (by default `asset <id>@<version>`). The skill keeps its newest candidate:
a candidate of an older version of the asset, or one that names no asset or another one, is discarded as
every new version discards one, while a candidate of a newer version stays. The store decides in the
save's transaction (compare-and-set), so a version proposed late, such as by a delayed job, never
replaces a newer candidate, and of two proposals at once the newer version stays. An application that
replaced `INhAssistantAgentConfiguration`, for example with a decorator that adds its own checks or audit,
is never bypassed: each candidate is saved through its replacement, as any save is. The check before the
save still answers `newer-proposed` then, but the store no longer decides between two proposals at once,
so run one proposal at a time there.
`NhAssistantInstructionAssetCandidatesDto` reports per skill (`NhAssistantInstructionAssetCandidateDto`)
`proposed` with the candidate's version, `already-proposed` when its candidate names that version and
hash already, `newer-proposed` with the candidate's version when it names a newer version (nothing is
saved or audited), `locked` (`assistant-package-locked` with the save's `instructions: locked`) when an
agent package locks the skill's instructions and `refused` with the save's code and field errors; one
skill never stops the others. Treat an outcome you do not know as nothing saved for that skill. Agents created in the administration
that name an older version are listed only: an agent has no candidate, so an administrator saves it. It
fails, saving nothing, with `assetId: invalid`, `assetVersion: invalid`, `reason: too-long`,
`assistant-instructions-asset-not-found` without a source or that version,
`assistant-instructions-asset-unavailable` when the source fails and `instructionsAsset: invalid` for an
asset that cannot be instructions. The candidates are audited as their saves. The audit names the asset as
`InstructionsVersion` (`<asset-id>@<version>`) with
`InstructionsHash` on `AdminAgentSkillDefinitionChanged`, `AdminAgentCreated` and
`AdminAgentUpdated`, and `AgentRunEnded` names the skill and agent versions that pin it; no text
reaches the audit, logs, problems or run facts. The administration's skill form and agent editor choose
between "Written here" and "The application's text" (SPM-320).

Keep an agent from starting itself again with a change it made, with a named filter on the trigger
event that a data trigger selects. `When` on the event concerns every trigger on it and knows no
agent; register a filter per concern instead with `Filter(name, description, (evt, ctx) => ...)`
on `NhAssistantTriggerEventBuilder` (lowercase dash-case name of at most 64 characters, unique per
event; a description of at most 300 characters that the administration shows). The run catalog lists
each event's filters (`NhAssistantRunBlockDto.Filters`), and a data trigger stores the names it
applies (`Filters` of `NhAssistantDataTriggerRequest` and `NhAssistantDataTriggerDto`, at most
`MaxTriggerFilters`; only an event trigger takes them). Every selected filter must accept the event.
The order is fixed: the agent's and the skill's state first (off ignores, stopped rejects), then the
event's `When`, then its `Subject` function, then the selected filters, and only then the message,
dedupe and payload functions. A refusing filter ignores the event with reason `filtered`, without
an audit, exactly like `When`. The filter receives `NhAssistantTriggerFilterContext`: `AgentId`,
`SkillId`, `TriggerId`, `Subject` (what the event's subject function returned, also for an event whose
type is known only when it fires) and `AgentActorId`, the actor the agent acts as in its runs. An event
published with `PublishAsync` inside the agent's own work carries it as `Cause` (`NhAssistantTriggerCause`,
AO-23): inside the application's execution of the agent's approved proposal
(`NhAssistantTriggerCauseSources.ApplicationExecution`, with the proposal, its tool, run and whether a switch
approved it) or inside the agent's own tool call or rule in a run (`AgentWork`), with the agent, its actor and
the subject it works on; `ctx.IsOwnChange` is true when that actor and subject equal the context's, so the
filter is `(evt, ctx) => !ctx.IsOwnChange`. An event published elsewhere, such as by a consumer of a message
bus after the commit, has no cause; for it stamp the cause on the event where the agent's tool makes the
change: inside the tool handler,
`NhAiInvocationContext.ActorId` (with `ActorKind` `Agent`) is that same actor, and
`NhAiAgentInvocationScopes.Current` is the agent's invocation scope with `AgentActorId` and the subject
the agent works in (`Subject.Subject`); stamp `NhAiInvocationContext.AgentRunId` as well when the
application traces a change back to the run that made it. Skip the event only when the event's actor
and subject both equal the context's: the agent then does not start itself again on the subject it
changed, while its
change made while it worked on another subject (a task's change on its project, say) and every
person's change still start it. Keep filters cheap and free of I/O like `When`. Saving a filter the
event does not register fails with `assistant-trigger-filter-not-found` and the field error
`filters: not-found`; changing the filters is the trigger's next version, audited like every
change. A stored filter that a later deploy removed fails closed: the trigger stays registered,
ignores every event with reason `filter-missing` and logs a warning, and the run configuration shows
it out of effect with the problem `unknown-filter` until an administrator clears the filter.

An agent created in the administration gets runs through run settings as data:
`INhAssistantAgentConfiguration.SaveRunSettingsAsync` or `PUT admin/agents/{id}/run-settings` sets
whom it answers to (`agent`, `subject-responsible`, or `service-account` with an account that exists
and may sign in), its approval policy, budget, run ceiling, retries, gateway reads, triage profile,
rule handler by name and the alert kinds it may raise (`alertKinds`, out of the kinds the code
registers with `AddAlertKind`, as `Alerts(...)` lists them for an agent in code; see the alerts rule,
SPM-395). Grants never become data: in headless runs such an agent acts with the rights
of the person or technical account it answers to, within its tool selectors. A tool is allowed when
that account, rebuilt with `INhAiPrincipalFactory` for every decision (with
`UsePrincipalsFromAccessSource` from the application's `INhAiAccessSource`, while its context is
younger than `MaxAge`), passes the tool's policies against the subject and its capability grants
cover the tool's `RequiredCapabilities`; the call,
proposal and audit record `NhAiGrantSource.Accountable`, reads are
shielded from thread readers without the tool's policies (or refused with `ElevatedReads` `deny`),
and an agent that answers to itself has no rights to lend. A person's turn in the thread and a
consultation keep that person's own rights, and the consult and request tools never run with the
account's rights: such an agent's run consults and requests only when it delegates from its
initiator, otherwise it is not offered them. An agent in code opts in with
`ActWithAccountableRights()`; startup refuses it for an agent that answers to itself. Once it has run
settings, the agent gets data skills and data triggers like an agent in code; its threads follow a
change of whom it answers to, and its run settings stay while data skills or triggers belong to it
(`assistant-run-settings-in-use`). An agent in code cannot get run settings as data
(`assistant-run-settings-in-code`). Hosts need `AddAssistantAgentRuns`, as for agents in code.

The initiator a turn delegates from and the account an agent answers to lend their rights for a tool
only as a whole: they pass the tool's policies and their capability grants (`AddCapabilityGrant`)
cover the tool's `RequiredCapabilities`, compared by name as the invoker compares them. One that
misses either lends nothing and the next source decides, in the order initiator, account, the
agent's grant; so an agent in code with a grant for the tool still uses it, while an agent created
in the administration, which has no grants, is neither offered the tool nor allowed it. When no
source fits and one of them failed only on a capability, the call is refused with
`ai-tool-capability-denied` instead of `ai-tool-agent-not-granted`; the tool call, the assistant's
`ToolInvoked` audit and the model read that code. A capability on a tool names the right the tool
itself needs, such as reading logs or managing projects: register it with the policy of that right,
the way the tool's own policies name it. Who may use the assistant at all is its `AccessPolicy`, an
agent's `RequiredPolicy` and, for MCP clients, the MCP endpoint's policy, never a capability on a
tool. A tool that only makes sense for a person is not exposed to agents: leave
`NhAiToolExposure.Agent` out of its `Exposure` instead of tying its capability to a right only people
hold (SPM-296).

An application that imports agents, for example from a package, creates one the way an
administrator does with `INhAssistantAgentConfiguration.CreateAgentAsync(NhAssistantAgentRequest)`
and then gives it run settings, skills and triggers as above; an existing id fails with
`assistant-agent-exists`. Keep agents that only work on their own out of the chat: in code with
`ConfigureAgent(id, run => run.HideFromChat())`, for an agent created in the administration with
`offeredInChat: false` (`OfferedInChat` on the request). Such an agent is left out of the agent picker
and `POST conversations` answers `assistant-agent-not-found` for it; its triggers, runs, subject
threads, consultations and existing conversations keep working. An agent created in the
administration works with the application's chat profile unless it chooses another (`profile` on
`POST`/`PUT admin/agents` and `Profile` on `NhAssistantAgentRequest`, shown as `profile` on
`NhAssistantAdminAgentDto`): only a profile of the run catalog's `Profiles` is accepted, the
registered profiles with chat, function calling and streaming that data skills choose from, so the
administration can never pick an arbitrary or unconfigured model (`profile: not-found` otherwise).
The profile the agent has and the chat profile stay accepted, so an editor that sends the agent back
unchanged is not refused. Omitted on an update keeps it; an agent in code takes its profile from its
code. The run catalog explains its
choices: `ApprovalPolicySummaries` says per policy who approves (the initiator, a subject role or an
authorization policy), how long a proposal waits, four eyes and whether the run waits, and
`AccountSearch` tells whether `GET admin/accounts?query=` finds accounts by name through
`INhActorSearch`; `GET admin/accounts?ids=` returns the names of stored account ids through
`INhActorDirectory`. Without a search the administration asks for the account's id
(`assistant-account-search-unavailable`). Whether an account may answer for an agent is still
checked when the run settings are saved.

People outside the thread hear about waiting proposals, due reminders,
escalations, unknown outcomes and failed runs through Web Push and every
`INhAssistantAgentNotificationChannel`; `INhAssistantAgentNotificationPolicy` picks the
recipients from the subject's member snapshot, by default its approvers. Whatever it picks, a
person the platform no longer resolves, for whom the principal factory rebuilds nobody, such as a
deleted, blocked or locked-out account, is left out for every subject. The proposals of a
run reach each person once per run: the policy is still asked per object
(`RunEndedWithProposals`) or per proposal (`ProposalExpiring`, `ProposalEscalated`), and the
platform then gives Web Push and the channels one context of `RunProposalsWaiting`,
`RunProposalsExpiring` or `RunProposalsEscalated` per group of recipients with the same objects,
whose `Objects` (`NhAssistantAgentNotificationObject`: subject, display name, conversation and
proposal count) name only what waits for them, the run's own thread first. Its `ConversationId`
and `Subject` are the object a click opens: the run's own thread for the run's initiator,
otherwise the object with the most proposals. The run maintenance bundles the reminders and the
escalations of one pass per run and recipient and still records every reminder per proposal; a
run whose reminders fall due in different passes is reminded per pass. A consultation's
proposals arrive the same way without a run, an inline wait as one object. Channels never
receive the per-object kinds any more, so handle the new kinds in a custom channel. For one
object the texts read as before; for several the title is "Assistant" and the text counts the
proposals and the objects, named by the subject type's plural (`NamedPlural`) in the recipient's
language, or "objects". The in-app message groups per run (`assistant-agent:run:{runId}`), and
the Web Push payload carries `runId` and a tag per run. Triggers,
ended runs, executions, resolutions, pauses, stops and resumes are content-free business
audit events; the reason of a state change stays with the state.

Brief the model about its subject with `AddSubjectBriefing<TProvider>()`, one
`INhAssistantSubjectBriefingProvider` per subject type. Every model turn about the subject reads
the briefing after its instructions, as data: headless runs (with the run's events as
`Inputs`), people's turns in the thread and consultations; rule handlers read data themselves and
get none. Return a few `NhAssistantBriefingSection`s with facts and their dates, most important
first, from the same domain checks the agent's rules use, so rules signal and the model decides;
a rule run that hands over gives the model its reason as the briefing's first section, with what
became of each proposal the rules asked for in the run (tool, object, outcome: recorded, superseding
others, placed, already open, recently rejected, not needed with its kind, refused or not placed) and
the recent rejections and invalidations of the thread they were given (tool, date, kind), at most 20
and 10 lines and within the briefing's bound; people's feedback stays in the continuity block. Briefings
are bounded by `MaxBriefingCharacters` (8,000, at most 32,000) at section boundaries, count
against the turn's history, and a provider that throws or takes longer than `BriefingTimeout`
leaves the turn without one. Briefings reach the model provider: include only what every reader of
the thread may see and what the agent's data classification allows.

Retrieved context complements the briefing: the briefing is what the application decides matters
about the subject, retrieved context is what matches the current inputs. An agent with
`UseRetrievedContext` (see `nh-ai-context-retrieval`) retrieves in a headless run with the
messages of its inputs and the subject's name, as the agent: context sources and their policy see
the agent actor, its accountable person, the run and the subject's execution scope, and with the
ASP.NET integration the subject's division where the host maps an active division, exactly as the
agent's tool calls do. `INhAiAgentInvocationContextFactory` creates that context; replace it only
to add execution scopes of your own. A person's message in the thread retrieves as that person, but
within the same subject and division scopes, not the active division of the person's request. The same rule as for briefings applies: what a run retrieves
may reach every reader of the thread through the model's text. `MaxCharacters` counts the block as
the model reads it, and a run or consultation whose text does not fit its model call keeps what fits
in the order of `nh-ai-context-retrieval`, with a warning that names its turn.

Let a headless run read application data through the API bridge gateway with
`AllowGatewayReads()` and tool selectors that select the gateway's tools (see `nh-ai-api-bridge`
and `AddNewHeapPlatformAIDelegatedReads`). A run that a person started reads with that person's
own rights, so asking an agent never lends someone else's; a run from a trigger reads with its
accountable person or service account. A turn that answers the message of someone other than that
reader, such as a message typed while the run worked, makes no gateway reads. Startup fails for an agent that answers to itself, without
an issuer or without a gateway. Consultations and turns inside a person's request keep reading with
that person's own rights. Each read is recorded with grant source `DelegatedRead` and the person
whose rights it used; only that person sees its result, whatever `ElevatedReads` says, and the run
counts as one that used restricted results, so a hand-off carries no summary of it. In a trigger
run the model may still restate what it read: keep what a subject's readers may see in line with
what its accountable person may read.

Bound the cost of one run with `MaxTokensPerRun(tokens)`: input and output tokens of every model
call of the run, checked before each next model call. A run at its ceiling fails with failure
class `budget` and `assistant-run-token-limit`, keeps its proposals and gets a new allowance when
an approver resumes it; a consultation uses the same ceiling for its one turn. There is no ceiling
by default; set one for every agent that runs on events.

Give one agent a broad role with skills instead of many tools on every call: `Skill(id, skill =>
...)` declares a part of the role with its own `Description`, rules (`UseRuleHandler`), model
profile (`UseProfile`), `Instructions` after the agent's, `Tools` within the agent's selectors,
`MaxTokensPerRun`, daily `Budget` and `UseApprovalPolicy`; it shares the agent's identity, grants,
thread, memory and briefing. A skill may work by rules first and still use a model: when its rules
return `HandOver(reason)`, the run continues in the same skill, with its tools, instructions,
profile (or else the agent's), ceiling, budget and state, and the reason in the briefing. A run
works in one skill, chosen in this order: the trigger (`.Skill(id)`), the agent's rules
(`NhAssistantRuleResult.UseSkill(id, reason)`), model triage
(`Triage(triage => triage.UseProfile(...))`, one tool-free call that may also end the run with
nothing to do) or none. The model sees only the skill's tools and can switch with `use_skill` at
most twice; people's turns start without a skill and load one the same way. Pause, stop and resume
a single skill with `PauseSkillAsync`, `StopSkillAsync` and `ResumeSkillAsync`; the agent's state
covers all its skills. Start with a trigger per skill and add triage only for events rules cannot
route; keep separate roles separate agents.

People's chats with an agent use its own tools only, unless the agent opts in with
`SkillsInChat()` (SPM-333): a chat turn then starts without a skill, `use_skill` lists the
agent's active skills that work live, and the model loads one when the question needs it, at most
twice per turn. There is no triage in a chat, and none of a run's routing applies. Once loaded, the
skill's instructions, `Tools`, profile, classification, file limits and its own `MaxTokensPerRun`
apply as in a run, always within the rights of the person whose turn it is; the skill's daily
`Budget` counts runs only. The agent's message of the turn records the skill
(`NhAssistantMessageDto.SkillId`, the skill it worked in at its end), so the application can tell
which skill answered; the next turn starts without a skill again. A turn that waits for a question
or an inline approval continues in the skill it worked in. Turn it on for a role agent that
people also chat with, such as a planner whose skills each fit a kind of question; leave it off for
an agent whose skills only make sense on events.

An agent with many tools and a few narrow skills should start with the choice:
`SkillsInChat(routesFirst: true)` (SPM-333). The first model round then offers `use_skill` and
`ask_question` and none of the agent's own or MCP tools, so the choice that decides the turn is made
with a short list in front of the model. A question or decision before the choice leaves the turn
choosing; a skill without `Tools` brings all of the agent's. That first choice is no
switch, so two switches remain to correct it. The agent's selectors stay the union of its skills and
the ceiling of every skill, and `MaxToolsPerAgent` bounds what one turn offers, so it no longer has to
fit that union. With no active skill that works live the turn has no tools and a warning names the
agent: switching skills off never hands the model the tools they narrowed.

Give an agent that only works in people's chats its chat settings with `ConfigureAgent` and
`ChatOnly()` (SPM-343), not with a `WorksOn` that hides it or with run settings it never uses. It
keeps what a chat applies: `Skill` with `SkillsInChat`, `AllowQuestions`, `MaxConsultationsPerTurn`
for the consultations it starts, `MaxTokensPerRun`, `AcceptsFiles`, `DataClassification`,
`UseApprovalPolicy` for its proposals in a chat and `Metadata`. It works on no subject
(`NhAssistantAgentRunOptions.ChatOnly`, `WorksOn` covers nothing): no object's page and no subject's
list of agents shows it, `POST threads/start`, `POST threads/open`, run now,
`INhAssistantAgentTriggers.StartAsync` and a hand-off are refused with
`assistant-agent-does-not-work-on`, as are a data trigger, the agent's shadow switch and a board;
nothing consults it, a replay never runs into or from it, run maintenance leaves it out and it needs no
background operations. The host refuses to start when the agent also calls a builder method that only
applies to runs on subjects (`WorksOn`, `WorksOnAllObjects`, `WorksOnApplication`, `PerDivision`,
`RunPolicy`, `ViewPolicy`, `InGroup`, `AcceptHandOffs`, `AllowConsultation`, `ConsultableAsData`,
`Shadow`, `ShadowOf`, `HideFromChat`, `StartsOff`, `Enabled`, `Accountability`, `ServiceAccount`,
`Grant`, `DelegateFromInitiator`, `ActWithAccountableRights`, `ElevatedReads`, `AllowGatewayReads`,
`Retry`, `Budget`, `Triage`, `Memory` or `UseRuleHandler`), and when a trigger starts it, another
agent is its shadow variant or accepts hand-offs from it, or `UseHandOffsAsData` or
`UseShadowVariantsAsData` names it. Its skills may still be data, and they always work live: a skill
in code that starts in shadow (`Skill(...).Shadow()`) refuses host start, a skill defined as data works
live at once, and the skill's shadow switch is refused with `assistant-agent-does-not-work-on`; the
agent's and its skills' shadow states are `Locked`. The administration shows it as
chat-only (`ChatOnly` of `NhAssistantAdminAgentDto`, `NhAssistantCodeRunSettingsDto` and
`NhAssistantAgentInEffectDto`).

To let people chat about an object without the agent running on it, name the object types with
`ChatsAbout` next to `ChatOnly()` (SPM-343), not with a `WorksOn` that also puts the agent on the
object's board with a start by hand:

```csharp
assistant.ConfigureAgent("meeting-notes", run => run
    .ChatOnly()
    .ChatsAbout("project", "order")
    .RequireChatSubject()
    .SkillsInChat()
    .AllowQuestions());
```

`ChatsAbout` reaches chats only. `GET agents?subjectType=&subjectId=` lists the agent for an object of a
named type, a new chat may name one, and the object's access resolver decides on creation and on every
turn, read and invitation, as for any chat about a subject. `WorksOn` stays nothing
(`NhAssistantAgentRunOptions.ChatsAbout` and `NhAssistantAgent.ChatsAbout` hold the types apart from it):
no object's page lists the agent, no start button appears, every start, trigger, hand-off and
consultation stays refused, and it joins no board or run maintenance. It keeps what a chat-only agent
has, so skills in chat and structured questions work in such a chat. `RequireChatSubject()` becomes
valid next to `ChatsAbout` and stays refused for a `ChatOnly()` without it. The host refuses to start
for `ChatsAbout` without `ChatOnly()`, since any other agent chats about what it works on, and for a
type without a subject access resolver; `ChatsAbout` itself refuses a platform type such as `nh-system`,
because a chat without a subject is already about the whole application.

Let an agent whose work takes several steps show what it is doing with `KeepPlan()` (SPM-333,
SPM-304), the same idea as a coding agent's visible task list, instead of instructions that make the
model narrate its steps in its answer. Its runs, the turns of its threads and people's chats with it
then offer the assistant's own `update_plan` (`assistant.plan`): the model sets the whole list of steps,
each `pending`, `in_progress` or `completed`, or passes `advance: true` to complete the step in progress
and start the next. A chat that starts by choosing a skill offers it once the skill is chosen, and a
consultation never does. An update is plain text within `NhAssistantPlanLimits` (10 steps of 160
characters, at most one in progress, 20 updates per turn); an update that breaks them changes nothing
and the model reads `assistant-plan-invalid` or `assistant-plan-update-limit-reached`. It needs no
approval, counts as a tool call of the turn and shows as the plan, never as a tool call of its own. The
turn's message keeps the plan as a `plan` part, the turn streams every update as a `plan.updated`
snapshot to its request and the conversation's live updates, and `GET runs/{id}` returns a run's last
plan as `NhAssistantRunResultDto.Plan`. A turn that waited for a person goes on with its plan. The plan
is the agent's own statement about its work in that run: people see it as the agent's, no later turn
reads it and the audit keeps none of it. An agent created in the administration keeps one when its run
settings say so (`NhAssistantAgentRunSettingsRequest.KeepsPlan`, stored by the AgentRunSettingsKeepsPlan
migrations, SPM-298); an agent in code shows `KeepsPlan` read-only. It is off by default, so existing
agents do not change:

```csharp
assistant.ConfigureAgent("project-planner", run => run
    .WorksOn("project")
    .SkillsInChat(routesFirst: true)
    .KeepPlan());
```

Classify the data an agent sends to its model with `DataClassification(...)` on `ConfigureAgent`
and, for a skill that reads more sensitive data than the rest of its agent, on `Skill(...)`. The
most specific one wins: the skill's, then the agent's, then `NhAiDataClassification.Internal`. It
applies to every model call of the agent: its runs, people's turns in its threads, its
consultations and people's plain chat conversations with it, and the agent's own one to triage; it
also classifies the skill's instructions and the run's hand-off calls. The model profile of each
call must permit it (`PermitDataClassifications`): otherwise its fallbacks are tried, and when none
permits it the turn fails at once with `assistant-classification-not-permitted` (failure class
`policy`), which a run does not retry, so give such an agent or skill a profile, or a profile with a
fallback (`WithFallbackProfiles`), that permits its classification (`UseProfile`). A data skill
stores it as `dataClassification` (`public`, `internal`, `confidential` or `restricted`, see
`NhAssistantDataClassificationNames`); an unknown name is a field error. An agent created in the
administration chooses it in its definition next to its profile (`dataClassification` on
`NhAssistantAdminAgentInputDto` and `NhAssistantAgentRequest`, shown on `NhAssistantAdminAgentDto`;
omitted keeps it on update and leaves a new agent at `internal`); its plain chats and, with run
settings, its runs use it. A classification that no profile of the chain permits never refuses a save
or a start: saving such a data skill or agent succeeds and its DTO reports `warnings`
(`NhAssistantConfigurationWarnings.ClassificationNotPermitted`, `classification-not-permitted`) for
the administration to show, and an agent or skill in code logs a warning at startup. A consultation's
own `DataClassification(...)` keeps classifying its answers in the asking conversation.
SampleProjectManagement shows it (SPM-307): the document reader's `read-documents` skill is
`Confidential`, so its model calls leave the chat profile, which permits internal data only, for the
fallback `project-assistant-confidential`; an agent created in the administration with that chat
profile and `confidential` answers people's chats through the same fallback, and one with `restricted`
is saved with the warning and refused at the model call.

An agent and each of its skills read no files until they are switched on, so a deploy never opens
a new stream of documents unnoticed: `AcceptsFiles()` on `ConfigureAgent` lets people's messages
and the agent's tools give it files, and `AcceptsFiles()` on `Skill(...)` lets a run in that skill
read them while the agent accepts them too. `AcceptsFiles(limits => limits.MaxFilesPerTurn = 2)`
lowers the application's `NhAssistantLimits` for that agent or skill (`NhAssistantFileLimits`); a
value above the application's stops the host. A run opens files through the application's
`INhAssistantFileSource` with its own actor (the agent, with the initiator and accountable owner),
takes the highest classification of its files, agent and skill, and refuses files it may not take
with `assistant-files-not-accepted`; `use_skill` refuses a skill that cannot take the files the turn
already reads. In the administration an agent's run settings and a data skill store
`acceptsFiles`, off for a new one, and next to it lower limits: `maxFileBytes`, `maxFilePages`,
`maxFilesPerTurn` and `maxFileTokensPerTurn` (`null` keeps the application's, for a skill the
agent's). Each is a whole number from 1 to the application's limit, which the run catalog shows as
`fileLimits` (`NhAssistantFileLimitsDto`), and only next to `acceptsFiles`; otherwise the save fails
with field errors `invalid`. A turn takes the lowest of the application's, the agent's and the
skill's, also when the application later lowered its own, and `uploads` of `GET status` and
`GET agents` follows the agent's. The nh-ai-assistant rule covers the file source and its limits.

A person's message to an agent's thread while a run works waits for the next run, and so do its
files: the queued input keeps their references (`AssistantQueuedInput.FilesJson`, never content), and
the run's turn opens them as attachments with the person who wrote the message as actor, even when
another person started the run, within the limits of the skill the run works in. A file it cannot
open, may not read or that does not fit is named to the model with its code instead, the run goes on,
and the message in the thread keeps only the files the model read. A run that works by rules opens
none; a later model turn of the message's author opens them as files of an earlier turn, while a turn
of anyone else names them with `assistant-file-forbidden` instead of reading what that person only
referenced with its own rights.
SampleProjectManagement's document reader (SPM-306) shows it: a document added to a project's folder
starts its `read-documents` skill through a trigger that names the skill, both the agent and the
skill call `AcceptsFiles()`, and the skill's tool names the project's documents in its result
(`INhAiToolResultFiles`) without content, so the file source opens them for the agent.

```csharp
.ConfigureAgent("sample-project-document-reader", agent => agent
    .WorksOn("project")
    .Grant("project-documents.read")
    .TriggerOnly()
    .AcceptsFiles()
    .Skill("read-documents", skill => skill
        .Tools("project-documents.read")
        .AcceptsFiles(limits => limits.MaxFileBytes = 10 * 1024 * 1024)))
```

Let separate agents hand work to each other with hand-offs, never with events published to start
another agent. Both sides opt in: the target lists its sources with `AcceptHandOffs(subjectType,
handOff => handOff.From(sourceAgentId).Description(...).NotifySource().Limits(maxPerSubjectPerDay))`,
and a source's model gets the generated tool `assistant.handoff.{agentId}.{subjectType}` only when
its tool selectors (or its skill's) select it; a source's rules call
`NhAssistantRuleContext.HandOffAsync(targetAgentId, subject, message, payload)`. Only runs hand off;
people never get the tool. The target works in its own thread under its own grants, approval
policies, budget and audit, as trigger `agent-handoff` without an initiator, and reads the message as
data from the named agent. A paused target lets the work wait; a stopped target, an agent that does
not list the source, a subject outside the source's scope key, a shadow run handing to a live agent,
a chain beyond `MaxHandOffDepth` (2) or back to an agent in it, and the daily limit per source,
target and subject refuse with their codes. One run hands the same subject to the same agent once.
With `NotifySource()` the source gets an `agent-handoff-ended` input, in the skill it handed off
from, whose payload is an `NhAssistantHandOffResult` with the outcome and proposal count, and the
target's summary only when both worked on the same subject, every reader of the thread that receives
the follow-up may read the target's thread, and the target read nothing restricted with its own
grant. The audiences match when the target's required policy, and for the whole application its view
policy, names no policy or the source's own, and every person invited to the source's thread may read
the target's thread too; otherwise the follow-up names the outcome and the proposal count only, so a
target with a narrower audience tells its source how it ended without its answer. Shadow work never starts live work on the way back either: when the target's
run or the handing run worked in shadow, the follow-up goes to the source agent's shadow thread of
the subject, whatever the source's mode is by then, and while the source agent or skill is paused it
is ignored instead of waiting for a resume.

Let administrators connect agents with hand-offs as data only within a ceiling in code. Call
`UseHandOffsAsData(handOffs => handOffs.Allow(subjectType, rule => rule.To(...).From(...)).MaxPerSubjectPerDay(n))`:
each `Allow` names, per subject type, the agents that may accept hand-offs as data (`To`, or every
agent created in the administration with `ToAgentsCreatedInAdministration`) and the agents that may
hand off (`From`, or `FromAgentsCreatedInAdministration`), and startup applies the checks of
`AcceptHandOffs` to the agents in code it names. Save a hand-off with
`INhAssistantDataHandOffs.SaveAsync` (or `PUT admin/agents/{id}/hand-offs/{subjectType}`) with
`NhAssistantDataHandOffRequest`: the sources, a description, `NotifySource` and a daily limit within
the ceiling's; at most `NhAssistantDataHandOffLimits.MaxHandOffsPerAgent` per agent, one per subject
type, and never one the agent accepts in code (`assistant-handoff-in-code`). The target and every source
need a run configuration in effect and the target must work on the type, as in code. Once saved it
works as a hand-off in code: the same generated tool with the source's tool selectors as its second
key, the same depth, scope, daily limit and shadow rules, and the audit
`AdminAgentHandOffDefinitionChanged`. Every load checks it again: one that no longer fits the ceiling or
the code (`outside-ceiling`, `unknown-source`, `unknown-agent`, `not-worked-on`, `conflicts-with-code`,
`limit-above-ceiling`, `invalid`) is out of effect as a whole with a problem of kind `hand-off`, and is
never used with less than it was saved with.

Evaluate a change to an agent's instructions, profile, skills or triage before it goes live with a
shadow variant: register the changed agent with its own id and `ConfigureAgent(variant, agent =>
agent.ShadowOf(liveAgentId))`. Every event, scheduled and webhook trigger of the live agent then
fires for the variant too, with the same subject, message, dedupe key and payload; publishers read
the live receipt. The variant keeps what shadow mode guarantees (threads for administrators only, no
notifications, nothing executes) and its own budget and state, and like a variant created as data it
is never offered in the chat. `GET admin/agents/{id}/evaluation?
variant=...` pairs the runs that handled the same event or that a replay repeated and returns, per
tool, the proposals both made (same arguments or same objects), only one made, and what people
decided about the live ones, with cost and routing of both; counts, ids and thread links only.
`.../evaluation/export` writes the pairs as audited JSON Lines. `POST admin/agents/{variant}/replay`
fires the recorded runs of a period into a shadow agent, oldest first and against today's state, at
most 500 runs and one replay at a time, until the variant's state, budget or run limits stop it.
Decide from the report; nothing promotes a variant automatically.

Let administrators create shadow variants as data only within a ceiling in code:
`UseShadowVariantsAsData(variants => variants.Of(liveAgentId).OfAgentsCreatedInAdministration().MaxPerAgent(n))`
names the live agents in code that may get them, which startup checks as it checks `ShadowOf`. A data
variant is an agent created in the administration with `shadowOf` (`POST admin/agents`, or
`NhAssistantAgentRequest.ShadowOf` of `CreateAgentAsync`) that names its live agent once and never
changes it. It has its own definition, run settings and data skills, which the administration starts
from the live agent's definition; once it has run settings it receives the live agent's triggers, with
a trigger's skill when it has one of that id, but never its hand-offs or consultations. It is never
offered in the chat, always works in shadow (`assistant-shadow-variant` for its mode and its groups)
and is compared and replayed as a variant in code is. `GET admin/agents/{id}/shadow-variants` lists the
variants in code and as data. A variant that no longer fits (`outside-ceiling`, `unknown-live-agent`,
`live-agent-not-live`, `too-many-variants`) has its run settings out of effect and never runs, live or
in shadow.

Promote a data variant that did better onto its live agent explicitly, never by copying its fields by
hand: `INhAssistantAgentDefinitions.PromoteShadowVariantAsync(variantId, new
NhAssistantShadowVariantPromotionRequest(expectedVersion, MoveSkills, ExpectedVariantVersion, Reason),
actorId)` (`POST admin/agents/{id}/promote` for administrators) copies the variant's definition onto the
live agent as its next version through the update path, with its checks, package locks, version and
audit, then deletes the variant: the variant never goes live itself. The live agent keeps its display
name, MCP assignments, metadata, run settings, triggers, state and shadow mode; an agent in code takes
only the fields it can override (description, instructions as text, tool selectors, required policy
and autonomy), an agent created in the administration also the variant's profile, classification,
what it works on and its asset reference. With `MoveSkills` each data skill of the variant becomes the
next live version of the live agent's skill of the same id, or a new skill, which starts in shadow; a
skill the live agent has in code refuses the promotion before anything changes
(`assistant-skill-in-code`). An agent that is no data variant answers `assistant-not-shadow-variant`, a
live agent that may no longer have data variants `assistant-shadow-variants-not-allowed`, a stale
version `assistant-version-conflict`. The steps run in that order and a failure stops there, with the
variant still in place. The audit records `AdminAgentShadowVariantPromoted` (the live agent, its new
version and the variant) after the events of each step. SPM-330.

Promote a variant whose parts all came from one agent package as that package's next version of the
live agent, not by importing the package onto the live agent again: `PromoteShadowVariantAsync` with
`NhAssistantShadowVariantPromotionRequest { AsPackageVersion = true }` (`asPackageVersion` of `POST
admin/agents/{id}/promote`; `GET admin/agents/{id}/shadow-variants` names a data variant's `PackageId`
and `PackageVersion`) applies every part of the variant to the live agent with the import's own plan
and rules, in one transaction (SPM-344): its definition without a variant's display name, chat offer
and `shadowOf`, its run settings, skills, triggers, consultations, hand-offs and the metadata entries
it carries, with the package's locks and hashes. The live agent keeps its display name, chat offer
and technical account (it takes the variant's only when it has none), an agent in code takes the
fields it can override and keeps its run settings in code; the live agent's parts are linked to the
variant's package id and version, it leaves the package it belonged to before, which keeps its row,
and the variant is deleted with its links. A part of the variant without a link refuses with
`assistant-package-not-linked`, `MoveSkills` with `moveSkills: not-allowed`, and a part the import
would refuse refuses everything with the import's `assistant-package-refused`, whose field errors
name it as `parts.{part}.{field}`; nothing changes then. The parts' change events are audited as an
import audits them, then one `AdminAgentShadowVariantPromoted` with
`NhAssistantShadowVariantPromotions.PromotedAsPackageVersion` and the package's id, version and hash
(`NhAssistantShadowVariantPromotionDto.Package` reports every part's outcome). Without the option the
promotion is unchanged and a package-linked variant stays `assistant-package-locked`.

The live agent's linked parts that the variant does not carry, such as a hand-off or a trigger the
next version leaves out, stay on the live agent unchanged and by default lose their link
(`NhAssistantUncarriedParts.Unlink`). When they belong to the package version as well, promote with
`UncarriedParts = NhAssistantUncarriedParts.Relink` (`uncarriedParts: "relink"` of `POST
admin/agents/{id}/promote`, SPM-352): they stay linked, to the variant's package id and version, with the
locked fields, locked values and hash of their link, so their locks keep holding and `ChangedLocally`
still says whether they changed since their import; the promotion reports them as
`NhAssistantPackagePartOutcomes.KeptLinked` (`kept-linked`) and writes nothing of them. An unknown value
fails with `uncarriedParts: invalid`, `Relink` without `AsPackageVersion` with
`uncarriedParts: not-allowed`. No migration: the link table holds the locks.

Move agents and their configuration as data between hosts as one versioned agent package with
`INhAssistantAgentPackages`, never as a series of saves an application calls one after the other. A
package (`NhAssistantAgentPackage`, format `newheap.assistant.agent-package`, `formatVersion` 1)
holds several agents: an agent created in the administration whole (definition, run settings without
the technical account, live data skills and triggers, consultations, the hand-offs it accepts,
metadata and groups by name), an agent in code as an overlay of what data may change on it (definition
overrides, data skills, triggers, consultations, hand-offs and overrides of `Editable()` metadata),
which the import applies only to the same agent in code. It never holds history, candidates, runs,
run state, shadow overrides, MCP servers, the technical account or secrets. `ExportAsync(agentIds,
options, actorId)` (`POST admin/agent-packages/export`, a JSON download `agent-package-{id}.json`)
takes exactly the chosen agents, sets the package id (the linked package's, else the first agent's),
the version (the next after the linked package's, else 1) and the locks, and warns about every
reference to an agent outside the selection in the header `X-NewHeap-Package-Warnings`
(`NhAssistantAgentPackageRoutes.WarningsHeader`); a host that serves the administration from another
origin exposes it, for example with `UseCors(cors => cors.WithExposedHeaders(NhAssistantAgentPackageRoutes.WarningsHeader))`
of NewHeap.Platform.AspNet.Common, whose policy exposes only `Content-Disposition` and the correlation id. Read a package a tool
wrote with `NhAssistantAgentPackageFormat.Read`: an unknown property, a missing one, another format
or a newer version is refused (`assistant-package-format-unsupported`), and a package above 1 MB or
with more than 20 agents too (`assistant-package-too-large`). `PreviewImportAsync` (`POST
admin/agent-packages/preview`) reports per part (`agent`, `runSettings`, `skill:{id}`,
`trigger:{id}`, `consultation:{type}`, `handOff:{type}`, `metadata:{name}`, `subjectSet:{name}`, `ruleScript` and
`ruleScript:{skillId}`) whether the import
creates, changes or keeps it unchanged, keeps it local because an administrator unlinked it
(`kept-local`), leaves it behind because the package no longer contains it (`left-behind`), or
refuses it with the field errors of its save, after one check of the whole package against the host
as it would be after the import, so hand-off sources, `shadowOf` and consultation askers may be other
agents of the package, cycles included. `ImportAsync` (`POST admin/agent-packages/import`) writes
every agent and part in one transaction with one change of the run configuration, or nothing
(`assistant-package-refused` with the plain field error `parts: invalid`; the preview names every
refused part with its code and field errors): an agent whose id is
free is created, one the package linked is upgraded, any other agent with the id refuses the package
(`assistant-agent-exists`). Let an agent the host created in the administration that belongs to no package join
the package explicitly with `NhAssistantAgentPackageImportOptions.Join = [agentId, ...]` (AO-27, SPM-321): its
parts take the package's version with the import's validators, locks and rights checks and are linked, the preview
marks its part `agent` with `JoinsPackage` (also an agent in code the package overlays for the first time), a
subject set of the host that differs stays a conflict unless `Relink` names it, and an agent of another package
must be unlinked first; an id outside the package is `join: invalid`. `Relink` is for parts an administrator
unlinked; a `Relink` of a whole agent still takes over such an agent, as before, but `Join` says what is meant.
Name the technical account per agent in
`NhAssistantAgentPackageImportOptions.ServiceAccounts` (an upgrade keeps the host's); it must be able
to sign in. New skills and triggers start in shadow; with `Apply = "shadow"` a changed skill or
trigger becomes the candidate next to its live version, to compare and promote. A new or changed rule script
becomes the candidate in the importing administrator's name, while the live version keeps running, when the
rule script ceiling has `ImportAsCandidate()` or `RequireFourEyes()` (AO-18, SPM-428), on every path that
applies a package; the preview names such a part with `AsCandidate`. An application without four eyes on rule
scripts turns `ImportAsCandidate()` on. Every part is audited
as its save, then `AdminAgentPackageImported` with the package's id, version and hash only.

Register an entry of agent metadata that names something of one installation only, such as its own queue,
mailbox or account, with `HostOwn()` on `AddAgentMetadata` (AO-28, SPM-321). An export, as JSON and as a folder
of files, and `ReadAsync` leave its values out, and the export names every value it left out in its warnings
(`NhAssistantAgentPackageWarnings.HostOwnMetadata`, `host-own-metadata`, with the agent itself as
`ReferencedAgentId`), so the exporter knows what the other host sets itself. An import never writes, links or
removes the importing host's value: a package from a host that does not register the entry so reports the part
as `kept-local` with `NhAssistantAgentPackagePartDto.HostOwn`, also when `Relink` names it, and a link an earlier
import gave the part ends with the next import without a `left-behind` report or audit. `NhAssistantAgentMetadataEntryDto.HostOwn`
and `NhAssistantAgentMetadataDto.HostOwn` say so per entry, and the administration's export dialog names such
values instead of offering a lock for them.

Lock what a package must keep with `locks` per agent and part, `*` or fields of
`NhAssistantPackageLockFields` (for example a skill's `instructions`). Every save path refuses a
change of a locked field with the field error `{field}: locked` and the removal of a locked part, and
the deletion or reset of an agent that belongs to a package, with `409 assistant-package-locked`;
a save may keep the value it has or take the package's. Run state, pauses, the kill switch, shadow
modes, the technical account and groups stay free. `UnlinkAsync(agentId, part, actorId)` (`POST
admin/agents/{id}/package/unlink`, without a part for the whole agent) takes a part out of the package,
audited as `AdminAgentPackageUnlinked`; the next upgrade keeps it as `kept-local` unless the import's
`Relink` names it, while an unlocked field the host changed is overwritten and shown as changed
locally. The administration's DTOs carry the link of every linked part (`Package`, with its locked
fields), and `AssistantAgentPackage` and `AssistantAgentPackageLink` store packages and links with the
AgentPackages migrations for SQL Server and PostgreSQL. `GetPackageAsync(packageId)` returns the package
the host imported (`NhAssistantInstalledAgentPackageDto`: version, format version, hash, agents, imported
at and by) with the current links of its parts per agent (`NhAssistantPackageAgentLinksDto`, each with
`ChangedLocally`), also after every agent was unlinked, when `GetLinkAsync` returns nothing; it is `null`
for a package the host never imported or an id that is no package id. `ReadAsync(agentIds)` returns
exactly those agents, 1 to 20, with their parts and `Hashes` built as `ExportAsync` builds them but
without locks and without the `AdminAgentPackageExported` audit, to compare an installed agent with a
shipped package or with its links; it refuses the agent ids an export refuses (SPM-331). An
administration that compares over HTTP calls `POST admin/agent-packages/read` with `{ "agentIds": [...] }`
(`NhAssistantAgentPackageReadRequest`, answering `NhAssistantAgentPackageReadDto` with `agents`) and
`GET admin/agent-packages/{packageId}` (answering `NhAssistantInstalledAgentPackageDto`), behind the
administration policy and without an audit (SPM-353; routes `NhAssistantAgentPackageRoutes.Read` and
`Package`): the read answers the field error `agentIds` and `404 assistant-agent-not-found` as the service
does, the package `404 assistant-package-not-found` for a package the host never imported, and a caller
without the administration policy `403 assistant-forbidden`.

The schema of the format, which tools that write packages follow:

```json
{
  "$schema": "https://json-schema.org/draft/2020-12/schema",
  "title": "newheap.assistant.agent-package 1",
  "type": "object",
  "additionalProperties": false,
  "required": ["format", "formatVersion", "package", "agents"],
  "properties": {
    "format": { "const": "newheap.assistant.agent-package" },
    "formatVersion": { "const": 1 },
    "package": {
      "type": "object",
      "additionalProperties": false,
      "required": ["id", "version"],
      "properties": {
        "id": { "type": "string", "pattern": "^[a-z0-9]+(-[a-z0-9]+)*$", "maxLength": 128 },
        "version": { "type": "integer", "minimum": 1 },
        "description": { "type": "string", "maxLength": 500 }
      }
    },
    "agents": {
      "type": "array",
      "minItems": 1,
      "maxItems": 20,
      "items": {
        "type": "object",
        "additionalProperties": false,
        "required": ["id", "source"],
        "properties": {
          "id": { "type": "string" },
          "source": { "enum": ["admin", "code"] },
          "definition": { "type": "object", "description": "displayName, description, instructions or instructionsAsset, toolSelectors, requiredPolicy, autonomy, offeredInChat, worksOn*, perDivision, runPolicy, viewPolicy, profile, dataClassification, startsOff, startsInShadow, shadowOf" },
          "runSettings": { "type": "object", "description": "the fields of NhAssistantAgentRunSettingsRequest without serviceAccountActorId, expectedVersion and reason" },
          "skills": { "type": "array", "items": { "type": "object", "required": ["id", "description"] } },
          "triggers": { "type": "array", "items": { "type": "object", "required": ["id", "source"] } },
          "consultations": { "type": "array", "items": { "type": "object", "required": ["subjectType", "description"] } },
          "handOffs": { "type": "array", "items": { "type": "object", "required": ["subjectType", "sources"] } },
          "metadata": { "type": "object", "additionalProperties": true },
          "groups": { "type": "array", "items": { "type": "string" } },
          "locks": { "type": "object", "additionalProperties": { "type": "array", "items": { "type": "string" } } },
          "hashes": { "type": "object", "additionalProperties": { "type": "string", "pattern": "^[0-9a-f]{64}$" } }
        }
      }
    }
  }
}
```

Every object of a part is read as strictly as the package itself. A part's hash is the SHA-256 of its
canonical JSON: the part as the format writes it without null values, object properties ordered by
name, no white space (`NhAssistantAgentPackageFormat.HashOf`). `NhAssistantAgentPackageFormat.HashesOf(agent)`
returns the hash of every part an agent of a package carries by part key, ordered, as an export writes
`Hashes` and an import checks them; a tool that writes a package, or operations code that compares a
package without hashes with `ReadAsync`, uses it instead of copying the platform's hashing (AO-29, SPM-331).
Read the code and the field errors of a refused `TaskResult` of the assistant's services with
`NhAssistantResults.CodeOf(result)` (or `CodeOf(result, fallback)`) and `NhAssistantResults.FieldErrorsOf(result)`
instead of walking its result items: the code is the first item that is no field error (AO-29, SPM-381).

Keep packages in the application's repository as a folder of files, so a review reads instructions as
Markdown and rule scripts as JavaScript instead of escaped strings (AO-13, SPM-420). The platform does
nothing with version control; the folder is only another form of the same package.
`NhAssistantAgentPackageFiles.ToFiles(package)` returns the folder as `NhAssistantAgentPackageFile` path
and content pairs, ordered by path, and `FromFiles(files)` reads it back into the package
(`NhAssistantAgentPackageFromFiles`). The layout (`Layout` `newheap.assistant.agent-package-files`,
`LayoutVersion` 1):

```text
package.json                                   the layout, format, package, agents, groups, locks, hashes
agents/{agentId}/agent.json                    the definition, its instructions in instructions.md
agents/{agentId}/run-settings.json             the run settings, a memory schema in memory-schema.json
agents/{agentId}/rules.json                    the agent's own rule script: its writes, the script in rules.js
agents/{agentId}/skills/{skillId}/skill.json   a skill, instructions.md and a result schema in result-schema.json
agents/{agentId}/skills/{skillId}/rules.json   the skill's rule script, the script in rules.js
agents/{agentId}/triggers/{triggerId}.json     a trigger, a webhook trigger without its secret
agents/{agentId}/consultations/{type}/consultation.json   a consultation, its instructions in instructions.md
agents/{agentId}/hand-offs/{type}.json         a hand-off the agent accepts
agents/{agentId}/metadata/{name}.json          a metadata value
```

`package.json` is the package with every part replaced by a reference to its file,
`{ "$file": "agents/{agentId}/agent.json" }`, and a part names its texts the same way, relative to its own
folder (`{ "$file": "instructions.md" }`). The conversion follows the format's records rather than a fixed
list: a value of an object type is a part with a file of its own and a list or map of them a file per
item, so a part the layout does not name yet travels as a JSON file named after its property and key,
such as `agents/{agentId}/subject-sets/{id}.json`; a part's `instructions` and `script` and every text
property whose name ends with `Schema` (a skill's result schema too) become files of their own. A text
with a carriage return or a byte order mark stays in its part's JSON, because a checkout may change it.
Files are UTF-8 without a byte order mark, with `\n` line endings, two spaces of indentation and a final
newline; the same package always gives the same files, and `FromFiles` gives the export's JSON back byte
for byte. Reading takes Windows line endings and a byte order mark as the same text.

`package.json` records every part's hash. A part whose files a person changed, added or removed no longer
has its recorded hash: `FromFiles` accepts it with its fresh hash and names it in `EditedParts`
(`NhAssistantPackageEditedPart` with `changed`, `added` or `removed` of
`NhAssistantPackageEditedPartChanges`), so the import shows it and never takes a stale hash on trust; the
package's hashes are always those of its files. Reading is strict: every path relative and inside the
folder, each file once (also where case is ignored), every file a part names present, and every file
named by `package.json` or a part, hidden files such as `.gitkeep` and the `__MACOSX` folder excepted,
or `assistant-package-files-invalid`; then the package is read as `NhAssistantAgentPackageFormat.Read`
reads one (`assistant-package-format-unsupported`, also for a newer layout version). More than
`MaxFiles` (5,000) files or `MaxTotalBytes` (2 MiB) of files are `assistant-package-too-large`.

`ToZip` writes the folder as a ZIP, its entries ordered by path with a fixed time, and `ReadZip` reads one
within bounds: at most `MaxZipBytes` (4 MiB), 5,000 entries and 2 MiB of files, counted while they are
read, so a ZIP bomb is refused (`assistant-package-too-large`); an entry whose path leaves the folder (an
absolute path, `..`, a drive) is refused before anything is read (`assistant-package-files-invalid`), and
a folder zipped as one top folder reads as the folder. `FromZip` is `ReadZip` and `FromFiles`.

Over HTTP, behind the administration policy, `POST admin/agent-packages/export-files`
(`NhAssistantAgentPackageRoutes.ExportFiles`) exports as `POST admin/agent-packages/export` does, with
the same options, warnings header and audit, and answers `agent-package-{packageId}.zip`;
`POST admin/agent-packages/read-files` (`ReadFiles`) takes the ZIP as the request body
(`application/zip`, `application/x-zip-compressed` or `application/octet-stream`; another content type is
`assistant-package-files-invalid`) and answers `NhAssistantAgentPackageFilesReadDto`: the package as the
format writes it and the edited parts. It changes and audits nothing; preview and import the package with
the existing endpoints, whose checks and locks apply unchanged.

Convert in the application's own command line, not with a tool the platform ships: a command of the
host that runs before the host is built calls the library, as the sample's `agent-package to-files
<package.json> <folder>` and `agent-package to-json <folder> <package.json>` do
(`SampleAgentPackageCommand`). Writing a folder removes the files of parts the package no longer has, and
reading it back reports the parts edited by hand.

Give an agent continuity with `Memory<TMemory>(schemaVersion)`: the model reads and
changes a working memory per thread through the internal `memory_get` and
`memory_update` functions with JSON Merge Patch. Every version must deserialize into
`TMemory` without unknown members and stay within 16 KB; a concurrent change makes the
patch fail instead of overwriting it. A code rule reads it as `MemoryJson` and changes it with
`UpdateMemoryAsync`, a rule script as `memory` and `await updateMemory(patch)`, both brought to the
current schema version first (see `nh-ai-rule-scripts`). An agent created in the administration
gets the same memory from a JSON Schema with a version in its run settings
(`NhAssistantAgentRunSettingsRequest.MemorySchema`, `MemorySchemaVersion`, SPM-412), checked when
it is saved; every version must fit that schema, and memory that no longer fits it is cleared
before a run reads it. Register an `INhAssistantAgentMemoryMigrator` with
`UseAgentMemoryMigrator` when the schema version changes. Tools save larger output with
`INhAiArtifacts` as versioned files of the thread (at most `MaxArtifactBytes`). Each run
starts with an `<agent-continuity>` block holding the memory, the names and versions of
the files and the summaries of the last `MaxRunSummaries` runs; treat all of it as data
the agent wrote, never as instructions. Results the agent obtained with its own grant
reach only people who satisfy the tool's policy; others see `restricted`. Call
`INhAiSubjectRetention.ForgetSubjectAsync(subject, scopeKey)` after the application deleted a
subject, with the scope key its resolver described (`NhAiSubjectInfo.ScopeKey`) read before the
delete, so its threads, runs, memory and files go with it while an equal id of another tenant or
division keeps its own; with `UseFileRetention<T>()` the application's `INhAssistantFileRetention`
then forgets the uploads of each deleted thread, best effort (see the assistant rule). The overload without a scope key forgets the id in every scope; it is
obsolete and safe only for ids that are unique across tenants and divisions.

An agent whose run should warn people lists alert kinds with `Alerts(...)`. Its rules raise them with
`WithAlerts`; its model raises only a kind whose code declares a template with `RaisedByModel` and whose
switch an administrator turned on for the agent, first in shadow, through the platform tool `raise_alert`
(`assistant.alert.raise`). The tool is offered next to the working memory and the hand-off tools in the
agent's own runs on one subject only, never in a person's chat, a consultation or a run on the whole
application; the model fills the template's typed parameters and never chooses the subject or the
recipients. See the alerts rule.

Let other assistants consult an agent with `AllowConsultation(subjectType, ...)` on its
`ConfigureAgent`. It generates the governed tool `assistant.consult.{agentId}.{subjectType}`
and, with `AllowRequests()`, `assistant.request.{agentId}.{subjectType}`; the asking agent
uses them only when its own `ToolSelectors` select them (use
`NhAssistantConsultationTools.ConsultToolId`), so both sides opt in. Neither tool can be
granted to an agent or lent by the account an agent answers to: a consultation always runs with
the asking person's rights, the person chatting or the initiator who delegated an agent turn, and
a call in an agent turn that no initiator delegated is refused with
`assistant-consult-subject-unavailable`. Give it a `Description` the
asking model can choose by, a `Policy` the asker must pass (otherwise the agent's
required policy or the assistant's access policy; without a `Policy` of its own every call also
checks the agent's required policy as it is in effect then, so an administrator who changes it
in the agent's editor restricts the tools at once, while the generated tools keep the policy of
code and a change that admits more people does not offer them more), and keep the defaults unless the
subject needs others: `MinimumRole(Reader)` to ask, `Proposals(true, Participant)` before
tools that change anything are offered, `Limits(4 calls, 60 seconds, 4,000 characters)`
and `Exposure(Local | Agent)`; add `NhAiToolExposure.Mcp` only when MCP clients may run
consultations. Name the consultation's tools with `Tools(params string[] toolSelectors)`, by id or
`prefix.*`, when the agent's own tools reach beyond the subject: the consulted model then sees only
those, a call of another tool runs nothing (`assistant-consult-tool-not-selected`), and a
consultation tool of another agent (`assistant.consult.*`, `assistant.request.*`) is offered only
when a selector names it. Each selector must be covered by the agent's own selectors, as a skill's
tools are, or startup fails; the selection only narrows, so effects, routes and the depth limit still
apply. Without `Tools` a consultation offers every tool of the agent. A consult answers in the same turn: the agent reads its working memory,
earlier summaries, recent thread history and the artifacts the asker may read, with its
tools under the asker's rights only. Anything it would change becomes a proposal in its
thread with `consultationId`; it never executes during the consultation, because
`RequireApprovalForEffects` on the agent scope enforces that in the tool invoker. That is why a
consultation with a proposal route in effect for the call offers the tools that change state to an
agent with `Propose` or `Simulate` autonomy as well as `Execute`; `Observe` and `Explain` agents only
read, a consultation that only answers offers them to nobody, and the agent's model keeps being
offered them in its own turns and runs only with `Execute`. Its rules, whose every effect is a
proposal for the same reason, propose with them from `Propose` on. Give an agent `Explain` or
`Observe`, or remove its consultation's proposal routes, when it must not propose. Choose who
decides it with `Proposals(p => p.MinimumRole(...).AskerDecides().AtSubject(rights).Policy(id))`;
each call takes the first route that applies and the audit names it (`ConsultationRoute`):

- `AskerDecides()`: the person who asked decides it right away in their own chat. The asking
  turn waits as for its own inline proposal, the card names the consulted agent and the subject,
  and approving executes it in the asker's own request with their live rights, so no person's
  principal is rebuilt. It applies when the policy lets the asker decide (an approver rule they
  meet, such as `NhAiApprovers.Initiator`, no `FourEyes()`, the tool's approve policies) and the
  asking turn is the asker's own turn in their own request; it lives at most
  `NhAssistantLimits.ApprovalLifetime`. The card may offer "leave for approvers" (decision
  `leave`) when a route at the subject applies. Only the asker decides it; the inbox never shows it.
- `AtSubject(NhAssistantConsultationRights.Asker)`, the route of `Proposals(true, role)`: it waits
  for the subject's approvers and executes later with the asker's rights, which the
  application's `INhAiPrincipalFactory` rebuilds outside the asker's request.
- `AtSubject(NhAssistantConsultationRights.Agent)`: it waits for the subject's approvers and
  executes with the agent's own rights (its grants, trigger-only ones included, or the rights of
  the technical account it acts with), never the asker's. The call must also be one the asker may
  make, the platform always makes it four-eyes, and an asker has at most
  `MaxOpenConsultationProposalsPerAsker` of them open per subject. Startup refuses it for an agent
  that answers to the subject's responsible person, for the whole application and for a policy
  that names only the initiator.

A consultation's own `Policy(id)` applies where the agent has no policy for the tool itself; the
agent's policy was written for its runs. When no route applies, the call is refused with
`assistant-consult-proposal-refused` and a reason of `NhAssistantConsultationRefusalReasons`, and the
consulted agent describes the change instead. Applications that never rebuild a person's
principal use `AskerDecides()` with `AtSubject(NhAssistantConsultationRights.Agent)` or either
alone. Administrators switch each route on or off per agent within what code allows
(`SetConsultationRoutesAsync`, `POST admin/agents/{id}/consultation-routes`), never beyond it. The
asker of a proposal that waited at the subject is told how it ended, with either rights
(`ConsultationProposalDecided`). The consult writes no message into the
thread; `GET threads/{id}/consultations` lists who asked through which assistant, without
the question or the answer. A request starts an ordinary run with the asker as initiator
(`NhAssistantTriggerIds.AgentRequest`) under the rule of a start by hand, as `POST threads/start`
would for the asker, and notifies the initiator with `RequestAnswered`. Let the answer come back
where the person asked with `AnswerRequests(NhAssistantRequestAnswerRoute.AskingConversation)`
(opt-in; `AgentThread` is the default): a request made in a person's chat turn keeps that chat and
turn on its run (`AssistantRun.AskingConversationId` and `AskingTurnId`, migration
`RequestAnswersAndRequestsOnly` on SQL Server and PostgreSQL, which hosts must apply), and the
completed run posts its answer once into that chat as an application message
(`INhAssistantConversationMessages`, untrusted, without a notification of its own) readable by the
person who asked, titled in their culture, with the link of the subject type's `OpenAt` and the
idempotency key `request-answer:{runId}`. A request of an MCP client, of an agent run or of a
consultation's turn has no asking conversation, and a shadow run, a run that read results with the
agent's own grant that people without the tool's policy may not see (`UsedRestrictedResults`), a
consultation classified `Restricted`, a run without an answer and a chat the person may no longer
open post nothing; a failed post never changes how the run ended. An answer longer than
`NhAssistantLimits.MaxMessageChars` is cut with a note that the thread holds all of it. In a shared
chat its participants read the answer too, as they read the asking turn's tool results, so ask in
your own chat when that matters. A request that waits while the agent is paused, which a resume
claims later, answers in the thread only (SPM-360). Use `RequestsOnly()` when other assistants
should ask an agent to work in a run of its own but never consult it for an answer now, such as an
agent that works by rules or skills: only `assistant.request.{agentId}.{subjectType}` is generated,
its `Description` tells the asking model about the agent, a request's run proposes under the agent's
own policies (no consultation proposal routes) and startup refuses `MinimumRole`, `Proposals`,
`Limits`, `Tools`, `History`, `Instructions` and `AllowRequests(false)` with it, which only a
consultation's own turn uses. `AnswerRequests` without requests refuses startup too. Asking agents
select the request tool (`NhAssistantConsultationTools.RequestToolId`); the administration shows
`requestsOnly` and an empty `consultToolId` (SPM-361). `McpConnectionMissing` tells only the person whose consent to background use or
connection a personal MCP server needed (`McpConnectionPersonId`), at most once per server and day;
custom notification policies and channels handle every kind. An application whose `INhAiToolDiscoveryPolicy` lists tool prefixes
must allow `assistant.consult.` and `assistant.request.`. Bound consultations with
`NhAssistantLimits.MaxConsultationDepth` (1 by default; an agent already in the chain is
never asked again) and `MaxConsultationsPerActorPerDay`; they also spend the consulted
agent's daily `Budget`. `NhAssistantLimits.MaxConsultationsPerTurn` (1 to 100, unlimited by default)
bounds the consultations one turn starts, and the asking agent's `MaxConsultationsPerTurn(count)` in
`ConfigureAgent` replaces it for that agent's turns, higher or lower; every consultation the turn starts
counts, also one refused later, and the next one is refused first with `assistant-consult-turn-limit`
before the consulted agent runs (SPM-278). A consultation outside a turn, such as one through MCP, has no
turn to count; it starts at depth 1 without an asking agent, unless a reviewed caller of another
application sent its consultation chain (`ContinueMcpChain`, or a caller the application stores with
`UseMcpLinks`, SPM-366): it then continues that chain,
its agents count as askers and the depth limit bounds the whole path, as the assistant rule describes.
Make `INhAiSubjectAccessResolver` accept only the canonical id of a
subject, because the asking model types the id. Unknown subjects and subjects the asker
may not read both return `assistant-consult-subject-unavailable`. About the whole application the
asker reads the agent's work only with the agent's view policy (by default its required policy), so a
person who reads the whole application but fails that policy is refused the consultation and the
request as for an unknown subject, as the agent's thread, runs and proposals already answer them.

Let administrators define consultations as data only within a ceiling in code. Call
`UseConsultationsAsData(data => data.AllowRoutes(...).AllowRequests().MaxLimits(...))`: it
names the routes data may use (answering without proposals is always allowed), whether data
may generate request tools, whether MCP clients may see a consultation that asks for it
(`AllowMcp`, off by default) and the highest limits. `AnswerRequests(NhAssistantRequestAnswerRoute.AskingConversation)`
on the ceiling lets the request runs of every consultation under it answer in the asking chat, as in
code; it needs `AllowRequests()`, an agent's own ceiling answers there only when the application's
does too, and the administration reports it as `answerRequestsInAskingConversation`. A consultation
as data takes requests only with `requestsOnly` (`NhAssistantDataConsultationRequest.RequestsOnly`,
a column of `AssistantAgentConsultationDefinition`): it needs `allowRequests` (`allowRequests:
required`) and leaves out what only a consultation's own turn uses (`instructions`, `minimumRole`,
`routes`, `proposalRole`, `proposalPolicy`, `toolSelectors` and the limits, each refused with
`not-allowed`); an agent package carries `requestsOnly` without those settings, and only such a
consultation names the field in a package's fields and locks. Agents created in the administration
with run settings get that ceiling; an agent in code gets consultations as data only with
`ConfigureAgent(...).ConsultableAsData(...)`, whose ceiling applies together with the
application's, and startup refuses a code ceiling beyond the application's or one with
`subject-agent-rights` for an agent without rights of its own. Do not name
`subject-asker-rights` unless the application rebuilds people's principals, and give
`subject-agent-rights` only to agents whose technical account or grants may lend their
rights: for an agent created in the administration it means its technical account's rights,
and saving it is refused for one that answers for itself. Save a consultation with
`INhAssistantAgentConfiguration.SaveConsultationAsync` (or `PUT admin/agents/{id}/consultations/{subjectType}`)
with `NhAssistantDataConsultationRequest`: a description, optional instructions, who may
ask (`minimumRole` and an `askerPolicy` listed with `AddAgentPolicy`; without one the agent's
required policy as it is in effect at each call decides, as in code), the routes, the
proposal role and approval policy, the tools (`ToolSelectors`, within the agent's own selectors,
refused otherwise with `toolSelectors: not-allowed`; none offers every tool of the agent), limits
within the bounds of `AllowConsultation` and the ceiling, requests, MCP and the classification of
the answers; at most
`NhAssistantAgentConfigurationLimits.MaxConsultationsPerAgent` per agent. A consultation is
in effect once saved, versioned like a data trigger, audited with
`AdminAgentConsultationDefinitionChanged` and never changes one in code
(`assistant-consultation-in-code`). A new one starts off only when asked to (`StartsOff` of
`NhAssistantDataConsultationRequest`) or when the application's ceiling says so for every new one
(`StartOff()` on `NhAssistantConsultationCeilingBuilder`, reported as
`NhAssistantConsultationCeilingDto.StartsOff`); consultations saved before keep their state. Off
(`NhAssistantDataConsultationDto.Off`), it is saved and checked but not offered: asking agents get none
of its tools until an administrator switches it on with `SetConsultationStateAsync` (`POST
admin/agents/{id}/consultations/{subjectType}/state` with `NhAssistantConsultationStateRequest`,
`state` one of `NhAssistantConsultationStates`, `on` or `off`), without a new version, and a change
keeps whether it is on. The administration's consultation form offers "Start off", and the list marks
one that is off and switches it on and off. It answers only when an asking agent selects its tool:
the asking side stays the asking agent's tool selectors, so prefer an exact
`NhAssistantConsultationTools.ConsultToolId` over `assistant.consult.*`. Its tools live in
the catalog `assistant-consultations-data`, which follows the configuration in effect on
every host within seconds; a call of a tool whose consultation was removed or whose contract
changed fails with `assistant-consult-agent-unavailable`, while proposals it left can still be
decided. An MCP client sees a consultation that asks for MCP only through
`WithNewHeapPlatformAITools`: a stateful MCP server (`Stateless = false`) tells its sessions with
`notifications/tools/list_changed` when consultations come and go, clients of a stateless server
see the change on their next `tools/list`, and a call of a removed consultation from a stale list
is refused by the export with `ai-tool-not-authorized` before the agent is consulted. Data that no
longer fits after a deploy is reported as a problem of kind
`consultation`: out of effect when its agent, subject type, works-on or asker policy no
longer fits, without the routes, requests or MCP exposure that no longer fit, or with limits
capped at the ceiling. A tool selector the agent's own selectors no longer cover drops with
`tools-not-allowed`; when none is left the consultation offers no tools, never every tool of the
agent (`ToolSelectorsInEffect` is then empty). The route switches of `SetConsultationRoutesAsync` apply to
consultations in code and as data alike. Run settings of an agent created in the
administration stay while consultations belong to it. The administration's run configuration
(`NhAssistantAgentRunConfigurationComponent`) shows them in its Consultations section, with a form
that offers only what the ceiling and the agent allow, the agent's own tools as check boxes under
Advanced (none checked offers every tool), the agents that ask each one, its tools and its
problems.

Learn from rejected proposals before letting an agent learn by itself. After a person
rejects a proposal, offer the optional feedback of `PUT approvals/{approvalId}/feedback`:
a category from `NhAssistantProposalFeedbackCategories` and at most
`MaxFeedbackCharacters` of text, never a required step and never a question before the
decision. The categories fall into `NhAssistantProposalFeedbackGroups`; count only the
`wrong` group as a mistake of the agent, because `not-now` and `already-done` say the
proposal was right at the wrong moment. The person who decided the proposal and the
subject's approvers may give feedback on rejected, expired, withdrawn and stale proposals,
one record each that they may change; `POST approvals/feedback` marks feedback for
proposals rejected together as bulk. `NhAssistantProposalDto` returns only the caller's own
`feedback` and `canGiveFeedback`. The next run on the same subject starts with the thread's
last `MaxRejectionsInContext` rejections of `RejectionContextWindow` and their feedback
inside its `<agent-continuity>` block, as people's notes rather than instructions, so it
does not propose them again unchanged; consultations never receive them. Administrators
compare rejection rates and categories per tool and agent version with
`GET admin/agents/{id}/feedback/summary`, read the texts with `GET admin/agents/{id}/feedback`
and export JSON Lines for their own analysis with `.../feedback/export`, which is audited.
Forward feedback to the application's analytics with `AddProposalFeedbackSink`; the sink
receives the text, the business audit sink only the category
(`AgentProposalFeedbackGiven`). Feedback is deleted with the subject's threads.

See what is routine from the numbers before anything runs without approval. Each summary row
carries `DecisionTime` (`NhAssistantDecisionTimeDto`): the median and the 90th percentile of the
time from a proposal to a person's approval or rejection, in whole seconds and interpolated as
`percentile_cont` does. Expired, withdrawn and invalidated proposals do not count, nor decisions
of agents or of the platform. The numbers are a bounded load with provider-neutral LINQ, the same
on SQL Server and PostgreSQL: at most the newest 1,000 decisions per row, and `Sampled` says
when there were more. A decision time runs from `AssistantApproval.ProposedAt` to `DecidedAt`,
both on the application's clock; `CreatedAt` stays on the system clock, which the proposal guards
compare with the subject's own changes, and counts only for a proposal made before 30.1, which has
no `ProposedAt`. `GET admin/proposal-kinds` (`NhAssistantProposalKindsDto`) is the administration's view
per kind of action over all agents: per tool the counts, `ApprovalRate`, `RejectionRate`,
`DecisionTime`, `LastRejectedAt` and the name the proposal cards show (from the newest
proposal's presentation in the caller's culture, the tool id without one), and per agent a
`NhAssistantRoutineCandidateDto` with `AgentId`, `ToolId`, the numbers, `Candidate` and the
`UnmetThresholds` (`NhAssistantRoutineCandidateReasons`). A kind is a candidate for running
without approval for an agent when the period meets every threshold of
`NhAssistantRoutineCandidateOptions` (`NewHeap:AI:Assistant:RoutineCandidates` or
`ConfigureRoutineCandidates`): at least `MinimumDecisions` (50), at least `MinimumApprovalRate`
(98%) approved, no rejection within `QuietPeriod` (7 days) before the period's end and at most
`MaximumStaleOrFailedAfterApproval` (none) approved proposals that closed as stale when they ran
or failed. Keep the defaults in production; lower `MinimumDecisions` only for a development
database. A candidate is a suggestion only: nothing about deciding changes, and the view is behind
the admin policy like the rest of the administration. Filter it with `agentId` and `toolId`; the
period defaults to 30 days and spans at most 366.

Let an agent run a routine kind of action without approval only with both keys, and try it in
shadow first (FB82, SPM-391). This is the one exception to "grants never become data": a trust
decision that an administrator makes as data, so keep it narrow. The tool's key is in code,
`AllowWithoutApproval` on `NhAiToolAttribute` (see `nh-ai-protected-actions` for what it must weigh
and which contracts may carry it): set it only on a reversible change of the application's own data
of low risk. The administrator's key is a switch per agent and tool, `INhAssistantWithoutApprovalSwitches`
or `GET admin/agents/{id}/without-approval` (the agent's tools that carry the code key, with the
switch in effect, its `version`, `contractChanged` and `applies`), `PUT
admin/agents/{id}/tools/{toolId}/without-approval` `{ mode, expectedVersion, reason }` and `GET
.../without-approval/versions`, behind the admin policy (`403 assistant-forbidden` otherwise). A
switch goes from `off` to `shadow`, and only from `shadow` to `live`
(`assistant-without-approval-shadow-first`); it goes back to shadow or off at any time. A tool
without the code key, a tool outside the agent's selectors and an agent without work of its own (a
chat-only agent, a shadow variant or an agent without runs) answer `409
assistant-without-approval-not-allowed`, a stale `expectedVersion` `409 assistant-version-conflict`,
and the same mode again changes nothing. Every change is the next version of
`AssistantAgentToolSwitch`, with who switched, when on the application's clock, the reason (at most
500 characters) and the tool's contract hash, and is audited as `AdminAgentToolWithoutApprovalChanged`
(mode and `WithoutApprovalVersion`, never the reason). A switch applies only to the contract it was
made for: once the tool's contract changes it reads as `off` with `contractChanged` and goes through
shadow again. Every call reads the switch from the database, so switching off asks again at the next
call on every host. A switch applies only to a call of the agent's own run in its live thread: never in
a person's chat or a person's own turn in the thread, a request turn, a consultation (which only
proposes), a rule turn unless the agent opts in (see below), a run in a shadow thread, a call for another
object than the run's own, a tool the application executes (`ExecuteInApplication`) unless its declaration opts in;
stopping the agent, the kill switch included, still
cancels its runs. Before it lifts the approval, the call must fit every rule its proposal
would meet: the application's approval policy selector must not refuse it, no open or recently rejected
proposal for the same objects may stand in its way, and every guard of the tool at the proposal,
decision and execution stages must find it needed and fitting; otherwise it becomes the proposal it
was, which reports why. In shadow the proposal waits for people as every other one, records the switch's
version (`AssistantApproval.WithoutApprovalVersion`) and is audited as
`AgentProposalWouldRunWithoutApproval` next to its `ApprovalRequested`, so the numbers of the kind show
how people decided such proposals; people deciding the proposal do not see the mark. Live, the governed
invoker runs the call without a proposal with every other rule intact (the tool's authorization, the
agent's grants and rights, capabilities, budgets, concurrency, idempotency and the verifier); the call's
row records `WithoutApprovalVersion`, and the audit records `AgentToolRanWithoutApproval` with the
version and the outcome next to `ToolInvoked`. Watch the candidates of the view per kind of action
before you put a kind live; the administration offers the switch on the agent's Rollout and next to the
numbers, where a kind that is no candidate names the thresholds it misses before it goes live.

Let only a person who could approve the kind of action put its switch above off (AO-19, SPM-409): a switch is a
standing approval, so nobody hands one out that they could not give once. A change that leaves the switch in
`shadow` or `live` (from off to shadow, from shadow to live, and a new daily maximum of a live switch), except one that
lowers it from live to shadow, is refused with `403 assistant-without-approval-not-approver` unless the person passes
the tool's approve policies (`ApprovalPolicy`, otherwise its authorization policies) and is not shut out by an
approval policy of the agent's runs (the agent's policy for the tool, each skill's, each trigger's, else
`trigger-default`): a policy whose approvers are all authorization policies (`NhAiApprovers.Policy`) needs one the
person passes, while a subject role and the initiator can only be decided at a proposal and never refuse here. Both
are evaluated without a subject, first as the administration's own policies are (a division policy reads the division
the person works in now), otherwise in one of the divisions `INhDivisionDirectory` lists; the approval policy selector
is not asked. Switching off and lowering to shadow stay open to everyone, the platform's own fallback is exempt, and
switches that are live already stay until their next change. The endpoint checks the person of the request, the
agent builder the person it acts for (also one the platform cannot rebuild, who is refused), and an actor the
platform knows as no person is application code that decides for itself, as for `UseAgentRightsPolicy`; development
data that seeds a switch in a person's name needs a person who passes outside a request, in one of the listed
divisions for a division policy. Grant the people
who put switches live the rights of the tools they switch, or ask someone who holds them; the administration says so
in the change form and explains the refusal.

Say once for the whole application what running without approval may do (AO-1, SPM-411), and bound it (AO-5).
`ConfigureWithoutApproval(options => ...)` sets the ceiling in code: `Mode` (`NhAssistantWithoutApprovalSetting`) is
`Off` (every switch reads as off and nothing is marked), `ShadowOnly` (a live switch reads as shadow) or `Allowed`, the
default, so an application without the call changes nothing. `MaxRunsPerDay` is the most runs without approval per
agent and tool per day on the application's clock (UTC date); a call beyond it becomes the proposal it would have
been, marked `daily-maximum` (`AssistantApproval.WithoutApprovalMark`, `NhAssistantWithoutApprovalMarks`) and audited
as `AgentToolWithoutApprovalHeld` with `assistant-without-approval-daily-maximum`. `FallbackAfterFailures` and
`FallbackPeriod` (7 days without one) return a live switch to shadow by itself once the runs its live version let
through ended failed, stale or uncertain that often within the period: a new version by `assistant-system` with the
reason code `repeated-failures` (`NhAssistantWithoutApprovalReasons`), audited as `AgentToolWithoutApprovalFellBack`
and told through the agent notification channels (`NhAssistantAgentNotificationKind.WithoutApprovalFellBack`, by
default to the administrator who put it live). The configuration `NewHeap:AI:Assistant:WithoutApproval` (`Mode`,
`MaxRunsPerDay`, `FallbackAfterFailures`, `FallbackPeriod`) can only make each value stricter per installation and is
read for every call, as the switches are; a value set in code outside its range stops the host. Turn the maximum and
the fallback on: they are off by default only so an upgrade changes nothing. The switches stay stored, so raising the
setting again restores them. `GET admin/agents/{id}/without-approval` returns the setting in effect
(`NhAssistantWithoutApprovalSettingDto`) and per tool the mode in effect next to the mode it was set to (`setMode`),
the administrator's `maxRunsPerDay`, the `maxRunsPerDayInEffect`, `runsToday` and the `reasonCode` of a version the
platform set; `PUT` refuses a mode beyond the setting with `409 assistant-without-approval-setting`, also for the agent
builder, and takes `maxRunsPerDay`, lower than the application's (`400 maxRunsPerDay not-allowed` above it), 0 to
remove it and left out to keep it. Every run without approval is a row of `AssistantWithoutApprovalRun`, numbered per
agent, tool and day so the maximum holds across hosts, with its source (`model`, `rule-script`, `rule`), the switch's
version and its outcome (`NhAssistantWithoutApprovalOutcomes`: `succeeded`, `failed`, `stale`, `uncertain`, `refused`
before the tool ran, which never counts, or `pending`). `INhAssistantWithoutApprovalReport` reads them across agents:
per agent, tool and day the runs and outcomes, the newest runs with the switch version that let each run, the switches
that are not off with their daily maximum in effect, and the switches that fell back and why.

Feed the application's own data into the setting through a source, not through the options (AO-24, SPM-437). An
application whose administrators pause running alone in the application itself, for example during an audit or an
incident, implements `INhAssistantWithoutApprovalModeSource` and registers it with
`AddWithoutApprovalModeSource<TSource>()` (scoped, so it may read the application's database; several may be added).
`ReadAsync` answers the highest `NhAssistantWithoutApprovalSetting` the data allows now, or `null` when it lowers
nothing; it is read for every call, every change of a switch and every view of the administration, so keep it cheap
and cache the value, clearing the cache when it changes. A source only lowers the mode: the mode in effect is the
strictest of code, configuration and every source, an undefined value counts as `Off`, and a source that throws counts
as `Off` for that call and is logged as an error, so a setting that cannot be read never lets more run alone. The daily
maximum keeps its data layer in each switch and the fallback stays with code and configuration. Where the setting is
reported the platform names the layer that lowered it: `setting.loweredBy` of `GET admin/agents/{id}/without-approval`
and of the report (`NhAssistantWithoutApprovalSettingDto.LoweredBy`: `code`, `configuration`
(`NhAssistantWithoutApprovalLayers`) or the source's `Name`, the layer above naming it when they agree), the field error
`loweredBy` of `409 assistant-without-approval-setting`, and one log line per change of the setting in effect on a
host. A source's `Name` is dash-case, at most 64 characters, unique and neither `code` nor `configuration`, or the host
does not start. Replace a post-configure of `NhAssistantOptions.WithoutApproval` fed by a change token or a poller
with a source: it names itself to the administrator, and code and configuration stay a ceiling it cannot raise. The
administration shows the layer next to the setting on an agent's Rollout and in "Ran on its own"; the mock API takes
`withoutApproval.setting.loweredBy` (`configuration` by default below `allowed`).

Watch what ran on its own across agents before you widen anything (AO-12, SPM-413). `GET admin/without-approval/report`
serves `INhAssistantWithoutApprovalReport` behind the administration policy: `from` and `to` (days as `yyyy-MM-dd` on
the application's clock, the last 30 days up to today by default, at most 366 days), `agentId`, `toolId` and `maxRuns`
(1 to 1,000, 200 by default, with `runsTruncated` when the period had more). A refused filter answers
`400 assistant-run-filter-invalid` with the refused fields (`from`, `agentId`, `toolId`, `maxRuns`), as the runs view
does; an unknown agent or tool lists nothing. The administration shows it as the section "Ran on its own" of
`nh-assistant-admin` (`without-approval` of `NhAssistantAdminTab`, `NhAssistantAdminWithoutApprovalReportComponent`,
`NhAssistantAdminApiService.getWithoutApprovalReport`): the setting in effect, per kind of action and agent the runs
with their outcomes and the busiest day against the daily maximum, the switches that are not off, the switches that
fell back to shadow with their reason and time, and the newest runs with the switch version that let each run, its
source and outcome. A run opens as in the runs view and its conversation in the assistant panel; `openSwitch` opens a
switch on its agent's Rollout, which the page reports through `locationChange`. A host that switches over
`NhAssistantAdminTab` exhaustively handles `without-approval`. The mock API answers a fixed example, or the scenario's
`admin.withoutApproval.report`.

Read the history of the switches from the report instead of keeping an outbox of switch changes (AO-30, SPM-413).
The report's `Changes` (`NhAssistantWithoutApprovalSwitchChangeDto`) list every version a switch got within the period,
newest first and at most 500 (`NhAssistantWithoutApprovalReportQuery.MaxChanges`, with `ChangesTruncated` when there were
more), read from the switches' append-only versions with no table of their own: `Kind`
(`NhAssistantWithoutApprovalChangeKinds`: `went-live`, `raised-to-shadow` from off, `lowered` by a person or the
application, `fell-back` when the platform wrote it with a `ReasonCode` such as `repeated-failures`, and `changed` when
the mode stayed and only the daily maximum, the contract or the rule scripts changed), `FromMode` (`off` before the first
version, also read from a version before the period) and `ToMode`, `ChangedBy` (`assistant-system` for the platform) and
`ChangedAt` on the application's clock, the `Reason` given with it and its `MaxRunsPerDay` next to
`PreviousMaxRunsPerDay`. The filters of the report narrow it to an agent, a tool and the period. "Ran on its own" shows it as
"Changes of the switches", each opening its switch on the agent's Rollout; the mock API's example carries a history
(`NhAssistantMockWithoutApprovalReport.changes`). Assert the history on both providers when you test the report.

See what starts the agents when across agents (AO-12, SPM-419). `GET admin/schedule` serves `INhAssistantScheduleReport`
behind the administration policy: every trigger in effect of every agent, in code and defined as data, read through the
registration's snapshot that every fire reads, so a source the report does not know is listed by its name. Each trigger
(`NhAssistantScheduleTriggerDto`) has its agent, skill, `source` and `origin` (`code` or `data`), whether its runs work
in shadow now with the reason (`NhAssistantScheduleShadowReasons`: `candidate`, `trigger`, `agent`, `skill`), the
candidate version of a data trigger marked with its version, `blockedBy` when something keeps it from firing now
(`NhAssistantScheduleBlocks`: agent work off or the assistant disabled on the host, the agent off in code, stopped,
paused or off, its skill stopped, paused or off), for an event trigger the event (a trigger in code by the name its
event type is registered under with `AddTriggerEvent`, else the type's name), for a schedule its cron, time zone,
subject set and `nextTick`, the next minute after the application's clock in the schedule's time zone as Hangfire
computes it with the cron parser it carries, for a webhook its address `triggers/{id}`, and `lastRun`, the newest run
it started for its own agent (a candidate: of its own version) with its status, time, outcome, subject and the run and
conversation to open it with. The report says whether this host runs the schedules (`runsSchedules`; the hosts whose
Hangfire servers run them tick at the next tick), whether agents work on it and how many data triggers are out of
effect. Schedules come first by their next tick, then events, webhooks and other sources by agent and id; filters
`agentId`, `source`, `mode` (`live` or `shadow`) and `maxTriggers` (1 to 1,000, 200 by default) with the `total` that
matches; a refused filter answers `400 assistant-run-filter-invalid` with the refused fields. The administration shows
it as the section "Schedule" of `nh-assistant-admin` (`schedule` of `NhAssistantAdminTab`,
`NhAssistantAdminScheduleComponent`, `NhAssistantAdminApiService.getSchedule`): schedules by their next tick, events
grouped by their event, webhooks with their address and any other source by its name; a last run opens as in the runs
view and `openTrigger` opens a trigger on its agent's Build. A host that switches over `NhAssistantAdminTab`
exhaustively handles `schedule`. The mock API answers a fixed example, or the scenario's `admin.schedule`.

Let a rule run a routine write alone only where the agent opts in (AO-2, SPM-409). A rule script's writes use the
switches when its ceiling says so (`UseRuleScriptsAsData(scripts => scripts.ForAgent(id, agent =>
agent.AllowWithoutApproval()))`, or `ForAgentsCreatedInAdministration`), a code rule's proposals when the agent's
registration says so (`AllowRulesWithoutApproval()`): only for an agent that executes, in its live thread. The write
must still be opted in, counts toward the writes per run and passes every guard; a live switch then runs it, and a code
rule's `ProposeAsync` returns `NhAssistantProposeOutcome.Ran` with the tool's `Result` (and its `Code` when it failed).
A rule script's `propose()` always proposes. The switch remembers the agent's live rule scripts when it is set
(`AssistantAgentToolSwitch.RuleScriptsHash`): once another version goes live, a live switch reads as shadow with
`scriptChanged` until an administrator puts it live again. A dry run of the live version reports such a write as
`would-run-without-approval`; shadow runs and dry runs stay without effects. The code rules of an agent created in the
administration keep proposing.

Let a live switch approve a tool the application executes (AO-3, SPM-410) only when its declaration allows it:
`ExecuteInApplication(toolId, reportWithin, options => options.AllowWithoutApproval())`, next to the tool's own key.
After every check its proposal would meet, the call is recorded as a proposal approved by the switch (status approved,
decided by `assistant-system`, marked `approved`, audited as `AgentProposalApprovedWithoutApproval`, the tool result
`assistant-proposal-approved-without-approval`) and executed as after a person's approval: the hand-off carries
`NhAssistantProposalHandOff.WithoutApproval` (`NhAssistantWithoutApprovalEvidence`: the switch's version, who set it and
when, the tool's contract hash, the source and a rule script's hash), which the application records instead of an
approver. The report closes the proposal as always, an uncertain outcome still waits for an approver, and such
proposals count in no approval number. A switch's decisions name what a person's decision names (AO-21): the audit
events `AgentProposalApprovedWithoutApproval`, `AgentToolWithoutApprovalHeld`, `AgentProposalWouldRunWithoutApproval`
and `AgentToolRanWithoutApproval` carry `SubjectType`, `SubjectId` and `RunId` as `ApprovalApproved` does,
`AgentToolWithoutApprovalFellBack` the run whose outcome tipped the fallback with its object, and an asker's decision
or expiry of a consultation's proposal the consulted agent's object; record decisions as events without looking the
object up. Without the declaration's key a switch never applies to the tool
(`applies: false`). The administration's Rollout shows the setting and its bounds, a switch the setting keeps lower, one
a new rule script or repeated failures put back in shadow, today's runs against the daily maximum and the daily maximum
with the switch; the mock API of `@newheap/platform-ai-chat/testing` takes `admin.withoutApproval`.

Close proposals that people overtook. A proposal can wait for days while a person does the
work by hand. Register an `INhAiProposalGuard` for the tools it knows with
`AddProposalGuard<TGuard>(toolSelectors)`; several guards may apply to one tool and the first
stale result wins. `GetKeysAsync` names the application objects a proposal changes
(`NhAiProposalKey`, such as `("project-task", id)`), which the platform indexes with the
thread's scope key when the proposal is made. `CheckAsync` returns
`NhAiPreconditionResult.Satisfied` or, when the proposal no longer fits, `AlreadyDone`,
`NotApplicable` or `Stale` (changed) with a reason code and an explanation callback, which the
platform renders in every supported UI culture with that culture current, for example "Already
completed by Henk on 14 October". Guards run without a person in their own service scope; keep
them read-only and fast. A guard that throws never closes a proposal. Guards run at every stage
by default (`NhAiProposalGuardStages`): when the application revalidates, before an approval in
either decision endpoint, also for a person's own chat proposal, and right before execution next
to `RequireUnchangedSubject`. Limit an expensive guard to `Decision | Execution`, knowing it then
never closes an open proposal by itself.

Keep work that is already done from being proposed at all. Add `NhAiProposalGuardStages.Proposal`
to a guard's stages (`AddProposalGuard<TGuard>(selectors, NhAiProposalGuardStages.All |
NhAiProposalGuardStages.Proposal)`; `All` leaves it out): its `CheckAsync` then also runs when a
rule (`NhAssistantRuleContext.ProposeAsync`) or the model proposes, before anything is recorded.
A stale result records no proposal, no approval and no `ApprovalRequested` audit event. Rules get
`NhAssistantProposeOutcome.NotNeeded` with the guard's reason code as `Code`, the kind of its result
as `NotNeededKind` (`NhAiStaleKind.AlreadyDone`, `NotApplicable` or `Changed`), its explanation in
the run's culture as `Explanation` and in every supported UI culture as `Explanations` (culture name
to text, the same texts a stale proposal stores), so `Done(culture => ...)` can say in each reader's
language why nothing was proposed; the model gets `assistant-proposal-not-needed` with `reason`,
`kind` and `explanation` as its tool result, and the tool call reads `not-executed`. A guard that
throws at proposal time lets the proposal be recorded; the decision and the execution check again.

Know the call that proposes. At the proposal stage, and for the keys of the new proposal, the
`NhAiProposalGuardContext` also names the call that proposes: `Invocation` (its `NhAiInvocationContext`
with the actor, scope, tenant and run), `ConversationId`, `TurnId` and `Channel`, the application's
channel of `INhAssistantConversationTurns` such as `messaging-chat`. A guard can then refuse before an
approval card is shown, for example a change that a channel's chat may not propose, with a stale result
whose reason and explanation the model reads (SPM-349 keeps the messaging app from proposing to archive
a project). At revalidation, decision and execution no call proposes and they are `null`, as they are
for a proposal an asker leaves for the subject's approvers, so register such a guard for
`NhAiProposalGuardStages.Proposal` alone and never authorize or refuse at the later stages on them.
They take no part in the proposal hash or the approval evidence, and the guard still runs without a
signed-in person: the tool's policies keep authorizing the call.

Ground a value the model proposes in what a tool returned. At the proposal stage, or inside a tool,
`INhAssistantTurnToolResults.FindAsync(value)` searches the results of the turn's successful calls,
also those before a question the turn waited for, and returns which calls hold the value. It compares
and gives the guard no result text, so results with mail or customer data stay where they are. The
assistant's own functions and scripts are no source, because a model wrote what they return, and a
failed call is none either. Each `NhAssistantToolResultMatch` names its `ToolId` and `InArguments`: a
lookup that returns what it was asked confirms a value exists, a search that repeats its query proves
nothing, so decide per tool. Treat `Complete` being false as "not seen", not as "not there", and let
the proposal through when the search fails or cannot tell: a check that refuses the good cases is worse
than none (SPM-349). Outside a turn it fails with `assistant-tool-results-no-turn`, and a consultation,
which records no calls, with `assistant-tool-results-not-recorded`.

Know the policy a proposal waits under. At revalidation, decision and execution the context names the
approval policy as the proposal recorded it: `PolicyId`, also one an approval policy selector chose, and
`Mode` (`NhAiApprovalMode`), the mode the proposal got, which the route may set apart from the policy's.
They are `null` when a call proposes and for the keys of a new proposal, because the policy is chosen after
the guards ran, and `PolicyId` is `null` for a person's own chat, which has no approval policy. A guard can
then check whether what decided a selector's choice still holds while the proposal waits: SPM-379 closes a
review that waits without four eyes as `not-applicable` once a second approver joined the project. Register
such a guard for `Revalidation | Decision`, and leave out `Execution` when an approved proposal should
execute as approved. Read them from the context instead of the assistant's tables.

Revalidate after the change committed. Call `INhAssistantProposalRevalidation`
`RevalidateSubjectAsync(subject)` or `RevalidateKeysAsync(keys, scopeKey)` from the outbox
consumer or after the commit (without a scope key it uses `global`), or declare it with
`AddProposalRevalidation<TEvent>` and its `Subject`, `Keys` and `ScopeKey`:
`INhAssistantAgentTriggers.PublishAsync` then checks whether an agent has an open proposal about
the event's subject or objects and only then queues the revalidation as a background operation,
which runs once the publisher's transaction committed; an event without open proposals costs one
indexed query. Call the explicit form from a consumer that runs after the commit anyway, to skip
the background operation altogether. Revalidation covers the
open proposals of agent runs and consultations; a person's own chat proposal is checked when
they approve it, and repeating a revalidation changes nothing. A proposal that no longer fits
closes as `stale` with `staleKind` (`NhAssistantStaleKinds`), its reason code in
`executionResultCode` and `staleExplanation` in the reader's language; its tool call reads
`not-executed`, `AgentWorkChanged` reaches the subject's members, the business audit sink
receives `AgentProposalInvalidated` with the kind, reason code and stage
(`NhAssistantInvalidationStages`) but no explanation, and a run that waits for the inline
proposal continues with "not executed". Approving such a proposal is refused with
`409 assistant-proposal-stale`; a failing guard refuses it with
`503 assistant-proposal-check-failed` and keeps it open. The feedback report counts proposals
that closed before a decision as `invalidated` per kind and reason, never as rejected, and the
next run's continuity lists the already-done and no-longer-applicable ones in
`<invalidated-proposals>`. The agent inbox and the subject suggestions keep a proposal that
closes while it is shown as a closed card with its reason until it is dismissed.
A guard may name who overtook a proposal with `NhAiPreconditionResult.ByActorId`; proposals then
carry `staleByActorId` and `staleByDisplayName`, and every proposal carries the objects its
guards named as `objects` (`NhAssistantProposalObjectDto`), so clients group proposals by object
without parsing `targets`. A guard that only names keys and returns `Satisfied` is enough.

Let a proposal whose object is gone close on its own. When the subject's access resolver describes
the subject as unknown (`DescribeAsync` returns `null`), nobody has a role on it and nobody could
decide its proposals. The platform then closes them as `stale` with `not-applicable` and
`assistant-proposal-subject-gone`: on any decision, which answers `409 assistant-proposal-stale`
for whoever may see the proposal, on `RevalidateSubjectAsync` and `RevalidateKeysAsync` whatever
the guards say, and in the run maintenance, which looks once per
`NhAssistantLimits.GoneSubjectCheckInterval` (an hour by default, `TimeSpan.Zero` at every pass)
and reads at most `MaxGoneSubjectChecksPerPass` proposals per pass. So return `null` from
`DescribeAsync` only for a subject that does not exist, whoever asks, and throw when you cannot
tell: a resolver that throws keeps the proposals open and is logged without content. Subjects of
a type without a resolver and the platform's own subjects are never treated as gone. The
application's own deletion should still forget the subject (`INhAiSubjectRetention`); code
that removes records without it, such as an import, calls `RevalidateSubjectAsync` for each removed
subject to close its proposals at once instead of within the hour. Do not write a job that reads the
assistant's tables to find such proposals: `INhAssistantOpenProposals.ListAsync` lists the open
proposals of agent runs and consultations without their content, filtered by subject type, subject
and scope key, in pages of at most 200 in the order they were made, with an opaque continuation
token; it checks no person, so the application decides who may learn about them (SPM-282).

Withdraw as an administrator only as a last resort. When nobody can decide a proposal, such as when
its project's only approver left, an administrator of the assistant (its admin policy) withdraws it
with `POST admin/approvals/{approvalId}/withdrawal` and a reason of 1 to 500 characters, or from the
application's code with `INhAssistantProposalWithdrawal.WithdrawAsync`. No subject role or approval
policy is asked, the administrator's tenant bounds what they reach, and only a pending proposal of
an agent run or consultation is withdrawn, once. It becomes `withdrawn` with
`assistant-proposal-withdrawn-by-administrator`, the administrator and the reason; a run that waits
for it inline continues without it, the asker of a consultation is told, and the audit records
`AdminProposalWithdrawn` without the reason. Prefer a decision or revalidation whenever one works:
a proposal whose object is gone needs no administrator.

Keep agents from repeating themselves. Before a proposal of an agent run or a consultation is
recorded, the platform compares it with the same agent's proposals under the thread's scope key.
An identical proposal (the same tool and canonical arguments) that still waits or executes is
not recorded again; the model receives an "already proposed" result
(`assistant-proposal-already-open`) instead. A proposal for the same objects, the keys its guards
name, with other arguments replaces the pending one by default: the older one closes as
`withdrawn` with `assistant-proposal-superseded` and `supersededByApprovalId`, a run that waits
for it inline continues, and an approved or executing proposal is never replaced. Choose
`Duplicates(NhAiDuplicateProposals.Skip)` on the approval policy to keep the older proposal or
`Allow` to record both. People's rejections hold for the policy's `RejectionCooldown`, seven days
by default and at most `MaxRejectionCooldown`: the same proposal, or one for the same objects, is
refused as `assistant-proposal-recently-rejected` within it. Duplicates are audited as
`AgentProposalDeduplicated` and replacements as `AgentProposalSuperseded`; neither counts,
notifies or shows as a new proposal. A person's own proposals in a chat turn are never compared.
A shadow proposal never waits for a decision, so it counts as open for exactly its proposal
lifetime: an identical one (the same tool and canonical arguments) of the agent in its shadow
threads of the scope is not recorded again and the model or the rules receive `AlreadyOpen`, as
live would, with the `AgentProposalDeduplicated` audit event (SPM-324). Shadow proposals also store
the objects their guards name, as live ones do, so after the identity rule the policy's rule for a
newer proposal for the same objects applies among the agent's shadow proposals in its shadow threads
of the scope that are still within their lifetime (SPM-339): `Skip` reports the newer one as
`AlreadyOpen`, `Supersede` records it and closes the older one as `shadow-superseded`
(`NhAssistantApprovalStatuses.ShadowSuperseded`) with `supersededByApprovalId` and the
`AgentProposalSuperseded` audit event, and `Allow` keeps both. The rejection cooldown does not
apply, because nobody rejects a shadow proposal. Shadow proposals, `shadow-superseded` ones included
(`NhAssistantApprovalStatuses.IsShadow`), stay out of revalidation by subject or object, inboxes,
`INhAssistantProposalCounts`, feedback and notifications. The evaluation of a shadow variant counts
every proposal once, in the run that made it: a replaced shadow proposal pairs with the live proposal
that a newer one replaced too, as `withdrawn`, so it compares what the live agent would really propose.

Run an agent by fixed rules when its decisions follow from data. Implement
`INhAssistantAgentRuleHandler` and register it with `UseRuleHandler<THandler>()` on
`ConfigureAgent`: event, schedule, webhook, manual, request and follow-up runs then call the
handler instead of the model, spend no tokens and read `kind: "rule"` (`NhAssistantRunKinds`).
The handler reads the application's own data and evaluates the subject as it is now, because
runs keep no typed event, a coalesced run receives several inputs and retries repeat them; a
trigger may store a small `Payload(...)` per input (at most the payload of the limits in effect,
`NhAssistantLimitOptions.MaxInputPayloadCharacters`, 4,000 characters of JSON by default; a longer
one rejects the trigger with `assistant-trigger-payload-too-large` in its receipt)
that the handler reads with `GetPayload<T>()`. It proposes with
`NhAssistantRuleContext.ProposeAsync(toolId, arguments, rationale)` through the same governed flow
as a model's tool call: the agent's selectors and grants, its approval policy (always deferred for
rules), presenters, guards, deduplication, audit and live updates. Only tools that need approval
can be proposed and nothing executes before people decide; a tool the agent may not use, or one
whose arguments do not fit, is `Refused`. Every effect of a rule turn is a proposal, so the rules
of an agent with `Propose`, `Simulate` or `Execute` autonomy propose with its tools that change
state, also while the turn offers or withholds compositions and the script tool; the rules of an
`Observe` or `Explain` agent are refused. A rule turn uses exactly the tools it selects and never
the agent's selectors in their place. The rationale is rendered in every supported culture;
approvers read it as `rationale` on the proposal and its approval part, and it ends the rule's
message in the thread. Finish with `NhAssistantRuleResult.Done(culture => summary)` so people read the
run's result in their own language (`Done(summary)` writes it in the run's culture only), or hand an unclear case
over with `HandOver(reason)`: the same run continues with the model, which reads in its briefing the
reason, what became of each proposal the rules asked for and the recent decisions they saw, and reads
`rule-then-model`. `UseModel()` on a trigger sends its runs to the
model. A person's message in the thread and a consultation always reach the model, so keep a model
profile and instructions that answer questions about the rules' proposals from the thread.

Keep the application's own data about agents, such as the cost center their work is booked on, as
agent metadata instead of a table of the application keyed by agent id. Register each entry once with
`AddAgentMetadata<T>(name, entry => entry.MaxBytes(...).Validate(...).IndexBy(...).Editable())`: `T` is
the value's JSON shape (camelCase), the size limit counts the bytes of its JSON (4,096 by default, at
most `NhAssistantAgentMetadataLimits.MaxBytes`), and a validator reports stable dash-case codes per
field through `NhAssistantAgentMetadataErrors`, never the value itself. An agent in code sets its value
in `ConfigureAgent` with `Metadata(name, value)`; startup checks it exactly as a save checks data, so a
value that a save would refuse fails startup. Administrators change the entry of an agent in code only
when it is `Editable()`: their value is an override with a version of its own, and removing it lets the
value in code apply again. An agent created at runtime gets values with its definition (`metadata` of
`POST` and `PUT admin/agents`, `NhAssistantAgentRequest.Metadata` of `CreateAgentAsync`) or per entry
with `PUT admin/agents/{id}/metadata/{name}` and `INhAssistantAgentConfiguration.SaveMetadataAsync`,
always with the expected version: each change is the agent's next version. Values are stored per agent
and name in `AssistantAgentMetadata` (the AgentMetadata migrations) and removed with the agent. Read them
with `INhAssistantAgentMetadata`: `GetAgentAsync` returns the agent with the values in effect (typed
with `NhAssistantAgentWithMetadata.Get<T>`), and `ListAgentsAsync(name, value)` finds the agents whose
searchable value (`IndexBy`) matches, trimmed and without regard to case on both providers. NewHeap
never interprets metadata and it never grants an agent or a person anything: authorize what the
application does with it in the application. The audit records `AdminAgentMetadataChanged` with the
entry's name and the version only.

Declare several searchable values with `IndexByEach(value => value.Codes)` when one agent belongs to
several of them, such as the departments it works for, instead of joining them into one `IndexBy`
string. An entry declares `IndexBy` or `IndexByEach`, never both. Each value is trimmed, in lowercase
and stored once, at most `NhAssistantAgentMetadataLimits.MaxIndexValuesPerEntry` (50) of at most 256
characters (`value: too-long` otherwise, a failed startup for a value in code), in
`AssistantAgentMetadataIndexValue` (the MetadataIndexValues migrations), written in the same save as the
value and removed with it. `ListAgentsAsync(name, value)` matches any of them, stored or in code;
`NhAssistantAgentMetadataValue.IndexValues` and `NhAssistantAgentMetadataEntryDto.IndexedByEach` show
them. Values stored before the entry declared `IndexByEach`, or before its selector changed, get their
values when the process first reads the agents, each guarded by its version; the main `IndexBy` column
still changes only on the next save. SPM-313.

Change the definitions of agents from code with `INhAssistantAgentDefinitions` (`UpdateAsync(agentId,
request, expectedVersion, actorId)`, `ResetAsync`, `DeleteAsync`), never by writing the agent tables or
calling the administration's endpoints from the application. It applies the administration's checks,
also that `RequiredPolicy` is a registered policy, its versions, package locks and audit, to agents
created at runtime and to overrides of agents in code; `NhAssistantAgentDefinitionRequest` replaces the
six fields of the definition and keeps every optional field, also the MCP assignments, unless it names
them. Read agents as they are in effect with `INhAssistantAgentDirectory` (`GetAsync`, `ListAsync` with
`NhAssistantAgentDirectoryFilter`): `NhAssistantAgentInEffectDto` holds the source, the name and
description in effect (keys for an agent in code), the instructions resolved from an asset or the
asset's problem, tool selectors, autonomy, profile, run state with `INhAssistantAgentControl`'s state,
shadow and `ShadowOf`, and the metadata in effect. A read and a change at its `Version` refuse a change by
someone else in the meantime. Both are server APIs that authorize nothing and the directory returns
instructions in full: call them for an administrator or process the application authorized. SPM-329.

Raise the limits of agent work at one place when an application processes lists or larger payloads
(AO-6, SPM-408). `ConfigureLimits(limits => ...)` on the assistant builder sets the ceiling of
`NhAssistantLimitOptions`: the steps of one composition or script call (`MaxToolSteps`, 64 up to 256),
the length of a script (`MaxScriptLength`, 10,000 up to 40,000), the writes of one rule script run
(`MaxRuleScriptWritesPerRun`, 16 up to 64), the subjects of a dry run (`MaxDryRunSubjects`, 20 up to
100), the shadow runs kept per version (`MaxShadowRunsKept`, 20 up to 200), the payload of a trigger
or hand-off for rules (`MaxInputPayloadCharacters`, 4,000 up to 32,000), the stored arguments and
results of a tool call (`MaxStoredJsonCharacters`, 65,536 up to 262,144) and the result of a run
(`MaxRunResultCharacters`, 20,000 up to 100,000). Today's values are the defaults (the `Default…`
constants, and the former constants such as `NhAssistantLimits.MaxInputPayloadCharacters` keep them);
the `HardMax…` constants are what the platform enforces. A value set in code below today's value or
above its hard maximum stops the host at startup with a message that names the limit, and so does a
longer script whose stored arguments would not hold it when every character is escaped: raise
`MaxStoredJsonCharacters` to at least six times `MaxScriptLength` and 13 along. The host also stops
when what code declares elsewhere does not fit: a composition with more steps, a rule script ceiling
with more writes per run (`MaxWritesPerRun`) or script limits of `NewHeap.Platform.AI.Scripting`
above the ceiling. Configuration (`NewHeap:AI:Assistant:Limits`, `NhAssistantOptions.Limits`) chooses
within the ceiling per installation: a configured value counts from today's value up to the value
code set, a value outside that range as its nearest bound, and without `ConfigureLimits`
configuration raises nothing. The limits are read for every piece of work they bound, so a reloaded
configuration applies to the next one; a lowered limit cuts a request, a composition or a ceiling to
it instead of failing. The columns that hold such values (`AssistantRuleScriptVersion.Script`,
`AssistantQueuedInput.PayloadJson`, `AssistantRun.Result`) are as wide as the hard maxima since the
`WorkLimits` migrations, so a later change needs no migration. The administration reads the limits in
effect as `NhAssistantLimitsInEffectDto` in the run catalog (`Limits`) and in every rule script. Raise
only what an application needs: every raised limit costs storage, and a longer script or result costs
the model and the people who review it.

Today's value is the floor of every limit (AO-14, SPM-408): running and stored work was validated
against it, so no layer goes below it. A configured value below the floor counts as the floor, a value
above the ceiling of code as the ceiling, and a script length the stored arguments cannot hold as the
length they hold; the host logs each such key once as a warning when it starts, with the configured
value and the value in effect, and goes on. A reloaded configuration is not checked again. The limits in
effect carry their floor (`NhAssistantLimitsInEffectDto.Floor`, `NhAssistantLimitFloorDto`), and the rule
script section says when a limit it names is raised above it: a script, payload or result beyond the
floor may not work on an installation that did not raise it, such as one an agent package goes to. A
payload is application data, so its size is an expected outcome, not an error: `PublishAsync` rejects a
trigger whose `Payload` is longer as JSON than `MaxInputPayloadCharacters` with
`assistant-trigger-payload-too-large` in its receipt, before anything is queued, audits and logs it as a
warning and fires the event's other triggers; a rule's `HandOffAsync` refuses such a payload with
`assistant-handoff-payload-too-large`. Read the receipt and split the work, or raise the limit.

For a small installation that wants less load, keep the limits of agent work at today's values and
bound the work where it is chosen instead: the script limits of `NewHeap.Platform.AI.Scripting`
(`NhAiScriptLimits`: `Timeout`, `MaxStatements`, `MaxMemoryBytes`, `MaxToolCalls` and `MaxResultBytes`,
with `ConfigureDefaults`, per agent with `ConfigureAgent` or for rule scripts with `ConfigureRuleScripts`,
which may go below their defaults), the agent's `Budget` (tool calls and tokens per day, concurrent runs
and runs per subject per day), fewer or less frequent schedules and triggers, and for running without
approval the daily maximum and the fallback to shadow after failures (`ConfigureWithoutApproval` and
`NewHeap:AI:Assistant:WithoutApproval`, AO-5). These bound how often and how long agents work; the limits
of agent work bound only how large one piece of work may be.

## Avoid
- Polling `FindRunAsync` in a loop to learn that a step of the application's flow ended, a trigger event per
  step of a flow, or reading a typed outcome out of a run's Markdown result; start the step with an
  `NhAssistantAgentStart`, give its skill a result schema and continue in an `INhAssistantAgentRunEndedHandler`
  whose filter names the agents and trigger kinds it handles, that returns for an end it handled before and
  checks what it acts on (AO-11, SPM-418).
- Asking a model for a typed result only in the text of its answer, or retrying a whole run after a result that
  did not fit; the model gives it with `submit_result`, which names the place so it corrects the result in the
  same turn, and a step that still fails carries `ResultProblem` for the flow (AO-16, SPM-418).
- An application tool exported as `submit_result`: in a run turn of a skill with a result schema the platform
  offers its own tool of that name.
- A flow engine in the platform: the order of steps, people and waiting stay with the application.
- An approval policy selector that writes, calls a remote service without a deadline or chooses a weaker
  policy when the approver directory answers `Complete: false`; return `null` and keep the policy code
  resolved when the answer is not certain.
- Exposing `INhAssistantApproverDirectory` through an endpoint of its own; it lists people, so an
  application shows only what its own authorization allows.
- Declaring an `INhAssistantApproverCandidates` list complete while people outside it may pass one of the
  query's `PolicyNames` at the subject, or naming people of another tenant; answer
  `NhAssistantApproverCandidateList.Unknown` for a policy whose people the application cannot list.
- Starting a run with rules only to obtain a proposal for a person, or writing approvals yourself; record it
  with `INhAssistantProposals.ProposeForAsync`, which checks the person's own rights and keeps four eyes.
- Passing an actor id to `ProposeForAsync` that the application did not authenticate, or presentations
  built from text the person typed without bounds; the approvers read them as the application's own.
- Deciding rights, routes or approvals from agent metadata in NewHeap hooks; metadata is the
  application's data and never widens what an agent may do.
- Putting secrets, prompts or people's data in agent metadata, or validator codes that repeat the value;
  the administration shows it and export may carry it.
- Registering one metadata name in two compositions; register each entry once, next to the agent that
  needs it, and let other agents get values for it.

- An event `When` that compares the event with one agent: it applies to every trigger on the event.
  Register a named filter with `Filter(...)` and select it on the data trigger.
- Skipping every change an agent made, whatever the subject: its change on one subject may rightly
  start it on another. Compare both the actor and the subject with the filter context.
- A cause scope of the application's own around its executor (an `AsyncLocal` the application sets to know
  that a change comes from an agent's approved proposal); read `NhAssistantExecutionContext.Current` and let
  `NhAssistantTriggerFilterContext.Cause` carry the agent into the filters (AO-23, SPM-410).
- Waiting for a proposal in the application's flow by its own timer or by reading the assistant's tables; read
  `INhAssistantProposalStatus.GetAsync` by the approval id and react to `expired` (AO-20, SPM-418).
- Leaving the step of a cancelled flow to run; withdraw it with `WithdrawStepAsync` and ignore the end of the
  step the flow withdrew (AO-22, SPM-418).
- Reading the database or calling services in a trigger filter: it runs for every published event.
- Deciding with `INhAssistantProposalDecisionService` for a person the channel did not authenticate,
  such as an actor id or address read from the reply itself: the service believes the person it is
  given. Bind the reply to the person with a token the application issued to them, and rebuild their
  principal as their own sign-in would.
- Deduplicating channel deliveries in the application before deciding, or deciding again after a
  timeout to be sure: pass the delivery as the idempotency key and let a repeat return the earlier
  decision.
- Stopping an agent by editing its definition or sending `isEnabled`; pause or stop it with
  `INhAssistantAgentControl` or `POST admin/agents/{id}/state`.
- Stopping an agent for an import or a migration that should lose no events; pause it.
- Setting `NewHeap:AI:Assistant:Enabled` to `false`, or stopping every agent, to keep agents from
  working on a host while people should keep chatting and the administration should serve; set
  `NewHeap:AI:Assistant:AgentWork` to `false` instead, and expect events meanwhile to be refused rather
  than to wait.
- Letting a skill read confidential data while its model calls stay `Internal`: any profile that
  permits `Internal` then takes them. Classify the skill or agent with `DataClassification(...)`.
- Pausing an agent for weeks: every event of the period waits and runs at the resume. Switch it off
  instead, so switching it on replays nothing.
- `Enabled(false)` for an agent that administrators should switch on after a deploy: it reads
  `configured-off` until the next deploy. Use `StartsOff()`.
- Deploying to put an agent or a skill live after an evaluation in shadow, or to replace its
  technical account; change it at runtime with `INhAssistantAgentControl`.
- Registering a skill or trigger in code that administrators are meant to change; register its
  building blocks and let them define it as data. Putting a data skill or trigger live without
  reading its shadow runs first, or putting a real change of a live skill or trigger live without
  evaluating it as a candidate (`Apply` `shadow`); changing a live trigger's filters in place to see
  what they would do.
- Creating an agent at runtime that should be evaluated before it acts live and putting it in shadow
  in a later request: use `StartsInShadow`, so no event reaches it live in between. Letting a new
  consultation be offered before it was reviewed when the application wants that: save it with
  `StartsOff` or set `StartOff()` on the ceiling.
- Letting an administration agent answer to a technical account with more rights than its work
  needs, or to itself when it must use tools: it then has no rights at all.
- Changing the text of a published version of a text asset: every load refuses it as `asset-changed`.
  Publish a new version and save it as the skill's or agent's next version.
- A text asset source that answers a missing asset by throwing: return `null`, so the problem says
  `asset-missing` instead of an unavailable source.
- A technical account with more rights than the agent needs: it lends them to gateway reads.
- Letting the model read a subject's basic facts through tool calls in every run; brief it.
- A tool whose input names an object without `[NhAiSubject]` when runs for the whole application or for
  another object propose it: the proposal then waits in the run's own thread and is authorized in the
  run's scope instead of the object's.
- Trusting the model, or a rule, to choose where a proposal waits; declare the subject and let the
  platform check the object.
- Splitting one role into several agents with their own threads only to give its tasks separate
  tools, models or budgets; declare skills. Use separate agents for separate roles.
- Model triage for events a trigger or rule can route.
- Putting judgements, instructions or data that not every reader of the thread may see in a
  briefing.

- Granting a tool to an agent without `AllowAgentGrant` on the tool, or adding
  `AllowAgentGrant` to tools that do not need it.
- Tying a tool's capability to a policy only people pass to keep agents or technical accounts away
  from it, or using capabilities to decide who may use the assistant; leave `Agent` out of the tool's
  `Exposure`, and use the assistant's `AccessPolicy` and the MCP policy.
- Filtering refused tool calls on `ai-tool-authorization-denied` alone: a refusal carries its own
  code, such as `ai-tool-capability-denied`, `ai-tool-agent-not-granted` or `ai-tool-effect-denied`.
- Running an agent under a person's identity so that its actions look like that
  person's actions.
- Letting the agent decide or execute its own proposals, or approving them on a
  client-supplied hash instead of the server's proposal.
- Deriving who may decide a thread's proposal in the client from the subject role alone;
  four-eyes and the tool's approve policy are part of `thread.decisions`.
- Authorizing thread access from the member snapshot instead of the resolver.
- Keeping a person's subject-joined participant rows after their role ended instead of calling
  `INhAiSubjectAccess.RefreshAsync` when the people on the subject change.
- Publishing triggers inside a transaction on a DbContext that does not hold the
  background operations, or inside an ambient `TransactionScope`, which the
  background operations do not support; the platform cannot defer such a trigger.
- Reading the run or thread from the receipt of a trigger published inside a
  transaction; it reads `deferred` until the commit. Keep its `InputId` or the event's dedupe key and
  find the run with `INhAssistantAgentRunLookup` after the commit.
- Finding the run of an event through `AssistantRun.TriggerEventKey` alone: a run that coalesced
  several events records the first event's key only.
- Reading a run's status, summary or result from the assistant's tables; read them with
  `INhAssistantAgentRunLookup.FindRunAsync`, and never render its result as HTML.
- Deciding at revalidation, decision or execution on `NhAiProposalGuardContext.Invocation`,
  `ConversationId`, `TurnId` or `Channel`: only the proposal stage names the call that proposes, and
  the later stages read them as `null`. Register a guard that needs them for the proposal stage alone.
- Reading `PolicyId` and `Mode` of a proposal from the assistant's tables in a guard or an executor; the
  guard context (at revalidation, decision and execution) and the hand-off carry them. Deciding on them at
  the proposal stage, where they are `null`.
- Comparing whole `NhAiProposalGuardContext` or `NhAssistantExecutionReportReceipt` records, for example
  in a cache key or a test: their init-only properties take part in record equality. Compare the
  members you mean.
- Writing a guard without object keys for a tool whose arguments change on every run, such as a due
  date of today, when its agent is evaluated in shadow: without keys every changed argument is a new
  shadow proposal and the evaluation counts more than the live agent would propose.
- Removing the assistant's schedule registrations by their internal types on a host that must not run
  the schedules, or leaving `RunSchedules` true on a host without a Hangfire server or with other
  agents, whose data schedule sync removes the jobs it does not know; set `RunSchedules` to `false`.
- Placing agent runs on a queue of their own without a reservation when other work can fill the global
  limit, or reserving slots without a queue limit when agent work must leave room for other work.
- Treating `execution-unknown` as failed and executing a non-idempotent tool
  again automatically.
- Waiting for an asynchronous system inside a tool's function, or polling it from an agent run, instead of
  declaring the tool with `ExecuteInApplication` and reporting through
  `INhAssistantProposalExecutionReports` when the system answers.
- Trusting an object id in a tool call's or a hand-off's arguments because the tool's policy passed:
  the policy authorized the active division or the subject, never the id. Load the object within the
  authorized division in the tool's function, and bind it to the approver again in an executor.
- Starting the work of a hand-off twice for one approval id, reporting without the hand-off's
  `TenantId`, putting free text or people's data into a report's code, or putting into its summary what
  the model must follow; the summary is information, the code goes to the audit.
- Cancelling an agent run's background operation to stop the run instead of `POST runs/{id}/cancel`.
- Accepting unsigned webhook calls, sharing one secret between triggers, or passing
  free text from a webhook body to the agent as instructions.
- Copying the secret of a webhook trigger defined as data into a package, a log, a ticket or a trigger's
  message, or keeping it in a screen after it was shown once; rotate it instead of asking for it again.
- Letting a package import overwrite a subject set the host composed itself, or copying the objects a set lists
  into a package instead of its definition.
- Reading a subject set as data with a person's, an administrator's or the platform's rights, or listing the
  objects of a schedule in code by a query that skips the gateway's rights, instead of the agent's own
  delegated gateway read; or declaring a gateway source whose resource lists objects the agent's technical
  account may read but must not work on.
- Picking notification recipients from the run's background-operation owner instead
  of the subject's members.
- Keeping secrets, personal data that outlives the subject or instructions for later
  runs in the working memory or in artifacts.
- Asking approvers to decide on the tool input alone, or on the model's own description
  of the change, which may differ from what the proposal executes.
- Showing results of agent-granted reads to everyone who can see the thread, or
  leaving a deleted subject's agent threads behind.
- Letting a consulted agent use its own grants, execute changes or update its memory, or
  writing the asking person's question and the answer into the consulted agent's thread.
- Offering a consulted agent every tool it has when the consultation concerns one kind of object,
  or narrowing them with a second agent or a skill instead of `Tools(...)` on the consultation.
- Posting a requested run's answer into the asking chat yourself from a notification channel or a
  hand-built lookup instead of `AnswerRequests(NhAssistantRequestAnswerRoute.AskingConversation)`, or
  passing that answer on as a trusted message; generating a consult tool, with its own limits and
  proposal routes, for an agent that should only take requests instead of `RequestsOnly()`.
- Rebuilding a person's principal outside their request to execute a consultation's proposal in
  an application that cannot do so safely, instead of `AskerDecides()` or
  `AtSubject(NhAssistantConsultationRights.Agent)`; letting the asker approve a proposal that runs
  with the agent's rights, or giving that route to an agent that answers to a person.
- Building agent-to-agent calls by hand (for example a tool that calls
  `INhAssistantAgentTriggers` and waits, or an event published only to start another agent)
  instead of `AllowConsultation` or `AcceptHandOffs`, or raising `MaxConsultationDepth` or
  `MaxHandOffDepth` without a reason.
- Accepting hand-offs from every agent, letting a source wait inside its run for the target, or
  passing a target's results to the source beyond its summary.
- Opening every agent created in the administration to every agent in `UseHandOffsAsData` when the
  application means a few connections, or expecting a stored hand-off to keep working with fewer
  sources or a lower limit after a deploy narrowed the ceiling: it goes out of effect.
- Expecting a data shadow variant to go live: its mode never changes; promote it onto its live agent
  with `PromoteShadowVariantAsync`, which copies its definition and removes it, or create the live agent
  separately.
- Importing a package onto the live agent again, unlinking and deleting its variant by hand, to put a
  package version evaluated as a shadow variant live: promote it with `AsPackageVersion`, which does
  all of it in one transaction.
- Hiding an agent that only chats with an empty `WorksOn` statement, `StartsOff` or a narrow
  `RunPolicy`: say `ChatOnly()`, which startup checks, and keep run settings off it.
- Changing agents through the agent tables or the administration's HTTP endpoints from the application,
  or reading `NhAssistantAdminAgentDto` to show an agent: use `INhAssistantAgentDefinitions` and
  `INhAssistantAgentDirectory`, and send the version read with the change.
- Joining several codes into one `IndexBy` value to search an agent by any of them: declare
  `IndexByEach`.
- Importing agents with a series of saves, or writing a package with a technical account, secrets or
  MCP servers in it; import the package once with `INhAssistantAgentPackages` and name the account per
  agent in the import options.
- Locking whole parts to keep one field, or expecting a lock to stop an administrator for good: lock the
  fields that must stay, and know that an administrator may unlink a part.
- Exporting agents only to compare them with a package, which audits an export, or reading the
  installed version from the links, which an unlink removes: use `ReadAsync` and `GetPackageAsync`, or
  over HTTP `POST admin/agent-packages/read` and `GET admin/agent-packages/{packageId}`.
- Saving the skills and agents that name a text asset live automatically when the application publishes
  a new version, or saving a candidate per skill by hand: propose it with
  `INhAssistantInstructionAssetUsage.ProposeCandidatesAsync`, which respects package locks and keeps
  the newest candidate, and let an administrator compare and promote each candidate and save each listed
  agent. Do not order or lock publication jobs to keep an older version from replacing a newer
  candidate, and do not treat `newer-proposed` as a failure: the store already keeps the newer one,
  unless the application replaced `INhAssistantAgentConfiguration`, which then receives the saves and
  needs its proposals run one at a time.
- Unlinking and relinking the live agent's parts by hand after a promotion as the package's version, or
  copying them into the variant only to keep them linked: promote with
  `UncarriedParts = NhAssistantUncarriedParts.Relink`.
- Reading a package leniently or dropping what a host does not know; read it with
  `NhAssistantAgentPackageFormat.Read` and fix a refused package at its source.
- Naming an existing agent of no package in `Relink` so an import takes it over: name it in `Join`, which says
  that it joins the package; `Relink` is for parts an administrator unlinked.
- Stripping an installation's own metadata, such as its queue or mailbox, from an export by hand, or letting an
  import take another installation's value of it: register the entry with `HostOwn()`.
- Copying the platform's part hashing or its reading of a refusal's code into the application: use
  `NhAssistantAgentPackageFormat.HashesOf` and `NhAssistantResults.CodeOf`, which follow every part kind and
  code the platform adds.
- Registering an agent's triggers twice to evaluate a variant; use `ShadowOf`. Promoting a variant
  on percentages of a few runs, or reading a replay as the past: it ran against today's state.
- Requiring a reason before a person may reject a proposal, or counting `not-now` and
  `already-done` feedback as the agent's mistakes.
- Feeding one subject's feedback text into runs on other subjects or scope keys, or
  changing an agent's instructions automatically from feedback without a person's review.
- Writing feedback text to logs or business audit sinks; it is a person's words about a
  subject.
- Presenting a proposal in only one language in a multilingual application, or building
  presentation text from the request culture of whoever happened to start the run.
- Polling agent-run endpoints for changes instead of reloading on `AgentWorkChanged`, or
  putting content in a live update. A run a person started by hand reports its start and end
  to that person too; poll it only as a fallback for a missing hub connection.
- Resolvers whose `ResolveAsync` or `ListMembersAsync` depend on the current HTTP request; live
  updates and notifications call them from background operations.
- Calling the thread lookup once per agent or the subject work once per list row; use the
  subject work for one subject and the summary for lists.
- Starting a run just to open the conversation about a subject; use `threads/open`.
- Revalidating inside the domain transaction with `INhAssistantProposalRevalidation`, where
  guards in their own scope read uncommitted or locked rows, or revalidating on reads instead of
  after changes.
- Guards that change data, call slow external systems on every revalidation, or report stale
  when their own check failed.
- Writing feedback in the name of the system for proposals that closed as stale, or counting
  them as rejections.
- Proposal keys without the scope key in an application whose ids repeat across tenants or
  divisions.
- Driving deterministic decisions through a scripted chat client or a model prompt; register a
  rule handler.
- Changing data from a rule handler through the application's services instead of proposing it,
  or deciding from the run's message text instead of the subject's current state or a payload.
- Choosing `Allow` or a zero cooldown so that rules propose again; fix the rule or let people
  decide the open proposal.
- Reading a whole thread's proposals to refresh the one a live update names, or polling proposals
  by id instead of reading them when `AgentWorkChanged` names them.
- Searching subjects in the client or returning every subject from `INhAiSubjectSearch`; search the
  person's own subjects server-side within the limit, and leave access to `ResolveAsync`.
- Naming subject types in the client's own texts, or registering an application type that starts
  with `nh-`; name the type with `Named` where it is registered.
- Leaving an agent that works on a few object types without `WorksOn`, or checking in a tool or
  page whether an agent may work on a type; declare it and let the platform refuse other starts.
- `Subject(e => new NhAiSubjectRef("project", ...))` on a trigger whose type is fixed; use
  `Subject("project", e => ...)` so startup checks it.
- A placeholder object such as an "application" subject type, or a subject set that yields one fixed
  subject, for work on the whole application; leave the subjects out and declare
  `WorksOnApplication()`.
- `PerDivision()` in an application that does not list its divisions, or a division directory that
  lists divisions the division access does not know.
- Leaving the read policy of the whole application at an access policy that needs an active division;
  nobody would read it app-wide.
- Relying on the approve policy of the whole application to let people run its agents by hand; give
  the agent a `RunPolicy` (by default the administration policy decides).
- A path of your own that creates a run for a person, such as a restart, a waiting message or a
  request, without the rule of `POST threads/start`; call `INhAssistantAgentTriggers.StartAsync` only
  after checking that the person may start the agent.
- Showing a run's result from `NhAssistantLatestRunDto.Result`, `NhAssistantRunHistoryDto.Result` or
  `NhAssistantRunResultDto.Result` as HTML; it is model output and may carry MCP tool output.
- Writing a rule handler's result once with `NhAssistantRuleResult.Done(summary)` in an application
  with more languages; people would read it in the culture the run worked in. Use
  `Done(culture => ...)` with the application's localized texts.
- Listing runs for people straight from the database, or reading a run's answer from its summary; use
  `GET runs` and `GET runs/{id}`, which decide per object and per view policy who sees a run.
- Counting runs for usage or billing by querying the assistant's tables or by parsing `ResultCode`; read
  `TriggerKind`, `Shadow`, `SkillVersion`, `ModelCallCount`, `RunStatus` and `RunFailureCode` of
  `AgentRunEnded` in a business audit sink.
- Granting the read policy of the whole application to people who should not see one agent's work
  there; the agent's thread of the whole application also needs its view policy, so give the agent a
  `ViewPolicy` (by default its required policy decides).
- Building a dashboard page of agents with own queries for their latest results; register a group with
  `AddAgentGroup`, put the agents in it in code or in the administration and show it with
  `nh-assistant-agent-board`, which follows the view policies and records the visits.
- Registering one group id with different names in two compositions; register the same group, for
  example through one shared helper.
- Grouping or naming inbox proposals by calling a subject resolver per proposal, or sorting a page of
  the inbox on the client; name the parent in `DescribeAsync` and ask the server for `grouped=true`.
- Fetching every page of the inbox to count proposals per kind of action, agent or object; ask
  `GET approvals/inbox/summary`, which counts with the same filter in grouped queries, and filter the
  inbox with `toolId`, `expiresBefore` and `sort` instead of on the client.
- Presenting the summary's counts as what a person may decide; they count what is listed, and four-eyes,
  the approver rules and the tool's approve policy still refuse per proposal when it is decided.
- Deciding a filter by fetching its pages and sending their ids in chunks; a closed page leaves half a
  decision, nothing binds it to what the person saw, and a proposal that arrived meanwhile gets decided.
  Ask for `POST approvals/bulk-decisions/overview`, show what it names, and decide its token.
- Deciding several proposals by id without their `ExpectedProposalHashes`; the person then decides a
  version they did not see.
- Leaving a tool whose effect cannot be undone, such as a message to an external party, open to bulk
  decisions; declare `RequireIndividualDecision` on it.
- Selecting or deciding the proposals of a group on pages the approver has not seen; a group's total
  may span pages, and only the proposals shown may be selected.
- Registering a group id that starts with `nh-`; the platform reserves those ids.
- Storing the whole application's work under the host's tenant, or giving every person no tenant, to
  let one customer's people see it; call `UseSingleTenant` with the tenant that
  `UseAuthenticatedClaimsForSingleTenant` projects.
- Passing `null` as `NhAssistantDecidingPerson.TenantId` for a person who has a tenant: the person's
  digest counts zero, their decisions and subject work read as unknown, and a channel may decide
  whole-application work the person may not take part in; pass the tenant the context resolver gives
  the person, and treat the `NhAssistantTenancy` warning in the log as this mistake.
- Relying on the subject access resolver for the tenant boundary, or calling `INhAssistantSubjectWork`
  without the person's tenant in a host with several tenants; the resolver gets no tenant, so pass
  the person with `NhAssistantDecidingPerson` and let the platform compare tenants.
- Forgetting a deleted subject without its scope key in an application whose ids repeat across
  tenants or divisions, which deletes another tenant's threads with the same id.
- Putting a kind of action live without trying it in shadow and reading how people decided it, switching
  a tool live for every agent at once, or letting application code switch tools on its own; the switch
  is an administrator's trust decision and keeps its versions and audit.
- Raising every limit of agent work to its hard maximum by default, raising `MaxScriptLength` without
  `MaxStoredJsonCharacters`, or expecting configuration to raise a limit beyond what `ConfigureLimits`
  set; configuration only chooses within the ceiling of code.
- Configuring a limit of agent work below today's value to lower the load of a small installation, or
  ignoring the startup warning that it counts as today's value; bound the work with the agents' script
  limits, budgets, schedules and the daily maximum and fallback of running without approval (AO-14).
- Catching an exception around `PublishAsync` for a payload that is too large, or building a payload
  from an unbounded list without reading the receipt; a trigger over the limit is rejected with
  `assistant-trigger-payload-too-large` and the publisher splits the work or raises the limit.

## Verification

For the limits of agent work (AO-6), assert that a value set in code outside its range and a script that
would not fit the stored arguments stop the host with the limit's name, that configuration counts within
the ceiling of code and as its nearest bound outside it, and on both providers that a host with raised
limits keeps a rule script, a payload and a run result of the hard maximum
(`AssistantLimitOptionsTests`, `AssistantLimitTests`, SPM-408). For the floor (AO-14), assert that a value
configured below today's value, above the ceiling or cut by the stored arguments is logged with its key
and the value in effect, that the limits in effect carry their floor, that a published event whose
payload is over the limit answers a rejected receipt with `assistant-trigger-payload-too-large` and an
audit while its other triggers fire, and that a hand-off with such a payload is refused with
`assistant-handoff-payload-too-large` (`AssistantLimitOptionsTests`, `AssistantAgentRuleRunTests`,
`AssistantAgentHandOffTests`, SPM-408).

For running a kind of action without approval, on both providers, assert that a tool without the code
key, a tool outside the agent's tools, an agent without work of its own and a live switch from off are
refused, that a person without the admin policy gets `403`, that in shadow the run still proposes and
records the switch's version on the proposal and in the audit, that live the run executes without a
proposal and audits `AgentToolRanWithoutApproval`, that switching off proposes again at the next call,
that a person's chat and a shadow run still ask, that a switch of another contract reads as off and
that the kill switch still stops the agent (`AssistantWithoutApprovalTests`, SPM-391). For the view "Ran on
its own", assert that `GET admin/without-approval/report` answers `403` without the admin policy, answers what
`INhAssistantWithoutApprovalReport` answers for the same query, narrows to an agent, a tool, a period and
`maxRuns`, and refuses every invalid filter at once with `400 assistant-run-filter-invalid`
(`AssistantWithoutApprovalReportEndpointTests`, SPM-413). For the view "Schedule", assert on both providers
with a test clock that `GET admin/schedule` answers `403` without the admin policy, answers what
`INhAssistantScheduleReport` answers, lists code and data triggers with their next tick in their time zone, a data
trigger in shadow and a candidate with the last run of its own version, a stopped and a paused agent and agent work
off as `blockedBy`, narrows to an agent, a source and a mode within `maxTriggers` with the total, lists nothing for a
source nothing uses and refuses every invalid filter at once (`AssistantScheduleReportEndpointTests`, SPM-419).

For subject access, remove a member after they opened the thread and assert on both providers
that the refresh removes their subject-joined participant row while an invitation stays, and that
no live update, Web Push or in-app notification of the thread reaches them, also before the
refresh; assert that agent notifications leave out a person the principal factory no longer
rebuilds (`AssistantLiveReadRuleTests`, `AssistantNotificationReadRuleTests`,
`AssistantUnresolvedPeopleTests`, SPM-270).

For agent metadata, on both providers, save a value of an agent created at runtime and assert the
agent's next version, a stale `expectedVersion` (`assistant-version-conflict`), the field errors of
the validator (`value.<field>`), `value: too-long` above the size limit and `value: invalid` for a
field the type does not have; override an editable entry of an agent in code and assert its own version
and the value in code next to it, refuse a read-only entry (`assistant-metadata-read-only`), find agents
with `ListAgentsAsync` in another case, delete the agent and assert that its values are gone, assert
`403` for people who do not administer and that the audit carries the entry's name only; assert that
startup refuses a value in code that a save would refuse.

For the inbox overview, on both providers, assert the flat expiry order without `Groups`, the grouped
order (groups by first expiry, a group's own subject first, runs together) with each group's `Count`
and `Total` and its continuation on the pages before and after, that the division and run filters
group what they keep with their own totals, that a proposal records the parent its resolver named when it
was made and keeps it when the parent changes later, that a subject named as its own parent is refused,
that `NewApprovalIds` follows the last visit per person and scope (all before the first visit),
that a visit of a division the caller does not work in answers `404` and stores nothing, that the run
maintenance keeps recent inbox visits, and that `AddAgentGroup` refuses `nh-` ids.

For the inbox by kind of action, on both providers, assert that `toolId` (one or several) and
`expiresBefore` filter the flat and grouped inbox, that `sort=createdAt` and `sort=expiresAt` order it
(grouped by the first proposal of that time), that another sort, an empty kind and more than 20 kinds
answer `400`, and that `GET approvals/inbox/summary` counts per agent, kind of action (named by the
stored presentation, otherwise the tool id), subject type with its distinct subjects and expiry within
24 hours exactly what the inbox lists with the same filter, never another approver's proposal or another
status, and nothing for a person without a role (`AssistantInboxOverviewTests`, SPM-310).

For bulk decisions, on both providers, assert that the overview counts the set per kind of action and
subject type and leaves the proposals of an individual-decision tool out with their count, that the
token decides for nobody else (`404`), that a proposal changed after the overview is stale with
`assistant-proposal-hash-mismatch`, one decided meanwhile stale with `assistant-approval-not-pending`, one
that arrived after it stays pending, that four-eyes and the approver rules still refuse per proposal,
that every decision's audit carries the token as its batch id, that a repeat reports with `Repeated` and
decides nothing, that a claimed set answers `409 assistant-bulk-decision-in-progress` and is taken over
after the lease, that an expired set is refused and removed a day later, that a set holds at most 200 and
says what remains, and that `POST approvals/decisions` checks the hashes sent and refuses an
individual-decision tool (`AssistantBulkDecisionTests`, SPM-310).

For webhook triggers defined as data, on both providers, assert that a signed call starts the agent in
shadow with the body as payload, that a replay, a stale timestamp, a wrong signature, an oversized body, too
many calls per minute, an unknown or removed trigger and one the code no longer allows are refused with their
codes, that the previous secret verifies calls only for the period after a rotation, and that no DTO, audit
event, stored row or package holds the secret.

For subject sets composed in the administration, on both providers, assert that a tick starts the agent on
exactly the objects the set's filters, order and maximum select, never on an object the agent's technical
account may not read through the resource, that an undeclared source, a filter or order field the resource
does not offer and an agent without gateway reads are refused with their codes at save and at a tick, that a
change is the next version, that the preview reads with the administrator's own rights within its bound and
with the count, and that a person without the administration's policy is refused every endpoint. For a
package, assert that an export carries the set its trigger names and no other, that an import creates it, keeps
an equal one, changes one it brought, refuses an unknown source and another definition with their codes and
imports nothing then, and that a locked field holds for every save and the removal of the set.

For webhook deliveries, on both providers, post a signed delivery that starts a run and a second one
that joins it, let the run claim both and end, and assert that delivering either again answers
`deduplicated` with that run and starts none; do the same for two deliveries that waited while the
agent was paused and that the resume run claimed.

For a proposal's status (AO-20), on both providers, read a pending deferred proposal by id and assert its
tool, agent, subject, run, policy and `CanBeDecided`, an unknown id and another tenant's as
`assistant-approval-not-found`, let the policy escalate it and assert `AgentProposalEscalated` with the run and
the object, let a lifetime pass and assert `CanBeDecided` false before the maintenance's pass, and after it
`expired` with `AgentProposalExpired` or `AgentProposalWithdrawnAfterEscalation` (`AssistantPlacedProposalTests`,
SPM-418). For a withdrawn step (AO-22), on both providers, withdraw a queued step and assert `withdrawn`, its run
`cancelled` and signalled and its input dropped, a step that waits while the agent is paused and assert that the
resume starts nothing, a started step and assert `cancelled` in the application's name, and assert
`already-ended`, `not-found` and the audit (`AssistantAgentStepTests`, SPM-418). For the execution context
(AO-23), assert that the executor and a task it starts read the agent, proposal and run and that nothing is
ambient afterwards (`AssistantApplicationExecutionTests`), and that an event published inside the execution or
the agent's tool call carries the cause that skips the agent's own change on the subject only
(`AssistantTriggerEventFilterTests`, SPM-410).

For trigger event filters, publish the agent's own change on the trigger's subject and assert
`ignored` with `filtered` and no audit, publish the same agent's change made on another subject and a
person's change and assert a run each, assert that the filter's `AgentActorId` and `Subject` equal
`NhAiInvocationContext.ActorId` and the ambient scope's subject inside the agent's tool call, assert
that a tool in a run reads the run's id as `AgentRunId` while `RunId` is the turn's, save an
unknown filter and assert `assistant-trigger-filter-not-found`, and store a filter the code no longer
registers and assert `filter-missing` and the problem `unknown-filter`, on both providers.

For a rule about runs, call the tool in a person's chat and assert that it answers although
`ActorKind` is `Agent`, and call it in a run and in a consultation and assert that the rule refuses,
so a rule on the wrong signal cannot pass.

For the trigger event lookup, on both providers, assert that the receipts of a started, a coalesced, a
waiting and a deferred fire name their input, a deferred one before the commit, and a redelivery none;
that `FindByEventAsync` returns a started event's input with its queued run, a coalesced event's input
waiting without a run and then with the run that claimed it, a waiting event's input and after the resume
the run of the resume, a deferred event only once its fire ran and a redelivery's first delivery; that
`FindByInputAsync` returns the same; and that a lookup for another tenant finds nothing, also for the
whole application's work, which the single tenant finds. For `FindRunAsync` assert the facts of a
queued and an ended run, `null` for an unknown run and for another tenant's run, and the whole
application's run for the tenant that takes part. For hosts that do not run schedules, assert that
a host with `RunSchedules` false starts without Hangfire, fires its schedules and adds or removes no
recurring job next to the scheduling host's storage, and that a host with the default registers the jobs
of schedules in code and as data and removes a data schedule's job its snapshot does not know. For the
agent runs' queue, assert that every assistant operation type uses it and that the queue gets its limit.
SPM-326 is the executable reference.

Publish the event twice and assert one run. Assert that the run's background
operation is owned by the agent, that the deferred proposal is visible only to
people with a role on the subject, that the initiator cannot approve under four
eyes, that an approver executes it once through a background operation, and that
an edited subject closes an approved proposal as stale. Read the thread conversation as
the initiator, a second approver and a participant and assert `canDecide` and
`reasonCode` per proposal, `authorKind: "trigger"` on the trigger's message, and no open
decision once the proposal was decided. Fire a burst of events and
assert one pending run, repeat a schedule tick and a webhook delivery and assert no
second run, refuse a forged or stale signature, engage the kill switch and assert
cancelled runs and rejected triggers, and assert that shadow work notifies nobody. Switch
`AgentWork` off at runtime and assert `assistant-agent-work-off` for an event, a schedule tick,
a start, a hand-off, a consultation and an application message, a person's chat that completes,
and an approved proposal that the maintenance job queues only once agent work is on.
Patch the memory with a value outside the schema and assert that nothing changed,
assert that the next run receives the memory, the files and the previous summary,
that a viewer without the tool's policy sees a restricted result, and that deleting
the subject removes its thread. Verify the `nhai` migrations and the
background-operation owner columns on SQL Server and PostgreSQL. Consult an agent as a
participant and assert the answer, the consultation record without content and no new
thread message; consult as someone without a role and as a reader and assert the shared
refusal code and that no tool that changes anything was offered; assert that a
consultation's proposal waits deferred and executes with the asker's rights only, that with
`AskerDecides()` the asker decides it in their own chat and it executes in their request, that with
`AtSubject(NhAssistantConsultationRights.Agent)` the asker cannot approve it and it executes with the
agent's grant, with a principal factory that refuses people and counts calls, that every refusal
reason reaches the model and that the maintenance job expires both kinds, that a
loop or a deeper chain is refused and that consultations count in the agent's daily
usage on both providers. Give a consultation `Tools(...)` and assert that a tool outside it is
neither offered nor executed when the model names it; save a data consultation with a tool outside
the agent's selectors and assert `toolSelectors: not-allowed`, then narrow the agent's selectors and
assert `tools-not-allowed` with no tools offered, on both providers. For `AnswerRequests`, request in a
person's chat, end the run completed and assert one application message there with the answer, the
subject's link and the run's idempotency key, nothing more after a second end or post, nothing for a
person who may no longer open the chat, for a request outside a turn, for a shadow run, for
`UsedRestrictedResults` and for a restricted consultation, and the columns on both providers. For
`RequestsOnly()`, assert that only the request tool is generated in code and as data, that startup
refuses each setting of a consultation's own turn, and that a requests-only save refuses those fields.
Reject a proposal and assert that only its decider and the
subject's approvers may give feedback, that a pending or approved proposal refuses it,
that a second feedback replaces the first, that the next run's continuity lists the
rejection with the feedback on one line, that the report counts statuses, categories and
distinct authors per tool and agent version on both providers, and that forgetting the
subject deletes the feedback. Make a proposal in a headless run in one culture and read it
in each supported culture; close a deferred proposal by rejection and by expiry and assert
that its tool call reads `rejected` and `not-executed`; let an inline proposal expire under
`FailRun` and under `Withdraw`, once with the run's operation waking first and once with the
maintenance job first, and assert the run's status by the policy, one `AgentRunEnded` event
and one live update of the proposal in both orders, on both providers; let a run wait inline, then
cancel its operation as an operator, fail it as `dispatch-stalled` and fail it on its payload schema,
and assert that the maintenance job leaves it alone until the operation has been terminal for
`StaleAttemptTimeout` of real time, then ends it once with its code and class, withdraws its
proposal, frees its thread for the next run that completes, and that further rounds change
nothing, while a run whose operation still waits stays waiting; cancel a waiting run as a
participant and assert that its thread is idle and the next run completes; approve an inline
proposal, cancel its run as a participant and assert that the job leaves the proposal `approved`
until the operation has been terminal for `StaleAttemptTimeout`, then withdraws it once with one
proposal update and no tool call, on both providers; let a model keep failing for an agent with
`Retry(5)` and with `Retry(0)` and assert six and one failed attempts and a run failed as
transient; decide a proposal and assert that
`AgentWorkChanged` reaches the subject's members. Start an agent by hand on a subject without a
member snapshot, as a person no member list names, let the run propose nothing and assert that
`AgentWorkChanged` reaches that person and the subject's members when the run runs and when it
ends, that it no longer reaches the person once their role is gone, and that a shadow thread
started by hand reaches only its own audience and fills no snapshot. Read a subject's work as an
approver, the initiator, a participant and an outsider and assert the decision rights and the refusal;
summarize several subjects in one request and assert the counts per role; open a thread for a
subject without work and assert that no run started. Change an object by hand, revalidate by
subject and by key and assert that only the guarded proposal closes with its kind, reason code
and an explanation in each supported culture, that a second revalidation changes nothing and
another scope is left alone, that approving it is refused with `assistant-proposal-stale`, that
a throwing guard keeps a proposal open, that a waiting inline run continues with not executed,
and that the report counts the invalidation apart from rejections, on both providers. Start a
rule handler from an event and assert that no model was called, that the run reads `rule` with no
tokens, that the proposal waits deferred with its rationale in each supported culture and that the
thread's message reads `rule`; watch the whole application's work on the hub as a person who passes
an agent's view policy and as one who does not and assert who receives its proposals, that renewing
sends nothing twice and that stopping the watch ends them, on both providers; finish a rule run with `Done(culture => ...)` and assert that `GET
runs/{id}`, `GET runs`, `GET admin/agents/{id}/runs`, the agents of the subject and the board read the
result in an English and a Dutch request and a model's answer as written, on both providers; hand a
run over and assert `rule-then-model` and that the model's briefing names what became of each rule
proposal and the rejections the rules saw; assert `NotNeededKind` and `Explanations` per supported
culture for a proposal a proposal-time guard found not needed; assert that such a guard sees the
invocation, conversation, turn and channel of a channel's turn and refuses before the card, that the
decision's guard sees them as `null` and that the stored proposal does not carry the channel
(SPM-349). Propose the same change
twice from rules and from a model and assert one proposal and the deduplication audit; propose for
the same objects with other arguments and assert the replacement, `Skip`, `Allow` and that an
approved proposal stays; reject a proposal and assert that it is refused within the cooldown and
accepted after it; assert that a tool without approval or outside the agent's selectors is refused
and that the kill switch and shadow mode apply to rule runs, on both providers. Publish inside an
application transaction with the background operations in the application's own context and
assert that a rollback leaves no thread, run, input or operation, that a retried commit with the
same dedupe key starts one run with only its input after the commit, that publications of one
transaction coalesce, that publishing after the commit is unchanged, that a retried deferred
operation fires once and that maintenance queues a run again that lost its operation, on both
providers. Read a proposal by
id in every status and assert its fields and the live decision right of an approver, the initiator
under four eyes and a reader; assert 404 without a role, for another tenant and for a hidden agent,
that a lookup returns only visible proposals in request order and refuses more than 100 ids, and
that reading does not join the thread, on both providers. Decide through
`INhAssistantProposalDecisionService` and assert that every refusal of the decision endpoint is the
service's and its facts' (a wrong hash, an expired proposal, a participant, an outsider, the initiator
under four eyes, an agent, a decided proposal, a proposal decided in a conversation and a proposal of
the whole application for an approver without the agent's view policy), that the audit records the
channel and the idempotency key where the endpoint records `web`, that a repeated delivery returns
the earlier decision once without a second execution or audit event, and that another answer
afterwards is refused as not pending, on both providers. Record a proposal for a person with
`INhAssistantProposals.ProposeForAsync` and assert that it waits deferred in the agent's thread at the
subject without a run, with the person as initiator under four eyes, the selector asked with `Source`
`Application`, the prepared presentations per culture, the audit kind `AgentProposalRecordedForPerson`
with the key, a repeat and two racing calls with the same key recording one proposal, a conflict for the key
with other arguments, the refusals (another person's principal, someone outside the subject, a person
without the tool's rights although the agent has a grant, arguments the contract refuses, a read or
unselected tool, an unknown policy, a presentation over the limits) recording nothing, the guards,
duplicates and cooldown, and an approved proposal failing once the person lost the right, on both
providers. Pause an agent and assert that
events wait once per dedupe key, start no run and skip schedule ticks, that a run queued before
the pause ends without claiming its inputs, and that resuming starts one run per thread; stop it
and assert cancelled runs, withdrawn proposals, dropped waiting events, refused triggers and held
executions that the resume queues, consultations included, behind more than a batch of queued
executions; assert that the version is unchanged, that editing and reset keep the state, that a
code-disabled agent reads `configured-off` and refuses to resume, that a stopped agent and a `When`
filter evaluate no further lambda and that the global switch stops triggers, schedules, runs and
execution queuing, on both providers. Switch an agent off and assert that an event, a data trigger,
a schedule tick and a webhook read `ignored` with `agent-off` without running a lambda, waiting or
an audit; that a run that started finishes and its proposal stays decidable and executes while its
follow-up is ignored; that people still chat and start it by hand; that waiting inputs of a pause
end and switching on starts no run; that a skill that is off ignores its triggers with `skill-off`
and that rules and triage do not route to it; that releasing the kill switch leaves an agent that
was off off and its skills in their states, while a paused or stopped agent resumes, and that
`OffBeforeStop` is true only while an agent that was off is stopped; and that
`StartsOff()` applies only at the first start, also after a new host start and a deploy, on both
providers. Assert that a skill's classification, or else its agent's, reaches the model call, also
in a plain chat with the agent, where it moves to the profile's fallback that permits it; that a
profile chain that does not permit it refuses the call with
`assistant-classification-not-permitted` without a retry; that a data skill and an agent created
in the administration store their classification and refuse an unknown one, and are saved with the
warning `classification-not-permitted` when no profile of the chain permits it, on both providers;
and that an agent or skill in code with such a classification is logged at startup. Assert that a
host whose chat, agent, skill or triage profile does not permit the execution region through its
fallbacks does not start, that a data skill and an agent created in the administration with such a
profile are refused with `profile: region-not-permitted`, and that a turn no profile may serve in the
region for its classification fails with `assistant-model-region-denied` without a model call or a
retry, on both providers. Assert that a shadow run proposes an unchanged finding once within the
proposal's lifetime and again after it, and that approving a proposal of a changed object with
`RequireUnchangedSubject` is refused as `assistant-proposal-stale` through the endpoint and the
decision service, also with the application's own precondition, while the decision facts report
`SubjectChanged`. Assert that an agent configured for runs and a skill refuse files with
`assistant-files-not-accepted` until `AcceptsFiles()` or `acceptsFiles` in the administration switches
them on, that a run opens a file for the agent, and that an agent's limit only lowers the
application's, on both providers. SPM-306 runs the sample's document reader end to end: its skill
reads a PDF and a Word document a tool result names, and an upload to the intake reviewer's thread is
refused with `assistant-files-not-accepted`. Assert that an agent created in the administration keeps the profile it chose, uses
the chat profile without one and refuses a profile that the run catalog does not offer, on both
providers. Assert that a headless run, a consultation and a person's
turn in the thread read the briefing once, before the continuity, with markup neutralized; that a
rule run that hands over passes its reason inside it; that a briefing over its bound is cut at a
section boundary with a note and that a throwing or slow provider leaves the turn without one; and
that a run at its ceiling fails with `assistant-run-token-limit`, keeps its proposals and finishes
after a resume, on both providers. Assert that a trigger with a skill runs that skill and records
it, that rules and triage route to a skill with only its tools, instructions and profile, that
triage can end a run with nothing to do, that `use_skill` switches at most twice and that a person's
turn starts without a skill, that a chat offers `use_skill` only with `SkillsInChat`, without triage,
narrows the tools to the skill's, applies the skill's token ceiling and records the skill on the
turn's message, that a chat-only agent keeps its skills and questions in a chat while every start
path refuses it with `assistant-agent-does-not-work-on`, no subject lists it and startup refuses each
run-only setting with it, that a stopped skill refuses its triggers before any lambda while the
other skills work, that a paused skill lets its events wait and resumes one run per thread, that
a skill's budget stops its runs, that a skill's rules hand over to the skill's own model with its
tools, instructions, profile and ceiling, and that a follow-up run continues in the skill of the
run that proposed unless that skill is stopped, on both providers. Assert that a rule and a model
hand a subject to a target that works in its own thread without an initiator under its own
policy, that one run
hands the same subject off once, that a paused target lets the work wait and runs it after the
resume, that every refusal carries its code, that the chain and daily limits hold, and that the
source's follow-up carries the target's summary only for the same subject without restricted reads,
on both providers. Put an agent and a skill in shadow at runtime and assert that a trigger,
a routed run and a run queued before the change work in the shadow thread with shadow proposals,
that waiting events move along on the resume, that `use_skill` in a live thread does not offer the
skill, that members see the live thread and its open proposals but neither the shadow thread nor a
manual start, that a variant cannot change and that `code` follows the code again; replace a
technical account and assert that an unknown account is refused, that new runs and the threads
answer to the new one while earlier runs keep theirs, on both providers. Add a data skill and a data
trigger and assert that both start in shadow, that the trigger's runs work in the shadow thread in
the skill by its named rules until both are live, that saving refuses names code does not register,
tools outside the agent's selectors and skills or triggers in code with field errors and conflicts,
that every change is a version and audited, that a change stored by another host is followed through
the stamp, that data which no longer fits is reported instead of loaded and that a data schedule
starts its skill for every subject of its set, on both providers. Give an administration agent run
settings and assert that its rules propose with its technical account's rights as `Accountable`, that
an unknown account and names code does not register are refused, that an agent that answers to itself
is refused the tool, that its thread follows a change of whom it answers to and that its settings stay
while triggers belong to it; assert that a read with accountable rights is shielded from a viewer
without the tool's policies, on both providers. Give an account and a delegating initiator a tool's
policy without its capability and assert that an agent in code with a grant runs the tool as `Agent`,
that an agent without a grant is not offered it and is refused with `ai-tool-capability-denied`, and
that a principal with both lends its rights as `Accountable` or `Delegated`. Save a data skill and an agent created in the
administration with a reference to the application's text asset on both providers and assert that the
skill's runs and the agent's turns read the asset's text, that a wrong hash, a missing asset and a
reference without a source are refused at save, that a hash that changes later takes the skill out of
effect and keeps the agent from running at the next load, that a failing source keeps a verified text,
that inline instructions are unchanged and that people who do not administer neither list nor read the
assets. Assert that the asset usage lists every skill version and agent that names the asset with the
version and hash it uses, leaves out an agent whose own instructions merely share the asset's id, keeps
naming the old version after a new one is published until it is saved, and refuses an id that is not an
asset id, on both providers. Save a change of a live data skill for shadow and
assert that an event starts the live version's run live and the candidate's run in the shadow thread
with its own version, rules and inputs, that a repeated delivery starts neither again, that the
comparison pairs the two, that promoting makes the candidate live without a second run, and that a
discarded candidate's queued run ends while its versions stay as history, on both providers. Assert that a `ShadowOf`
variant receives every event, tick and webhook of the live agent once, notifies nobody and executes nothing while its own triggers work; that the
evaluation pairs runs of the same event, counts agreed, live-only and variant-only proposals with the
live decisions and holds no message or argument; and that a replay fires the recorded inputs oldest
first, records the runs it replays, stops at the variant's budget and refuses a live agent and a
second replay, on both providers. Assert that a hand-off defined as data is saved only within
`UseHandOffsAsData` and as `AcceptHandOffs` checks code, that a stored one that no longer fits is out of
effect with its problem, that in effect it offers the generated tool and keeps the depth, scope, daily
limit and shadow-to-live rules, and that a data shadow variant receives the live agent's triggers in
shadow, cannot change its mode and is paired by the evaluation, on both providers; people who do not
administer neither read nor change them. Assert that a headless run with retrieved context retrieves once
with its inputs and subject, as the agent with the subject's scopes, on both providers. Assert that
a run with gateway reads records `DelegatedRead`, reads with its starter's rights when a person
started it, shows the result only to the person whose rights it used, also with `ElevatedReads.Deny`,
and that startup fails without an accountable person or an issuer. Search a subject type as a
member, an outsider and an approver and assert that only readable subjects of the caller's tenant
return, once each and within the limit, that a short query, an unknown type and a type without
search answer their codes, and that the catalog and the thread, proposal and work DTOs name the type
in the reader's language and link to the subject, on both providers; assert that startup refuses an
`nh-` type, two resolvers of one type and a configuration without its resolver. Declare what an
agent works on and assert, on both providers, that an event, a schedule tick, a manual start and a
hand-off on another type are refused with `assistant-agent-does-not-work-on` and audited without a
thread, that an agent created in the administration stores its statement, keeps it when an update
omits it, refuses unknown and reserved types, types next to all objects, nothing, per division without
divisions and unlisted policies at their fields, that its runs follow the statement, that a typed data
trigger is refused for an agent that does not work on its type and goes out of effect when the
statement narrows, and that the hints name the types of typed triggers, hand-offs and threads; assert
that startup refuses typed triggers, hand-offs and consultations on types the agent does not work on,
unknown types and unregistered policies, and that the endpoints answer `409` and `canStart: false`.
Tick a schedule without subjects and assert, on both providers, one run in the agent's thread of
`nh-system/global` and a deduplicated repeat in the same minute, one run per listed division in a
thread per division (scope `division:{id}`, its division on the background operation) within
`MaxSubjectsPerTick`, and refused starts of a per-division agent app-wide and of an app-wide agent in a
division; save a data schedule without a subject set for an agent that works on the application and
one that does not (`subjectSet: required`), and assert that narrowing the agent leaves it out of
effect. Assert the roles on the whole application (reader by the read policy, approver by the approve
policy, none without a principal or division access), that the policies are evaluated for the
rebuilt principal against the subject's division, that a system run's invocation context has no
subject scope and only the division in a division, that the run catalog lists `nh-system` with
`IsSystem` and `Divisions`, and that startup lets the platform's own resolver through, refuses an
application `nh-` type, per division without a division directory, a schedule without subjects for an
agent that does not work on the application and unregistered system policies. Over HTTP on both
providers, assert that the run policy decides who runs an agent for the whole application (not the
approve policy, the administration policy without one), that the agent's statement and scope refuse
starts with `409`, that a person without access to a division does not see it, that a reader of an
object may not start, and that `GET subjects/{type}/{id}/agents` lists only agents that work on the
subject and that the caller may use, with the newest run, the first 300 characters of its result and
the open, unexpired proposals. Assert on both providers that a message to a busy agent thread, a
restart and the request tool create no run and no waiting input for an approver of the whole
application who fails the run policy, a person who fails the required policy or a participant of an
agent in shadow, and that someone who may start the agent gets the run. Assert that a run started by
hand that acts for the accountable account
leaves a personal MCP server out while a scheduled run and the accountable person's own start use
that person's connection. Assert that the generator emits a declared subject, keeps the contract hash of tools
without one and refuses invalid declarations. On both providers, run an agent for the whole application
whose rules propose a tool with a declared subject for other objects and assert that each proposal
waits deferred in the agent's thread at its object with the run, the origin, the object's version and
execution scope, that the run's thread keeps the call as placed, that a type the agent does not work on,
a missing object, another tenant, another division for a per-division agent, an account without read
access and the run's limit are refused with their reasons without failing the run, that a call about
the run's own object and a tool without a declared subject stay in the run's thread, that a run in
shadow places shadow proposals in the shadow thread, that duplicates are refused, that the object's
approver (not the run's initiator, not a reader) decides it and that it executes in the object's scope
with the agent's account; assert that the inbox and the thread list it with `PlacedBy`, and that the
proposals of the whole application reach its approvers in the inbox, the subject summary and the
notifications, and that a placement a later check refuses, such as a duplicate, leaves no thread at the
object. On both providers, execute a run whose model answers more than 20,000 characters and assert the
bounded result with `ResultTruncated` next to the small summary, that a rule run keeps its rules'
summary and that a run of two turns keeps both answers; over HTTP assert that `GET runs` shows the runs
of objects the caller reads and of the whole application by the agent's view policy (by default its
required policy), never another object's or shadow work, that `GET runs/{id}` answers `404` for a run
the caller may not see, lists the proposals placed at objects the caller reads and counts the others,
and serves the run's own files, that `GET admin/agents/{id}/runs` lists every run with shadow marked
for administrators only, and that the filters, the paging and `assistant-run-filter-invalid` behave the
same on SQL Server and PostgreSQL. On both providers end runs started by an event, a schedule, a person
and a trigger defined as data, a shadow variant's run, a run in a skill defined as data and a run that
fails after a retry, and assert that each `AgentRunEnded` carries the stored trigger kind, shadow, skill
version, model calls (those of both attempts, 0 for rules), status and failure code, that the model
calls equal the run's usage records, and that runs, runs without a model call and shadow runs per agent
and skill follow from the events alone. Assert that the migrations leave no pending model changes. On both
providers assert that an agent's thread of the whole application, its conversation, proposals, runs and
files answer `404` to a reader of the whole application who does not pass the agent's view policy, also
after an invitation, that such a person neither finds the agent in the subject's work nor starts it,
that an approver without the view policy neither finds its proposals in the inbox or the summary nor
decides them (`404`) while one with it does, and that operation status, notifications and live updates
reach only people who pass it. Assert that a start by hand answers `waiting` for a paused agent and
`409 assistant-trigger-rate-limited` over its daily limit, that an invalid run filter names its
parameter in `errors`, and that board visit retention removes old visits and visits of unregistered
groups. For groups, assert the startup checks
(unknown group, names and descriptions, a group registered twice), that `PUT admin/agents/{id}/groups`
stores only choices that differ from code and that they win over `InGroup`, that `GET boards` and `GET
boards/{group}` show the agents by their view or required policy, that `IsNew` follows the visit per
person and per scope (the whole application and a division), that open proposals count the proposals a
run placed at objects, that an agent that works only on objects counts the proposals and shows the newest
run at the objects the caller reads, without those of an object the caller does not read and on a
division's board only that division's, on SQL Server and PostgreSQL, and that a board of another division or an unknown group answers
`assistant-board-not-found`. For the overview of an agent, assert that `GET admin/tools` names the
type of a tool with `[NhAiSubject]` and `null` for one without and for MCP tools, that a schedule in
code without subjects reports `nh-system` and an untyped trigger `null`, and that an agent in code
reports its accountability, approval policy and rules while an agent created as data reports none.
For `UseSingleTenant`, on both providers assert that a person projected into the tenant finds the whole
application's proposal in the inbox and decides it, through the endpoint and the decision service, sees
the agent on its board, in the run history, its thread and the subject's work, and that the approver runs
it now; that a caller of another tenant and a person without the agent's view policy see nothing; that
without the mode the same people neither see the work nor decide, resolve, start, open or read it by id
(also through the decision service), while an operator without a tenant who passes the policies does;
and that startup refuses another fixed tenant or a tenant claim.
For the tenant of objects, on both providers sign one person in for two tenants with the same actor id
and a role on a project of one of them, and assert that for the other tenant every route by id, every
decision, resolution and feedback, the decision service, the conversation route, the routes about a
subject, the inbox, the counts and the consult and request tools answer as for an unknown thread,
proposal or subject, write no participant row, change no run or proposal and start nothing, while the
project's own tenant keeps working; and that forgetting a subject with its scope key leaves the threads,
runs, proposals and member snapshot of an equal id in another tenant. `AssistantTenantBindingTests` is
the reference.
For a tool the application executes, on both providers assert that an approved proposal is handed over
with its payload, hash, approver and deadline and waits as `awaiting-application` without running the
tool's function, that each outcome closes it with its status and code, that the audit carries the outcome
and code but never the summary, that the summary reaches the thread without the trusted flag, that the
same report again is a duplicate and a late one is refused, that a report of another tenant reads as
unknown, that the deadline makes it `execution-unknown` and `hand-to-application` hands it over again
with a higher attempt, and that a host that declares such a tool without an executor does not start.
For trigger versions, on both providers assert that a change with `apply: shadow` keeps the live
version firing unchanged while the candidate fires into the shadow thread with its own filters, that
an event the live version filters out starts only the candidate and one both select starts both,
that a candidate's run records `TriggerVersion` and `TriggerCandidate` and `AgentRunEnded` carries
the version, that a deferred fire and a data schedule fire the candidate too, that the comparison
counts both versions and their paired events, that promote and discard check the candidate's
version and keep every version as history, also after the trigger is removed, and that the
administration endpoints refuse people who do not administer and stay within the caller's tenant.
Assert that an agent created with `StartsInShadow` and run settings and a trigger in the same request
runs its first event in its shadow thread, and that a consultation saved with `StartsOff` or under a
ceiling with `StartOff()` offers no tool until `SetConsultationStateAsync` switches it on.
For agent packages, on both providers, export agents and import the package on another host to the same
parts and hashes, assert every outcome of the preview, that a refused part refuses the whole package and
stores nothing, also when a write fails inside the transaction, that missing references are refused with
the save validators' codes, that agents of one package refer to each other in a cycle, that the technical
account is required, must be able to sign in and never travels, that `Apply = "shadow"` makes candidates a
promote puts live, that every save path refuses a locked field and the removal or deletion of a locked part
while operations stay free, that an unlinked part stays `kept-local` until `Relink` names it, that an agent
in code takes the overlay, that the format is read strictly, and that the endpoints refuse people who do
not administer. Assert that `GetPackageAsync` returns the imported version, hash and links, shows a part
changed on the host as changed locally and still returns the package after every agent was unlinked,
and that `ReadAsync` equals the parts and hashes of an export of the same agents and writes no audit.
SPM-321 and SPM-331 are the executable references. Over HTTP assert that `POST admin/agent-packages/read`
and `GET admin/agent-packages/{packageId}` answer the same, refuse people who do not administer and audit
nothing (SPM-353). For a package as a folder of files, assert that an exported package goes to files and
back byte for byte, that the same package gives the same files, that a hand-edited file is reported with
its fresh hash, that a ZIP above its bounds or with an entry outside the folder is refused, and that both
endpoints refuse people who do not administer (SPM-420). For a promotion with `UncarriedParts = Relink`, assert that the uncarried parts keep
their locks and the hash of their link, are reported `kept-linked` and are held by the new package version
(SPM-352). For `ProposeCandidatesAsync`, assert a candidate per live skill on an older version, a skill a
package locks reported `locked` while the others are proposed, `already-proposed` on a repeat and that a
refused call saves and audits nothing (SPM-351). On both providers, assert that a newer version replaces
the candidate of an older one, that an older version proposed after a newer one answers `newer-proposed`
and saves and audits nothing, that two proposals at once leave the newer version as the only candidate,
and that an application's replacement of `INhAssistantAgentConfiguration` receives every save of a
proposal.
For proposals on their way, on both providers, assert that `GET approvals/inbox` stays `pending` by
default, that `awaiting-application` lists by report deadline only until the report falls due, flat and
grouped, that `execution-unknown` lists by decision, that another status is `400`, that the initiator of
a run and the whole application's live approvers see exactly what they see for pending proposals, and
that `INhAssistantProposalCounts` returns the same totals per status and zero for a tenant that takes no
part in the whole application. For the members of the whole application assert that an unopened thread
notifies nobody without `Members<T>()`, that with it the listed approvers are notified and listed
readers, people without a role and unusable ids are not, that a division counts only people who work
there and that a list is read up to its bound. For `AlsoInline` assert the hand-off of a chat approval,
the turn's tool result, the report posted into that chat without the trusted flag, the deadline and a
refused executor, that the report, the uncertain post and the deadline post read in the culture of the
turn that approved it, title included, that an approval without a supported culture reads in the default
one and that an agent thread keeps the default, that only the person who approved resolves an uncertain chat proposal, that a
proposal in another status is refused and that handing it again starts a new attempt with a new deadline,
and that without it the inline approval still runs the function. For the decision culture assert on
both providers that a decision through the service with `NhAssistantDecidingPerson.Culture`, through
the endpoints in the request culture and an inline approval in the turn's culture reach
`NhAssistantProposalHandOff.DecisionCulture` and `NhAssistantExecutionReportReceipt.DecisionCulture`,
that another culture of a supported language records the supported one and that an unsupported
language records none while the decision stands (SPM-348). For
`MaxConsultationsPerTurn` assert the refusal beyond the limit before the consulted agent runs, the
default without a limit and an agent's own limit. SPM-327 and SPM-328 are the executable references.
On both providers, override the required policy of an agent in code to one an asker lacks and assert
that its consult and request tools, in code and as data without an asker policy, refuse that asker
with `assistant-agent-forbidden` and leave no consultation, run or input, that someone who passes the
override is served, and that a consultation with its own asker policy keeps admitting its askers.
Assert that an agent of the whole application with a `ViewPolicy` refuses the consultation to a reader
of the whole application who fails it, with `assistant-consult-subject-unavailable`, before a
consultation is recorded or its model runs, and serves someone who passes it. Run a delegating agent
whose new data trigger is still in shadow and assert that its consult call of a live agent is refused,
that its request call is a shadow proposal of the asking run, and that the live agent gets no
consultation, thread, proposal or run.
For definitions from code, on both providers, update an agent created at runtime at its version and
with a stale one, assert that its MCP assignments stay unless named, that a field a package locks is
refused, that an agent in code is overridden, reset and never deleted, and that the directory returns an
agent in code, an overridden one, an agent with an asset and with its problem, and stopped and switched
off agents as in effect. For `IndexByEach`, assert normalization, the bound of 50 values, any-value
matches of stored values and values in code, replacement on a change, removal with the agent and the
values stored before the entry declared them. For a promotion, assert the fields an agent in code and
one created at runtime take, moved skills, the variant's removal, the refusals before anything changes
and the endpoint's refusal of people who do not administer. SPM-329, SPM-330 and SPM-313 are the
executable references.
For an approval policy selector, on both providers, assert that the chosen policy is the proposal's
`PolicyId` and `PolicyJson`, that the decision refuses the initiator under a chosen four-eyes policy and
a participant under any, and that a later choice of the selector changes no waiting proposal; that
`null` and the resolved id keep the resolved policy; that an unknown id, a selector that throws and one
past its time limit, also one that ignores its token, record nothing, end the call `not-executed` with
their code in the result and the audit and log the selector's type only; and that the selector is asked
for a run, a rule run (whose proposal reads the code), a person's message in an agent's thread, a
composition's step with its `Origin` and a consultation, also when the asker leaves its proposal for the
subject's approvers. For the approver directory, assert the members a policy admits in the resolver's
order, the excluded person, agents, named roles, policy rules (`Complete: false`), the limit, the
defaults, an unknown policy and subject, another tenant's subject and the whole application; for a
proposal, on both providers, the policy copy with four eyes, the initiator first, a placed proposal, a
consultation the asker decides, the tool's approve policies and another tenant, and that the people it
lists are exactly those the decision's check accepts. SPM-356 and SPM-357 are the executable references.
With an `INhAssistantApproverCandidates`, on both providers, assert one and two candidates who pass a
policy rule counted complete, a declared-incomplete list and a throwing service that stay incomplete,
candidates who fail the rule (no permission, no principal, an agent) left out, the limit and
`MaxCandidates`, the subject's tenant in the query and another tenant's subject unknown before it is asked,
the whole application with `SubjectRoleHolders`, and four eyes for a proposal; for FB51, that a guard reads
`PolicyId` and `Mode` at revalidation, decision and execution and `null` when the call proposes, and that the
hand-off carries them. SPM-378 and SPM-379 are the executable references.
SPM-268 to SPM-280, SPM-282 to SPM-288, SPM-290 to SPM-297, SPM-301 to SPM-304, SPM-310, SPM-314,
SPM-316 and SPM-317 are the executable references.
