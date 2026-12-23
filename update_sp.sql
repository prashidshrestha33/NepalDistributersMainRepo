ALTER PROCEDURE [dbo].[sp_ManageOrderRecords]  
    @Action NVARCHAR(50),   
      
    -- Order Header Parameters   
    @OrderId BIGINT = NULL,  
    @OrderNumber NVARCHAR(200) = NULL,  
    @BuyerCompanyId BIGINT = NULL,  
    @SellerCompanyId BIGINT = NULL,  
    @CreatedBy BIGINT = NULL,  
    @Status NVARCHAR(50) = NULL,  
    @RequiredByDate DATE = NULL,  
    @ShippingAddress NVARCHAR(MAX) = NULL,  
    @GoogleMapLocation NVARCHAR(MAX) = NULL,
    @ShippingCharge DECIMAL(12, 2) = NULL,  
    @VatAmount DECIMAL(12, 2) = NULL,  
    @GrandTotal DECIMAL(14, 2) = NULL,  
    @Remarks NVARCHAR(MAX) = NULL,  
      
    -- Additional Filter Parameters for GET_LIST  
    @FromDate DATE = NULL,  
    @ToDate DATE = NULL,  
      
    -- Order Items JSON Array (for CREATE / UPDATE / APPEND)  
    @OrderItemsJSON NVARCHAR(MAX) = NULL   
