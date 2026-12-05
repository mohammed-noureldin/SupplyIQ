using System.ComponentModel.DataAnnotations;

namespace SupplyIQ.API.DTOs.Auth;

/// <summary>
/// Payload for onboarding a new tenant Company along with its initial Manager account.
/// </summary>
public class RegisterCompanyDto
{
    [Required, MaxLength(150)]
    public string CompanyName { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(256)]
    public string CompanyEmail { get; set; } = string.Empty;

    [Required, MaxLength(150)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(8), MaxLength(100)]
    public string Password { get; set; } = string.Empty;
}
