-- ============================================================
-- Fix: sp_SubmitBulkQuotation
-- Error: UNIQUE KEY violation on dbo.quotes.quote_number
-- Root cause: SP inserts one quotes row PER ITEM using the same
--             quote_number, violating the UNIQUE constraint.
--
-- Correct design:
--   1. Insert ONE row into dbo.quotes  (master header)
--   2. Insert N rows into dbo.quote_items (one per item)
--
-- Run this on the server DB.
-- ============================================================

USE [NepalDistributers]
GO

CREATE OR ALTER PROCEDURE [dbo].[sp_SubmitBulkQuotation]
    @QuotedBy       BIGINT,
    @DeliveryCharge DECIMAL(12,2),
    @Notes          NVARCHAR(500),
    @ItemsJSON      NVARCHAR(MAX)   -- JSON Array of BulkQuoteItemDto
AS
BEGIN
    SET NOCOUNT ON;

    BEGIN TRY
        BEGIN TRANSACTION;

        -- 1. Parse the JSON array into a temp table
        SELECT
            CAST(JSON_VALUE(value, '$.OrderId')     AS BIGINT)       AS OrderId,
            CAST(JSON_VALUE(value, '$.OrderItemId') AS BIGINT)       AS OrderItemId,
            CAST(JSON_VALUE(value, '$.ProductId')   AS BIGINT)       AS ProductId,
            CAST(JSON_VALUE(value, '$.Quantity')    AS DECIMAL(18,3))AS Quantity,
            CAST(JSON_VALUE(value, '$.UnitRate')    AS DECIMAL(12,2))AS UnitRate
        INTO #TempItems
        FROM OPENJSON(@ItemsJSON);

        -- 2. Get the OrderId (all items belong to one order in a bulk quote)
        DECLARE @OrderId     BIGINT        = (SELECT TOP 1 OrderId FROM #TempItems);
        DECLARE @QuoteNumber NVARCHAR(200) = 'QT-' + CAST(NEWID() AS NVARCHAR(50));
        DECLARE @QuoteId     BIGINT;

        -- 3. Insert ONE master row into dbo.quotes
        INSERT INTO dbo.quotes (
            quote_number,
            order_id,
            quoted_by,
            shipping_charge,    -- maps to DeliveryCharge
            status,
            created_at
        )
        VALUES (
            @QuoteNumber,
            @OrderId,
            @QuotedBy,
            @DeliveryCharge,
            'open',
            SYSDATETIMEOFFSET()
        );

        SET @QuoteId = SCOPE_IDENTITY();

        -- 4. Insert each item into dbo.quote_items (detail rows)
        INSERT INTO dbo.quote_items (
            quote_id,
            product_id,
            quantity,
            unit_rate,
            total_amount
        )
        SELECT
            @QuoteId,
            ProductId,
            Quantity,
            UnitRate,
            Quantity * UnitRate     -- total per item (delivery charge is on the header)
        FROM #TempItems;

        DROP TABLE #TempItems;

        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO
