using Dapper;
using Marketplace.Model.Models;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Marketpalce.Repository.Repositories.StaticValueReop
{

    public class StaticValueRepository : IStaticValueRepository
    {
        private readonly IDbConnection _db;
        private static bool _approveColumnChecked = false;

        public StaticValueRepository(IDbConnection db)
        {
            _db = db;
        }

        private async Task EnsureApproveColumnAsync()
        {
            if (_approveColumnChecked) return;
            try
            {
                const string ensureSql = @"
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
                    END";
                await _db.ExecuteAsync(ensureSql);
                _approveColumnChecked = true;
            }
            catch
            {
                // Ignore if permissions prevent DDL; queries below still assume column if present
            }
        }

        // Create
        public async Task<bool> CreateAsync(StaticValue model)
        {
            await EnsureApproveColumnAsync();
            const string sql = @"
                INSERT INTO dbo.static_value 
                (Catalog_id, static_value, static_data, display_order, approve_fg, Static_desc, company_id)
                VALUES (@catalogid, @StaticValueKey, @StaticData, @DisplayOrder, @ApproveFg, @StaticDesc, @CompanyId);";
            var rows = await _db.ExecuteAsync(sql, model);
            return rows > 0;
        }// Read single
        public async Task<StaticValue?> GetSingleAsync(StaticValueFilter model)
        {
            await EnsureApproveColumnAsync();
            string sql = @"
        SELECT TOP 1 
            s.static_id AS StaticId,
            s.Catalog_id AS CatalogId,
            s.static_value AS StaticValueKey,
            s.static_data AS StaticData,
            s.display_order AS DisplayOrder,
            s.approve_fg AS ApproveFg,
            s.Static_desc AS StaticDesc,
            s.company_id AS CompanyId,
            c.*
        FROM dbo.static_value s
        LEFT JOIN static_value_cataglog c ON s.Catalog_id = c.Catalog_id
        WHERE 1=1
    ";

            if (model.key != null)
            {
                sql += " AND s.static_value = @key "; // make sure param name matches
            }
            else if (model.catalogId != null && model.staticId != null)
            {
                sql += " AND c.Catalog_id = @catalogId AND s.static_id = @staticId ";
            }
            else if (model.catalogkey != null)
            {
                sql += " AND c.Catalog_Name = @catalogkey ";
            }

            sql += ";";

            // Return single object (or null if not found)
            return await _db.QueryFirstOrDefaultAsync<StaticValue>(sql, model);
        }


        // Read single
        public async Task<IEnumerable<StaticValue>> GetAsync(StaticValueFilter model, List<string> roles = null)
        {

            await EnsureApproveColumnAsync();
            string sql = "SELECT s.static_id as StaticId,s.Catalog_id as CatalogId, s.static_value AS StaticValueKey, s.static_data AS StaticData,s.display_order as " +
               "DisplayOrder, s.approve_fg AS ApproveFg, s.Static_desc AS StaticDesc, s.company_id AS CompanyId, c.* FROM dbo.static_value s " +
               "left join  static_value_cataglog c on s.Catalog_id = c.Catalog_id where 1=1 ";
            if (model.key != null)
            {
                sql += "AND static_value = @staticValue ";
            }
            else if (model.catalogId != null && model.staticId != null)
            {
                sql += "AND c.Catalog_id = @catalogId AND s.static_id =@staticId ";

            }
            else if (model.catalogkey != null && model.catalogkey != null)
            {
                sql += " AND c.Catalog_Name =  @catalogkey ";

                if (model.catalogkey == "roles" && roles.Contains("sadmin") || roles.Contains("ceditor"))
                {
                    sql += " AND display_order <> 0 ";
                }

            }
            sql += " order by display_order;";
            return await _db.QueryAsync<StaticValue>(sql, model);
        }

        // Update
        public async Task<bool> UpdateAsync(StaticValue model)
        {
            try
            {
                await EnsureApproveColumnAsync();
                const string sql = @"
            UPDATE dbo.static_value
            SET 
            static_data = @StaticData
            ,static_value=@StaticValueKey
            ,display_order=@DisplayOrder
            ,approve_fg = COALESCE(@ApproveFg, approve_fg)
            ,Static_desc = COALESCE(@StaticDesc, Static_desc)
            WHERE static_id = @StaticId
            AND Catalog_id=@CatalogId;";
                var rows = await _db.ExecuteAsync(sql, model);
                return rows > 0;
            }
            catch (Exception ex)
            {
                return false;
            }
        }

        // Delete
        public async Task<bool> DeleteAsync(string key)
        {
            const string sql = @"
                DELETE FROM dbo.static_value
                WHERE CAST(static_id AS NVARCHAR(50)) = @StaticValue
                   OR static_value = @StaticValue;";
            var rows = await _db.ExecuteAsync(sql, new { StaticValue = key });
            return rows > 0;
        }

        // List all
        public async Task<IEnumerable<StaticValue>> ListAllAsync(string cid)
        {
            await EnsureApproveColumnAsync();
            const string sql = "SELECT s.static_id as StaticId, s.Catalog_id as CatalogId, s.static_value AS StaticValueKey, s.static_data AS StaticData, s.display_order as DisplayOrder, s.approve_fg as ApproveFg, s.Static_desc AS StaticDesc, s.company_id AS CompanyId, c.CatalogTitle, c.KeyTitle, c.DataTitle FROM dbo.static_value s LEFT JOIN dbo.static_value_cataglog c ON s.Catalog_id = c.Catalog_id where s.Catalog_id=@cid order by s.display_order";

            return await _db.QueryAsync<StaticValue>(sql, new { cid = cid });
        }
        // Create
        public async Task<long> CreateCatalogAsync(StaticValueCatalog model)
        {
            const string sql = @"INSERT INTO dbo.static_value_cataglog
            (Catalog_Name, Catalog_Type,Catalog_Description)
            OUTPUT INSERTED.Catalog_id
            VALUES (@CatalogName, @CatalogType,@CatalogDescription);";
            var rows = await _db.ExecuteAsync(sql, model);
            return rows;
        }

        // Read single
        public async Task<StaticValueCatalog?> GetCatalogAsync(long id)
        {
            const string sql = "SELECT Catalog_id as CatalogId, Catalog_Name as CatalogName, Catalog_Type as CatalogType, Catalog_Description as CatalogDescription, CatalogTitle, KeyTitle, DataTitle FROM dbo.static_value_cataglog WHERE Catalog_id = @Catalog_id";
            return await _db.QuerySingleOrDefaultAsync<StaticValueCatalog>(sql, new { Catalog_id = id });
        }

        // Update
        public async Task<bool> UpdateCatalogAsync(StaticValueCatalog model)
        {
            const string sql = @"
            UPDATE dbo.static_value_cataglog
            SET 
            Catalog_Name = @CatalogName,
            Catalog_Type = @CatalogType,
            Catalog_Description = @CatalogDescription,
            WHERE Catalog_id = @CatalogId;";
            var rows = await _db.ExecuteAsync(sql, model);
            return rows > 0;
        }

        // Delete
        public async Task<bool> DeleteCatalogAsync(long id)
        {
            const string sql = "DELETE FROM dbo.static_value_cataglog WHERE Catalog_id = @CatalogId;";
            var rows = await _db.ExecuteAsync(sql, new { Catalog_id = id });
            return rows > 0;
        }

        // List all
        public async Task<IEnumerable<StaticValueCatalog>> ListAllCatalogAsync()
        {
            const string sql = "SELECT Catalog_id as CatalogId, Catalog_Name as CatalogName, Catalog_Type as CatalogType, Catalog_Description as CatalogDescription, CatalogTitle, KeyTitle, DataTitle FROM dbo.static_value_cataglog";
            return await _db.QueryAsync<StaticValueCatalog>(sql);
        }

    }
}
