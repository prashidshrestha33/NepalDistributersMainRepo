USE [NepalDistributers]
GO

-- 1. Insert into static_value_cataglog if it doesn't exist
IF NOT EXISTS (SELECT 1 FROM dbo.static_value_cataglog WHERE Catalog_Name = 'DeliveryStatus')
BEGIN
    INSERT INTO dbo.static_value_cataglog 
        (Catalog_Name, Catalog_Type, Catalog_Description, CatalogTitle, KeyTitle, DataTitle)
    VALUES 
        ('DeliveryStatus', 'System', 'Statuses for the Kanban Board and Track Order', 'Delivery Statuses', 'Status Name', 'Description')
END
GO

-- 2. Get the Catalog_id
DECLARE @CatalogId INT = (SELECT Catalog_id FROM dbo.static_value_cataglog WHERE Catalog_Name = 'DeliveryStatus')

-- 3. Insert static values if they don't exist
IF NOT EXISTS (SELECT 1 FROM dbo.static_value WHERE Catalog_id = @CatalogId)
BEGIN
    INSERT INTO dbo.static_value (Catalog_id, static_value, static_data, display_order)
    VALUES 
        (@CatalogId, 'Inprogress', 'Order Confirmed', 1),
        (@CatalogId, 'Out for Delivery', 'The order is on its way to your destination.', 2),
        (@CatalogId, 'Delivered (Payment Received)', 'The order has been successfully delivered and paid.', 3),
        (@CatalogId, 'Delivery Completed', 'The order has been successfully delivered.', 4)
END
GO
