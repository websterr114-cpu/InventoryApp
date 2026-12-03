using System;
using System.Collections.Generic;
using System.Data;
using Microsoft.Data.SqlClient;

// All database work lives here. It never reads from or writes to the console:
// it takes values in and hands results back, and Program decides how to show them.
public class InventoryRepository
{
    // IMPORTANT: these must match your table's column definitions.
    private const int ItemNameSize = 100;
    private const int ItemCodeSize = 50;

    // SQL Server error numbers for "duplicate value in a unique column/index".
    private const int SqlErrorUniqueConstraint = 2627;
    private const int SqlErrorUniqueIndex = 2601;

    private const string SelectColumns = "ItemName, ItemCode, Quantity, CreatedDate, LastUpdated";

    private readonly string _connectionString;

    public InventoryRepository(string connectionString)
    {
        _connectionString = connectionString;
    }

    // ---------- Reading ----------

    public bool ItemCodeExists(string itemCode)
    {
        using (SqlConnection connection = OpenConnection())
        {
            string query = "SELECT COUNT(*) FROM dbo.Inventory WHERE ItemCode = @ItemCode";

            using (SqlCommand command = new SqlCommand(query, connection))
            {
                AddCodeParameter(command, itemCode);

                return Convert.ToInt32(command.ExecuteScalar()) > 0;
            }
        }
    }

    // Returns the item, or null if the code doesn't exist.
    public InventoryItem GetByCode(string itemCode)
    {
        using (SqlConnection connection = OpenConnection())
        {
            string query = $@"SELECT {SelectColumns}
                              FROM dbo.Inventory
                              WHERE ItemCode = @ItemCode";

            using (SqlCommand command = new SqlCommand(query, connection))
            {
                AddCodeParameter(command, itemCode);

                List<InventoryItem> items = ReadItems(command);

                return items.Count > 0 ? items[0] : null;
            }
        }
    }

    public List<InventoryItem> GetAll()
    {
        using (SqlConnection connection = OpenConnection())
        {
            string query = $@"SELECT {SelectColumns}
                              FROM dbo.Inventory
                              ORDER BY ItemName";

            using (SqlCommand command = new SqlCommand(query, connection))
            {
                return ReadItems(command);
            }
        }
    }

    public List<InventoryItem> GetLowStock(int threshold)
    {
        using (SqlConnection connection = OpenConnection())
        {
            string query = $@"SELECT {SelectColumns}
                              FROM dbo.Inventory
                              WHERE Quantity <= @Threshold
                              ORDER BY Quantity ASC";

            using (SqlCommand command = new SqlCommand(query, connection))
            {
                AddThresholdParameter(command, threshold);

                return ReadItems(command);
            }
        }
    }

    public InventoryStats GetStats(int lowStockThreshold)
    {
        using (SqlConnection connection = OpenConnection())
        {
            string query = @"SELECT COUNT(*),
                                    ISNULL(SUM(Quantity), 0),
                                    ISNULL(SUM(CASE WHEN Quantity <= @Threshold THEN 1 ELSE 0 END), 0),
                                    ISNULL(AVG(CAST(Quantity AS FLOAT)), 0)
                             FROM dbo.Inventory";

            using (SqlCommand command = new SqlCommand(query, connection))
            {
                AddThresholdParameter(command, lowStockThreshold);

                using (SqlDataReader reader = command.ExecuteReader())
                {
                    reader.Read();

                    return new InventoryStats
                    {
                        TotalRecords = reader.GetInt32(0),
                        TotalQuantity = reader.GetInt32(1),
                        LowStockItems = reader.GetInt32(2),
                        AverageQuantity = reader.GetDouble(3)
                    };
                }
            }
        }
    }

    // ---------- Writing ----------

