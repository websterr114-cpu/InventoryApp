using System;
using System.Collections.Generic;
using System.IO;
using Microsoft.Data.SqlClient;

// Program only deals with the console: menus, prompts and printing.
// Everything that touches the database is in InventoryRepository.
class Program
{
    static readonly string connectionString =
        @"Server=(localdb)\MSSQLLocalDB;Database=InventoryDB;Trusted_Connection=True;";

    static readonly InventoryRepository repository = new InventoryRepository(connectionString);

    // One place to change what "low stock" means (used by the report and the dashboard).
    const int LowStockThreshold = 5;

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
        if (repository.ItemCodeExists(itemCode))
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

        if (repository.Add(inventoryItem))
        {
            Console.WriteLine("\nItem Added Successfully!");
        }
        else
        {
            Console.WriteLine("\nItem Code already exists!");
        }
    }

    static void SearchItem()
    {
        string searchCode = ReadItemCode("Enter Item Code: ");

        Console.WriteLine($"Searching for: {searchCode}");

        InventoryItem item = repository.GetByCode(searchCode);

        if (item == null)
        {
            Console.WriteLine("Item not found.");
            return;
        }

        Console.WriteLine("\nItem Found!");
        Console.WriteLine($"Name: {item.ItemName} | Code: {item.ItemCode} | Quantity: {item.Quantity}");
    }

    static void UpdateQuantity()
    {
        string itemCode = ReadItemCode("Enter Item Code: ");

        int newQuantity = ReadQuantity("Enter New Quantity: ");

        if (repository.UpdateQuantity(itemCode, newQuantity))
        {
            Console.WriteLine("\nQuantity updated successfully!");
        }
        else
        {
            Console.WriteLine("\nItem code not found.");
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

        if (repository.Delete(itemCode))
        {
            Console.WriteLine("\nItem deleted successfully!");
        }
        else
        {
            Console.WriteLine("\nItem code not found.");
        }
    }

    static void LowStockReport()
    {
        List<InventoryItem> items = repository.GetLowStock(LowStockThreshold);

        Console.WriteLine("\n=== LOW STOCK REPORT ===");

        if (items.Count == 0)
        {
            Console.WriteLine("No low-stock items found.");
            return;
        }

        foreach (InventoryItem item in items)
        {
            Console.WriteLine($"Name: {item.ItemName} | Code: {item.ItemCode} | Quantity: {item.Quantity}");
        }
    }

    static void DisplayInventory()
    {
        List<InventoryItem> items = repository.GetAll();

        Console.WriteLine("\n=== INVENTORY LIST ===");

        if (items.Count == 0)
        {
            Console.WriteLine("No inventory items found.");
            return;
        }

        foreach (InventoryItem item in items)
        {
            Console.WriteLine($"Name: {item.ItemName} | Code: {item.ItemCode} | Quantity: {item.Quantity} | Created: {item.CreatedDate} | Updated: {item.LastUpdated}");
        }
    }

    static void ExportToCsv()
    {
        string filePath = "InventoryExport.csv";

        List<InventoryItem> items = repository.GetAll();

        using (StreamWriter writer = new StreamWriter(filePath))
        {
            writer.WriteLine("ItemName,ItemCode,Quantity,CreatedDate,LastUpdated");

            foreach (InventoryItem item in items)
            {
                writer.WriteLine(string.Join(",",
                    CsvEscape(item.ItemName),
                    CsvEscape(item.ItemCode),
                    CsvEscape(item.Quantity),
                    CsvEscape(item.CreatedDate),
                    CsvEscape(item.LastUpdated)));
            }
        }

        Console.WriteLine($"\nInventory exported successfully to {Path.GetFullPath(filePath)}");
    }

    static void InventoryDashboard()
    {
        InventoryStats stats = repository.GetStats(LowStockThreshold);

        Console.WriteLine("\n=== INVENTORY DASHBOARD ===");
        Console.WriteLine($"Total Inventory Records : {stats.TotalRecords}");
        Console.WriteLine($"Total Stock Quantity    : {stats.TotalQuantity}");
        Console.WriteLine($"Low Stock Items         : {stats.LowStockItems}");
        Console.WriteLine($"Average Quantity        : {stats.AverageQuantity:F2}");
    }
}
