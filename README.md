# Inventory Console App

A C# console application for managing stock, backed by SQL Server LocalDB.

## Features

- Add, view, search, update and delete inventory items
- Low stock report (threshold is set by `LowStockThreshold` in `Program.cs`)
- Export the inventory to a CSV file
- Dashboard with total records, total quantity, low stock count and average quantity
- Item codes are stored in upper case and must be unique
- Parameterized SQL queries and friendly error messages for database and file problems

## Requirements

- Windows with Visual Studio (any recent version with the .NET desktop workload)
- SQL Server LocalDB (installed with Visual Studio's data storage and processing workload)
- NuGet package: `Microsoft.Data.SqlClient`

## Setup

1. Clone the repository and open the project in Visual Studio.
2. Restore NuGet packages (Visual Studio does this automatically on build).
3. Open **View > SQL Server Object Explorer**, right-click `(localdb)\MSSQLLocalDB`, choose **New Query**, then paste and run `setup.sql`. This creates the `InventoryDB` database and the `dbo.Inventory` table.
4. Press **F5** to run the app.

The connection string in `Program.cs` points to `(localdb)\MSSQLLocalDB`. Change it if your server is different.

## Database

| Column      | Type          | Notes                   |
|-------------|---------------|-------------------------|
| Id          | INT           | Identity, primary key   |
| ItemName    | NVARCHAR(100) | Required                |
| ItemCode    | NVARCHAR(50)  | Required, unique        |
| Quantity    | INT           | Required, 0 or higher   |
| CreatedDate | DATETIME      | Set when the item is added |
| LastUpdated | DATETIME      | Set on add and on quantity update |

## Possible next steps

- Move the database code into a separate repository class
- Store the connection string in a config file
- Add a restock option and search by name
