
using System.ComponentModel.DataAnnotations;

namespace SupplyIQ.API.DTOs.Purchasing;

public class UpdateSupplierDto
{
    [Required(ErrorMessage = "Supplier name is required.")]
    [StringLength(150, MinimumLength = 2,
        ErrorMessage = "Supplier name must be between 2 and 150 characters.")]
    public string Name { get; set; } = string.Empty;

    [Phone(ErrorMessage = "Invalid phone number.")]
    [StringLength(30,
        ErrorMessage = "Phone cannot exceed 30 characters.")]
    public string? Phone { get; set; }

    [EmailAddress(ErrorMessage = "Invalid email address.")]
    [StringLength(150,
        ErrorMessage = "Email cannot exceed 150 characters.")]
    public string? Email { get; set; }

    public bool? IsActive { get; set; }
}
