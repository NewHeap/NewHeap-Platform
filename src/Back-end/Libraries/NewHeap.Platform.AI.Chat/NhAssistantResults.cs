using NewHeap.Platform.Common.Models;

namespace NewHeap.Platform.AI.Chat;

/// <summary>
/// Reads the stable code and the field errors of a failed <see cref="TaskResult"/> as the assistant builds
/// them: the code is the name of the first result item, and field errors follow as items named
/// <c>field:</c> and the field. An application that answers the assistant's refusals in its own way, such as
/// a channel that maps a code to an HTTP status with <c>NhAssistantHttpStatuses.Of</c>, reads them here
/// instead of walking the result items itself (AO-29).
/// </summary>
public static class NhAssistantResults
{
    /// <summary>
    /// The code of a failed result, such as <c>assistant-approval-not-found</c>: the name of its first result
    /// item that is no field error. <see langword="null"/> when it names none, as a succeeded result does.
    /// Codes are content-free and stable; compare them with the constants of <see cref="NhAssistantErrorCodes"/>.
    /// </summary>
    public static string? CodeOf(TaskResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.GetResultItems()
            .Select(item => item.Name)
            .FirstOrDefault(name => !string.IsNullOrWhiteSpace(name)
                && !name.StartsWith(NhAssistantValidationErrors.FieldPrefix, StringComparison.Ordinal));
    }

    /// <summary>
    /// The code of a failed result as <see cref="CodeOf(TaskResult)"/> reads it, or
    /// <paramref name="fallback"/> when it names none, so the caller always has a code to answer with.
    /// </summary>
    public static string CodeOf(TaskResult result, string fallback)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fallback);
        return CodeOf(result) ?? fallback;
    }

    /// <summary>
    /// The field errors of a failed result by field, such as <c>instructions</c> with <c>locked</c>, each
    /// value once; empty when it has none.
    /// </summary>
    public static IReadOnlyDictionary<string, string[]> FieldErrorsOf(TaskResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        return result.GetResultItems()
            .Where(item => item.Name.StartsWith(NhAssistantValidationErrors.FieldPrefix, StringComparison.Ordinal))
            .GroupBy(item => item.Name[NhAssistantValidationErrors.FieldPrefix.Length..], StringComparer.Ordinal)
            .ToDictionary(
                group => group.Key,
                group => group
                    .SelectMany(item => item.ErrorMessages)
                    .Select(message => message.ToString())
                    .Distinct(StringComparer.Ordinal)
                    .ToArray(),
                StringComparer.Ordinal);
    }
}
