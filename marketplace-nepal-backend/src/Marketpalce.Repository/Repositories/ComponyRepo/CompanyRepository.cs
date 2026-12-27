using Dapper;
using Marketplace.Model.Models;
using Marketplace.Models;
using System.Collections.Generic;
using System.ComponentModel.Design;
using System.Data;
using System.Text.Json;
using System.Transactions;

namespace Marketpalce.Repository.Repositories.ComponyRepo
{
    public class CompanyRepository : ICompanyRepository
    {
        private readonly IDbConnection _db;
        public CompanyRepository(IDbConnection db) => _db = db;

        public async Task<CompanyNotificationSettingsDto?> GetNotificationSettingsAsync(long companyId)
        {
            var lookup = new Dictionary<long, CompanyNotificationSettingsDto>();

            await _db.QueryAsync<CompanyNotificationSettingsDto, CategoryNotificationDto, CompanyNotificationSettingsDto>(
                "dbo.sp_GetCompanyNotificationSettings",
                (company, category) =>
                {
                    // Check if we already have the base Company DTO in our dictionary dictionary
                    if (!lookup.TryGetValue(company.CompanyId, out var currentCompany))
                    {
                        currentCompany = company;
                        currentCompany.Categories = new List<CategoryNotificationDto>();
                        lookup.Add(currentCompany.CompanyId, currentCompany);
                    }

                    // Append assigned categories if they cleanly joined from the table (Id > 0 removes null left joins)
                    if (category != null && category.CategoryId > 0)
                    {
                        currentCompany.Categories.Add(category);
                    }

                    return currentCompany;
                },
                new { CompanyId = companyId },
                splitOn: "CategoryId", // 👈 Tells Dapper where the Company table ends and Category table begins
                commandType: CommandType.StoredProcedure
            );

            // Return the successfully populated single object grouping
            return lookup.Values.FirstOrDefault();
        }

        public async Task<bool> UpdateNotificationSettingsAsync(UpdateNotificationSettingsRequest req)
        {
            string categoriesJson = req.Categories != null
                 ? JsonSerializer.Serialize(req.Categories)
                 : "[]";
            var p = new DynamicParameters();
            p.Add("@CompanyId", req.CompanyId);
            p.Add("@NotifyFg", req.NotifyFg);
            p.Add("@CategoryPrefsJSON", categoriesJson);
            await _db.ExecuteAsync("dbo.sp_UpdateCompanyNotificationSettings", p, commandType: CommandType.StoredProcedure);
            return true;
        }


        public async Task<long> CreateAsync(Company company, IDbTransaction? transaction = null)
        {
            try
            {
                const string sql = @"
                INSERT INTO dbo.companies (name, contact_person, mobile_phone, landline_phone, registration_document, company_type, status, user_type, credits, tier, location, google_map_location, created_at, approve_dt)
                OUTPUT INSERTED.id
                VALUES (@Name, @ContactPerson, @MobilePhone, @LandlinePhone, @RegistrationDocument, @CompanyType, @Status, @UserType, @Credits, @Tier, @Location, @GoogleMapLocation, SYSUTCDATETIME(), @ApproveDt);";

                var id = await _db.QuerySingleAsync<long>(sql, new
                {
                    company.Name,
                    ContactPerson = company.ContactPerson,
                    MobilePhone = company.MobilePhone,
                    LandlinePhone = company.LandlinePhone,
                    RegistrationDocument = company.RegistrationDocument,
                    CompanyType = company.CompanyType,
                    Status = company.Status ?? "active",
                    UserType = company.UserType,
                    Credits = company.Credits,
                    Tier = company.Tier,
                    Location = company.Location,
                    // Pass WKT string for geography column
                    GoogleMapLocation = company.GoogleMapLocationpoint != null
                        ? $"POINT({company.GoogleMapLocationpoint.Lng} {company.GoogleMapLocationpoint.Lat})"
                        : null,
                    ApproveDt = company.ApproveDt
                }, transaction: transaction);

                return id;
            }
            catch (Exception ex)
            {
                string message = ex.Message;
                // Log the exception (you can use any logging framework you prefer)
                Console.WriteLine($"Error creating company: {ex.Message}");
                throw; // Re-throw the exception after logging it
            }
        }
        public async Task<Company?> GetByIdAsync(long id)
        {
            const string sql = @"
SELECT TOP (1)
  id AS Id,
  name AS Name,
  contact_person AS ContactPerson,
  mobile_phone AS MobilePhone,
  landline_phone AS LandlinePhone,
  registration_document AS RegistrationDocument,
  company_type AS CompanyType,
  status AS Status,
  user_type AS UserType,
  credits AS Credits,
  tier AS Tier,
  location AS Location,
   CAST(google_map_location AS NVARCHAR(MAX)) AS GoogleMapLocation,
  created_at AS CreatedAt,
  updated_at AS UpdatedAt,
  approve_fg AS ApproveFg,
  CAST(approve_ts AS datetime) AS ApproveTs,
  reject_comment AS RejectComment,
  ISNULL(order_flow_mode, 'H') AS OrderFlowMode
FROM dbo.companies
WHERE id = @Id;";

            var company = await _db.QueryFirstOrDefaultAsync<Company>(sql, new { Id = id });
            if (company != null)
            {
                const string sqlCategories = "SELECT category_id FROM dbo.companies_category_assigned WHERE company_id = @CompanyId";
                var categoryIds = await _db.QueryAsync<long>(sqlCategories, new { CompanyId = id });
                company.AssignedCategoryIds = categoryIds.ToList();
            }
            return company;
        }

