namespace SupplyIQ.API.Entities.Enums;

/// <summary>
/// Defines the direction of every inventory change recorded in the audit log.
/// Used on: StockMovements.MovementType.
/// Stored as readable text ("IN", "OUT", "TRANSFER") in SQL Server via Fluent API.
/// </summary>
public enum MovementType
{
    /// <summary>
    /// Stock enters a warehouse (receiving a shipment or initial stock load).
    /// Requires ToWarehouseId; FromWarehouseId must be NULL.
    /// </summary>
    IN,

    /// <summary>
    /// Stock leaves a warehouse for consumption, issue, or write-off.
    /// Requires FromWarehouseId; ToWarehouseId must be NULL.
    /// Used by Team 2 to calculate average daily consumption.
    /// </summary>
    OUT,

    /// <summary>
    /// Stock moves between two warehouses in the same company.
    /// Requires both FromWarehouseId and ToWarehouseId (must be different).
    /// Excluded from consumption calculations because total company stock stays the same.
    /// </summary>
    TRANSFER
}
