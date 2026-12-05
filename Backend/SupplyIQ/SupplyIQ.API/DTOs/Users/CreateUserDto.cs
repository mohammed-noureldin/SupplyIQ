using System.ComponentModel.DataAnnotations;

namespace SupplyIQ.API.DTOs.Users;

/// <summary>
/// Payload used by a Company Manager to create a staff member inside their own tenant.
/// Intentionally omits CompanyId—CompanyId is always taken from the Manager's verified JWT.
/// </summary>
public class CreateUserDto
{
    [Required, MaxLength(100)]
    public string FullName { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required, MinLength(8), MaxLength(100)]
    public string Password { get; set; } = string.Empty;

    [Required]
    public string Role { get; set; } = string.Empty;
}
