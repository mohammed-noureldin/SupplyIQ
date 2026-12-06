using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SupplyIQ.API.DTOs.Users;

/// <summary>
/// Payload used by a Company Manager to activate or deactivate a staff account.
/// </summary>
public class UpdateUserStatusDto
{
    [Required]
    [JsonRequired]
    public bool IsActive { get; set; }
}