        public async Task<IEnumerable<Company>> ListAsync(int page = 1, int pageSize = 50)
        {
            try
            {
                const string autoApproveExpiredSql = @"
UPDATE u
SET u.approve_fg = 'Y',
    u.approve_dt = SYSDATETIME(),
    u.updated_at = SYSDATETIME()
FROM dbo.users u
INNER JOIN dbo.companies c ON u.company_id = c.id
WHERE UPPER(ISNULL(c.approve_fg, '')) = 'S'
  AND c.suspendts IS NOT NULL
  AND c.suspendts <= SYSUTCDATETIME();

UPDATE dbo.companies
SET approve_fg = 'Y',
    approve_ts = SYSDATETIME(),
    updated_at = SYSDATETIME(),
    reject_comment = NULL,
    suspendts = NULL
WHERE UPPER(ISNULL(approve_fg, '')) = 'S'
  AND suspendts IS NOT NULL
  AND suspendts <= SYSUTCDATETIME();";

                await _db.ExecuteAsync(autoApproveExpiredSql);

                const string sql = @"SELECT 
    id AS Id,
    name AS Name,
    Contact_Person AS ContactPerson,
    Mobile_Phone AS MobilePhone,
    Landline_Phone AS LandlinePhone,
    company_type AS CompanyType,
    registration_document AS RegistrationDocument,
    user_type AS UserType,
    Credits,
    location AS Location,
    status AS status,
    created_at AS CreatedAt,
    updated_at AS UpdatedAt,
    approve_fg AS ApproveFg,
    CAST(approve_ts AS datetime) AS ApproveTs,
    ISNULL(order_flow_mode, 'H') AS OrderFlowMode
FROM dbo.companies
ORDER BY id 
OFFSET @Skip ROWS FETCH NEXT @Take ROWS ONLY;";

                return await _db.QueryAsync<Company>(sql, new { Skip = (page - 1) * pageSize, Take = pageSize });
            }
            catch (Exception ex)
            {
                return null;
            }
        }
        public async Task<bool> ApprovecompaniesAsync(long companieId, string approvedBy, string details, IDbTransaction? transaction = null)
        {
            try
            {
                const string approveSql = @"
                UPDATE dbo.companies
                SET
                    approve_dt = SYSUTCDATETIME(),
                    approve_fg = 1,
                    updated_at = SYSUTCDATETIME()
                WHERE
                    id = @Id;
                ";

                var approveRows = await _db.ExecuteAsync(approveSql, new { Id = companieId }, transaction);

                if (approveRows > 0)
                {
                    // Action is on a company, so productId is null and companyId is passed.
                    await UserLogRepository.LogUserActionAsync(_db, null, companieId, "approve", details, approvedBy, transaction);
                    return true;
                }

                return false;
            }
            catch (Exception)
            {
                return false;
            }
        }
        public async Task<long> AssignCategoryAsync(long CategoryId, long companyId)
        {
            try
            {
                const string sql = @"
IF NOT EXISTS (
    SELECT 1 
    FROM dbo.companies_category_assigned 
    WHERE category_id = @CategoryId 
      AND company_id = @CompanyId
)
BEGIN
    INSERT INTO dbo.companies_category_assigned
        (category_id, company_id, created_at, updated_at, push_notificaion)
    OUTPUT INSERTED.id
    VALUES
        (@CategoryId, @CompanyId, SYSUTCDATETIME(), SYSUTCDATETIME(), @PushNotification);
END
ELSE
BEGIN
    SELECT 0; -- already exists
END
";

                var id = await _db.ExecuteScalarAsync<long>(sql, new
                {
                    CategoryId = CategoryId,
                    CompanyId = companyId,
                    PushNotification = "Y"
                });

                return id;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error assigning category: {ex.Message}");
                throw;
            }
        }

