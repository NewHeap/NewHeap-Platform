namespace NewHeap.Platform.AI.Chat;

/// <summary>
/// The application's default preferences, as <see cref="NhAssistantBuilder.UseDefaultPreferences"/>
/// sets them in code: what a person gets who saved no preferences of their own. The values start as
/// the library's defaults, so an application sets only what it wants to differ.
/// </summary>
public sealed class NhAssistantDefaultPreferences
{
    /// <summary>One of <see cref="NhAssistantStyles"/>.</summary>
    public string Style { get; set; } = NhAssistantStyles.Default;

    /// <summary>One of <see cref="NhAssistantAddressForms"/>.</summary>
    public string AddressForm { get; set; } = NhAssistantAddressForms.Informal;

    /// <summary>One of <see cref="NhAssistantResponseLengths"/>.</summary>
    public string ResponseLength { get; set; } = NhAssistantResponseLengths.Normal;

    /// <summary>
    /// One of <see cref="NhAssistantLanguageLevels"/>, or <see langword="null"/> for no default level:
    /// a person who chose none then gets no language-level line.
    /// </summary>
    public string? LanguageLevel { get; set; }

    internal bool IsValid => NhAssistantStyles.IsValid(Style)
        && NhAssistantAddressForms.IsValid(AddressForm)
        && NhAssistantResponseLengths.IsValid(ResponseLength)
        && (LanguageLevel is null || NhAssistantLanguageLevels.IsValid(LanguageLevel));
}
