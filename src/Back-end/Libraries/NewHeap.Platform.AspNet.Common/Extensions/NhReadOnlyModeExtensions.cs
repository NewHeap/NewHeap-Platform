using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NewHeap.Platform.AspNet.Common.Middlewares;
using NewHeap.Platform.AspNet.Common.Models.Options;

namespace NewHeap.Platform.AspNet.Common;

/// <summary>Registers and places the read-only switch for maintenance windows.</summary>
public static class NhReadOnlyModeExtensions
{
    /// <summary>
    /// Binds <see cref="NhReadOnlyModeOptions"/> from <see cref="NhReadOnlyModeOptions.SectionName"/>,
    /// read again whenever the configuration reloads, and lets <c>UseNewHeapPlatformAspNetCommon</c>
    /// place the switch in the pipeline. <paramref name="configure"/> runs after the binding, also
    /// after every reload; set <see cref="NhReadOnlyModeOptions.OpenPaths"/> there and leave
    /// <see cref="NhReadOnlyModeOptions.Enabled"/> to the configuration.
    /// </summary>
    public static IServiceCollection AddNewHeapReadOnlyMode(
        this IServiceCollection services,
        Action<NhReadOnlyModeOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        var options = services
            .AddOptions<NhReadOnlyModeOptions>()
            .BindConfiguration(NhReadOnlyModeOptions.SectionName);

        if (configure is not null)
        {
            options.Configure(configure);
        }

        if (services.All(descriptor => descriptor.ServiceType != typeof(NhReadOnlyModeMarker)))
        {
            services.AddSingleton<NhReadOnlyModeMarker>();
        }

        return services;
    }

    /// <summary>
    /// Adds the read-only switch at this point of a pipeline that the application builds itself:
    /// after authentication and before anything that writes. <c>UseNewHeapPlatformAspNetCommon</c>
    /// adds it on its own when <see cref="AddNewHeapReadOnlyMode"/> registered it.
    /// </summary>
    public static IApplicationBuilder UseNewHeapReadOnlyMode(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);

        return app.UseMiddleware<NhReadOnlyModeMiddleware>();
    }

    /// <summary>
    /// Adds an optional JSON file outside the published folder that holds the switch, for example
    /// <c>{"NewHeap": {"PlatformAspNetCommon": {"ReadOnlyMode": {"Enabled": true}}}}</c>. The file is
    /// read again when it changes, so the switch turns on and off without a restart, and a deployment
    /// that replaces the published folder does not reset it. A missing file leaves the switch off.
    /// </summary>
    /// <param name="builder">The application's configuration.</param>
    /// <param name="path">The absolute path of the file.</param>
    public static IConfigurationBuilder AddNewHeapReadOnlyModeFile(this IConfigurationBuilder builder, string path)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        if (!Path.IsPathFullyQualified(path))
        {
            throw new ArgumentException(
                "The read-only mode file needs an absolute path outside the published folder.",
                nameof(path));
        }

        return builder.AddJsonFile(path, optional: true, reloadOnChange: true);
    }

    internal static bool IsRegistered(IServiceProvider services)
    {
        return services.GetService<NhReadOnlyModeMarker>() is not null;
    }

    private sealed class NhReadOnlyModeMarker;
}
