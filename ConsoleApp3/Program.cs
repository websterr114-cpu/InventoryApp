using System;
using System.Data;
using System.IO;
using Microsoft.Data.SqlClient;

/*
 * RUN THIS ONCE in SQL Server (Visual Studio > View > SQL Server Object Explorer,
 * right-click InventoryDB > New Query). It stops duplicate item codes at the database level.
 *
 *   -- Make existing codes upper case so they match the new behaviour:
 *   UPDATE dbo.Inventory SET ItemCode = UPPER(ItemCode);
 *
 *   ALTER TABLE dbo.Inventory
 *   ADD CONSTRAINT UQ_Inventory_ItemCode UNIQUE (ItemCode);
 *
 * If the UPDATE or ALTER fails, you probably have two rows with the same code already.
 * Fix or delete the duplicates first.
 */

public class InventoryItem
{
    public string ItemName { get; set; }
    public string ItemCode { get; set; }
    public int Quantity { get; set; }
}

class Program
{
    static readonly string connectionString =
        @"Server=(localdb)\MSSQLLocalDB;Database=InventoryDB;Trusted_Connection=True;";

    // One place to change what "low stock" means (used by the report and the dashboard).
    const int LowStockThreshold = 5;

    // SQL Server error numbers for "duplicate value in a unique column/index".
    const int SqlErrorUniqueConstraint = 2627;
    const int SqlErrorUniqueIndex = 2601;

    // IMPORTANT: change these sizes to match your table's column definitions.
    const int ItemNameSize = 100;
    const int ItemCodeSize = 50;

    static void Main()
    {
        while (true)
        {
            Console.WriteLine("\n=== INVENTORY MENU ===");
            Console.WriteLine("1. Add Item");
            Console.WriteLine("2. View Inventory");
            Console.WriteLine("3. Search Item");
            Console.WriteLine("4. Update Quantity");
            Console.WriteLine("5. Delete Item");
            Console.WriteLine("6. Low Stock Report");
            Console.WriteLine("7. Export Inventory CSV");
            Console.WriteLine("8. Inventory Dashboard");
            Console.WriteLine("9. Exit");

            Console.Write("Choose Option: ");
            string choice = ReadText();

            // If anything goes wrong with the database or the file system,
            // show a friendly message instead of crashing the whole program.
            try
            {
                switch (choice)
                {
                    case "1": AddItem(); break;
                    case "2": DisplayInventory(); break;
                    case "3": SearchItem(); break;
                    case "4": UpdateQuantity(); break;
                    case "5": DeleteItem(); break;
                    case "6": LowStockReport(); break;
                    case "7": ExportToCsv(); break;
                    case "8": InventoryDashboard(); break;
                    case "9": return;
                    default:
                        Console.WriteLine("Invalid Option");
                        break;
                }
            }
            catch (SqlException ex)
            {
                Console.WriteLine($"\nDatabase error: {ex.Message}");
                Console.WriteLine("Check that LocalDB is running and that dbo.Inventory exists.");
            }
            catch (IOException ex)
            {
                Console.WriteLine($"\nFile error: {ex.Message}");
                Console.WriteLine("If the CSV is open in Excel, close it and try again.");
            }
        }
    }

    // ---------- Input helpers ----------

    // Reads a line and makes sure we never get null or stray spaces.
    static string ReadText()
    {
        return (Console.ReadLine() ?? "").Trim();
    }

    // Item codes are stored in upper case so "abc1" and "ABC1" are always the same item.
    static string ReadItemCode(string prompt)
    {
        Console.Write(prompt);
        return ReadText().ToUpperInvariant();
    }

    // Keeps asking until the user types a whole number that is 0 or higher.
    static int ReadQuantity(string prompt)
    {
        Console.Write(prompt);

        int quantity;
        while (!int.TryParse(ReadText(), out quantity) || quantity < 0)
        {
            Console.Write("Please enter a valid number (0 or higher): ");
        }

        return quantity;
    }

    // Wraps a value in quotes if it contains a comma, quote or line break,
    // so it can't break the columns in the CSV file.
    static string CsvEscape(object value)
    {
        string text = Convert.ToString(value) ?? "";

        if (text.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0)
        {
            text = "\"" + text.Replace("\"", "\"\"") + "\"";
        }

        return text;
    }

    // ---------- Parameter helpers (explicit types instead of AddWithValue) ----------

    static void AddCodeParameter(SqlCommand command, string itemCode)
    {
        command.Parameters.Add("@ItemCode", SqlDbType.NVarChar, ItemCodeSize).Value = itemCode;
    }

    static void AddQuantityParameter(SqlCommand command, int quantity)
    {
        command.Parameters.Add("@Quantity", SqlDbType.Int).Value = quantity;
    }

