namespace NewHeap.Platform.AspNet.Common.Models.Options;

/// <summary>
/// The read-only switch for a maintenance window, bound from <see cref="SectionName"/> and read again
/// on every request, so it turns on and off without a restart when its configuration source reloads.
/// While <see cref="Enabled"/> is on, every request that is not <c>GET</c>, <c>HEAD</c> or
/// <c>OPTIONS</c> answers <c>423 Locked</c> with <c>{"code": "read-only", "message": "..."}</c>,
/// unless its path is open.
/// </summary>
/// <remarks>
/// Register the switch with <c>AddNewHeapReadOnlyMode</c>; <c>UseNewHeapPlatformAspNetCommon</c> then
/// places it after authentication, CORS and request localization and before the application's own
/// middleware, routing to controllers and authorization. Keep <see cref="Enabled"/> outside the
/// published folder, for example in a file added with <c>AddNewHeapReadOnlyModeFile</c>, so a
/// deployment does not reset it.
/// </remarks>
public sealed class NhReadOnlyModeOptions
{
    /// <summary>The configuration section: <c>NewHeap:PlatformAspNetCommon:ReadOnlyMode</c>.</summary>
    public const string SectionName = NewHeapAspNetCommonOptions.DefaultSettingsPrefix + ":ReadOnlyMode";

    /// <summary>Whether writes are refused. <see langword="false"/> by default.</summary>
    public bool Enabled { get; set; }

    /// <summary>
    /// The <c>message</c> of the refusal, for example with the end of the window. Empty uses
    /// <see cref="NhReadOnlyMode.DefaultMessage"/>.
    /// </summary>
    public string? Message { get; set; }

    /// <summary>
    /// Paths that keep accepting writes, after the path base, such as <c>/account/authorize</c>.
    /// A path opens itself and everything below it, by whole segments and ignoring case:
    /// <c>/account/authorize</c> opens <c>/account/authorize/2fa</c>, not <c>/account/authorized</c>.
    /// </summary>
    public List<string> OpenPaths { get; set; } = [];

    /// <summary>
    /// Whether <see cref="NhReadOnlyMode.PlatformOpenPaths"/>, the platform's sign-in paths and its
    /// hubs, stay open, so people can sign in, refresh and sign out and real-time connections keep
    /// working. <see langword="true"/> by default.
    /// </summary>
    public bool KeepPlatformPathsOpen { get; set; } = true;
}

/// <summary>The fixed parts of the read-only switch's answer and its open paths.</summary>
public static class NhReadOnlyMode
{
    /// <summary>The <c>code</c> of the refusal, by which a client recognizes it.</summary>
    public const string FailureCode = "read-only";

    /// <summary>The <c>message</c> of the refusal when <see cref="NhReadOnlyModeOptions.Message"/> is empty.</summary>
    public const string DefaultMessage =
        "The application is read-only during maintenance. Your change was not saved; try again later.";

    /// <summary>
    /// The translation key for a client that shows the refusal in its own language when it recognizes
    /// <see cref="FailureCode"/>; the <c>nh-common</c> translations have English and Dutch texts.
    /// </summary>
    public const string MessageKey = "nh-common.read-only.active";

    /// <summary>
    /// The platform paths that stay open while <see cref="NhReadOnlyModeOptions.KeepPlatformPathsOpen"/>
    /// is on: signing in with a password, Microsoft or a passkey and its second factor, refreshing and
    /// signing out, and <c>/hub</c>, where SignalR negotiates with a <c>POST</c>. Enrolling a second
    /// factor, impersonation and every other write stay closed.
    /// </summary>
    public static IReadOnlyList<string> PlatformOpenPaths { get; } =
    [
        "/authentication/login",
        "/authentication/refresh",
        "/authentication/logout",
        "/authentication/method",
        "/authentication/oath/microsoft",
        "/authentication/passkey",
        "/authentication/two-factor/verify",
        "/authentication/two-factor/email",
        "/authentication/two-factor/passkey",
        "/hub"
    ];
}
