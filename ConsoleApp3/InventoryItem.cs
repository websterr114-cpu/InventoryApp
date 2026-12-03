using System;

// One row of the dbo.Inventory table.
public class InventoryItem
{
    public string ItemName { get; set; }
    public string ItemCode { get; set; }
    public int Quantity { get; set; }

    // Nullable because these columns allow NULL in the database.
    public DateTime? CreatedDate { get; set; }
    public DateTime? LastUpdated { get; set; }
}

// The numbers shown on the dashboard.
public class InventoryStats
{
    public int TotalRecords { get; set; }
    public int TotalQuantity { get; set; }
    public int LowStockItems { get; set; }
    public double AverageQuantity { get; set; }
}