    static void AddThresholdParameter(SqlCommand command)
    {
        command.Parameters.Add("@Threshold", SqlDbType.Int).Value = LowStockThreshold;
    }

    // ---------- Menu actions ----------

    static void AddItem()
    {
        Console.Write("Enter Item Name: ");
        string itemName = ReadText();

        string itemCode = ReadItemCode("Enter Item Code: ");

        if (string.IsNullOrWhiteSpace(itemName) || string.IsNullOrWhiteSpace(itemCode))
        {
            Console.WriteLine("\nItem name and code cannot be empty.");
            return;
        }

        // Friendly early check. The database constraint is the real safety net.
        if (ItemCodeExists(itemCode))
        {
            Console.WriteLine("\nItem Code already exists!");
            return;
        }

        int quantity = ReadQuantity("Enter Quantity: ");

        InventoryItem inventoryItem = new InventoryItem()
        {
            ItemName = itemName,
            ItemCode = itemCode,
            Quantity = quantity
        };

        bool saved = SaveToDatabase(inventoryItem);

        if (saved)
        {
            Console.WriteLine("\nItem Added Successfully!");
        }
        else
        {
            Console.WriteLine("\nItem Code already exists!");
        }
    }

    private static bool ItemCodeExists(string itemCode)
    {
        using (SqlConnection connection = new SqlConnection(connectionString))
        {
            connection.Open();

            string query = "SELECT COUNT(*) FROM dbo.Inventory WHERE ItemCode = @ItemCode";

            using (SqlCommand command = new SqlCommand(query, connection))
            {
                AddCodeParameter(command, itemCode);

                int count = Convert.ToInt32(command.ExecuteScalar());

                return count > 0;
            }
        }
    }

    static void SearchItem()
    {
        string searchCode = ReadItemCode("Enter Item Code: ");

        Console.WriteLine($"Searching for: {searchCode}");

        using (SqlConnection connection = new SqlConnection(connectionString))
        {
            connection.Open();

            string query = @"SELECT ItemName, ItemCode, Quantity
                             FROM dbo.Inventory
                             WHERE ItemCode = @ItemCode";

            using (SqlCommand command = new SqlCommand(query, connection))
            {
                AddCodeParameter(command, searchCode);

                using (SqlDataReader reader = command.ExecuteReader())
                {
                    if (reader.Read())
                    {
                        Console.WriteLine("\nItem Found!");
                        Console.WriteLine($"Name: {reader["ItemName"]} | Code: {reader["ItemCode"]} | Quantity: {reader["Quantity"]}");
                    }
                    else
                    {
                        Console.WriteLine("Item not found.");
                    }
                }
            }
        }
    }

    static void UpdateQuantity()
    {
        string itemCode = ReadItemCode("Enter Item Code: ");

        int newQuantity = ReadQuantity("Enter New Quantity: ");

        using (SqlConnection connection = new SqlConnection(connectionString))
        {
            connection.Open();

            string query = @"UPDATE dbo.Inventory
                             SET Quantity = @Quantity, LastUpdated = GETDATE()
                             WHERE ItemCode = @ItemCode";

            using (SqlCommand command = new SqlCommand(query, connection))
            {
                AddQuantityParameter(command, newQuantity);
                AddCodeParameter(command, itemCode);

                int rowsAffected = command.ExecuteNonQuery();

                if (rowsAffected > 0)
                {
                    Console.WriteLine("\nQuantity updated successfully!");
                }
                else
                {
                    Console.WriteLine("\nItem code not found.");
                }
            }
        }
    }

