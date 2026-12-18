using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using NewHeap.Platform.AI.Chat.AspNet.Mcp;
using NewHeap.Platform.AI.Chat.Entities;
using NewHeap.Platform.AI.Chat.Runtime;
using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat.AspNet.Http;

/// <summary>
/// One request of an HTTP connection, as the tools and the administrator's test send it.
/// </summary>
/// <param name="Method">The HTTP method.</param>
/// <param name="Path">The relative path the caller gave, below the connection's base address.</param>
/// <param name="Query">The query parameters, encoded by the client.</param>
/// <param name="Body">The JSON body of <c>http.send</c>, or <see langword="null"/>.</param>
internal sealed record NhAssistantHttpRequest(
    HttpMethod Method,
    string Path,
    IReadOnlyList<KeyValuePair<string, string>> Query,
    byte[]? Body);

/// <summary>
/// Builds the address of a request from a connection's base address and a relative path: a model or a script
/// never chooses the host. A path is refused when it is a full address, starts with a scheme or <c>//</c>, holds
/// a backslash, a query or fragment of its own, a control character or a <c>.</c> or <c>..</c> segment, also
/// percent-encoded; the address it makes must stay on the base address's origin and below its path.
/// </summary>
internal static partial class NhAssistantHttpPaths
{
    public static TaskResult<Uri> Target(Uri baseAddress, string path, IReadOnlyList<KeyValuePair<string, string>> query)
    {
        ArgumentNullException.ThrowIfNull(baseAddress);
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(query);
        if (!IsRelativePath(path))
        {
            return PathInvalid();
        }

        var basePath = baseAddress.AbsolutePath.EndsWith('/') ? baseAddress.AbsolutePath : baseAddress.AbsolutePath + "/";
        var relative = path.TrimStart('/');
        var builder = new UriBuilder(baseAddress)
        {
            Path = relative.Length == 0 ? baseAddress.AbsolutePath : basePath + relative,
            Query = Encode(query),
            Fragment = string.Empty
        };

        var target = builder.Uri;
        var sameOrigin = string.Equals(target.GetLeftPart(UriPartial.Authority), baseAddress.GetLeftPart(UriPartial.Authority), StringComparison.OrdinalIgnoreCase);
        var below = relative.Length == 0
            ? string.Equals(target.AbsolutePath, baseAddress.AbsolutePath, StringComparison.Ordinal)
            : target.AbsolutePath.StartsWith(basePath, StringComparison.Ordinal);
        if (!sameOrigin || !below)
        {
            return PathInvalid();
        }

        return TaskResult<Uri>.Succeeded(target);
    }

    /// <summary>
    /// Whether <paramref name="path"/> is a relative path the client may append to a base address.
    /// </summary>
    public static bool IsRelativePath(string path)
    {
        if (path.Length > NhAssistantHttpConnections.MaxPathLength)
        {
            return false;
        }
        if (path.Any(character => char.IsControl(character) || character is '\\' or '?' or '#'))
        {
            return false;
        }

        var trimmed = path.TrimStart('/');
        if (path.StartsWith("//", StringComparison.Ordinal)
            || path.Contains("://", StringComparison.Ordinal)
            || SchemePattern().IsMatch(trimmed))
        {
            return false;
        }

        // A dot segment, also percent-encoded, could walk out of the base path.
        foreach (var segment in trimmed.Split('/'))
        {
            string decoded;
            try
            {
                decoded = Uri.UnescapeDataString(segment);
            }
            catch (UriFormatException)
            {
                return false;
            }
            if (decoded is "." or ".." || decoded.Contains('/') || decoded.Contains('\\'))
            {
                return false;
            }
        }

        return true;
    }

    private static string Encode(IReadOnlyList<KeyValuePair<string, string>> query)
    {
        return string.Join("&", query.Select(pair => Uri.EscapeDataString(pair.Key) + "=" + Uri.EscapeDataString(pair.Value)));
    }

    private static TaskResult<Uri> PathInvalid()
    {
        return TaskResult<Uri>.Failed(NhAssistantHttpCodes.PathInvalid, "The path must be relative to the connection's base address.");
    }

