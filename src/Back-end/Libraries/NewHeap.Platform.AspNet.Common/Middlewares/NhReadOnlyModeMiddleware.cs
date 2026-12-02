using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using NewHeap.Platform.AspNet.Common.Models.Options;

namespace NewHeap.Platform.AspNet.Common.Middlewares;

/// <summary>
/// Refuses writes while <see cref="NhReadOnlyModeOptions.Enabled"/> is on: <c>GET</c>, <c>HEAD</c>,
/// <c>OPTIONS</c> and the open paths pass, every other request answers <c>423 Locked</c> with the
/// failure code as the name of its only error, as a failed <c>TaskResult</c> answers <c>400</c>.
/// The options are read per request, so the switch follows its configuration without a restart.
/// </summary>
internal sealed class NhReadOnlyModeMiddleware(
    RequestDelegate next,
    IOptionsMonitor<NhReadOnlyModeOptions> options,
    ILogger<NhReadOnlyModeMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var current = options.CurrentValue;
        var request = context.Request;

        if (!current.Enabled || IsReading(request.Method) || IsOpen(request.Path, current))
        {
            await next(context);
            return;
        }

        logger.LogDebug("Refused {Method} {Path}: the application is read-only.", request.Method, request.Path);

        var message = string.IsNullOrWhiteSpace(current.Message)
            ? NhReadOnlyMode.MessageKey
            : current.Message.Trim();

        context.Response.StatusCode = StatusCodes.Status423Locked;
        context.Response.Headers.CacheControl = "no-store";
        await context.Response.WriteAsJsonAsync(new Dictionary<string, string[]>
        {
            [NhReadOnlyMode.FailureCode] = [message]
        });
    }

    private static bool IsReading(string method)
    {
        return HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method);
    }

    private static bool IsOpen(PathString path, NhReadOnlyModeOptions current)
    {
        var platformPaths = current.KeepPlatformPathsOpen ? NhReadOnlyMode.PlatformOpenPaths : [];

        return platformPaths
            .Concat(current.OpenPaths)
            .Where(openPath => !string.IsNullOrWhiteSpace(openPath))
            .Any(openPath => path.StartsWithSegments(AsPath(openPath), StringComparison.OrdinalIgnoreCase));
    }

    private static PathString AsPath(string openPath)
    {
        var trimmed = openPath.Trim().TrimEnd('/');
        return new PathString(trimmed.StartsWith('/') ? trimmed : "/" + trimmed);
    }
}
