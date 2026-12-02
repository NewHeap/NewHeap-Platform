using NewHeap.Platform.Common.Models;
using NewHeap.Platform.Common.Utilities;

namespace NewHeap.Platform.Common.Exceptions;

/// <summary>
/// A client filter that collection processing cannot run: a node without key or operator, a key
/// that is not a filterable path, an operator the runtime does not know or that does not apply to
/// the member, or a value the member cannot hold. Collection processing fails before the query runs.
/// </summary>
/// <remarks>
/// The base controllers and the platform's MVC filter return <see cref="Exception.Message"/>, which
/// names the offending key, operator or value, as <c>400</c> under the empty model-state key, as they
/// always have. <see cref="Code"/> and <see cref="MessageKey"/> name the kind of failure for code that
/// handles it: service code that returns <see cref="TaskResult"/> converts the exception with
/// <see cref="ToTaskResult"/>.
/// </remarks>
public class InvalidFilterCollectionResultException : Exception
{
    /// <summary>A filter failure with the general code <see cref="NhCollectionFailureCodes.InvalidFilter"/>.</summary>
    public InvalidFilterCollectionResultException(string message)
        : this(NhCollectionFailureCodes.InvalidFilter, message)
    {
    }

    /// <summary>A filter failure with one of the <see cref="NhCollectionFailureCodes"/>.</summary>
    public InvalidFilterCollectionResultException(string code, string message)
        : base(message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);

        Code = code;
    }

    /// <summary>The safe failure code, one of the <see cref="NhCollectionFailureCodes"/>.</summary>
    public string Code { get; }

    /// <summary>The translation key of <see cref="Code"/>.</summary>
    public string MessageKey => NhCollectionFailureCodes.MessageKey(Code);

    /// <summary>
    /// A failed result with one error: <see cref="Code"/> as its name and <see cref="MessageKey"/> as
    /// its message, as the platform's other coded failures.
    /// </summary>
    public TaskResult ToTaskResult()
    {
        return TaskResult.Failed(Code, SafeFormattableStringFactory.Create(MessageKey));
    }

    /// <summary>
    /// A failed result with one error: <see cref="Code"/> as its name and <see cref="MessageKey"/> as
    /// its message, as the platform's other coded failures.
    /// </summary>
    public TaskResult<T> ToTaskResult<T>()
    {
        return TaskResult<T>.Failed(Code, SafeFormattableStringFactory.Create(MessageKey));
    }
}

/// <summary>
/// Safe failure codes of a client filter that collection processing rejects. A failed
/// <see cref="TaskResult"/> uses the code as the name of its error and the matching
/// <see cref="MessageKey"/> as its message, so clients can localize it. The keys are part of the
/// <c>nh-common</c> translations.
/// </summary>
public static class NhCollectionFailureCodes
{
    /// <summary>A filter node without key or operator, or an empty node.</summary>
    public const string InvalidFilter = "collection-invalid-filter";

    /// <summary>
    /// A key that is not a filterable path: a segment that is not <c>[Filterable]</c> on the view
    /// model or the type the previous segment reaches, and not a configured <c>WithFilterable</c> key.
    /// </summary>
    public const string InvalidFilterField = "collection-invalid-filter-field";

    /// <summary>
    /// An operator that the collection runtime does not know, or that does not apply to the member,
    /// such as <c>LIKE</c> on a number or <c>&gt;</c> on text.
    /// </summary>
    public const string InvalidFilterOperator = "collection-invalid-filter-operator";

    /// <summary>A value that the member's type cannot hold, or no value for <c>IN</c> or <c>NOT IN</c>.</summary>
    public const string InvalidFilterValue = "collection-invalid-filter-value";

    private const string MessageKeyPrefix = "nh-common.collection.";
    private const string CodePrefix = "collection-";

    /// <summary>
    /// Returns the translation key of a failure code, for example
    /// <c>nh-common.collection.invalid-filter-operator</c> for <see cref="InvalidFilterOperator"/>.
    /// </summary>
    public static string MessageKey(string failureCode)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(failureCode);

        var suffix = failureCode.StartsWith(CodePrefix, StringComparison.Ordinal)
            ? failureCode[CodePrefix.Length..]
            : failureCode;

        return MessageKeyPrefix + suffix;
    }
}
