namespace SupplyIQ.API.Localization;

/// <summary>
/// Tells the API which language the current request asked for.
/// The frontend sends the header "X-Language: ar" or "X-Language: en" on every call,
/// so the same endpoint can return Arabic names or English names without changing its shape.
/// </summary>
public interface ILanguageContext
{
    /// <summary>True when the request asked for English.</summary>
    bool IsEnglish { get; }
}
