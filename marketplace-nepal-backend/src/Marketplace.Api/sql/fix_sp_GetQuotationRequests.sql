-- ============================================================
-- Fix: sp_GetQuotationRequests
-- Updates:
--   1. Filters by seller's category access (only shows accessible items).
--   2. Hides items the seller has already quoted.
--   3. Calculates Remaining Quantity (original requested quantity minus 
--      confirmed/approved quantities from confirmed purchase orders).
--   4. Excludes items that are fully confirmed/fulfilled (RemainingQuantity <= 0).
--   5. Returns the remaining quantity as RequestedQuantity so the maximum limits
--      are automatically respected.
--   6. Correctly maps ProductImageUrl to match the C# DTO property name.
--
-- Run this on the server DB.
-- ============================================================

USE [NepalDistributers]
GO

CREATE OR ALTER PROCEDURE [dbo].[sp_GetQuotationRequests]
    @SellerCompanyId BIGINT
AS
BEGIN
    SET NOCOUNT ON;

    -- Use ROW_NUMBER() to deduplicate in case a JOIN causes
    -- the same order_item to appear more than once per seller.
    WITH RankedItems AS (
        SELECT
            oi.id                       AS OrderItemId,
            o.id                        AS OrderId,
            o.order_number              AS OrderNumber,
            o.created_at                AS CreatedAt,
            o.shipping_address          AS ShippingAddress,
            o.google_map_location       AS GoogleMapLocation,
            o.status                    AS Status,
            p.name                      AS ProductName,
            p.id                        AS ProductId,
            (SELECT TOP 1 ImageName FROM dbo.ProductImages WHERE ProductId = p.id ORDER BY IsDefault DESC, id ASC) AS ProductImageUrl,
            
            -- Calculate Remaining Quantity = Requested - Confirmed
            oi.quantity - COALESCE((
                SELECT SUM(coi.confirmed_quantity)
                FROM dbo.confirmed_orders co
                INNER JOIN dbo.confirmed_order_items coi ON co.id = coi.confirmed_order_id
                WHERE co.rfq_order_id = o.id
                  AND coi.product_id = oi.product_id
                  AND co.status <> 'cancelled'
            ), 0)                       AS RemainingQuantity,
            
            p.unit                      AS Unit,
            ROW_NUMBER() OVER (
                PARTITION BY oi.id, o.id    -- deduplicate per order item
                ORDER BY o.created_at DESC
            ) AS rn
        FROM dbo.orders o
        INNER JOIN dbo.order_items oi   ON oi.order_id = o.id
        INNER JOIN dbo.products p       ON p.id = oi.product_id
        INNER JOIN dbo.companies_category_assigned cca
                                        ON cca.category_id = p.category_id
                                       AND cca.company_id = @SellerCompanyId
        WHERE o.status NOT IN ('cancelled', 'delivered')
          -- Filter: The seller HAS NOT sent a quotation for this order item yet
          AND NOT EXISTS (
              SELECT 1 
              FROM dbo.quotes q
              INNER JOIN dbo.quote_items qi ON q.id = qi.quote_id
              WHERE q.order_id = o.id 
                AND q.quoted_by = @SellerCompanyId
                AND qi.product_id = oi.product_id
          )
    )
    SELECT
        OrderItemId,
        OrderId,
        OrderNumber,
        CreatedAt,
        ShippingAddress,
        GoogleMapLocation,
        Status,
        ProductName,
        ProductId,
        ProductImageUrl,
        RemainingQuantity AS RequestedQuantity, -- Return remaining quantity as RequestedQuantity
        Unit,
        NULL AS QuotedBy
    FROM RankedItems
    WHERE rn = 1
      AND RemainingQuantity > 0 -- Only show items with positive remaining quantity
    ORDER BY CreatedAt DESC;
END
GO
