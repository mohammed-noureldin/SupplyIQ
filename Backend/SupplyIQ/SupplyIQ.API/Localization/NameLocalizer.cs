namespace SupplyIQ.API.Localization;

/// <summary>
/// One rule for every bilingual value in the API:
/// if the request asked for English and an English value is stored, return it;
/// otherwise return the primary (Arabic) value exactly as before.
/// Nothing is renamed and nothing is dropped, so a record without a translation
/// keeps behaving exactly like the API did before this feature.
/// </summary>
public static class NameLocalizer
{
    /// <summary>
    /// Picks the value to return for a name-like field (name, unit, description, location).
    /// </summary>
    /// <param name="primary">The value stored in the original column (Arabic).</param>
    /// <param name="english">The value stored in the "...En" column, or null when there is no translation.</param>
    /// <param name="englishRequested">True when the request asked for English.</param>
    public static string Resolve(string? primary, string? english, bool englishRequested)
        => englishRequested && !string.IsNullOrWhiteSpace(english)
            ? english!
            : primary ?? string.Empty;
}
