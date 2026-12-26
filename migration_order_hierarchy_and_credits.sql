-- ============================================================================
-- Nepal Distributors: Order Hierarchy Override & Credit Management Migration
-- Run this script on [NepalDistributers] database
-- ============================================================================
USE [NepalDistributers];
GO

-- ============================================================================
-- 1. COMPANY ORDER HIERARCHY & CUSTOM OVERRIDE TABLES
-- ============================================================================

-- Add order_flow_mode to dbo.Companies ('H' = Hierarchy, 'C' = Custom Override)
IF COL_LENGTH('dbo.Companies', 'order_flow_mode') IS NULL
BEGIN
    ALTER TABLE dbo.Companies
    ADD order_flow_mode CHAR(1) NOT NULL CONSTRAINT DF_Companies_OrderFlowMode DEFAULT 'H';
END
GO

-- Add Distributor and Dealer to dbo.company_types if that lookup table exists
IF OBJECT_ID('dbo.company_types', 'U') IS NOT NULL
BEGIN
    IF NOT EXISTS (SELECT 1 FROM dbo.company_types WHERE LOWER(type_name) = 'distributor')
    BEGIN
        INSERT INTO dbo.company_types (type_name) VALUES ('Distributor');
    END
    IF NOT EXISTS (SELECT 1 FROM dbo.company_types WHERE LOWER(type_name) = 'dealer')
    BEGIN
        INSERT INTO dbo.company_types (type_name) VALUES ('Dealer');
    END
END
GO

-- Add Distributor and Dealer to dbo.static_value (Catalog_id = 1, CompanyType) for dropdowns
IF NOT EXISTS (SELECT 1 FROM dbo.static_value WHERE Catalog_id = 1 AND LOWER(static_value) = 'distributor')
BEGIN
    INSERT INTO dbo.static_value (Catalog_id, static_value, static_data, display_order)
    VALUES (1, 'Distributor', 'Distributor', 4);
END
IF NOT EXISTS (SELECT 1 FROM dbo.static_value WHERE Catalog_id = 1 AND LOWER(static_value) = 'dealer')
BEGIN
    INSERT INTO dbo.static_value (Catalog_id, static_value, static_data, display_order)
    VALUES (1, 'Dealer', 'Dealer', 5);
END
GO

