-- ============================================================
-- Fix: sp_GetBuyerConfirmedOrders & sp_GetSellerConfirmedOrders
-- Root Cause: LEFT JOIN dbo.ProductImages pi ON p.id = pi.ProductId AND pi.IsDefault = 1
--             returns multiple rows for a single product if multiple images exist
--             with IsDefault = 1 or if data is duplicated, causing order items
--             to show up multiple times (e.g. 3 times) in the UI.
--
-- Solution: 
--   Replace the LEFT JOIN with a safe subquery:
--   (SELECT TOP 1 ImageName FROM dbo.ProductImages WHERE ProductId = p.id ORDER BY IsDefault DESC, id ASC) AS ProductImageUrl
--
-- Run this on the server DB.
-- ============================================================

USE [NepalDistributers]
GO

-- 1. Update Buyer Stored Procedure
CREATE OR ALTER PROCEDURE dbo.sp_GetBuyerConfirmedOrders
    @BuyerCompanyId BIGINT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT 
        -- Grouping Master Header
        co.id AS OrderId,
        co.purchase_order_number AS PoNumber,
        co.shipping_address AS ShippingAddress,
        co.grand_total_amount AS TotalAmount,
        co.status AS Status,
        co.created_at AS CreatedAt,
        
        -- Items specific to this PO (splitOn starts here)
        coi.id AS ItemId,
        p.name AS ProductName,
        (SELECT TOP 1 ImageName FROM dbo.ProductImages WHERE ProductId = p.id ORDER BY IsDefault DESC, id ASC) AS ProductImageUrl,
        coi.confirmed_quantity AS Quantity,
        coi.unit_rate AS UnitRate,
        coi.total_item_price AS ItemTotal
    FROM dbo.confirmed_orders co
    INNER JOIN dbo.confirmed_order_items coi ON co.id = coi.confirmed_order_id
    INNER JOIN dbo.products p ON coi.product_id = p.id
    WHERE co.buyer_company_id = @BuyerCompanyId
    ORDER BY co.created_at DESC;
END
GO

-- 2. Update Seller Stored Procedure
CREATE OR ALTER PROCEDURE dbo.sp_GetSellerConfirmedOrders
    @SellerCompanyId BIGINT
AS
BEGIN
    SET NOCOUNT ON;

    SELECT 
        -- Grouping Master Header
        co.id AS OrderId,
        co.purchase_order_number AS PoNumber,
        co.shipping_address AS ShippingAddress,
        co.grand_total_amount AS TotalAmount,
        co.status AS Status,
        co.created_at AS CreatedAt,
        
        -- Items specific to this PO (splitOn starts here)
        coi.id AS ItemId,
        p.name AS ProductName,
        (SELECT TOP 1 ImageName FROM dbo.ProductImages WHERE ProductId = p.id ORDER BY IsDefault DESC, id ASC) AS ProductImageUrl,
        coi.confirmed_quantity AS Quantity,
        coi.unit_rate AS UnitRate,
        coi.total_item_price AS ItemTotal
    FROM dbo.confirmed_orders co
    INNER JOIN dbo.confirmed_order_items coi ON co.id = coi.confirmed_order_id
    INNER JOIN dbo.products p ON coi.product_id = p.id
    WHERE co.seller_company_id = @SellerCompanyId
    ORDER BY co.created_at DESC;
END
GO
