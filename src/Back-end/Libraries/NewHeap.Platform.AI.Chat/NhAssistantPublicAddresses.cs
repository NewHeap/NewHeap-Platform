namespace NewHeap.Platform.AI.Chat;

/// <summary>
/// The public addresses the platform reports for its endpoints (AO-25), from
/// <see cref="NhAssistantOptions.PublicBaseUrl"/>.
/// </summary>
internal static class NhAssistantPublicAddresses
{
    /// <summary>
    /// The full public address of a webhook trigger, <c>{publicBaseUrl}/triggers/{triggerId}</c>;
    /// <see langword="null"/> without a public base URL.
    /// </summary>
    public static string? WebhookAddressOf(string? publicBaseUrl, string triggerId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(triggerId);
        if (string.IsNullOrWhiteSpace(publicBaseUrl))
        {
            return null;
        }

        return publicBaseUrl.Trim().TrimEnd('/') + "/triggers/" + Uri.EscapeDataString(triggerId);
    }

    /// <summary>
    /// Throws <see cref="InvalidOperationException"/> when a configured public base URL is not an absolute https URL
    /// without a query, a fragment or user information; http is accepted on a loopback host only when
    /// <paramref name="allowLoopbackHttp"/>, outside Production. An empty value is no public base URL.
    /// </summary>
    public static void Validate(string? publicBaseUrl, bool allowLoopbackHttp)
    {
        if (string.IsNullOrWhiteSpace(publicBaseUrl))
        {
            return;
        }

        var valid = Uri.TryCreate(publicBaseUrl.Trim(), UriKind.Absolute, out var uri)
            && uri.Query.Length == 0
            && uri.Fragment.Length == 0
            && string.IsNullOrEmpty(uri.UserInfo)
            && (uri.Scheme == Uri.UriSchemeHttps
                || (uri.Scheme == Uri.UriSchemeHttp && allowLoopbackHttp && NhAiLoopbackNames.IsLoopbackName(uri)));
        if (!valid)
        {
            throw new InvalidOperationException(
                "NewHeap:AI:Assistant:PublicBaseUrl must be the absolute https URL of the assistant's endpoints without a query, a fragment or user information, such as https://api.example.com/api/assistant (http only on a loopback host outside Production).");
        }
    }
}