    // Returns true if the item was saved, false if the code already exists.
    // Any other database problem is thrown so the caller can report it.
    public bool Add(InventoryItem item)
    {
        try
        {
            using (SqlConnection connection = OpenConnection())
            {
                string query = @"INSERT INTO dbo.Inventory
                                 (ItemName, ItemCode, Quantity, CreatedDate, LastUpdated)
                                 VALUES
                                 (@ItemName, @ItemCode, @Quantity, GETDATE(), GETDATE())";

                using (SqlCommand command = new SqlCommand(query, connection))
                {
                    command.Parameters.Add("@ItemName", SqlDbType.NVarChar, ItemNameSize).Value = item.ItemName;
                    AddCodeParameter(command, item.ItemCode);
                    AddQuantityParameter(command, item.Quantity);

                    command.ExecuteNonQuery();
                }
            }

            return true;
        }
        catch (SqlException ex) when (ex.Number == SqlErrorUniqueConstraint || ex.Number == SqlErrorUniqueIndex)
        {
            // The unique constraint caught a duplicate code.
            return false;
        }
    }

    // Returns true if an item was updated, false if the code wasn't found.
    public bool UpdateQuantity(string itemCode, int newQuantity)
    {
        using (SqlConnection connection = OpenConnection())
        {
            string query = @"UPDATE dbo.Inventory
                             SET Quantity = @Quantity, LastUpdated = GETDATE()
                             WHERE ItemCode = @ItemCode";

            using (SqlCommand command = new SqlCommand(query, connection))
            {
                AddQuantityParameter(command, newQuantity);
                AddCodeParameter(command, itemCode);

                return command.ExecuteNonQuery() > 0;
            }
        }
    }

    // Returns true if an item was deleted, false if the code wasn't found.
    public bool Delete(string itemCode)
    {
        using (SqlConnection connection = OpenConnection())
        {
            string query = "DELETE FROM dbo.Inventory WHERE ItemCode = @ItemCode";

            using (SqlCommand command = new SqlCommand(query, connection))
            {
                AddCodeParameter(command, itemCode);

                return command.ExecuteNonQuery() > 0;
            }
        }
    }

    // ---------- Private helpers ----------

    private SqlConnection OpenConnection()
    {
        SqlConnection connection = new SqlConnection(_connectionString);

        try
        {
            connection.Open();
            return connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    // Runs a SELECT and turns every row into an InventoryItem.
    private static List<InventoryItem> ReadItems(SqlCommand command)
    {
        List<InventoryItem> items = new List<InventoryItem>();

        using (SqlDataReader reader = command.ExecuteReader())
        {
            int nameColumn = reader.GetOrdinal("ItemName");
            int codeColumn = reader.GetOrdinal("ItemCode");
            int quantityColumn = reader.GetOrdinal("Quantity");
            int createdColumn = reader.GetOrdinal("CreatedDate");
            int updatedColumn = reader.GetOrdinal("LastUpdated");

            while (reader.Read())
            {
                items.Add(new InventoryItem
                {
                    ItemName = reader.GetString(nameColumn),
                    ItemCode = reader.GetString(codeColumn),
                    Quantity = reader.GetInt32(quantityColumn),
                    CreatedDate = reader.IsDBNull(createdColumn) ? (DateTime?)null : reader.GetDateTime(createdColumn),
                    LastUpdated = reader.IsDBNull(updatedColumn) ? (DateTime?)null : reader.GetDateTime(updatedColumn)
                });
            }
        }

        return items;
    }

    private static void AddCodeParameter(SqlCommand command, string itemCode)
    {
        command.Parameters.Add("@ItemCode", SqlDbType.NVarChar, ItemCodeSize).Value = itemCode;
    }

    private static void AddQuantityParameter(SqlCommand command, int quantity)
    {
        command.Parameters.Add("@Quantity", SqlDbType.Int).Value = quantity;
    }

    private static void AddThresholdParameter(SqlCommand command, int threshold)
    {
        command.Parameters.Add("@Threshold", SqlDbType.Int).Value = threshold;
    }
}
