namespace SupplyIQ.API.DTOs.Purchasing;

public class SupplierDto
{
    public int SupplierId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string? Phone { get; set; }

    public string? Email { get; set; }

    public bool IsActive { get; set; }
}