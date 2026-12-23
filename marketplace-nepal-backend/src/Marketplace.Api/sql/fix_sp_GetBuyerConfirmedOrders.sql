-- ============================================================
-- New Stored Procedure: sp_GetBuyerConfirmedOrders
-- Purpose: Retrieves confirmed purchase orders along with their 
--          items for a specific buyer.
-- Used by: /management/orders/track page to track confirmed POs.
-- ============================================================

USE [NepalDistributers]
GO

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
        pi.ImageName AS ProductImageUrl,
        coi.confirmed_quantity AS Quantity,
        coi.unit_rate AS UnitRate,
        coi.total_item_price AS ItemTotal
    FROM dbo.confirmed_orders co
    INNER JOIN dbo.confirmed_order_items coi ON co.id = coi.confirmed_order_id
    INNER JOIN dbo.products p ON coi.product_id = p.id
    LEFT JOIN dbo.ProductImages pi ON p.id = pi.ProductId AND pi.IsDefault = 1
    WHERE co.buyer_company_id = @BuyerCompanyId
    ORDER BY co.created_at DESC;
END
GO
