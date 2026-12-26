-- ============================================================================
-- EXACT RESET & SEED SCRIPT FOR NEPAL DISTRIBUTERS (SQL Server)
-- Tables match UserRepository.cs & CompanyRepository.cs exactly:
--   dbo.users
--   dbo.companies
-- ============================================================================
-- Deletes all users and companies, reseeds IDs, inserts 4 approved companies
-- (ADMIN, RETAILER, WHOLESALER, MANUFACTURER), and inserts 1 Super Admin user
-- for prashidshrestha33@gmail.com.
--
-- SAFE DEFAULT: Ends with ROLLBACK TRANSACTION so you can preview first.
-- Change ROLLBACK to COMMIT when you are ready to apply!
-- ============================================================================

SET XACT_ABORT ON;
BEGIN TRANSACTION;

-- 1. Preview BEFORE counts
SELECT 'BEFORE - dbo.users' AS Info, COUNT(*) AS Total FROM dbo.users
UNION ALL
SELECT 'BEFORE - dbo.companies' AS Info, COUNT(*) AS Total FROM dbo.companies;

-- 2. Delete existing users and companies (users first because of FK to companies)
--    NOTE: If other tables (e.g. orders, products, company_categories) have FK
--    references to dbo.companies or dbo.users, delete/update those rows first.
DELETE FROM dbo.users;
DELETE FROM dbo.companies;

-- 3. Reseed IDENTITY columns to start cleanly from 1
DBCC CHECKIDENT ('dbo.users', RESEED, 0);
DBCC CHECKIDENT ('dbo.companies', RESEED, 0);

-- 4. Insert 4 starter companies (all approved: approve_fg = 'y')
DECLARE @AdminCompanyId INT, @RetailerCompanyId INT, @WholesalerCompanyId INT, @ManufacturerCompanyId INT;

INSERT INTO dbo.companies
    (name, contact_person, mobile_phone, landline_phone, registration_document,
     company_type, status, user_type, credits, tier, location,
     google_map_location, created_at, updated_at, approve_fg, approve_dt, approve_ts)
VALUES
    (N'Nepal Distributors HQ', N'Prashid Shrestha', N'9800000001', NULL, NULL,
     N'ADMIN', N'active', N'admin', 1000, N'gold', N'Kathmandu, Nepal',
     geography::Point(27.7172, 85.3240, 4326), SYSUTCDATETIME(), SYSUTCDATETIME(), N'y', SYSUTCDATETIME(), SYSUTCDATETIME());
SET @AdminCompanyId = SCOPE_IDENTITY();

INSERT INTO dbo.companies
    (name, contact_person, mobile_phone, landline_phone, registration_document,
     company_type, status, user_type, credits, tier, location,
     google_map_location, created_at, updated_at, approve_fg, approve_dt, approve_ts)
VALUES
    (N'Starter Retailer Co.', N'Retailer Admin', N'9800000002', NULL, NULL,
     N'RETAILER', N'active', N'retailer', 100, N'basic', N'Kathmandu, Nepal',
     geography::Point(27.7172, 85.3240, 4326), SYSUTCDATETIME(), SYSUTCDATETIME(), N'y', SYSUTCDATETIME(), SYSUTCDATETIME());
SET @RetailerCompanyId = SCOPE_IDENTITY();

INSERT INTO dbo.companies
    (name, contact_person, mobile_phone, landline_phone, registration_document,
     company_type, status, user_type, credits, tier, location,
     google_map_location, created_at, updated_at, approve_fg, approve_dt, approve_ts)
VALUES
    (N'Starter Wholesaler Co.', N'Wholesaler Admin', N'9800000003', NULL, NULL,
     N'WHOLESALER', N'active', N'wholesaler', 100, N'basic', N'Kathmandu, Nepal',
     geography::Point(27.7172, 85.3240, 4326), SYSUTCDATETIME(), SYSUTCDATETIME(), N'y', SYSUTCDATETIME(), SYSUTCDATETIME());
SET @WholesalerCompanyId = SCOPE_IDENTITY();

INSERT INTO dbo.companies
    (name, contact_person, mobile_phone, landline_phone, registration_document,
     company_type, status, user_type, credits, tier, location,
     google_map_location, created_at, updated_at, approve_fg, approve_dt, approve_ts)
VALUES
    (N'Starter Manufacturer Co.', N'Manufacturer Admin', N'9800000004', NULL, NULL,
     N'MANUFACTURER', N'active', N'manufacturer', 100, N'basic', N'Kathmandu, Nepal',
     geography::Point(27.7172, 85.3240, 4326), SYSUTCDATETIME(), SYSUTCDATETIME(), N'y', SYSUTCDATETIME(), SYSUTCDATETIME());
SET @ManufacturerCompanyId = SCOPE_IDENTITY();

-- 5. Insert 1 Super Admin user (role = 'admin' + company_type = 'ADMIN' => claim 'admin_ADMIN')
--    OTP login works directly by email (password_hash is a non-null placeholder).
INSERT INTO dbo.users
    (company_id, email, password_hash, full_name, phone, role, status,
     credits, tier, google_id, facebook_id, created_at, updated_at)
VALUES
    (@AdminCompanyId,
     N'prashidshrestha33@gmail.com',
     N'OTP_LOGIN_ONLY',
     N'Prashid Shrestha',
     N'9800000001',
     N'admin',
     N'active',
     1000,
     N'gold',
     NULL,
     NULL,
     SYSUTCDATETIME(),
     SYSUTCDATETIME());

-- 6. Preview inserted rows
SELECT id, name, company_type, status, approve_fg, credits, tier
FROM dbo.companies
ORDER BY id;

SELECT id, company_id, email, full_name, role, status, credits, tier
FROM dbo.users
ORDER BY id;

-- 7. SAFE DEFAULT: ROLLBACK (change to COMMIT when ready!)
ROLLBACK TRANSACTION;
-- COMMIT TRANSACTION;