        public async Task<(int totalRows, List<string> emails)> ApproveCompanyAsync(
     long companyId,
     string approveFg,
     string rejectComment,
     DateTime? suspendTs = null)
        {
            try
            {
                // 1️⃣ Update companies table
                const string sqlCompany = @"
        UPDATE dbo.companies
        SET 
            approve_ts = SYSDATETIME(),
            approve_fg = @ApproveFg,
            updated_at = SYSDATETIME(),
            reject_comment = @RejectComment,
            suspendts = @SuspendTs
        WHERE id = @CompanyId;";

                var companyRows = await _db.ExecuteAsync(sqlCompany, new
                {
                    CompanyId = companyId,
                    ApproveFg = approveFg,
                    RejectComment = rejectComment,
                    SuspendTs = string.Equals(approveFg, "S", StringComparison.OrdinalIgnoreCase) ? suspendTs : null
                });
                // 2️⃣ Update users table
                const string sqlUsers = @"
        UPDATE dbo.users
        SET 
            approve_dt = SYSDATETIME(),
            approve_fg = @ApproveFg,
            updated_at = SYSDATETIME()
        WHERE company_id = @CompanyId;";

                var userRows = await _db.ExecuteAsync(sqlUsers, new
                {
                    CompanyId = companyId,
                    ApproveFg = approveFg
                });

                // 3️⃣ Select emails of users with role 'Cadmin'
                const string sqlEmails = @"
        SELECT email 
        FROM dbo.users
        WHERE company_id = @CompanyId
          AND role = 'Cadmin';";

                var emails = (await _db.QueryAsync<string>(sqlEmails, new { CompanyId = companyId })).ToList();

                // Return total affected rows and emails
                return (companyRows + userRows, emails);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error approving company and users: {ex.Message}");
                throw;
            }
        }

        public async Task<CompanyDetailDto?> GetCompanyDetailAsync(long companyId)
        {
            const string sql = @"
    SELECT 
        id AS Id,
        name AS Name,
        contact_person AS ContactPerson,
        mobile_phone AS MobilePhone,
        landline_phone AS LandlinePhone,
        company_type AS CompanyType,
        status AS Status,
        user_type AS UserType,
        credits AS Credits,
        tier AS Tier,
        location AS Location,
        CAST(google_map_location AS NVARCHAR(MAX)) AS GoogleMapLocation
    FROM dbo.companies
    WHERE id = @CompanyId;";

            return await _db.QueryFirstOrDefaultAsync<CompanyDetailDto>(
                sql,
                new { CompanyId = companyId }
            );
        }
        public async Task<bool> UpdateCompanyFieldAsync(UpdateCompanyFieldRequest request)
        {
            string sql = request.FieldName switch
            {
                "Name" => "UPDATE dbo.companies SET name = @Value, updated_at = SYSUTCDATETIME() WHERE id = @Id",
                "ContactPerson" => "UPDATE dbo.companies SET contact_person = @Value, updated_at = SYSUTCDATETIME() WHERE id = @Id",
                "MobilePhone" => "UPDATE dbo.companies SET mobile_phone = @Value, updated_at = SYSUTCDATETIME() WHERE id = @Id",
                "LandlinePhone" => "UPDATE dbo.companies SET landline_phone = @Value, updated_at = SYSUTCDATETIME() WHERE id = @Id",
                "Tier" => "UPDATE dbo.companies SET tier = @Value, updated_at = SYSUTCDATETIME() WHERE id = @Id",
                "Location" => "UPDATE dbo.companies SET location = @Value, updated_at = SYSUTCDATETIME() WHERE id = @Id",
                "Status" => "UPDATE dbo.companies SET status = @Value, updated_at = SYSUTCDATETIME() WHERE id = @Id",
                _ => null
            };

            if (sql == null)
                return false;

            var rows = await _db.ExecuteAsync(sql, new
            {
                Value = request.FieldValue,
                Id = request.CompanyId
            });

            if (rows > 0)
            {
                // Action is on a company, so productId is null and companyId is passed.
                await UserLogRepository.LogUserActionAsync(
                    _db,
                    null,
                    request.CompanyId,
                    "update-company-field",
                    $"{request.FieldName} updated",
                    request.UpdatedBy
                );
                return true;
            }

            return false;
        }