AS  
BEGIN  
    SET NOCOUNT ON;  
      
    -- ==========================================  
    -- 1. GET LIST OF ORDERS (With Optional Filters)  
    -- ==========================================  
    IF @Action = 'GET_LIST'  
    BEGIN  
        SELECT   
            id, order_number, buyer_company_id, seller_company_id, created_by, status,   
            required_by_date, shipping_address, google_map_location, shipping_charge, vat_amount, grand_total,   
            remarks, created_at, updated_at, approve_dt, approve_ts  
        FROM [dbo].[orders]  
        WHERE   
            (@BuyerCompanyId IS NULL OR buyer_company_id = @BuyerCompanyId)  
            AND (@SellerCompanyId IS NULL OR seller_company_id = @SellerCompanyId)  
            AND (@Status IS NULL OR status = @Status)  
            AND (@FromDate IS NULL OR CAST(created_at AS DATE) >= @FromDate)  
            AND (@ToDate IS NULL OR CAST(created_at AS DATE) <= @ToDate)  
        ORDER BY created_at DESC;  
    END  
  
    -- ==========================================  
    -- 2. GET SINGLE ORDER DETAILS  
    -- ==========================================  
    ELSE IF @Action = 'GET_DETAILS'  
    BEGIN  
        -- Return Header (Result Set 1)  
        SELECT * FROM [dbo].[orders] WHERE id = @OrderId;  
          
        -- Return Items (Result Set 2)  
        SELECT * FROM [dbo].[order_items] WHERE order_id = @OrderId;  
    END  
  
    -- ==========================================  
    -- 3. CREATE ORDER OR APPEND TO EXISTING  
    -- ==========================================  
    ELSE IF @Action = 'CREATE'  
    BEGIN  
        BEGIN TRY  
            BEGIN TRANSACTION;  
  
            DECLARE @TargetOrderId BIGINT = @OrderId;  
  
            -- If an OrderId isn't provided or doesn't exist, create a new one  
            IF ISNULL(@TargetOrderId, 0) = 0 OR NOT EXISTS (SELECT 1 FROM [dbo].[orders] WHERE id = @TargetOrderId)  
            BEGIN  
                -- Insert the Header  
                INSERT INTO [dbo].[orders] (  
                    order_number, buyer_company_id, seller_company_id, created_by, status,   
                    required_by_date, shipping_address, google_map_location, shipping_charge, vat_amount, grand_total,   
                    remarks, created_at, updated_at  
                )  
                VALUES (  
                    @OrderNumber, @BuyerCompanyId, @SellerCompanyId, @CreatedBy, ISNULL(@Status, 'draft'),   
                    @RequiredByDate, @ShippingAddress, @GoogleMapLocation, ISNULL(@ShippingCharge, 0), ISNULL(@VatAmount, 0), ISNULL(@GrandTotal, 0),   
                    @Remarks, SYSDATETIMEOFFSET(), SYSDATETIMEOFFSET()  
                );  
  
                SET @TargetOrderId = SCOPE_IDENTITY();  
            END  
            ELSE  
            BEGIN  
                -- If appending items, we update the timestamp of the existing header  
                UPDATE [dbo].[orders]   
                SET updated_at = SYSDATETIMEOFFSET()   
                WHERE id = @TargetOrderId;  
            END  
  
            -- Insert the Items if JSON is passed (natively handles arrays with multiple items)  
            IF @OrderItemsJSON IS NOT NULL  
            BEGIN  
                INSERT INTO [dbo].[order_items] (  
                    order_id, product_id, product_name, quantity, unit_rate, total_amount, remarks  
                )  
                SELECT   
                    @TargetOrderId,  
                    ProductId,   
                    ProductName,   
                    ISNULL(Quantity, 0),     -- defaults to 0 if NULL  
                    ISNULL(unit_rate, 0),    -- handles missing Rate  
                    ISNULL(total_amount, 0), -- handles missing Total Amount  
                    remarks  
                FROM OPENJSON(@OrderItemsJSON)  
                WITH (  
                    ProductId BIGINT '$.ProductId',  
                    ProductName NVARCHAR(800) '$.ProductName',  
                    Quantity BIGINT '$.Quantity',  
                    unit_rate DECIMAL(12, 2) '$.unit_rate',  
                    total_amount DECIMAL(14, 2) '$.total_amount',  
                    remarks NVARCHAR(MAX) '$.remarks'  
                );  
            END  
  
            COMMIT TRANSACTION;  
              
            -- Returns the targeted ID  
            SELECT @TargetOrderId AS id, 'Order processed successfully' AS Message;  
  
        END TRY  
        BEGIN CATCH  
            IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;  
            THROW;  
        END CATCH  
    END  
  
    -- ==========================================  
    -- 4. UPDATE ORDER & ITEMS (Replaces existing items completely)  
    -- ==========================================  
    ELSE IF @Action = 'UPDATE'  
    BEGIN  
        BEGIN TRY  
            BEGIN TRANSACTION;  
  
            -- Update Header (ignores NULL parameters)  
            UPDATE [dbo].[orders]  
            SET   
                buyer_company_id = ISNULL(@BuyerCompanyId, buyer_company_id),  
                seller_company_id = ISNULL(@SellerCompanyId, seller_company_id),  
                status = ISNULL(@Status, status),  
                required_by_date = ISNULL(@RequiredByDate, required_by_date),  
                shipping_address = ISNULL(@ShippingAddress, shipping_address),  
                google_map_location = ISNULL(@GoogleMapLocation, google_map_location),
                shipping_charge = ISNULL(@ShippingCharge, shipping_charge),  
                vat_amount = ISNULL(@VatAmount, vat_amount),  
                grand_total = ISNULL(@GrandTotal, grand_total),  
                remarks = ISNULL(@Remarks, remarks),  
                updated_at = SYSDATETIMEOFFSET()  
            WHERE id = @OrderId;  
  
            IF @OrderItemsJSON IS NOT NULL  
            BEGIN  
                -- Wipe old items  
                DELETE FROM [dbo].[order_items] WHERE order_id = @OrderId;  
  
                -- Insert new ones  
                INSERT INTO [dbo].[order_items] (  
                    order_id, product_id, product_name, quantity, unit_rate, total_amount, remarks  
                )  
                SELECT   
                    @OrderId,  
                    product_id,   
                    product_name,   
                    ISNULL(quantity, 0),  
                    ISNULL(unit_rate, 0),  
                    ISNULL(total_amount, 0),  
                    remarks  
                FROM OPENJSON(@OrderItemsJSON)  
                WITH (  
                    product_id BIGINT '$.product_id',  
                    product_name NVARCHAR(800) '$.product_name',  
                    quantity DECIMAL(18, 3) '$.quantity',  
                    unit_rate DECIMAL(12, 2) '$.unit_rate',  
                    total_amount DECIMAL(14, 2) '$.total_amount',  
                    remarks NVARCHAR(MAX) '$.remarks'  
                );  
            END  
  
            COMMIT TRANSACTION;  
            SELECT @OrderId AS id, 'Order updated successfully' AS Message;  
  
        END TRY  
        BEGIN CATCH  
            IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;  
            THROW;  
        END CATCH  
    END  
  
    -- ==========================================  
    -- 5. DELETE ORDER & ITEMS  
    -- ==========================================  
    ELSE IF @Action = 'DELETE'  
    BEGIN  
        BEGIN TRY  
            BEGIN TRANSACTION;  
              
            -- Delete dependent items first  
            DELETE FROM [dbo].[order_items] WHERE order_id = @OrderId;  
              
            -- Delete header  
            DELETE FROM [dbo].[orders] WHERE id = @OrderId;  
  
            COMMIT TRANSACTION;  
            SELECT @OrderId AS id, 'Order deleted successfully' AS Message;  
  
        END TRY  
        BEGIN CATCH  
            IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;  
            THROW;  
        END CATCH  
    END  
END
