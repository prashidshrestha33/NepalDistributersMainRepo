-- ============================================================
-- Fix: sp_GetBuyerQuotations
-- Old SP referenced wrong columns (order_item_id, product_id,
-- quantity, unit_rate, delevery_charge on dbo.quotes which
-- don't exist there — they are in dbo.quote_items).
--
-- New Design:
--   Returns flat rows (one per quote_item) with order info
--   so the Angular component can group by ORDER.
--   Each row carries: OrderId, OrderNumber + quote header +
--   individual item detail → Angular groups by orderId.
--
-- Result Set 1: Open quotes (Inbox) - within 24h
-- Result Set 2: Historical quotes (approved/rejected)
-- ============================================================

USE [NepalDistributers]
GO

CREATE OR ALTER PROCEDURE [dbo].[sp_GetBuyerQuotations]
    @BuyerCompanyId BIGINT
AS
BEGIN
    SET NOCOUNT ON;

    -- =====================================================
    -- RESULT SET 1: INBOX (Open quotes within last 24 hrs)
    -- One row per quote_item so Angular can show all items.
    -- Ordered by order, then cheapest unit rate first.
    -- =====================================================
    SELECT
        o.id                                    AS OrderId,
        o.order_number                          AS OrderNumber,
        o.created_at                            AS OrderCreatedAt,
        q.id                                    AS QuoteId,
        q.quote_number                          AS QuoteNumber,
        q.shipping_charge                       AS DeliveryCharge,
        q.status                                AS QuoteStatus,
        q.created_at                            AS QuoteCreatedAt,
        qi.id                                   AS QuoteItemId,
        qi.product_id                           AS ProductId,
        COALESCE(oi.product_name, p.name, 'Unknown Product') AS ProductName,
        qi.quantity                             AS QuotedQuantity,
        qi.unit_rate                            AS UnitRate,
        qi.total_amount                         AS TotalAmount
    FROM dbo.quotes q
    INNER JOIN dbo.orders o     ON o.id = q.order_id
    INNER JOIN dbo.quote_items qi ON qi.quote_id = q.id
    LEFT  JOIN dbo.products p   ON p.id = qi.product_id
    LEFT  JOIN dbo.order_items oi
                                ON oi.order_id = o.id
                               AND oi.product_id = qi.product_id
    WHERE o.buyer_company_id = @BuyerCompanyId
      AND q.status = 'open'
      AND q.created_at >= DATEADD(HOUR, -24, SYSDATETIMEOFFSET())
    ORDER BY o.created_at DESC, q.id ASC, qi.unit_rate ASC;


    -- =====================================================
    -- RESULT SET 2: HISTORY (Approved or Rejected quotes)
    -- =====================================================
    SELECT
        o.id                                    AS OrderId,
        o.order_number                          AS OrderNumber,
        o.created_at                            AS OrderCreatedAt,
        q.id                                    AS QuoteId,
        q.quote_number                          AS QuoteNumber,
        q.shipping_charge                       AS DeliveryCharge,
        q.status                                AS QuoteStatus,
        q.created_at                            AS QuoteCreatedAt,
        qi.id                                   AS QuoteItemId,
        qi.product_id                           AS ProductId,
        COALESCE(oi.product_name, p.name, 'Unknown Product') AS ProductName,
        qi.quantity                             AS QuotedQuantity,
        qi.unit_rate                            AS UnitRate,
        qi.total_amount                         AS TotalAmount
    FROM dbo.quotes q
    INNER JOIN dbo.orders o     ON o.id = q.order_id
    INNER JOIN dbo.quote_items qi ON qi.quote_id = q.id
    LEFT  JOIN dbo.products p   ON p.id = qi.product_id
    LEFT  JOIN dbo.order_items oi
                                ON oi.order_id = o.id
                               AND oi.product_id = qi.product_id
    WHERE o.buyer_company_id = @BuyerCompanyId
      AND q.status IN ('approved', 'rejected')
    ORDER BY q.created_at DESC, o.id ASC;
END
GO
