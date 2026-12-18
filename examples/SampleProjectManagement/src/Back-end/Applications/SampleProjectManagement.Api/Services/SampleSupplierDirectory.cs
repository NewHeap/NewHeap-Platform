using System.Collections.Concurrent;
using NewHeap.Platform.AI.Chat.AspNet.Http;

namespace SampleProjectManagement.Api.Services;

/// <summary>
/// SPM-414 (AO-24): the suppliers the sample works with and the host of each one's API, as the application keeps
/// them. An application keeps this in its own tables; the sample keeps it in memory so the case needs no migration.
/// A supplier added here may be reached by an HTTP connection at once, and one removed no longer, without a change of
/// the configuration.
/// </summary>
public sealed class SampleSupplierDirectory
{
    private readonly ConcurrentDictionary<string, string> _hosts = new(StringComparer.Ordinal);

    /// <summary>Records the supplier <paramref name="supplierId"/> with the host of its API.</summary>
    public void Add(string supplierId, string host)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(supplierId);
        ArgumentException.ThrowIfNullOrWhiteSpace(host);
        _hosts[supplierId] = host.Trim();
    }

    /// <summary>Removes the supplier; its host is no longer allowed from the next call on.</summary>
    public void Remove(string supplierId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(supplierId);
        _hosts.TryRemove(supplierId, out _);
    }

    /// <summary>The hosts of the suppliers the application works with now.</summary>
    public IReadOnlyCollection<string> Hosts => _hosts.Values.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
}

/// <summary>
/// SPM-414 (AO-24): the hosts of HTTP connections that come from the application's own data, the supplier directory.
/// The platform asks it on every call that checks a host, when an administrator saves or tests a connection and for
/// every request of the tools, so no post-configure, change token or poller copies the directory into the options.
/// Its hosts are added to <c>NewHeap:AI:Assistant:HttpConnections:AllowedHosts</c>; they never reach a private
/// network the code does not name with <c>AllowPrivateHosts</c>.
/// </summary>
public sealed class SampleSupplierHostSource(SampleSupplierDirectory directory) : INhAssistantHttpConnectionHostSource
{
    public ValueTask<IReadOnlyCollection<string>> GetAllowedHostsAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return ValueTask.FromResult(directory.Hosts);
    }
}
