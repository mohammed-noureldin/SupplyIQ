namespace SupplyIQ.API.Constants;

/// <summary>
/// Compile-time constants for SupplyIQ's 3 fixed RBAC roles shared across Team 1 and Team 2.
/// Using const strings lets controllers write [Authorize(Roles = AppRoles.Manager)] safely.
/// </summary>
public static class AppRoles
{
    public const string Manager = "Manager";
    public const string PurchasingOfficer = "PurchasingOfficer";
    public const string WarehouseKeeper = "WarehouseKeeper";

    public static readonly string[] All =
    {
        Manager,
        PurchasingOfficer,
        WarehouseKeeper
    };
}