    [GeneratedRegex("^[A-Za-z][A-Za-z0-9+.-]*:", RegexOptions.CultureInvariant)]
    private static partial Regex SchemePattern();
}

/// <summary>
/// The answer of a request as the client read it: its status, media type and bounded body.
/// </summary>
internal sealed record NhAssistantHttpAnswer(int Status, string? MediaType, string? Charset, byte[] Body);

/// <summary>
/// Sends the requests of HTTP connections with the outbound rules of MCP servers, without the MCP protocol: the
/// connection's own allowed hosts instead of those of MCP servers (the configured ones and those of the application's
/// host sources, read per call), https unless loopback where loopback is
/// allowed, the address checked again after DNS resolution at every connection (link-local addresses and cloud
/// metadata hosts always, and private networks by the connections' own switch, AO-17, for every host the code did
/// not name with <c>AllowPrivateHosts</c>), never a redirect, the credential of the connection's authentication mode
/// for every request (the stored secret or its reference, or an application's credential provider), the connect
/// timeout of MCP servers, the request timeout and the response limit of HTTP connections. Only text, JSON and CSV
/// are read. Secrets never reach a log, a result or an error.
/// </summary>
internal sealed class NhAssistantHttpConnectionClient(
    NhAssistantMcpHostGuard guard,
    NhAssistantMcpClientCertificates certificates,
    NhAssistantMcpAuthModeCatalog modes,
    IEnumerable<INhAssistantMcpCredentialProvider> providers,
    NhAssistantHttpConnectionRegistration registration,
    NhAssistantHttpConnectionHosts hosts,
    IOptionsMonitor<NhAssistantOptions> options)
{
    private readonly INhAssistantMcpCredentialProvider[] _providers = providers.ToArray();

    /// <summary>
    /// Sends <paramref name="request"/> over <paramref name="connection"/> for <paramref name="subject"/>. A
    /// failure is a result with its code: nothing was sent for a refused address, path or credential.
    /// </summary>
    public async Task<TaskResult<NhAssistantHttpAnswer>> SendAsync(
        AssistantMcpServer connection,
        NhAssistantHttpRequest request,
        NhAssistantMcpCredentialSubject subject,
        CancellationToken cancellationToken,
        bool readBody = true)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ArgumentNullException.ThrowIfNull(request);
        var settings = options.CurrentValue;
        // The configured hosts and those the application's host sources name for this call (AO-24).
        var allowedHosts = (await hosts.AllowedHostsAsync(cancellationToken)).ToArray();
        if (!Uri.TryCreate(connection.Url, UriKind.Absolute, out var baseAddress)
            || guard.CheckUri(baseAddress, allowedHosts, requireListed: true) is not null)
        {
            return Failed(NhAssistantHttpCodes.HostBlocked, "The connection's address is not allowed.");
        }

        var target = NhAssistantHttpPaths.Target(baseAddress, request.Path, request.Query);
        if (!target.Success)
        {
            return TaskResult<NhAssistantHttpAnswer>.Failed(target);
        }

        var provider = modes.ProviderFor(connection.AuthMode, _providers);
        if (provider is null)
        {
            return Failed(NhAssistantAdminErrorCodes.McpUnauthorized, "The connection's credential is not available.");
        }

        X509Certificate2? certificate = null;
        if (connection.ClientCertificateReference is { } reference)
        {
            var loaded = certificates.Load(reference);
            if (!loaded.Success)
            {
                return Failed(NhAssistantAdminErrorCodes.McpCertificateReferenceInvalid, "The connection's client certificate is not available.");
            }
            certificate = loaded.Data;
        }

        var credentials = new NhAssistantMcpCredentialSource(provider, connection, subject);
        using var client = new HttpClient(
            new NhAssistantMcpCredentialHandler(credentials, baseAddress, guard, allowedHosts)
            {
                InnerHandler = CreateSocketsHandler(certificate, settings)
            },
            disposeHandler: true)
        {
            Timeout = System.Threading.Timeout.InfiniteTimeSpan
        };
        using var message = new HttpRequestMessage(request.Method, target.Data);
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/csv", 0.9));
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/plain", 0.8));
        if (request.Body is { } body)
        {
            message.Content = new ByteArrayContent(body);
            message.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json") { CharSet = "utf-8" };
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(settings.HttpConnections.BoundedRequestTimeout());
        try
        {
            using var response = await client.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            return await ReadAsync(response, settings.HttpConnections.BoundedMaxResponseBytes(), readBody, timeout.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Failed(NhAssistantHttpCodes.Timeout, "The request took too long.");
        }
        catch (NhAssistantMcpException exception)
        {
            return Refused(exception.Code);
        }
        catch (HttpRequestException exception) when (Find<NhAssistantMcpException>(exception) is { } inner)
        {
            return Refused(inner.Code);
        }
        catch (HttpRequestException)
        {
            return Failed(NhAssistantHttpCodes.Unreachable, "The server could not be reached.");
        }
        catch (SocketException)
        {
            return Failed(NhAssistantHttpCodes.Unreachable, "The server could not be reached.");
        }
    }

    /// <summary>
    /// The text of a body in its charset, UTF-8 when it names none or one the host does not know.
    /// </summary>
    public static string Decode(NhAssistantHttpAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(answer);
        Encoding encoding;
        try
        {
            encoding = answer.Charset is { Length: > 0 } charset ? Encoding.GetEncoding(charset.Trim('"')) : Encoding.UTF8;
        }
        catch (ArgumentException)
        {
            encoding = Encoding.UTF8;
        }
        return encoding.GetString(answer.Body);
    }

    /// <summary>Whether a media type is JSON: <c>application/json</c> or a <c>+json</c> suffix.</summary>
    public static bool IsJson(string? mediaType)
    {
        return mediaType is not null
            && (string.Equals(mediaType, "application/json", StringComparison.OrdinalIgnoreCase)
                || mediaType.EndsWith("+json", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Whether the client reads an answer of <paramref name="mediaType"/>: JSON, <c>text/plain</c> and
    /// <c>text/csv</c>. Every other type, such as HTML, XML, images and files, is refused unread.
    /// </summary>
    public static bool IsReadable(string? mediaType)
    {
        return IsJson(mediaType)
            || string.Equals(mediaType, "text/plain", StringComparison.OrdinalIgnoreCase)
            || string.Equals(mediaType, "text/csv", StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<TaskResult<NhAssistantHttpAnswer>> ReadAsync(
        HttpResponseMessage response,
        int maxBytes,
        bool readBody,
        CancellationToken cancellationToken)
    {
        var status = (int)response.StatusCode;
        if (status is >= 300 and < 400)
        {
            // A redirect is never followed, also not on the same host: a path stays below its base address.
            return Failed(NhAssistantHttpCodes.RedirectRefused, "The server answered with a redirect, which is not followed.");
        }

        var contentType = response.Content.Headers.ContentType;
        var mediaType = contentType?.MediaType?.ToLowerInvariant();
        if (!readBody)
        {
            // A test only asks whether the server answered: the body stays unread.
            return TaskResult<NhAssistantHttpAnswer>.Succeeded(new NhAssistantHttpAnswer(status, mediaType, contentType?.CharSet, []));
        }

        var length = response.Content.Headers.ContentLength;
        if (length > maxBytes)
        {
            return Failed(NhAssistantHttpCodes.ResponseTooLarge, "The answer is longer than the host reads.");
        }
        if (length != 0 && mediaType is not null && !IsReadable(mediaType))
        {
            return Failed(NhAssistantHttpCodes.ContentTypeRefused, "The answer is no text, JSON or CSV.");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > maxBytes)
            {
                // The host stops reading as soon as the answer passed its bound.
                return Failed(NhAssistantHttpCodes.ResponseTooLarge, "The answer is longer than the host reads.");
            }
            buffer.Write(chunk, 0, read);
        }

        if (buffer.Length > 0 && !IsReadable(mediaType))
        {
            // A body without a type is no text the host can vouch for.
            return Failed(NhAssistantHttpCodes.ContentTypeRefused, "The answer is no text, JSON or CSV.");
        }

        return TaskResult<NhAssistantHttpAnswer>.Succeeded(new NhAssistantHttpAnswer(status, mediaType, contentType?.CharSet, buffer.ToArray()));
    }

    /// <summary>
    /// The addresses a request to <paramref name="host"/> may connect to, checked when the connection is made on
    /// every address the DNS lookup returned (AO-17): link-local addresses, cloud metadata hosts and loopback where it
    /// is not allowed refuse the host under every setting (<c>assistant-mcp-host-blocked</c>, which the client
    /// reports as <see cref="NhAssistantHttpCodes.HostBlocked"/>), and an address in a private network refuses it
    /// with <see cref="NhAssistantHttpCodes.PrivateNetworkBlocked"/> while the connections' own switch blocks private
    /// networks and the code did not name the host. One refused answer refuses the host, so a DNS answer cannot mix
    /// in an internal target.
    /// </summary>
    /// <exception cref="NhAssistantMcpException">The host is refused; nothing may be sent.</exception>
    internal static async Task<IReadOnlyList<IPAddress>> ResolveTargetAsync(
        NhAssistantMcpHostGuard guard,
        NhAssistantHttpConnectionRegistration registration,
        string host,
        string scheme,
        NhAssistantHttpConnectionOptions settings,
        CancellationToken cancellationToken)
    {
        var addresses = await guard.ResolveUnlessBlockedAsync(host, scheme, cancellationToken);
        if (addresses.Count == 0)
        {
            throw new NhAssistantMcpHostBlockedException();
        }
        if (registration.BlocksPrivateNetworkOf(host, settings) && addresses.Any(NhAssistantMcpHostGuard.IsPrivate))
        {
            throw new NhAssistantMcpException(
                NhAssistantHttpCodes.PrivateNetworkBlocked,
                "The connection's host is in a private network that the application does not allow.")
            {
                ToolNotRun = true
            };
        }

        return addresses;
    }

    /// <summary>
    /// The socket handler of one request: no redirects and no cookies, the connect timeout of MCP servers, the
    /// address checked again after DNS resolution by <see cref="ResolveTargetAsync"/>, and the client certificate.
    /// </summary>
    private SocketsHttpHandler CreateSocketsHandler(X509Certificate2? certificate, NhAssistantOptions settings)
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false,
            ConnectTimeout = settings.Mcp.ConnectTimeout,
            ConnectCallback = async (context, token) =>
            {
                var addresses = await ResolveTargetAsync(
                    guard,
                    registration,
                    context.DnsEndPoint.Host,
                    context.InitialRequestMessage.RequestUri?.Scheme ?? Uri.UriSchemeHttp,
                    settings.HttpConnections,
                    token);
                var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
                try
                {
                    await socket.ConnectAsync(addresses.ToArray(), context.DnsEndPoint.Port, token);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch
                {
                    socket.Dispose();
                    throw;
                }
            }
        };
        if (certificate is not null)
        {
            handler.SslOptions.ClientCertificates = new X509CertificateCollection { certificate };
        }
        return handler;
    }

    /// <summary>
    /// The failure of a request the outbound rules or the credential refused: a refused host is the HTTP connections'
    /// own code, and a private network says so.
    /// </summary>
    private static TaskResult<NhAssistantHttpAnswer> Refused(string code)
    {
        if (code == NhAssistantHttpCodes.PrivateNetworkBlocked)
        {
            return Failed(code, "The connection's host is in a private network that the application does not allow.");
        }

        return Failed(code == NhAssistantAdminErrorCodes.McpHostBlocked ? NhAssistantHttpCodes.HostBlocked : code, "The request could not be sent.");
    }

    private static T? Find<T>(Exception exception)
        where T : Exception
    {
        for (var current = exception.InnerException; current is not null; current = current.InnerException)
        {
            if (current is T found)
            {
                return found;
            }
        }
        return null;
    }

    private static TaskResult<NhAssistantHttpAnswer> Failed(string code, string message)
    {
        return TaskResult<NhAssistantHttpAnswer>.Failed(code, message);
    }
}
