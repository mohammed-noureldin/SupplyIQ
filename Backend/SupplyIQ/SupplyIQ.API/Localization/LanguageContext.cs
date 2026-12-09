namespace SupplyIQ.API.Localization;

/// <summary>
/// Reads the language of the current HTTP request from the "X-Language" header.
/// Deliberately NOT using Accept-Language: the browser sends that header on its own,
/// so an Egyptian user with an English browser would suddenly get English data while
/// the app itself is in Arabic. A missing header means Arabic, which is exactly how the
/// API behaved before this feature, so Swagger, Postman and any old client are unaffected.
/// </summary>
public class LanguageContext : ILanguageContext
{
    /// <summary>Name of the header the frontend uses to ask for a language.</summary>
    public const string HeaderName = "X-Language";

    private readonly IHttpContextAccessor _httpContextAccessor;

    public LanguageContext(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    public bool IsEnglish
    {
        get
        {
            var value = _httpContextAccessor.HttpContext?.Request.Headers[HeaderName].ToString();

            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            // Accepts "en", "EN", "en-US" and anything else that starts with "en".
            return value.Trim().StartsWith("en", StringComparison.OrdinalIgnoreCase);
        }
    }
}
