-- ============================================================
-- Fix: sp_ApproveQuotation
-- Root Cause: Old procedure retrieved columns (product_id, quantity,
--             unit_rate, total_amount) from dbo.quotes which are
--             now stored in dbo.quote_items for bulk quotation support.
--             This resulted in @Total being NULL, failing the
--             NOT NULL constraint on grand_total_amount in confirmed_orders.
--
-- New Design:
--   1. Retrieve header details from dbo.quotes
--   2. Calculate Grand Total as SUM(total_amount) of items + DeliveryCharge
--   3. Create or update confirmed_orders
--   4. Insert all items from dbo.quote_items into confirmed_order_items
--
-- Run this on the server DB.
-- ============================================================

USE [NepalDistributers]
GO

CREATE OR ALTER PROCEDURE [dbo].[sp_ApproveQuotation]
    @QuoteId BIGINT,
    @BuyerCompanyId BIGINT
AS
BEGIN
    SET NOCOUNT ON;
      
    BEGIN TRY
        BEGIN TRANSACTION;
  
        -- 1. Grab quote header details safely
        DECLARE @SellerId BIGINT, @OrderId BIGINT, @DeliveryCharge DECIMAL(12,2);
  
        SELECT 
            @SellerId = quoted_by, 
            @OrderId = order_id, 
            @DeliveryCharge = shipping_charge
        FROM dbo.quotes 
        WHERE id = @QuoteId AND status = 'open';
  
        IF @SellerId IS NULL
        BEGIN
            -- Failsafe: Quote not found or already closed!
            ROLLBACK TRANSACTION;
            RETURN;
        END
  
        -- Calculate the sum of all item prices under this quote
        DECLARE @ItemsSum DECIMAL(14,2) = 0;
        SELECT @ItemsSum = COALESCE(SUM(total_amount), 0)
        FROM dbo.quote_items
        WHERE quote_id = @QuoteId;

        -- Grand total = Sum of items + delivery charge from quote header
        DECLARE @GrandTotal DECIMAL(14,2) = @ItemsSum + @DeliveryCharge;

        -- 2. Officially mark quote as approved
        UPDATE dbo.quotes SET status = 'approved' WHERE id = @QuoteId;
  
        -- 3. Check if an active "Confirmed Order" already exists for this Buyer/Seller pair!
        DECLARE @ConfirmedOrderId BIGINT;
        SELECT @ConfirmedOrderId = id 
        FROM dbo.confirmed_orders 
        WHERE buyer_company_id = @BuyerCompanyId 
          AND seller_company_id = @SellerId 
          AND rfq_order_id = @OrderId;
  
        IF @ConfirmedOrderId IS NULL
        BEGIN
            -- 3A. Creating a totally new Master Purchase Order
            DECLARE @PoNumber NVARCHAR(200) = 'PO-' + CAST(NEWID() AS NVARCHAR(50));
            DECLARE @ShipAddr NVARCHAR(MAX);
            SELECT @ShipAddr = shipping_address FROM dbo.orders WHERE id = @OrderId;
  
            INSERT INTO dbo.confirmed_orders (
                purchase_order_number, buyer_company_id, seller_company_id, rfq_order_id, 
                grand_total_amount, shipping_address, status, created_at
            )
            VALUES (
                @PoNumber, @BuyerCompanyId, @SellerId, @OrderId, 
                @GrandTotal, @ShipAddr, 'Inprogress', SYSDATETIMEOFFSET()
            );
  
            SET @ConfirmedOrderId = SCOPE_IDENTITY();
        END
        ELSE
        BEGIN
            -- 3B. Quietly add to the exiting Master Order's financial total
            UPDATE dbo.confirmed_orders 
            SET grand_total_amount = grand_total_amount + @GrandTotal
            WHERE id = @ConfirmedOrderId;
        END
  
        -- 4. Insert all approved items from quote_items into confirmed_order_items
        -- Store the header delivery charge on the first item (RowNum = 1) so it doesn't multiply
        INSERT INTO dbo.confirmed_order_items (
            confirmed_order_id, quote_id, original_order_item_id, product_id, 
            confirmed_quantity, unit_rate, delivery_charge, total_item_price
        )
        SELECT 
            @ConfirmedOrderId,
            @QuoteId,
            COALESCE((SELECT TOP 1 oi.id FROM dbo.order_items oi WHERE oi.order_id = @OrderId AND oi.product_id = qi.product_id), 0) AS original_order_item_id,
            qi.product_id,
            qi.quantity,
            qi.unit_rate,
            CASE WHEN qi.RowNum = 1 THEN @DeliveryCharge ELSE 0 END AS delivery_charge,
            qi.total_amount
        FROM (
            SELECT 
                product_id,
                quantity,
                unit_rate,
                total_amount,
                ROW_NUMBER() OVER(ORDER BY id) AS RowNum
            FROM dbo.quote_items
            WHERE quote_id = @QuoteId
        ) qi;
  
        COMMIT TRANSACTION;
    END TRY
    BEGIN CATCH
        IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
        THROW;
    END CATCH
END
GO
