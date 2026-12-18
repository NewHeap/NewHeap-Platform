using Microsoft.Extensions.Options;

namespace NewHeap.Platform.AI.Chat.AspNet.Http;

/// <summary>
/// A source of the hosts HTTP connections may use that the application reads from its own data (AO-24), next to
/// <c>NewHeap:AI:Assistant:HttpConnections:AllowedHosts</c>. The platform asks it on every call that checks a host:
/// when an administrator saves a connection, when a connection is tested and for every request of the tools, so a
/// host the application's data adds or removes counts at the next call, without a post-configure, a change token or
/// a poller. Register it with <see cref="NhAssistantHttpConnectionsBuilder.UseHostSource{THostSource}"/>, or as a
/// scoped <see cref="INhAssistantHttpConnectionHostSource"/> of your own; several sources add up.
/// <para>
/// Its hosts are added to the configured list: a source is code, the layer above the configuration, and it may allow
/// the hosts the application's data names, as the configuration does. Those hosts never lift the block of private
/// networks (<c>NewHeap:AI:Assistant:HttpConnections:BlockPrivateNetworks</c>): only the hosts the code names with
/// <see cref="NhAssistantHttpConnectionsBuilder.AllowPrivateHosts"/> are reached in a private network. Every other
/// host rule applies to them unchanged.
/// </para>
/// </summary>
public interface INhAssistantHttpConnectionHostSource
{
    /// <summary>
    /// The host names or <c>*.</c> suffix patterns the application's data allows now, as
    /// <c>AllowedHosts</c> takes them; an empty or blank entry allows nothing. Called within the scope of the call
    /// that checks a host, so it may read the application's own database. Keep it quick: a tool's request waits for
    /// it. An exception is an unexpected failure of the call, not a refusal.
    /// </summary>
    ValueTask<IReadOnlyCollection<string>> GetAllowedHostsAsync(CancellationToken cancellationToken);
}

/// <summary>
/// The hosts HTTP connections may use on one call: the configured <c>AllowedHosts</c> and those of the application's
/// host sources (AO-24), read when the call asks.
/// </summary>
internal sealed class NhAssistantHttpConnectionHosts(
    IEnumerable<INhAssistantHttpConnectionHostSource> sources,
    IOptionsMonitor<NhAssistantOptions> options)
{
    private readonly INhAssistantHttpConnectionHostSource[] _sources = sources.ToArray();

    /// <summary>Whether the application registered a host source.</summary>
    public bool HasSource => _sources.Length > 0;

    /// <summary>
    /// The configured hosts followed by those every source names now; blank entries of a source are left out.
    /// </summary>
    public async Task<IReadOnlyList<string>> AllowedHostsAsync(CancellationToken cancellationToken)
    {
        var hosts = new List<string>(options.CurrentValue.HttpConnections.AllowedHosts);
        foreach (var source in _sources)
        {
            var named = await source.GetAllowedHostsAsync(cancellationToken);
            foreach (var host in named)
            {
                if (!string.IsNullOrWhiteSpace(host))
                {
                    hosts.Add(host.Trim());
                }
            }
        }

        return hosts;
    }
}
