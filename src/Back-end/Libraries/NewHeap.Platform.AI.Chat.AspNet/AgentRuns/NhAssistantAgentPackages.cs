using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.AspNet.AgentRuns;

/// <summary>
/// Agent packages (S7-2): agents with their configuration as data, exported as one versioned package,
/// previewed and imported on another host through the same validators as saving, with parts the
/// package locks against local changes until an administrator unlinks them. The endpoints under
/// <c>admin/agent-packages</c> (export, preview, import, read and the installed package) and
/// <c>admin/agents/{id}/package/unlink</c> use it, behind the administration policy; applications call
/// it as well, for example to ship packages with a deploy.
/// </summary>
public interface INhAssistantAgentPackages
{
    /// <summary>
    /// Exports exactly <paramref name="agentIds"/> (1 to 20) as one package (PK13, PK18): agents created
    /// in the administration whole, agents in code as an overlay of their data; never history,
    /// candidates, runs, run state, shadow overrides, MCP servers, the technical account or secrets.
    /// The options set the package id, version and locks; exporting linked agents keeps their package
    /// id. References to agents outside the selection are returned as warnings. An unknown agent fails
    /// with <c>assistant-agent-not-found</c>, invalid options with field errors. Audited as
    /// <c>AdminAgentPackageExported</c>.
    /// </summary>
    Task<TaskResult<NhAssistantAgentPackageExportDto>> ExportAsync(
        IReadOnlyList<string> agentIds,
        NhAssistantAgentPackageExportOptions options,
        string actorId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// What <see cref="ImportAsync"/> would do, per agent and part (PK6): <c>created</c>,
    /// <c>changed</c>, <c>unchanged</c>, <c>kept-local</c>, <c>left-behind</c> or <c>refused</c> with
    /// field errors, after one check of the whole package against the host as it would be after the
    /// import (PK17). Changes nothing. A package this host does not read fails with
    /// <c>assistant-package-format-unsupported</c>, one that is too large with
    /// <c>assistant-package-too-large</c>. An agent the host has outside every package refuses the package with
    /// <c>assistant-agent-exists</c> unless <see cref="NhAssistantAgentPackageImportOptions.Join"/> names it; it then
    /// joins the package, marked <see cref="NhAssistantAgentPackagePartDto.JoinsPackage"/> (AO-27).
    /// </summary>
    Task<TaskResult<NhAssistantAgentPackagePreviewDto>> PreviewImportAsync(
        NhAssistantAgentPackage package,
        NhAssistantAgentPackageImportOptions options,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Imports the package in one database transaction with one change of the run configuration and one
    /// reload (PK6): every agent and part of it, or nothing. Fails as <see cref="PreviewImportAsync"/>
    /// and with <c>assistant-package-refused</c> and the field error <c>parts: invalid</c> when a part is
    /// refused; the preview of the package says why per part. Every part is audited as its save, then
    /// the package as <c>AdminAgentPackageImported</c>.
    /// </summary>
    Task<TaskResult<NhAssistantAgentPackageImportDto>> ImportAsync(
        NhAssistantAgentPackage package,
        NhAssistantAgentPackageImportOptions options,
        string actorId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Unlinks one part of an agent (<paramref name="part"/> a key of
    /// <see cref="NhAssistantPackagePartKinds"/>), or the whole agent (<see langword="null"/>), from its
    /// package (PK10): its locks no longer hold and the next upgrade keeps it as <c>kept-local</c>
    /// unless the import relinks it. Fails with <c>assistant-agent-not-found</c>,
    /// <c>assistant-package-not-linked</c> for an agent or part without a link and a field error
    /// <c>part: invalid</c> for an unknown part key. Audited as <c>AdminAgentPackageUnlinked</c>.
    /// </summary>
    Task<TaskResult<NhAssistantAgentPackageUnlinkDto>> UnlinkAsync(
        string agentId,
        string? part,
        string actorId,
        string? reason = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The package the agent belongs to with its linked parts; <see langword="null"/> for an agent
    /// that belongs to none.
    /// </summary>
    Task<NhAssistantAgentPackageLinkDto?> GetLinkAsync(string agentId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The package this host imported as <paramref name="packageId"/>: its version, format version and
    /// hash, its agents, when and by whom it was imported, and the current link of every part still
    /// linked to it, per agent, each with whether it changed locally. The package stays known after its
    /// agents were unlinked, when <see cref="GetLinkAsync"/> returns nothing. <see langword="null"/> for a
    /// package the host never imported or an id that is not a package id (lowercase dash-case, at most
    /// 128 characters). Reads only; nothing is audited. <c>GET admin/agent-packages/{packageId}</c>
    /// answers it for administrators (FB34), with <c>404 assistant-package-not-found</c> for
    /// <see langword="null"/>.
    /// </summary>
    Task<NhAssistantInstalledAgentPackageDto?> GetPackageAsync(string packageId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Exactly <paramref name="agentIds"/> (1 to 20) as <see cref="ExportAsync"/> would put them in a
    /// package, in the same order: every part and its SHA-256 in
    /// <see cref="NhAssistantPackageAgent.Hashes"/>, built the same way, without locks, which only an
    /// export's options set. Compare them with a package's parts and hashes, or with the hashes of the
    /// parts' links, without exporting: nothing is audited and nothing changes. Fails with the field
    /// error <c>agentIds</c> as an export does (<c>required</c>, <c>too-long</c>, <c>invalid</c> for an id
    /// that is malformed or named twice) and with <c>assistant-agent-not-found</c>; agents of different
    /// packages may be read together. <c>POST admin/agent-packages/read</c> answers it for
    /// administrators (FB34).
    /// </summary>
    Task<TaskResult<IReadOnlyList<NhAssistantPackageAgent>>> ReadAsync(
        IReadOnlyList<string> agentIds,
        CancellationToken cancellationToken = default);
}