-- Create 1-to-many dbo.company_order_access table
IF OBJECT_ID('dbo.company_order_access', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.company_order_access (
        id BIGINT IDENTITY(1,1) PRIMARY KEY,
        company_id BIGINT NOT NULL,
        access_company_type NVARCHAR(50) NOT NULL,
        created_at DATETIMEOFFSET NOT NULL DEFAULT SYSUTCDATETIME(),
        CONSTRAINT UQ_company_order_access UNIQUE (company_id, access_company_type)
    );
END
GO

-- ============================================================================
-- 2. STATIC VALUES: Static_desc COLUMN & CATALOG ID 6 CREDIT CONFIGS
-- ============================================================================

IF COL_LENGTH('dbo.static_value', 'Static_desc') IS NULL
BEGIN
    ALTER TABLE dbo.static_value ADD Static_desc NVARCHAR(500) NULL;
END
GO

IF COL_LENGTH('dbo.static_value', 'approve_fg') IS NULL
BEGIN
    ALTER TABLE dbo.static_value ADD approve_fg VARCHAR(1) NULL;
END
GO

-- 1> Update existing rows in Catalog_id = 6 to 'Add Product Credit Config'
UPDATE dbo.static_value
SET Static_desc = 'Add Product Credit Config'
WHERE Catalog_id = 6
  AND (Static_desc IS NULL OR Static_desc = '');
GO

-- 2> Credit Price per credit (static_value = 500, static_data = 1)
IF NOT EXISTS (SELECT 1 FROM dbo.static_value WHERE Catalog_id = 6 AND Static_desc = 'Credit Price per credit')
BEGIN
    INSERT INTO dbo.static_value (Catalog_id, static_value, static_data, display_order, approve_fg, Static_desc)
    VALUES (6, '500', '1', 2, 'Y', 'Credit Price per credit');
END
GO

-- 3> Credit per order Seller (static_value = 1, static_data = 1)
IF NOT EXISTS (SELECT 1 FROM dbo.static_value WHERE Catalog_id = 6 AND Static_desc = 'Credit per order Seller')
BEGIN
    INSERT INTO dbo.static_value (Catalog_id, static_value, static_data, display_order, approve_fg, Static_desc)
    VALUES (6, '1', '1', 3, 'Y', 'Credit per order Seller');
END
GO

-- 4> Credit per order Buyer (static_value = 1, static_data = 1)
IF NOT EXISTS (SELECT 1 FROM dbo.static_value WHERE Catalog_id = 6 AND Static_desc = 'Credit per order Buyer')
BEGIN
    INSERT INTO dbo.static_value (Catalog_id, static_value, static_data, display_order, approve_fg, Static_desc)
    VALUES (6, '1', '1', 4, 'Y', 'Credit per order Buyer');
END
GO

-- 5> use multi credit while multi seller (static_value = y, static_data = 0)
IF NOT EXISTS (SELECT 1 FROM dbo.static_value WHERE Catalog_id = 6 AND Static_desc = 'use multi credit while multi seller')
BEGIN
    INSERT INTO dbo.static_value (Catalog_id, static_value, static_data, display_order, approve_fg, Static_desc)
    VALUES (6, 'y', '0', 5, 'Y', 'use multi credit while multi seller');
END
GO

-- 6> Credit QR Link (upload QR image from Static Values UI later; placeholder inserted here)
IF NOT EXISTS (SELECT 1 FROM dbo.static_value WHERE Catalog_id = 6 AND Static_desc = 'Credit QR Link')
BEGIN
    INSERT INTO dbo.static_value (Catalog_id, static_value, static_data, display_order, approve_fg, Static_desc)
    VALUES (6, '', 'Fpay QR', 6, 'Y', 'Credit QR Link');
END
GO

-- 7> Remarks Text
IF NOT EXISTS (SELECT 1 FROM dbo.static_value WHERE Catalog_id = 6 AND Static_desc = 'Remarks Text')
BEGIN
    INSERT INTO dbo.static_value (Catalog_id, static_value, static_data, display_order, approve_fg, Static_desc)
    VALUES (
        6,
        'Please mention your name, email, and amount of credit you want to buy in the receipt remarks',
        '0',
        7,
        'Y',
        'Remarks Text'
    );
END
GO

-- ============================================================================
-- 3. CREDIT REQUEST & GLOBAL UPLOADS TABLES
-- ============================================================================

IF OBJECT_ID('dbo.credit_request', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.credit_request (
        request_id BIGINT IDENTITY(1,1) PRIMARY KEY,
        company_id BIGINT NOT NULL,
        user_id BIGINT NULL,
        quantity INT NOT NULL,
        unit_price DECIMAL(18,2) NOT NULL DEFAULT 500,
        price DECIMAL(18,2) NOT NULL,
        image_id BIGINT NULL,
        remarks NVARCHAR(500) NULL,
        status NVARCHAR(30) NOT NULL DEFAULT 'pending',
        created_at DATETIMEOFFSET NOT NULL DEFAULT SYSUTCDATETIME(),
        approved_at DATETIMEOFFSET NULL,
        approved_by NVARCHAR(255) NULL
    );
END
GO

IF OBJECT_ID('dbo.Global_Uploades', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.Global_Uploades (
        id BIGINT IDENTITY(1,1) PRIMARY KEY,
        company_id BIGINT NOT NULL,
        request_id BIGINT NULL,
        user_id BIGINT NULL,
        image NVARCHAR(500) NOT NULL,
        created_at DATETIMEOFFSET NOT NULL DEFAULT SYSUTCDATETIME()
    );
END
ELSE
BEGIN
    IF COL_LENGTH('dbo.Global_Uploades', 'request_id') IS NULL
        ALTER TABLE dbo.Global_Uploades ADD request_id BIGINT NULL;
    IF COL_LENGTH('dbo.Global_Uploades', 'company_id') IS NULL
        ALTER TABLE dbo.Global_Uploades ADD company_id BIGINT NULL;
    IF COL_LENGTH('dbo.Global_Uploades', 'user_id') IS NULL
        ALTER TABLE dbo.Global_Uploades ADD user_id BIGINT NULL;
    IF COL_LENGTH('dbo.Global_Uploades', 'image') IS NULL
        ALTER TABLE dbo.Global_Uploades ADD image NVARCHAR(500) NULL;
END
GO

-- ============================================================================
-- 4. SITE VISITS TRACKING TABLE (ADMIN DASHBOARD)
-- ============================================================================
IF OBJECT_ID('dbo.site_visits', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.site_visits (
        id BIGINT IDENTITY(1,1) PRIMARY KEY,
        page_path NVARCHAR(255) NULL,
        visitor_ip NVARCHAR(100) NULL,
        user_id BIGINT NULL,
        visited_at DATETIMEOFFSET NOT NULL DEFAULT SYSUTCDATETIME()
    );
END
GO
