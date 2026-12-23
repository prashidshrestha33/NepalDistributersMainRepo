-- =============================================
-- Script: Add Company
-- Company Types: 1 = Manufacturer, 2 = Retailer
-- =============================================

-- 1. Add a Manufacturer company
INSERT INTO dbo.companies 
    (name, contact_person, mobile_phone, landline_phone, registration_document, 
     company_type, status, user_type, credits, tier, location, 
     google_map_location, created_at, updated_at, approve_dt, approve_ts)
VALUES 
    (N'Company Name Here',          -- name
     N'Contact Person Name',        -- contact_person
     N'98XXXXXXXX',                 -- mobile_phone
     N'01-XXXXXXX',                 -- landline_phone
     NULL,                          -- registration_document
     N'manufacturer',               -- company_type  (1 = manufacturer)
     N'active',                     -- status
     N'manufacturer',               -- user_type
     0,                             -- credits
     N'basic',                      -- tier
     N'Kathmandu, Nepal',           -- location
     geography::Point(27.7172, 85.3240, 4326),  -- google_map_location (lat, lng, SRID)
     SYSUTCDATETIME(),              -- created_at
     SYSUTCDATETIME(),              -- updated_at
     NULL,                          -- approve_dt
     SYSUTCDATETIME()               -- approve_ts
    );

PRINT 'Manufacturer company inserted with ID: ' + CAST(SCOPE_IDENTITY() AS VARCHAR(20));
GO

-- 2. Add a Retailer company
INSERT INTO dbo.companies 
    (name, contact_person, mobile_phone, landline_phone, registration_document, 
     company_type, status, user_type, credits, tier, location, 
     google_map_location, created_at, updated_at, approve_dt, approve_ts)
VALUES 
    (N'Retailer Company Name Here', -- name
     N'Contact Person Name',        -- contact_person
     N'98XXXXXXXX',                 -- mobile_phone
     N'01-XXXXXXX',                 -- landline_phone
     NULL,                          -- registration_document
     N'retailer',                   -- company_type  (2 = retailer)
     N'active',                     -- status
     N'retailer',                   -- user_type
     0,                             -- credits
     N'basic',                      -- tier
     N'Kathmandu, Nepal',           -- location
     geography::Point(27.7172, 85.3240, 4326),  -- google_map_location (lat, lng, SRID)
     SYSUTCDATETIME(),              -- created_at
     SYSUTCDATETIME(),              -- updated_at
     NULL,                          -- approve_dt
     SYSUTCDATETIME()               -- approve_ts
    );

PRINT 'Retailer company inserted with ID: ' + CAST(SCOPE_IDENTITY() AS VARCHAR(20));
GO