    static void DeleteItem()
    {
        string itemCode = ReadItemCode("Enter Item Code to delete: ");

        Console.Write($"Are you sure you want to delete '{itemCode}'? (y/n): ");
        if (!ReadText().Equals("y", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine("\nDelete cancelled.");
            return;
        }

        using (SqlConnection connection = new SqlConnection(connectionString))
        {
            connection.Open();

            string query = @"DELETE FROM dbo.Inventory WHERE ItemCode = @ItemCode";

            using (SqlCommand command = new SqlCommand(query, connection))
            {
                AddCodeParameter(command, itemCode);

                int rowsAffected = command.ExecuteNonQuery();

                if (rowsAffected > 0)
                {
                    Console.WriteLine("\nItem deleted successfully!");
                }
                else
                {
                    Console.WriteLine("\nItem code not found.");
                }
            }
        }
    }

    static void LowStockReport()
    {
        using (SqlConnection connection = new SqlConnection(connectionString))
        {
            connection.Open();

            string query = @"SELECT ItemName, ItemCode, Quantity
                             FROM dbo.Inventory
                             WHERE Quantity <= @Threshold
                             ORDER BY Quantity ASC";

            using (SqlCommand command = new SqlCommand(query, connection))
            {
                AddThresholdParameter(command);

                using (SqlDataReader reader = command.ExecuteReader())
                {
                    Console.WriteLine("\n=== LOW STOCK REPORT ===");

                    bool foundItems = false;

                    while (reader.Read())
                    {
                        foundItems = true;
                        Console.WriteLine($"Name: {reader["ItemName"]} | Code: {reader["ItemCode"]} | Quantity: {reader["Quantity"]}");
                    }

                    if (!foundItems)
                    {
                        Console.WriteLine("No low-stock items found.");
                    }
                }
            }
        }
    }

    // Returns true if the item was saved, false if the code already exists.
    // Any other database problem is thrown so Main can report it.
    static bool SaveToDatabase(InventoryItem item)
    {
        try
        {
            using (SqlConnection connection = new SqlConnection(connectionString))
            {
                connection.Open();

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
            // Someone else added the same code between our check and the insert,
            // or the check was skipped. The unique constraint caught it.
            return false;
        }
    }

    static void ExportToCsv()
    {
        string filePath = "InventoryExport.csv";

        using (SqlConnection connection = new SqlConnection(connectionString))
        {
            connection.Open();

            string query = @"SELECT ItemName, ItemCode, Quantity, CreatedDate, LastUpdated
                             FROM dbo.Inventory";

            using (SqlCommand command = new SqlCommand(query, connection))
            using (SqlDataReader reader = command.ExecuteReader())
            using (StreamWriter writer = new StreamWriter(filePath))
            {
                writer.WriteLine("ItemName,ItemCode,Quantity,CreatedDate,LastUpdated");

                while (reader.Read())
                {
                    writer.WriteLine(string.Join(",",
                        CsvEscape(reader["ItemName"]),
                        CsvEscape(reader["ItemCode"]),
                        CsvEscape(reader["Quantity"]),
                        CsvEscape(reader["CreatedDate"]),
                        CsvEscape(reader["LastUpdated"])));
                }
            }
        }

        Console.WriteLine($"\nInventory exported successfully to {Path.GetFullPath(filePath)}");
    }

    static void InventoryDashboard()
    {
        using (SqlConnection connection = new SqlConnection(connectionString))
        {
            connection.Open();

            string totalItemsQuery = "SELECT COUNT(*) FROM dbo.Inventory";
            string totalQuantityQuery = "SELECT ISNULL(SUM(Quantity), 0) FROM dbo.Inventory";
            string lowStockQuery = "SELECT COUNT(*) FROM dbo.Inventory WHERE Quantity <= @Threshold";
            string averageQuantityQuery = "SELECT ISNULL(AVG(CAST(Quantity AS FLOAT)), 0) FROM dbo.Inventory";

            int totalItems;
            int totalQuantity;
            int lowStockItems;
            double averageQuantity;

            using (SqlCommand command = new SqlCommand(totalItemsQuery, connection))
            {
                totalItems = Convert.ToInt32(command.ExecuteScalar());
            }

            using (SqlCommand command = new SqlCommand(totalQuantityQuery, connection))
            {
                totalQuantity = Convert.ToInt32(command.ExecuteScalar());
            }

            using (SqlCommand command = new SqlCommand(lowStockQuery, connection))
            {
                AddThresholdParameter(command);
                lowStockItems = Convert.ToInt32(command.ExecuteScalar());
            }

            using (SqlCommand command = new SqlCommand(averageQuantityQuery, connection))
            {
                averageQuantity = Convert.ToDouble(command.ExecuteScalar());
            }

            Console.WriteLine("\n=== INVENTORY DASHBOARD ===");
            Console.WriteLine($"Total Inventory Records : {totalItems}");
            Console.WriteLine($"Total Stock Quantity    : {totalQuantity}");
            Console.WriteLine($"Low Stock Items         : {lowStockItems}");
            Console.WriteLine($"Average Quantity        : {averageQuantity:F2}");
        }
    }

    static void DisplayInventory()
    {
        using (SqlConnection connection = new SqlConnection(connectionString))
        {
            connection.Open();

            string query = @"SELECT ItemName, ItemCode, Quantity, CreatedDate, LastUpdated
                             FROM dbo.Inventory
                             ORDER BY ItemName";

            using (SqlCommand command = new SqlCommand(query, connection))
            using (SqlDataReader reader = command.ExecuteReader())
            {
                Console.WriteLine("\n=== INVENTORY LIST ===");

                bool recordsFound = false;

                while (reader.Read())
                {
                    recordsFound = true;
                    Console.WriteLine($"Name: {reader["ItemName"]} | Code: {reader["ItemCode"]} | Quantity: {reader["Quantity"]} | Created: {reader["CreatedDate"]} | Updated: {reader["LastUpdated"]}");
                }

                if (!recordsFound)
                {
                    Console.WriteLine("No inventory items found.");
                }
            }
        }
    }
}