        public Task<bool> UpdateAsync(UpdateCompanyFieldRequest request)
        {
            throw new NotImplementedException();
        }

        public async Task<long> UpdateCompanyAsync(Company company)
        {
            try
            {
                const string sql = @"
UPDATE dbo.companies
SET
    name = ISNULL(@Name, name),
    contact_person = ISNULL(@ContactPerson, contact_person),
    mobile_phone = ISNULL(@MobilePhone, mobile_phone),
    landline_phone = ISNULL(@LandlinePhone, landline_phone),
    registration_document = ISNULL(@RegistrationDocument, registration_document),
    company_type = ISNULL(@CompanyType, company_type),
    status = ISNULL(@Status, status),
    credits = ISNULL(@Credits, credits),
    tier = ISNULL(@Tier, tier),
    location = ISNULL(@Location, location),
    google_map_location = CASE 
        WHEN @GoogleMapLocation IS NOT NULL THEN geography::STGeomFromText(@GoogleMapLocation, 4326) 
        ELSE google_map_location 
    END,
    updated_at = SYSUTCDATETIME(),
    approve_ts = SYSUTCDATETIME()
WHERE id = @CompanyId;
";

                // Generate WKT string safely
                string googleMapWKT = null;
                if (company.GoogleMapLocationpoint != null)
                {
                    googleMapWKT = $"POINT({company.GoogleMapLocationpoint.Lng.ToString(System.Globalization.CultureInfo.InvariantCulture)} {company.GoogleMapLocationpoint.Lat.ToString(System.Globalization.CultureInfo.InvariantCulture)})";
                }

                return await _db.ExecuteAsync(sql, new
                {
                    Name = company.Name,
                    CompanyId = company.Componeyid,
                    ContactPerson = company.ContactPerson,
                    MobilePhone = company.MobilePhone,
                    LandlinePhone = company.LandlinePhone,
                    RegistrationDocument = company.RegistrationDocument,
                    CompanyType = company.CompanyType,
                    Status = company.Status ?? "active",
                    UserType = company.UserType,
                    Credits = company.Credits,
                    Tier = company.Tier,
                    Location = company.Location,
                    GoogleMapLocation = googleMapWKT, // <-- properly formatted
                });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error updating company: {ex.Message}");
                throw;
            }
        }

        public async Task ClearCompanyCategoriesAsync(long companyId)
        {
            const string sql = "DELETE FROM dbo.companies_category_assigned WHERE company_id = @CompanyId";
            await _db.ExecuteAsync(sql, new { CompanyId = companyId });
        }

        public async Task<List<long>> GetAssignedCategoryIdsAsync(long companyId)
        {
            const string sql = "SELECT category_id FROM dbo.companies_category_assigned WHERE company_id = @CompanyId";
            return (await _db.QueryAsync<long>(sql, new { CompanyId = companyId })).ToList();
        }

        private async Task EnsureOrderAccessSchemaAsync()
        {
            const string sql = @"
                IF COL_LENGTH('dbo.Companies', 'order_flow_mode') IS NULL
                BEGIN
                    ALTER TABLE dbo.Companies ADD order_flow_mode CHAR(1) NOT NULL CONSTRAINT DF_Companies_OrderFlowMode DEFAULT 'H';
                END
                IF OBJECT_ID('dbo.company_order_access', 'U') IS NULL
                BEGIN
                    CREATE TABLE dbo.company_order_access (
                        id BIGINT IDENTITY(1,1) PRIMARY KEY,
                        company_id BIGINT NOT NULL,
                        access_company_type NVARCHAR(50) NOT NULL,
                        created_at DATETIMEOFFSET NOT NULL DEFAULT SYSUTCDATETIME(),
                        CONSTRAINT UQ_company_order_access UNIQUE (company_id, access_company_type)
                    );
                END";
            await _db.ExecuteAsync(sql);
        }

