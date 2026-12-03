-- Inventory app database setup (SQL Server LocalDB)
-- Run in Visual Studio: SQL Server Object Explorer > right-click (localdb)\MSSQLLocalDB > New Query.
-- Safe to run more than once: it only creates things that don't exist yet.

IF DB_ID('InventoryDB') IS NULL
BEGIN
    CREATE DATABASE InventoryDB;
END
GO

USE InventoryDB;
GO

IF OBJECT_ID('dbo.Inventory', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Inventory
    (
        Id          INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        ItemName    NVARCHAR(100)     NOT NULL,
        ItemCode    NVARCHAR(50)      NOT NULL,
        Quantity    INT               NOT NULL,
        CreatedDate DATETIME          NULL,
        LastUpdated DATETIME          NULL,
        CONSTRAINT UQ_Inventory_ItemCode UNIQUE (ItemCode)
    );
END
GO
