-- ============================================================================
-- Nepal Distributors Marketplace - Consolidated Schema & Seed Migration Script
-- Run this once against the target SQL Server database before deploying the API.
-- All statements are idempotent (safe to re-run).
-- ============================================================================

SET NOCOUNT ON;
GO

-- 1. dbo.company_credit_history
IF OBJECT_ID('dbo.company_credit_history', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.company_credit_history (
        id BIGINT IDENTITY(1,1) PRIMARY KEY,
        company_id BIGINT NOT NULL,
        change_amount DECIMAL(18,2) NOT NULL,
        balance_after DECIMAL(18,2) NULL,
        activity NVARCHAR(255) NOT NULL,
        reference_id BIGINT NULL,
        created_at DATETIMEOFFSET NOT NULL DEFAULT SYSUTCDATETIME(),
        created_by NVARCHAR(255) NULL
    );
    CREATE INDEX IX_company_credit_history_company_created
        ON dbo.company_credit_history (company_id, created_at DESC, id DESC);
END
GO

-- 2. dbo.companies: order_flow_mode & dbo.company_order_access
IF COL_LENGTH('dbo.companies', 'order_flow_mode') IS NULL
BEGIN
    ALTER TABLE dbo.companies
        ADD order_flow_mode CHAR(1) NOT NULL CONSTRAINT DF_Companies_OrderFlowMode DEFAULT 'H';
END
GO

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

-- 3. dbo.static_value: approve_fg, Static_desc, company_id
IF COL_LENGTH('dbo.static_value', 'approve_fg') IS NULL
BEGIN
    ALTER TABLE dbo.static_value ADD approve_fg VARCHAR(1) NULL;
END
IF COL_LENGTH('dbo.static_value', 'Static_desc') IS NULL
BEGIN
    ALTER TABLE dbo.static_value ADD Static_desc NVARCHAR(500) NULL;
END
IF COL_LENGTH('dbo.static_value', 'company_id') IS NULL
BEGIN
    ALTER TABLE dbo.static_value ADD company_id BIGINT NULL;
END
GO

-- 4. dbo.advertisment & dbo.Global_Uploades
IF OBJECT_ID('dbo.advertisment', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.advertisment (
        advertisement_id BIGINT IDENTITY(1,1) PRIMARY KEY,
        company_type NVARCHAR(100) NULL,
        company_id BIGINT NULL,
        note NVARCHAR(MAX) NULL,
        show_in_notice_board BIT NOT NULL DEFAULT 0,
        is_active BIT NOT NULL DEFAULT 1,
        created_at DATETIMEOFFSET NOT NULL DEFAULT SYSUTCDATETIME(),
        created_by NVARCHAR(255) NULL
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
        advertisement_id INT NULL,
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
    IF COL_LENGTH('dbo.Global_Uploades', 'advertisement_id') IS NULL
        ALTER TABLE dbo.Global_Uploades ADD advertisement_id INT NULL;
END
GO

-- 5. dbo.credit_request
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

-- 6. dbo.buyer_custom_requests & dbo.buyer_custom_request_items
IF OBJECT_ID('dbo.buyer_custom_requests', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.buyer_custom_requests (
        id BIGINT IDENTITY(1,1) PRIMARY KEY,
        quote_id BIGINT NOT NULL,
        order_id BIGINT NOT NULL,
        buyer_company_id BIGINT NOT NULL,
        seller_company_id BIGINT NOT NULL,
        delivery_charge DECIMAL(18,2) NOT NULL DEFAULT 0,
        notes NVARCHAR(MAX) NULL,
        status NVARCHAR(50) NOT NULL DEFAULT 'pending_seller_approval',
        created_at DATETIMEOFFSET NOT NULL DEFAULT SYSUTCDATETIME(),
        updated_at DATETIMEOFFSET NULL
    );
END
IF COL_LENGTH('dbo.buyer_custom_requests', 'updated_at') IS NULL
BEGIN
    ALTER TABLE dbo.buyer_custom_requests ADD updated_at DATETIMEOFFSET NULL;
END
GO

IF OBJECT_ID('dbo.buyer_custom_request_items', 'U') IS NULL
BEGIN
    CREATE TABLE dbo.buyer_custom_request_items (
        id BIGINT IDENTITY(1,1) PRIMARY KEY,
        request_id BIGINT NOT NULL,
        product_id BIGINT NOT NULL,
        product_name NVARCHAR(255) NOT NULL,
        requested_quantity DECIMAL(18,2) NOT NULL,
        unit_rate DECIMAL(18,2) NOT NULL,
        line_total DECIMAL(18,2) NOT NULL
    );
END
GO

-- 7. dbo.site_visits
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

-- 8. Homepage & Static Value Catalog Seed Data
IF NOT EXISTS (SELECT 1 FROM dbo.static_value_cataglog WHERE Catalog_Name = 'Advertisements')
BEGIN
    INSERT INTO dbo.static_value_cataglog (Catalog_Name, Catalog_Type, Catalog_Description, CatalogTitle, KeyTitle, DataTitle)
    VALUES ('Advertisements', 'Upload', 'Commercial supplier ads shown on the homepage sidebar', 'Advertisements', 'Ad Banner Image', 'Supplier Name');
END

IF NOT EXISTS (SELECT 1 FROM dbo.static_value_cataglog WHERE Catalog_Name = 'PrivacyPolicy')
BEGIN
    INSERT INTO dbo.static_value_cataglog (Catalog_Name, Catalog_Type, Catalog_Description, CatalogTitle, KeyTitle, DataTitle)
    VALUES ('PrivacyPolicy', 'Homepage', 'Privacy Policy statements', 'Privacy Policy', 'Section Header', 'Section Content');
END

IF NOT EXISTS (SELECT 1 FROM dbo.static_value_cataglog WHERE Catalog_Name = 'TermsAndConditions')
BEGIN
    INSERT INTO dbo.static_value_cataglog (Catalog_Name, Catalog_Type, Catalog_Description, CatalogTitle, KeyTitle, DataTitle)
    VALUES ('TermsAndConditions', 'Homepage', 'Terms and Conditions statements', 'Terms & Conditions', 'Section Header', 'Section Content');
END

IF NOT EXISTS (SELECT 1 FROM dbo.static_value_cataglog WHERE Catalog_Name = 'Testimonials')
BEGIN
    INSERT INTO dbo.static_value_cataglog (Catalog_Name, Catalog_Type, Catalog_Description, CatalogTitle, KeyTitle, DataTitle)
    VALUES ('Testimonials', 'Homepage', 'What our clients say about us', 'Testimonials', 'Client Name', 'Client Testimonial');
END

IF NOT EXISTS (SELECT 1 FROM dbo.static_value_cataglog WHERE Catalog_Name = 'PremierBrands')
BEGIN
    INSERT INTO dbo.static_value_cataglog (Catalog_Name, Catalog_Type, Catalog_Description, CatalogTitle, KeyTitle, DataTitle)
    VALUES ('PremierBrands', 'Upload', 'Trusted By Premier Brands logos shown on the homepage', 'Premier Brands', 'Brand Logo Image', 'Brand Name');
END

IF NOT EXISTS (SELECT 1 FROM dbo.static_value_cataglog WHERE Catalog_Name = 'Brand')
BEGIN
    INSERT INTO dbo.static_value_cataglog (Catalog_Name, Catalog_Type, Catalog_Description, CatalogTitle, KeyTitle, DataTitle)
    VALUES ('Brand', 'Upload', 'Brand partners with logos displayed on the homepage Brand Partners section', 'Brand Partners', 'Brand Logo', 'Brand Name');
END

UPDATE dbo.static_value_cataglog
SET KeyTitle = 'Ad Banner Image', DataTitle = 'Supplier Name'
WHERE Catalog_Name = 'Advertisements' AND KeyTitle = 'Supplier Name';

UPDATE dbo.static_value_cataglog
SET Catalog_Type = 'Upload',
    CatalogTitle = 'Brand Partners',
    KeyTitle = 'Brand Logo',
    DataTitle = 'Brand Name',
    Catalog_Description = 'Brand partners with logos displayed on the homepage Brand Partners section'
WHERE Catalog_Name = 'Brand' AND (Catalog_Type != 'Upload' OR KeyTitle IS NULL OR KeyTitle != 'Brand Logo');

UPDATE s
SET s.static_value = s.static_data, s.static_data = s.static_value
FROM dbo.static_value s
JOIN dbo.static_value_cataglog c ON s.Catalog_id = c.Catalog_id
WHERE (c.Catalog_Type = 'Homepage' OR c.Catalog_Type = 'Upload' OR c.Catalog_Type = 'hjomepage')
  AND (
      s.static_data LIKE 'http%'
      OR s.static_data LIKE '%.jpg'
      OR s.static_data LIKE '%.jpeg'
      OR s.static_data LIKE '%.png'
      OR s.static_data LIKE '%.webp'
      OR s.static_data LIKE '%.gif'
      OR s.static_data LIKE '%.svg'
      OR s.static_data LIKE '%.pdf'
  );
GO

DECLARE @AdsCatalogId INT = (SELECT TOP 1 Catalog_id FROM dbo.static_value_cataglog WHERE Catalog_Name = 'Advertisements');
IF @AdsCatalogId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.static_value WHERE Catalog_id = @AdsCatalogId)
BEGIN
    INSERT INTO dbo.static_value (Catalog_id, static_value, static_data, display_order)
    VALUES (@AdsCatalogId, 'https://images.unsplash.com/photo-1542838132-92c53300491e?q=80&w=600', 'Kathmandu Wholesale Traders', 1);
END

DECLARE @PrivacyId INT = (SELECT TOP 1 Catalog_id FROM dbo.static_value_cataglog WHERE Catalog_Name = 'PrivacyPolicy');
IF @PrivacyId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.static_value WHERE Catalog_id = @PrivacyId)
BEGIN
    INSERT INTO dbo.static_value (Catalog_id, static_value, static_data, display_order)
    VALUES
    (@PrivacyId, '1. Data Collection', 'We collect business details such as company name, contact numbers, email address, physical address, and product catalogues to build your storefront profile in our directory.', 1),
    (@PrivacyId, '2. Data Usage', 'Your listing data is made public to allow retail buyers to contact you for bulk quotes. We do not sell or share private account configurations with third parties.', 2),
    (@PrivacyId, '3. Security Measures', 'We use standard encryption protocols (SSL/TLS) to secure user sessions and protect your stored credentials.', 3);
END

DECLARE @TermsId INT = (SELECT TOP 1 Catalog_id FROM dbo.static_value_cataglog WHERE Catalog_Name = 'TermsAndConditions');
IF @TermsId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.static_value WHERE Catalog_id = @TermsId)
BEGIN
    INSERT INTO dbo.static_value (Catalog_id, static_value, static_data, display_order)
    VALUES
    (@TermsId, '1. Directory Listings', 'All distributors, wholesalers, and importers listed on this platform must provide accurate and verifiable business credentials.', 1),
    (@TermsId, '2. Supplier and Buyer Negotiations', 'Nepal Distributors is a lead-generation directory and B2B platform. We do not process payments or take commission on transactions.', 2),
    (@TermsId, '3. Intellectual Property', 'All content, branding, logos, and software code are the intellectual property of Nepal Distributors.', 3);
END

DECLARE @TestimonialsId INT = (SELECT TOP 1 Catalog_id FROM dbo.static_value_cataglog WHERE Catalog_Name = 'Testimonials');
IF @TestimonialsId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.static_value WHERE Catalog_id = @TestimonialsId)
BEGIN
    INSERT INTO dbo.static_value (Catalog_id, static_value, static_data, display_order)
    VALUES
    (@TestimonialsId, 'Prashid Shrestha', 'Nepal Distributors helped our importing business connect directly with wholesalers in Pokhara and Biratnagar. Zero commission means better margins for everyone.', 1),
    (@TestimonialsId, 'Aayush Shrestha', 'Generating verified B2B leads has never been easier. We received multiple tailored quotes for our hotel supplies within a day.', 2);
END

DECLARE @PremierBrandsId INT = (SELECT TOP 1 Catalog_id FROM dbo.static_value_cataglog WHERE Catalog_Name = 'PremierBrands');
IF @PremierBrandsId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.static_value WHERE Catalog_id = @PremierBrandsId)
BEGIN
    INSERT INTO dbo.static_value (Catalog_id, static_value, static_data, display_order)
    VALUES
    (@PremierBrandsId, '', 'Samsung', 1),
    (@PremierBrandsId, '', 'Unilever', 2),
    (@PremierBrandsId, '', 'Dabur Nepal', 3),
    (@PremierBrandsId, '', 'CG Corp Global', 4),
    (@PremierBrandsId, '', 'Surya Nepal', 5),
    (@PremierBrandsId, '', 'Himalayan Snax', 6);
END
GO
