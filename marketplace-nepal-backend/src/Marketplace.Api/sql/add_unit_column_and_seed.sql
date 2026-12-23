-- ============================================================
-- 1. Add unit column to products table
-- ============================================================
IF NOT EXISTS (
    SELECT * 
    FROM sys.columns 
    WHERE object_id = OBJECT_ID('dbo.products') 
      AND name = 'unit'
)
BEGIN
    ALTER TABLE dbo.products ADD unit NVARCHAR(50) NULL;
END
GO

-- ============================================================
-- 2. Seed 'units' static value catalog and values
-- ============================================================
IF NOT EXISTS (
    SELECT 1 
    FROM dbo.static_value_cataglog 
    WHERE Catalog_Name = 'units'
)
BEGIN
    -- Insert Catalog
    INSERT INTO dbo.static_value_cataglog 
    (Catalog_Name, Catalog_Type, Catalog_Description, CatalogTitle, KeyTitle, DataTitle)
    VALUES 
    ('units', 'units', 'Product measurement unit types', 'Units', 'Unit', 'Details');

    DECLARE @CatalogId BIGINT = SCOPE_IDENTITY();

    -- Insert Static Values
    INSERT INTO dbo.static_value 
    (Catalog_id, static_value, static_data, display_order)
    VALUES 
    (@CatalogId, 'pcs', 'Pieces', 1),
    (@CatalogId, 'kg', 'Kilograms', 2),
    (@CatalogId, 'litre', 'Litres', 3),
    (@CatalogId, 'meter', 'Meters', 4),
    (@CatalogId, 'box', 'Boxes', 5),
    (@CatalogId, 'pack', 'Packs', 6);
END
GO