        public async Task<(string OrderFlowMode, List<string> AccessTypes)> GetOrderAccessAsync(long companyId)
        {
            await EnsureOrderAccessSchemaAsync();
            var mode = await _db.ExecuteScalarAsync<string>(
                "SELECT ISNULL(order_flow_mode, 'H') FROM dbo.companies WHERE id = @CompanyId",
                new { CompanyId = companyId }) ?? "H";

            var types = (await _db.QueryAsync<string>(
                "SELECT access_company_type FROM dbo.company_order_access WHERE company_id = @CompanyId ORDER BY id",
                new { CompanyId = companyId })).ToList();

            return (mode.Trim().ToUpperInvariant(), types);
        }

        public async Task SaveOrderAccessAsync(long companyId, string orderFlowMode, List<string> accessTypes)
        {
            await EnsureOrderAccessSchemaAsync();
            var normalizedMode = string.Equals(orderFlowMode, "C", StringComparison.OrdinalIgnoreCase) ? "C" : "H";

            await _db.ExecuteAsync(
                "UPDATE dbo.companies SET order_flow_mode = @Mode, updated_at = SYSUTCDATETIME() WHERE id = @CompanyId",
                new { Mode = normalizedMode, CompanyId = companyId });

            await _db.ExecuteAsync(
                "DELETE FROM dbo.company_order_access WHERE company_id = @CompanyId",
                new { CompanyId = companyId });

            if (normalizedMode == "C" && accessTypes != null)
            {
                foreach (var t in accessTypes.Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).Distinct(StringComparer.OrdinalIgnoreCase))
                {
                    await _db.ExecuteAsync(
                        "INSERT INTO dbo.company_order_access (company_id, access_company_type) VALUES (@CompanyId, @AccessType)",
                        new { CompanyId = companyId, AccessType = t });
                }
            }
        }

        public async Task<int> AddCompanyCreditsAsync(long companyId, int amount, string? activity = null, long? referenceId = null, string? createdBy = null)
        {
            const string sql = @"
                UPDATE dbo.companies
                SET credits = ISNULL(credits, 0) + @Amount, updated_at = SYSUTCDATETIME()
                OUTPUT INSERTED.credits
                WHERE id = @CompanyId;";
            var newCredits = await _db.QuerySingleAsync<int>(sql, new { CompanyId = companyId, Amount = amount });
            await LogCreditHistoryAsync(
                companyId,
                amount,
                newCredits,
                string.IsNullOrWhiteSpace(activity) ? (amount >= 0 ? "Admin Credit Added" : "Admin Credit Deducted") : activity,
                referenceId,
                createdBy);
            return newCredits;
        }

        public async Task LogCreditHistoryAsync(long companyId, decimal changeAmount, decimal? balanceAfter, string activity, long? referenceId = null, string? createdBy = null)
        {
            const string sql = @"
                INSERT INTO dbo.company_credit_history (company_id, change_amount, balance_after, activity, reference_id, created_at, created_by)
                VALUES (@CompanyId, @ChangeAmount, @BalanceAfter, @Activity, @ReferenceId, SYSUTCDATETIME(), @CreatedBy);";
            await _db.ExecuteAsync(sql, new
            {
                CompanyId = companyId,
                ChangeAmount = changeAmount,
                BalanceAfter = balanceAfter,
                Activity = activity,
                ReferenceId = referenceId,
                CreatedBy = createdBy
            });
        }

        public async Task<IEnumerable<dynamic>> GetCreditHistoryAsync(long companyId, int? limit = null)
        {
            var topClause = limit.HasValue && limit.Value > 0 ? $"TOP ({limit.Value})" : string.Empty;
            var sql = $@"
                SELECT {topClause}
                    id AS Id,
                    company_id AS CompanyId,
                    change_amount AS ChangeAmount,
                    balance_after AS BalanceAfter,
                    activity AS Activity,
                    reference_id AS ReferenceId,
                    created_at AS CreatedAt,
                    created_by AS CreatedBy
                FROM dbo.company_credit_history
                WHERE company_id = @CompanyId
                ORDER BY created_at DESC, id DESC;";
            return await _db.QueryAsync<dynamic>(sql, new { CompanyId = companyId });
        }
    }
}