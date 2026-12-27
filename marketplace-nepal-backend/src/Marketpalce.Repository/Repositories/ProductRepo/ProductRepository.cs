using Dapper;
using Marketplace.Model.Models;
using System.Data;

namespace Marketpalce.Repository.Repositories.ProductRepo
{
    public class ProductRepository : IProductRepository
    {
        private readonly IDbConnection _db;
        public ProductRepository(IDbConnection db)
        {
            _db = db;
        }

        public async Task<IEnumerable<ProductModel>> GetAllAsync()
        {
            var sql = @"
    SELECT 
        p.Id,
        p.Sku,
        p.Name,
        p.Description,
        p.Short_Description AS ShortDescription,
        p.Category_Id AS CategoryId,
        p.Company_Id AS CompanyId,
        p.Rate,
        p.Brand_Id AS BrandId,
        p.Manufacturer_Id AS ManufacturerId,
        p.Hs_Code AS HsCode,
        p.Status,
        p.Is_Featured AS IsFeatured,
        p.Seo_Title AS SeoTitle,
        p.Seo_Description AS SeoDescription,
        p.Attributes,
        p.Unit,
        p.Created_By AS CreatedBy,
        p.Created_At AS CreatedAt,
        p.ActiveFlag,
        c.name AS CompanyName,
        u.full_name AS CreatedByName,

        pi.Id,
        pi.ProductId,
        pi.ImageName,
        pi.IsDefault,
        pi.CreatedAt

    FROM Products p
    LEFT JOIN ProductImages pi ON p.Id = pi.ProductId
    LEFT JOIN Companies c ON p.company_id = c.id
    LEFT JOIN Users u ON p.company_id = u.company_id AND p.created_by = u.email
    ORDER BY p.Created_At DESC
    ";

            var productDictionary = new Dictionary<int, ProductModel>();

            var products = await _db.QueryAsync<ProductModel, ProductImageModel, ProductModel>(
                sql,
                (product, image) =>
                {
                    if (!productDictionary.TryGetValue(product.Id, out var currentProduct))
                    {
                        currentProduct = product;
                        currentProduct.Images = new List<ProductImageModel>();
                        productDictionary.Add(currentProduct.Id, currentProduct);
                    }

                    if (image != null)
                    {
                        currentProduct.Images.Add(image);
                    }

                    return currentProduct;
                },
                splitOn: "Id"
            );

            return productDictionary.Values;
        }

        public async Task<PagedResult<ProductModel>> GetPaginatedAsync(int pageNumber, int pageSize, int? categoryId = null, long? companyId = null, long? brandId = null, long? manufacturerId = null, string? keyword = null, bool? activeFlag = null, string? createdBy = null, long? filterByAssignedCompanyId = null)
        {
            var offset = (pageNumber - 1) * pageSize;
            var keywordPattern = string.IsNullOrEmpty(keyword) ? null : $"%{keyword}%";

            var assignedCte = (filterByAssignedCompanyId.HasValue && filterByAssignedCompanyId.Value > 0)
                ? @"WITH AssignedTree AS (
                        SELECT c.id FROM dbo.Product_Categories c
                        INNER JOIN dbo.companies_category_assigned cca ON c.id = cca.category_id
                        WHERE cca.company_id = @AssignedCompanyId
                        UNION ALL
                        SELECT child.id FROM dbo.Product_Categories child
                        INNER JOIN AssignedTree t ON child.parent_id = t.id
                    ) "
                : "";

            var assignedFilter = (filterByAssignedCompanyId.HasValue && filterByAssignedCompanyId.Value > 0)
                ? " AND Category_Id IN (SELECT id FROM AssignedTree)"
                : "";

            // 1. Get total count
            var totalCountSql = assignedCte + "SELECT COUNT(*) FROM Products WHERE 1=1" + assignedFilter;
            if (categoryId.HasValue && categoryId > 0)
            {
                totalCountSql += " AND Category_Id = @CategoryId";
            }
            if (companyId.HasValue && companyId > 0)
            {
                totalCountSql += " AND Company_Id = @CompanyId";
            }
            if (brandId.HasValue && brandId > 0)
            {
                totalCountSql += " AND Brand_Id = @BrandId";
            }
            if (manufacturerId.HasValue && manufacturerId > 0)
            {
                totalCountSql += " AND Manufacturer_Id = @ManufacturerId";
            }
            if (!string.IsNullOrEmpty(keyword))
            {
                totalCountSql += " AND (Name LIKE @Keyword OR Sku LIKE @Keyword)";
            }
            if (activeFlag.HasValue)
            {
                totalCountSql += " AND ActiveFlag = @ActiveFlag";
            }
            if (!string.IsNullOrEmpty(createdBy))
            {
                totalCountSql += " AND created_by = @CreatedBy";
            }
            var totalCount = await _db.ExecuteScalarAsync<int>(totalCountSql, new { CategoryId = categoryId, CompanyId = companyId, BrandId = brandId, ManufacturerId = manufacturerId, Keyword = keywordPattern, ActiveFlag = activeFlag, CreatedBy = createdBy, AssignedCompanyId = filterByAssignedCompanyId });

            // 2. Get paginated product IDs
            var pagedIdsSql = assignedCte + @"
                SELECT Id FROM Products 
                WHERE 1=1" + assignedFilter;
            
            if (categoryId.HasValue && categoryId > 0)
            {
                pagedIdsSql += " AND Category_Id = @CategoryId";
            }
            if (companyId.HasValue && companyId > 0)
            {
                pagedIdsSql += " AND Company_Id = @CompanyId";
            }
            if (brandId.HasValue && brandId > 0)
            {
                pagedIdsSql += " AND Brand_Id = @BrandId";
            }
            if (manufacturerId.HasValue && manufacturerId > 0)
            {
                pagedIdsSql += " AND Manufacturer_Id = @ManufacturerId";
            }
            if (!string.IsNullOrEmpty(keyword))
            {
                pagedIdsSql += " AND (Name LIKE @Keyword OR Sku LIKE @Keyword)";
            }
            if (activeFlag.HasValue)
            {
                pagedIdsSql += " AND ActiveFlag = @ActiveFlag";
            }
            if (!string.IsNullOrEmpty(createdBy))
            {
                pagedIdsSql += " AND created_by = @CreatedBy";
            }

            pagedIdsSql += @" 
                ORDER BY Created_At DESC 
                OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY";

            var pagedIds = (await _db.QueryAsync<int>(pagedIdsSql, new { Offset = offset, PageSize = pageSize, CategoryId = categoryId, CompanyId = companyId, BrandId = brandId, ManufacturerId = manufacturerId, Keyword = keywordPattern, ActiveFlag = activeFlag, CreatedBy = createdBy, AssignedCompanyId = filterByAssignedCompanyId })).ToList();

            if (!pagedIds.Any())
            {
                return new PagedResult<ProductModel>
                {
                    Data = new List<ProductModel>(),
                    TotalCount = totalCount,
                    PageNumber = pageNumber,
                    PageSize = pageSize
                };
            }

            // 3. Get full data for those IDs
            var fullDataSql = @"
                SELECT 
                    p.Id, p.Sku, p.Name, p.Description, p.Short_Description AS ShortDescription,
                    p.Category_Id AS CategoryId, p.Company_Id AS CompanyId, p.Rate,
                    p.Brand_Id AS BrandId, p.Manufacturer_Id AS ManufacturerId, p.Hs_Code AS HsCode,
                    p.Status, p.Is_Featured AS IsFeatured, p.Seo_Title AS SeoTitle,
                    p.Seo_Description AS SeoDescription, p.Attributes, p.Created_By AS CreatedBy,
                    p.Unit,
                    p.Created_At AS CreatedAt, CAST(p.Updated_At AS datetime) AS UpdatedAt, CAST(p.Approve_Ts AS datetime) AS ApproveTs, p.ActiveFlag,
                    c.name AS CompanyName, u.full_name AS CreatedByName,
                    pi.Id, pi.ProductId, pi.ImageName, pi.IsDefault, pi.CreatedAt
                FROM Products p
                LEFT JOIN ProductImages pi ON p.Id = pi.ProductId
                LEFT JOIN Companies c ON p.company_id = c.id
                LEFT JOIN Users u ON p.company_id = u.company_id AND p.created_by = u.email
                WHERE p.Id IN @Ids
                ORDER BY p.Created_At DESC";

            var productDictionary = new Dictionary<int, ProductModel>();

            await _db.QueryAsync<ProductModel, ProductImageModel, ProductModel>(
                fullDataSql,
                (product, image) =>
                {
                    if (!productDictionary.TryGetValue(product.Id, out var currentProduct))
                    {
                        currentProduct = product;
                        currentProduct.Images = new List<ProductImageModel>();
                        productDictionary.Add(currentProduct.Id, currentProduct);
                    }
                    if (image != null)
                    {
                        currentProduct.Images.Add(image);
                    }
                    return currentProduct;
                },
                new { Ids = pagedIds },
                splitOn: "Id"
            );

            return new PagedResult<ProductModel>
            {
                Data = productDictionary.Values.ToList(),
                TotalCount = totalCount,
                PageNumber = pageNumber,
                PageSize = pageSize
            };
        }
        public async Task<List<CategoryDto>> GetAllCategoryAsync(long? companyId = null)
        {
            try
            {
                string sql;
                if (companyId.HasValue && companyId.Value > 0)
                {
                    sql = @"
    WITH AssignedDown AS (
        SELECT c.id, c.name, c.slug, c.parent_id, c.depth, c.imageUrl, c.ActiveFlag
        FROM dbo.Product_Categories c
        INNER JOIN dbo.companies_category_assigned a ON a.category_id = c.id
        WHERE a.company_id = @CompanyId
        UNION ALL
        SELECT child.id, child.name, child.slug, child.parent_id, child.depth, child.imageUrl, child.ActiveFlag
        FROM dbo.Product_Categories child
        INNER JOIN AssignedDown d ON child.parent_id = d.id
    ),
    AssignedUp AS (
        SELECT c.id, c.name, c.slug, c.parent_id, c.depth, c.imageUrl, c.ActiveFlag
        FROM dbo.Product_Categories c
        INNER JOIN dbo.companies_category_assigned a ON a.category_id = c.id
        WHERE a.company_id = @CompanyId
        UNION ALL
        SELECT parent.id, parent.name, parent.slug, parent.parent_id, parent.depth, parent.imageUrl, parent.ActiveFlag
        FROM dbo.Product_Categories parent
        INNER JOIN AssignedUp u ON parent.id = u.parent_id
    ),
    VisibleTree AS (
        SELECT id, name, slug, parent_id, depth, imageUrl, ActiveFlag, 1 AS has_access FROM AssignedDown
        UNION ALL
        SELECT id, name, slug, parent_id, depth, imageUrl, ActiveFlag, 0 AS has_access FROM AssignedUp
    )
    SELECT id AS Id, name AS Name, slug AS Slug, parent_id AS ParentId, depth AS Depth, imageUrl AS Image, ActiveFlag AS ActiveFlag, CAST(MAX(has_access) AS BIT) AS HasAccess
    FROM VisibleTree
    GROUP BY id, name, slug, parent_id, depth, imageUrl, ActiveFlag
    ORDER BY Depth ASC;";
                }
                else
                {
                    sql = @"
    SELECT id AS Id, name AS Name, slug AS Slug, parent_id AS ParentId, depth AS Depth, imageUrl as Image, ActiveFlag AS ActiveFlag
    FROM dbo.Product_Categories
    ORDER BY depth ASC";
                }

                var flatList = (await _db.QueryAsync<CategoryDto>(sql, new { CompanyId = companyId })).ToList();

                var lookup = flatList.ToDictionary(c => c.Id);

                foreach (var cat in flatList)
                    cat.Children = new List<CategoryDto>();

                var roots = new List<CategoryDto>();

                foreach (var cat in flatList)
                {
                    if (cat.ParentId.HasValue && cat.ParentId.Value != 0 && lookup.ContainsKey(cat.ParentId.Value))
                    {
                        lookup[cat.ParentId.Value].Children.Add(cat); // <--- NullReferenceException can happen here
                    }
                    else
                    {
                        roots.Add(cat);
                    }
                }

                return roots;
            }
            catch (Exception ex)
            {
                throw new Exception("Failed to load categories from database.", ex);
            }
        }
        public async Task<int> AddReviewAsync(ProductReview review)
        {
            string sql = @"
        INSERT INTO ProductReviews
        (
            ProductId,
            Rating,
            Comment
        )
        VALUES
        (
            @ProductId,
            @Rating,
            @Comment
        )";

            var result = await _db.ExecuteAsync(sql, review);

            return result;
        }
        public async Task<List<CategoryDto>> GetparentChild(int parentid = 0, long? companyId = null)
        {
            string sql;
            if (companyId.HasValue && companyId.Value > 0)
            {
                var parentCondition = parentid == 0
                    ? "(parent_id IS NULL OR parent_id = 0)"
                    : "parent_id = @ParentId";

                sql = $@"
        WITH AssignedDown AS (
            SELECT c.id, c.name, c.slug, c.parent_id, c.depth, c.ActiveFlag
            FROM dbo.Product_Categories c
            INNER JOIN dbo.companies_category_assigned a ON a.category_id = c.id
            WHERE a.company_id = @CompanyId
            UNION ALL
            SELECT child.id, child.name, child.slug, child.parent_id, child.depth, child.ActiveFlag
            FROM dbo.Product_Categories child
            INNER JOIN AssignedDown d ON child.parent_id = d.id
        ),
        AssignedUp AS (
            SELECT c.id, c.name, c.slug, c.parent_id, c.depth, c.ActiveFlag
            FROM dbo.Product_Categories c
            INNER JOIN dbo.companies_category_assigned a ON a.category_id = c.id
            WHERE a.company_id = @CompanyId
            UNION ALL
            SELECT parent.id, parent.name, parent.slug, parent.parent_id, parent.depth, parent.ActiveFlag
            FROM dbo.Product_Categories parent
            INNER JOIN AssignedUp u ON parent.id = u.parent_id
        ),
        VisibleTree AS (
            SELECT id, name, slug, parent_id, depth, ActiveFlag, 1 AS has_access FROM AssignedDown
            UNION ALL
            SELECT id, name, slug, parent_id, depth, ActiveFlag, 0 AS has_access FROM AssignedUp
        )
        SELECT
            id AS Id,
            name AS Name,
            slug AS Slug,
            parent_id AS ParentId,
            depth AS Depth,
            ActiveFlag AS ActiveFlag,
            CAST(MAX(has_access) AS BIT) AS HasAccess
        FROM VisibleTree
        WHERE {parentCondition}
        GROUP BY id, name, slug, parent_id, depth, ActiveFlag
        ORDER BY depth ASC;";
            }
            else
            {
                sql = @"
        SELECT
            id AS Id,
            name AS Name,
            slug AS Slug,
            parent_id AS ParentId,
            depth AS Depth,
            ActiveFlag AS ActiveFlag
        FROM dbo.Product_Categories where 1=1";

                if (parentid == 0)
                {
                    sql += " AND depth = 0";
                }
                else
                {
                    sql += " AND parent_id = @ParentId";
                }

                sql += " ORDER BY depth ASC";
            }

            var rootCategories = (await _db.QueryAsync<CategoryDto>(sql, new { ParentId = parentid, CompanyId = companyId })).ToList();
            return rootCategories;
        }

        public async Task<ProductModel> GetByIdAsync(int id)
        {
            var sql = @"
    SELECT 
        p.id AS Id,
        p.sku AS Sku,
        p.name AS Name,
        p.description AS Description,
        p.short_description AS ShortDescription,
        p.category_id AS CategoryId,
        p.company_id AS CompanyId,
        p.rate AS Rate,
        p.brand_id AS BrandId,
        p.manufacturer_id AS ManufacturerId,
        p.hs_code AS HsCode,
        p.status AS Status,
        p.is_featured AS IsFeatured,
        p.seo_title AS SeoTitle,
        p.seo_description AS SeoDescription,
        p.attributes AS Attributes,
        p.unit AS Unit,
        p.created_by AS CreatedBy,
        p.created_at AS CreatedAt,
        p.ActiveFlag,
        pc.name AS CategoryName,
        c.name AS CompanyName,
        u.full_name AS CreatedByName,

        pi.Id,
        pi.ProductId,
        pi.ImageName,
        pi.IsDefault,
        pi.CreatedAt

    FROM Products p
    LEFT JOIN ProductImages pi ON p.id = pi.ProductId
    LEFT JOIN Companies c ON p.company_id = c.id
    LEFT JOIN product_Categories pc ON p.category_id = pc.id
    LEFT JOIN Users u ON p.company_id = u.company_id AND p.created_by = u.email
    WHERE p.id = @Id";

            var productDictionary = new Dictionary<int, ProductModel>();

            var result = await _db.QueryAsync<ProductModel, ProductImageModel, ProductModel>(
                sql,
                (product, image) =>
                {
                    if (!productDictionary.TryGetValue(product.Id, out var productEntry))
                    {
                        productEntry = product;
                        productEntry.Images = new List<ProductImageModel>();
                        productDictionary.Add(productEntry.Id, productEntry);
                    }

                    if (image != null)
                        productEntry.Images.Add(image);

                    return productEntry;
                },
                new { Id = id },
                splitOn: "Id"
            );

            return productDictionary.Values.FirstOrDefault();
        }
        public async Task<int> CreateAsync(ProductModel product)
        {
            // 🔹 Check for duplicate: Name + Manufacturer + Brand + Category
            var duplicate = await _db.ExecuteScalarAsync<int>(@"
        SELECT COUNT(1)
        FROM [NepalDistributers].[dbo].[products]
        WHERE Name = @Name
          AND Manufacturer_Id = @ManufacturerId
          AND Brand_Id = @BrandId
          AND Category_Id = @CategoryId
    ", product);

            if (duplicate > 0)
                throw new Exception("A product with the same name, manufacturer, brand, and category already exists.");

            // 🔹 Generate SKU and SEO
            await GenerateSkuAndSeoAsync(product);

            // 🔹 Insert product
            var sql = @"
        INSERT INTO [NepalDistributers].[dbo].[products]
        (company_id, sku, name, description, short_description, category_id, brand_id, manufacturer_id,
         rate, hs_code, status, is_featured, seo_title, seo_description, attributes, unit,
         created_by, created_at, updated_at, ActiveFlag)
        VALUES
        (@CompanyId, @Sku, @Name, @Description, @ShortDescription, @CategoryId, @BrandId, @ManufacturerId,
         @Rate, @HsCode, @Status, @IsFeatured, @SeoTitle, @SeoDescription, @Attributes, @Unit,
         @CreatedBy, SYSDATETIME(), SYSDATETIME(), @ActiveFlag);

        SELECT CAST(SCOPE_IDENTITY() AS INT);
    ";

            return await _db.ExecuteScalarAsync<int>(sql, product);
        }

        public async Task<bool> UpdateAsync(ProductModel product)
        {
            await GenerateSkuAndSeoAsync(product);

            var parameters = new DynamicParameters();
            var setClauses = new List<string>();

            if (!string.IsNullOrEmpty(product.Sku))
            {
                setClauses.Add("sku = @Sku");
                parameters.Add("@Sku", product.Sku);
            }

            if (!string.IsNullOrEmpty(product.Name))
            {
                setClauses.Add("name = @Name");
                parameters.Add("@Name", product.Name);
            }

            if (!string.IsNullOrEmpty(product.Description))
            {
                setClauses.Add("description = @Description");
                parameters.Add("@Description", product.Description);
            }

            if (product.CategoryId > 0)
            {
                setClauses.Add("category_id = @CategoryId");
                parameters.Add("@CategoryId", product.CategoryId);
            }

            if (product.BrandId > 0)
            {
                setClauses.Add("brand_id = @BrandId");
                parameters.Add("@BrandId", product.BrandId);
            }

            if (product.ManufacturerId > 0)
            {
                setClauses.Add("manufacturer_id = @ManufacturerId");
                parameters.Add("@ManufacturerId", product.ManufacturerId);
            }

            setClauses.Add("rate = @Rate");
            parameters.Add("@Rate", product.Rate);

            if (!string.IsNullOrEmpty(product.HsCode))
            {
                setClauses.Add("hs_code = @HsCode");
                parameters.Add("@HsCode", product.HsCode);
            }

            if (!string.IsNullOrEmpty(product.Status))
            {
                setClauses.Add("status = @Status");
                parameters.Add("@Status", product.Status);
            }

            if (product.IsFeatured.HasValue)
            {
                setClauses.Add("is_featured = @IsFeatured");
                parameters.Add("@IsFeatured", product.IsFeatured);
            }

            if (!string.IsNullOrEmpty(product.SeoTitle))
            {
                setClauses.Add("seo_title = @SeoTitle");
                parameters.Add("@SeoTitle", product.SeoTitle);
            }

            setClauses.Add("ActiveFlag = @ActiveFlag");
            parameters.Add("@ActiveFlag", product.ActiveFlag);

            if (!string.IsNullOrEmpty(product.SeoDescription))
            {
                setClauses.Add("seo_description = @SeoDescription");
                parameters.Add("@SeoDescription", product.SeoDescription);
            }

            if (!string.IsNullOrEmpty(product.Attributes))
            {
                setClauses.Add("attributes = @Attributes");
                parameters.Add("@Attributes", product.Attributes);
            }

            if (!string.IsNullOrEmpty(product.Unit))
            {
                setClauses.Add("unit = @Unit");
                parameters.Add("@Unit", product.Unit);
            }

            // Always update timestamp
            setClauses.Add("updated_at = @UpdatedAt");
            parameters.Add("@UpdatedAt", DateTime.UtcNow);

            parameters.Add("@Id", product.Id);

            var sql = $@"
        UPDATE [NepalDistributers].[dbo].[products]
        SET {string.Join(", ", setClauses)}
        WHERE id = @Id";

            return (await _db.ExecuteAsync(sql, parameters)) > 0;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var sql = "DELETE FROM [NepalDistributers].[dbo].[products] WHERE id=@Id";
            return (await _db.ExecuteAsync(sql, new { Id = id })) > 0;
        }
        public async Task<long> AddCatagoryAsync(CreateCategoryDto dto, string? imageUrl)
        {
            // Step 1: Check duplicate name under same parent
            var existingName = await _db.ExecuteScalarAsync<int>(
                @"SELECT COUNT(1) 
          FROM dbo.Product_Categories 
          WHERE Name = @Name 
          AND ISNULL(parent_id, 0) = ISNULL(@ParentId, 0)",
                new { Name = dto.Name, ParentId = dto.ParentId });

            if (existingName > 0)
                throw new Exception("Category already exists under this parent.");

            // Step 2: Insert with stored procedure
            var p = new DynamicParameters();
            p.Add("@name", dto.Name);
            p.Add("@slug", dto.Slug);
            p.Add("@parent_id", (dto.ParentId == 0) ? null : dto.ParentId);
            p.Add("@image_url", imageUrl); 
            p.Add("@new_id", dbType: DbType.Int64, direction: ParameterDirection.Output);

            await _db.ExecuteAsync("dbo.sp_AddCategory", p, commandType: CommandType.StoredProcedure);

            long newId = p.Get<long>("@new_id");

            // 🔹 Ensure ActiveFlag is set correctly (default to 1 if not specified)
            await _db.ExecuteAsync("UPDATE dbo.Product_Categories SET ActiveFlag = @ActiveFlag WHERE id = @Id", 
                new { ActiveFlag = dto.ActiveFlag, Id = newId });

            return newId;
        }

        // Move (re-parent) a category with full professional validation
        public async Task MoveCatagoryAsync(MoveCategoryDto dto)
        {
            // Dapper requires the connection to be explicitly open for transactions
            if (_db.State != System.Data.ConnectionState.Open)
                _db.Open();

            using var tx = _db.BeginTransaction();
            try
            {
                // 1. Basic Validation: Existence
                var category = await GetCatagoryByIdAsync(dto.CategoryId, tx);
                if (category == null) throw new Exception("Source category does not exist.");

                // 2. Self-Move Prevention
                if (dto.CategoryId == dto.NewParentId)
                    throw new Exception("A category cannot be moved under itself.");

                // null = move to root, otherwise use the provided parent ID
                long? targetParentId = dto.NewParentId;
                CategoryDto? targetParent = null;

                if (targetParentId.HasValue)
                {
                    targetParent = await GetCatagoryByIdAsync(targetParentId.Value, tx);
                    if (targetParent == null) throw new Exception("Target parent category does not exist.");

                    // 3. Infinite Loop Prevention: Cannot move under its own descendants
                    bool isDescendant = await IsCategoryDescendantOfAsync(targetParentId.Value, dto.CategoryId, tx);
                    if (isDescendant) throw new Exception("Infinite loop detected: Cannot move a category under its own descendants.");
                }

                // 4. Calculate the new depth for the moved node
                short newDepth = (short)(targetParent == null ? 0 : targetParent.Depth + 1);

                // 5. Update the parent_id and initial depth
                await _db.ExecuteAsync(
                    "UPDATE dbo.Product_Categories SET parent_id = @ParentId, depth = @Depth, updated_at = SYSUTCDATETIME() WHERE id = @Id",
                    new { ParentId = targetParentId, Depth = newDepth, Id = dto.CategoryId },
                    transaction: tx
                );

                // 6. Recursively update all descendants' depth and slugs
                // We reuse the Rebuild logic but pass the transaction to keep it safe
                await RebuildAllCategorySlugsAsync(tx);

                tx.Commit();
            }
            catch (Exception)
            {
                tx.Rollback();
                throw;
            }
        }

        /** Helper to check if potentialParent is a child/descendant of sourceCategory */
        private async Task<bool> IsCategoryDescendantOfAsync(long potentialParentId, long sourceCategoryId, IDbTransaction tx)
        {
            // First check: is the potential parent itself the source?
            if (potentialParentId == sourceCategoryId) return true;

            var current = await GetCatagoryByIdAsync(potentialParentId, tx);
            // Walk up the tree from potentialParentId to root
            while (current != null && current.ParentId.HasValue)
            {
                if (current.ParentId.Value == sourceCategoryId) return true;
                current = await GetCatagoryByIdAsync(current.ParentId.Value, tx);
            }
            return false;
        }

        /** Overload for GetCatagoryByIdAsync to support transactions */
        private async Task<CategoryDto?> GetCatagoryByIdAsync(long id, IDbTransaction tx)
        {
            const string sql = "SELECT id AS Id, name AS Name, slug AS Slug, parent_id AS ParentId, depth AS Depth FROM dbo.Product_Categories WHERE id = @Id";
            return await _db.QueryFirstOrDefaultAsync<CategoryDto>(sql, new { Id = id }, transaction: tx);
        }

        private async Task RebuildAllCategorySlugsAsync(IDbTransaction? tx = null)
        {
            var categories = (await _db.QueryAsync<CategoryDto>(
                "SELECT id AS Id, name AS Name, slug AS Slug, parent_id AS ParentId, depth AS Depth FROM dbo.Product_Categories",
                transaction: tx
            )).ToList();
            
            var lookup = categories.ToDictionary(c => c.Id);
            
            foreach (var cat in categories) 
                cat.Children = new List<CategoryDto>();
                
            var roots = new List<CategoryDto>();
            
            foreach (var cat in categories)
            {
                if (cat.ParentId.HasValue && cat.ParentId.Value != 0 && lookup.ContainsKey(cat.ParentId.Value))
                    lookup[cat.ParentId.Value].Children.Add(cat);
                else
                    roots.Add(cat);
            }

            var updates = new List<(long Id, string Slug, short Depth)>();
            
            void Traverse(CategoryDto node, string parentSlug, short depth)
            {
                var segment = System.Text.RegularExpressions.Regex.Replace(node.Name.ToLower().Trim(), @"\s+", "-");
                segment = System.Text.RegularExpressions.Regex.Replace(segment, @"[^a-z0-9-]", "");
                
                var newSlug = string.IsNullOrEmpty(parentSlug) ? segment : $"{parentSlug}-{segment}";
                
                if (node.Slug != newSlug || node.Depth != depth)
                {
                    updates.Add((node.Id, newSlug, depth));
                }
                
                foreach (var child in node.Children)
                {
                    Traverse(child, newSlug, (short)(depth + 1));
                }
            }

            foreach (var root in roots)
            {
                Traverse(root, "", 0);
            }

            if (updates.Any())
            {
                var sql = "UPDATE dbo.Product_Categories SET slug = @Slug, depth = @Depth, updated_at = SYSUTCDATETIME() WHERE id = @Id";
                await _db.ExecuteAsync(sql, updates.Select(u => new { Slug = u.Slug, Depth = u.Depth, Id = u.Id }).ToList(), transaction: tx);
            }
        }

        // Return nested JSON tree (string) from stored proc
        public async Task<string> GetCatagoryTreeJsonAsync()
        {
            // sp_GetCategoriesTreeJson returns JSON text
            var json = await _db.QueryFirstOrDefaultAsync<string>("dbo.sp_GetCategoriesTreeJson", commandType: CommandType.StoredProcedure);
            return json ?? "[]";
        }

        // Get direct children
        public async Task<IEnumerable<CategoryDto>> GetCatagoryChildrenAsync(long? parentId)
        {
            var sql = @"SELECT id AS Id, name AS Name, slug AS Slug, parent_id AS ParentId, depth AS Depth
                        FROM dbo.Product_Categories
                        WHERE parent_id = @pid
                        ORDER BY name";
            return await _db.QueryAsync<CategoryDto>(sql, new { pid = parentId });
        }

        // Get single category by id
        public async Task<CategoryDto?> GetCatagoryByIdAsync(long id)
        {
            var sql = @"SELECT id AS Id, name AS Name, slug AS Slug, parent_id AS ParentId, depth AS Depth, ImageUrl AS Image, ActiveFlag AS ActiveFlag 
                        FROM dbo.Product_Categories WHERE id = @id";
            return await _db.QueryFirstOrDefaultAsync<CategoryDto>(sql, new { id });
        }
        public async Task<bool> UpdateCategoryAsync(int id, CreateCategoryDto dto, string? imageUrl)
        {
            try
            {

                // 🔹 Check exists
                var exists = await _db.ExecuteScalarAsync<int>(
                    "SELECT COUNT(1) FROM dbo.Product_Categories WHERE id = @Id",
                    new { Id = id });

                if (exists == 0)
                    throw new Exception("Category not found");

                // 🔹 Duplicate check
                if (!string.IsNullOrEmpty(dto.Name))
                {
                    var duplicate = await _db.ExecuteScalarAsync<int>(
                        @"SELECT COUNT(1)
              FROM dbo.Product_Categories
              WHERE name = @Name
              AND ISNULL(parent_id,0) = ISNULL(@ParentId,0)
              AND id <> @Id",
                        new
                        {
                            Name = dto.Name,
                            ParentId = dto.ParentId,
                            Id = id
                        });

                    if (duplicate > 0)
                        throw new Exception("Category already exists under same parent");
                }

                // 🔹 Build update
                var parameters = new DynamicParameters();
                var setClauses = new List<string>();

                if (!string.IsNullOrEmpty(dto.Name))
                {
                    setClauses.Add("name = @Name");
                    parameters.Add("@Name", dto.Name);
                }

                if (!string.IsNullOrEmpty(dto.Slug))
                {
                    setClauses.Add("slug = @Slug");
                    parameters.Add("@Slug", dto.Slug);
                }

                setClauses.Add("parent_id = @ParentId");
                parameters.Add("@ParentId", (dto.ParentId == 0) ? null : dto.ParentId);

                if (!string.IsNullOrEmpty(imageUrl))
                {
                    setClauses.Add("imageUrl = @ImageUrl"); // ⚠️ FIX THIS COLUMN NAME
                    parameters.Add("@ImageUrl", imageUrl);
                }

                // 🔹 Calculate new depth based on the parent
                long? resolvedParentId = (dto.ParentId == 0) ? null : dto.ParentId;
                short newDepth = 0;
                if (resolvedParentId.HasValue)
                {
                    var parentCat = await _db.QueryFirstOrDefaultAsync<CategoryDto>(
                        "SELECT id AS Id, depth AS Depth FROM dbo.Product_Categories WHERE id = @Id",
                        new { Id = resolvedParentId.Value }
                    );
                    newDepth = (short)(parentCat != null ? parentCat.Depth + 1 : 0);
                }

                setClauses.Add("depth = @Depth");
                parameters.Add("@Depth", newDepth);

                setClauses.Add("ActiveFlag = @ActiveFlag");
                parameters.Add("@ActiveFlag", dto.ActiveFlag);

                if (!setClauses.Any())
                    throw new Exception("No fields to update");

                setClauses.Add("updated_at = SYSUTCDATETIME()");

                parameters.Add("@Id", id);

                var sql = $@"
                    UPDATE dbo.Product_Categories
                    SET {string.Join(", ", setClauses)}
                    WHERE id = @Id";

                var rows = await _db.ExecuteAsync(sql, parameters);

                // 🔹 Cascading deactivation: If parent is inactive, all descendants become inactive
                if (rows > 0 && !dto.ActiveFlag)
                {
                    const string cascadeSql = @"
                        WITH CategoryTree AS (
                            SELECT id FROM dbo.Product_Categories WHERE parent_id = @Id
                            UNION ALL
                            SELECT c.id FROM dbo.Product_Categories c
                            INNER JOIN CategoryTree ct ON c.parent_id = ct.id
                        )
                        UPDATE dbo.Product_Categories 
                        SET ActiveFlag = 0, updated_at = SYSUTCDATETIME()
                        WHERE id IN (SELECT id FROM CategoryTree)";
                    
                    await _db.ExecuteAsync(cascadeSql, new { Id = id });
                }

                // 🔹 Rebuild slugs and sync depth for all descendants
                if (rows > 0)
                {
                    await RebuildAllCategorySlugsAsync();
                }

                return rows > 0;
            }
            catch (Exception ex)
            {

                throw;
            }
        }
        public async Task<bool> ApproveProductAsync(long Productid, string approvedBy, string details, IDbTransaction? transaction = null)
        {
            try
            {
                const string approveSql = @"
                UPDATE dbo.products
                    SET
                        approve_ts = SYSUTCDATETIME(),
                        approve_fg = 1,
                        updated_at = SYSUTCDATETIME()
                    WHERE
                    id = @Id;
                ";

                var approveRows = await _db.ExecuteAsync(approveSql, new { Id = Productid }, transaction);

                if (approveRows > 0)
                {
                    // For bulk approve, we don't have companyId easily available per product without fetching
                    // We can pass null or fetch it. For now, we'll allow null in LogUserActionAsync
                    await UserLogRepository.LogUserActionAsync(_db, Productid, null, "Product Approved", details, approvedBy, transaction);
                    return true;
                }

                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }
        public async Task<ProductModel> GetByIdAsync(int id, IDbTransaction tx)
        {
            var sql = @"
                SELECT 
                    p.Id,
                    p.Sku,
                    p.Name,
                    p.Description,
                    p.Short_Description AS ShortDescription,
                    p.Category_Id AS CategoryId,
                    p.Company_Id AS CompanyId,
                    p.Rate,
                    p.Brand_Id AS BrandId,
                    p.Manufacturer_Id AS ManufacturerId,
                    p.Hs_Code AS HsCode,
                    p.Status,
                    p.Is_Featured AS IsFeatured,
                    p.Seo_Title AS SeoTitle,
                    p.Seo_Description AS SeoDescription,
                    p.Attributes,
                    p.Unit,
                    p.Created_By AS CreatedBy,
                    p.Created_At AS CreatedAt,
                    p.ActiveFlag,
                    c.name AS CompanyName,
                    u.full_name AS CreatedByName
                FROM Products p
                LEFT JOIN Companies c ON p.company_id = c.id
                LEFT JOIN Users u ON p.company_id = u.company_id AND p.created_by = u.email
                WHERE p.id = @Id";

            return await _db.QuerySingleOrDefaultAsync<ProductModel>(sql, new { Id = id }, tx);
        }

        public async Task ApproveProductAsync(
            int id,
            int companyId,
            string approvedByEmail,
            string remarks,
            IDbTransaction tx)
        {
            await _db.ExecuteAsync(
                @"UPDATE dbo.products
                    SET
                        approve_ts = SYSUTCDATETIME(),
                        approve_fg = 1,
                        updated_at = SYSUTCDATETIME(),
                        status = 'Approved'
                    WHERE
                    id = @Id;",
                new { id },
                tx
            );

            await UserLogRepository.LogUserActionAsync(_db, id, companyId, "Product Approved", remarks ?? "Product approved by admin", approvedByEmail, tx);
        }

        public async Task RejectProductAsync(
            int id,
            int companyId,
            string rejectedByEmail,
            string remarks,
            IDbTransaction tx)
        {
            await _db.ExecuteAsync(
                @"UPDATE dbo.products
                    SET
                        approve_ts = SYSUTCDATETIME(),
                        approve_fg = 0,
                        updated_at = SYSUTCDATETIME(),
                        status = 'Rejected'
                    WHERE
                    id = @Id;",
                new { id },
                tx
            );

            await UserLogRepository.LogUserActionAsync(_db, id, companyId, "Product Rejected", remarks ?? "Product rejected by admin", rejectedByEmail, tx);
        }
        public async Task AddProductCreditAsync(
            int companyId,
            int productId,
            string remarks,
            string email,
            IDbTransaction tx)
        {
            await _db.ExecuteAsync(
                "sp_AddProductAndUpdateCredit",
                new
                {
                    company_id = companyId,
                    product_id = productId,
                    remarks = remarks
                },
                tx,
                commandType: CommandType.StoredProcedure
            );
        }

        public async Task InsertProductNoteAsync(
            int companyId,
            int productId,
            string email,
            string remarks,
            IDbTransaction tx)
        {
            await _db.ExecuteAsync(
                @"INSERT INTO Notes (companyId, source, email, Remarks)
              VALUES (@companyId, @source, @email, @remarks)",
                new
                {
                    companyId,
                    source = productId.ToString(),
                    email,
                    remarks
                },
                tx
            );
        }

        // Add this private helper method to the ProductRepository class to resolve CS0103
        private static Task GenerateSkuAndSeoAsync(ProductModel product)
        {
            // Example implementation: generate SKU and SEO fields if missing
            if (string.IsNullOrWhiteSpace(product.Sku))
            {
                product.Sku = $"SKU-{product.Name?.Replace(" ", "-").ToUpperInvariant()}";
            }
            if (string.IsNullOrWhiteSpace(product.SeoTitle))
            {
                product.SeoTitle = product.Name;
            }
            if (string.IsNullOrWhiteSpace(product.SeoDescription))
            {
                product.SeoDescription = product.Description?.Length > 150
                    ? product.Description.Substring(0, 150)
                    : product.Description;
            }
            return Task.CompletedTask;
        }

        public async Task InsertProductImagesAsync(int productId, List<ProductImageModel> images)
        {
            var sql = @"
        INSERT INTO ProductImages (ProductId, ImageName, IsDefault, CreatedAt)
        VALUES (@ProductId, @ImageName, @IsDefault, GETUTCDATE())";

            foreach (var image in images)
            {
                await _db.ExecuteAsync(sql, new
                {
                    ProductId = productId,
                    ImageName = image.ImageName,
                    IsDefault = image.IsDefault
                });
            }
        }
        public async Task DeleteProductImagesByIdsAsync(int productId, List<int> imageIds)
        {
            var query = "DELETE FROM ProductImages WHERE ProductId = @ProductId AND Id IN @ImageIds";
            await _db.ExecuteAsync(query, new { ProductId = productId, ImageIds = imageIds });
        }

        public async Task UpdateProductImageDefaultAsync(int productId, int? defaultImageId)
        {
            var clearSql = "UPDATE ProductImages SET IsDefault = 0 WHERE ProductId = @ProductId";
            await _db.ExecuteAsync(clearSql, new { ProductId = productId });

            if (defaultImageId.HasValue)
            {
                var setSql = "UPDATE ProductImages SET IsDefault = 1 WHERE ProductId = @ProductId AND Id = @DefaultImageId";
                await _db.ExecuteAsync(setSql, new { ProductId = productId, DefaultImageId = defaultImageId.Value });
            }
        }
        public async Task<IEnumerable<ProductModel>> SearchProductsAsync(
    string? categoryIds,
    string? keyword,
    long? companyId)
        {
            var parameters = new DynamicParameters();
            parameters.Add("@CategoryIds", categoryIds, DbType.String);
            parameters.Add("@Keyword", keyword, DbType.String);
            parameters.Add("@CompanyId", companyId, DbType.Int64);

            var spResults = (await _db.QueryAsync<ProductModel>(
                "dbo.sp_GetProductsByCategoryAndKeyword",
                parameters,
                commandType: CommandType.StoredProcedure
            )).ToList();

            // Hydrate properly aliased columns (CategoryId, CompanyId, BrandId, Status, Unit) for all SP results
            // AND include all non-rejected products added by the same company.
            var spIds = spResults.Select(x => x.Id).Distinct().ToList();
            if (spIds.Count > 0 || companyId.HasValue)
            {
                const string hydrateSql = @"
                    SELECT
                        p.id AS Id,
                        p.sku AS Sku,
                        p.name AS Name,
                        p.description AS Description,
                        p.short_description AS ShortDescription,
                        p.category_id AS CategoryId,
                        p.company_id AS CompanyId,
                        p.rate AS Rate,
                        p.brand_id AS BrandId,
                        p.manufacturer_id AS ManufacturerId,
                        p.hs_code AS HsCode,
                        p.status AS Status,
                        p.unit AS Unit,
                        p.created_by AS CreatedBy,
                        p.created_at AS CreatedAt,
                        p.ActiveFlag AS ActiveFlag,
                        pc.name AS CategoryName,
                        pc.slug AS CategorySlug
                    FROM dbo.products p
                    LEFT JOIN dbo.Product_Categories pc ON p.category_id = pc.id
                    WHERE (
                        (@HasIds = 1 AND p.id IN @Ids)
                        OR (
                            @CompanyId IS NOT NULL
                            AND p.company_id = @CompanyId
                            AND ISNULL(UPPER(p.status), 'PENDING') <> 'REJECTED'
                            AND (@Keyword IS NULL OR @Keyword = '' OR p.name LIKE '%' + @Keyword + '%' OR p.sku LIKE '%' + @Keyword + '%')
                        )
                    )
                    ORDER BY p.id DESC;";

                var hydrated = await _db.QueryAsync<ProductModel>(hydrateSql, new
                {
                    HasIds = spIds.Count > 0 ? 1 : 0,
                    Ids = spIds.Count > 0 ? spIds : new List<int> { -1 },
                    CompanyId = companyId,
                    Keyword = keyword
                });

                foreach (var item in hydrated)
                {
                    var idx = spResults.FindIndex(x => x.Id == item.Id);
                    if (idx >= 0)
                    {
                        item.DefaultImage ??= spResults[idx].DefaultImage;
                        spResults[idx] = item;
                    }
                    else
                    {
                        spResults.Insert(0, item);
                    }
                }
            }

            return spResults;
        }

        public async Task<(int GlobalCatalogCount, int MyProductsCount, int WaitingApprovalCount, int RejectedCount, List<dynamic> TopBrands, List<dynamic> TopManufacturers)> GetDashboardStatsAsync(bool myProducts, string? userEmail, long? companyId)
        {
            var param = new DynamicParameters();
            param.Add("CompanyId", companyId);
            param.Add("UserEmail", userEmail);

            string filter = " WHERE 1=1";
            if (myProducts && !string.IsNullOrEmpty(userEmail))
                filter = " WHERE prod.created_by = @UserEmail";
            else if (companyId.HasValue)
                filter = " WHERE prod.company_id = @CompanyId";

            int totalCount = await _db.ExecuteScalarAsync<int>($"SELECT COUNT(*) FROM products prod {filter}", param);
            int approvedCount = await _db.ExecuteScalarAsync<int>(
                $"SELECT COUNT(*) FROM products prod {filter} AND (UPPER(prod.status) = 'APPROVED' OR prod.approve_fg = '1')", param);
            int waitingCount = await _db.ExecuteScalarAsync<int>(
                $@"SELECT COUNT(*) FROM products prod {filter}
                   AND UPPER(ISNULL(prod.status, '')) <> 'REJECTED'
                   AND (UPPER(prod.status) = 'PENDING' OR prod.status IS NULL OR prod.approve_fg = '0')", param);
            int rejectedCount = await _db.ExecuteScalarAsync<int>(
                $@"SELECT COUNT(*) FROM products prod {filter}
                   AND UPPER(ISNULL(prod.status, '')) = 'REJECTED'
                   AND COALESCE(prod.approve_ts, prod.updated_at, prod.created_at) >= DATEADD(day, -7, SYSUTCDATETIME())", param);

            string joinFilter = "";
            if (myProducts && !string.IsNullOrEmpty(userEmail))
                joinFilter = " AND prod.created_by = @UserEmail";
            else if (companyId.HasValue)
                joinFilter = " AND prod.company_id = @CompanyId";

            var topBrands = (await _db.QueryAsync<dynamic>($@"
                SELECT TOP 4
                    COALESCE(sv.static_value, 'Brand ' + CAST(prod.brand_id AS VARCHAR)) AS name,
                    prod.brand_id AS id,
                    COUNT(*) AS productCount
                FROM products prod
                LEFT JOIN static_value sv ON prod.brand_id = sv.static_id
                WHERE prod.brand_id > 0 {joinFilter}
                GROUP BY sv.static_value, prod.brand_id
                ORDER BY productCount DESC", param)).ToList();

            var topManufacturers = (await _db.QueryAsync<dynamic>($@"
                SELECT TOP 4
                    COALESCE(m.name, 'Manuf. ' + CAST(prod.manufacturer_id AS VARCHAR)) AS name,
                    prod.manufacturer_id AS id,
                    COUNT(*) AS productCount
                FROM products prod
                LEFT JOIN manufacturers m ON prod.manufacturer_id = m.id
                WHERE prod.manufacturer_id > 0 {joinFilter}
                GROUP BY m.name, prod.manufacturer_id
                ORDER BY productCount DESC", param)).ToList();

            return (totalCount, approvedCount, waitingCount, rejectedCount, topBrands, topManufacturers);
        }

        public async Task<bool> DuplicateProductExistsAsync(string name, int categoryId, int brandId, int? excludeId = null)
        {
            var sql = excludeId.HasValue
                ? @"SELECT COUNT(1) FROM dbo.products
                    WHERE id <> @ExcludeId
                      AND LOWER(LTRIM(RTRIM(ISNULL(name, '')))) = LOWER(LTRIM(RTRIM(@Name)))
                      AND category_id = @CategoryId
                      AND brand_id = @BrandId
                      AND LOWER(ISNULL(status, '')) <> 'rejected';"
                : @"SELECT COUNT(1) FROM dbo.products
                    WHERE LOWER(LTRIM(RTRIM(ISNULL(name, '')))) = LOWER(LTRIM(RTRIM(@Name)))
                      AND category_id = @CategoryId
                      AND brand_id = @BrandId
                      AND LOWER(ISNULL(status, '')) <> 'rejected';";

            var count = await _db.ExecuteScalarAsync<int>(sql, new { ExcludeId = excludeId, Name = name ?? string.Empty, CategoryId = categoryId, BrandId = brandId });
            return count > 0;
        }

        public async Task<List<(long UserId, long? CompanyId, string? Email, string? FmcToken)>> GetAdminNotificationRecipientsAsync()
        {
            var rows = await _db.QueryAsync<(long UserId, long? CompanyId, string? Email, string? FmcToken)>(@"
                SELECT DISTINCT u.id AS UserId, u.company_id AS CompanyId, u.email AS Email, u.fmc_token AS FmcToken
                FROM dbo.users u
                INNER JOIN dbo.companies c ON c.id = u.company_id
                WHERE UPPER(ISNULL(c.company_type, '')) = 'ADMIN'");
            return rows.ToList();
        }

        public async Task<(bool Found, bool RequiresStaticApproval, List<(string Type, int StaticId, int CatalogId, string Value)> UnapprovedItems, ProductModel? Product)> ProcessApprovalActionAsync(
            int id, int actorCompanyId, string actorEmail, string action, string? remarks, bool approveNewStaticValues)
        {
            if (_db.State != ConnectionState.Open)
                _db.Open();

            using var tx = _db.BeginTransaction();
            try
            {
                var product = await GetByIdAsync(id, tx);
                if (product == null)
                {
                    tx.Rollback();
                    return (false, false, new List<(string, int, int, string)>(), null);
                }

                if (action == "Approved")
                {
                    var unapprovedStaticItems = new List<(string Type, int StaticId, int CatalogId, string Value)>();

                    if (product.BrandId > 0)
                    {
                        var b = await _db.QueryFirstOrDefaultAsync<dynamic>(
                            "SELECT static_id AS StaticId, Catalog_id AS CatalogId, ISNULL(static_value, static_data) AS Value, ISNULL(approve_fg, 'Y') AS ApproveFg FROM dbo.static_value WHERE static_id = @Id",
                            new { Id = product.BrandId }, tx);
                        if (b != null && !string.Equals(Convert.ToString(b.ApproveFg), "Y", StringComparison.OrdinalIgnoreCase))
                            unapprovedStaticItems.Add(("Brand", Convert.ToInt32(b.StaticId), Convert.ToInt32(b.CatalogId), Convert.ToString(b.Value) ?? ""));
                    }

                    if (product.ManufacturerId > 0)
                    {
                        var m = await _db.QueryFirstOrDefaultAsync<dynamic>(
                            "SELECT static_id AS StaticId, Catalog_id AS CatalogId, ISNULL(static_value, static_data) AS Value, ISNULL(approve_fg, 'Y') AS ApproveFg FROM dbo.static_value WHERE static_id = @Id",
                            new { Id = product.ManufacturerId }, tx);
                        if (m != null && !string.Equals(Convert.ToString(m.ApproveFg), "Y", StringComparison.OrdinalIgnoreCase))
                            unapprovedStaticItems.Add(("Manufacture", Convert.ToInt32(m.StaticId), Convert.ToInt32(m.CatalogId), Convert.ToString(m.Value) ?? ""));
                    }

                    if (!string.IsNullOrWhiteSpace(product.Unit))
                    {
                        var u = await _db.QueryFirstOrDefaultAsync<dynamic>(@"
                            SELECT TOP 1 s.static_id AS StaticId, s.Catalog_id AS CatalogId, ISNULL(s.static_value, s.static_data) AS Value, ISNULL(s.approve_fg, 'Y') AS ApproveFg
                            FROM dbo.static_value s
                            INNER JOIN dbo.static_value_cataglog c ON c.Catalog_id = s.Catalog_id
                            WHERE LOWER(c.Catalog_Name) = 'units' AND (s.static_value = @Unit OR s.static_data = @Unit)",
                            new { Unit = product.Unit }, tx);
                        if (u != null && !string.Equals(Convert.ToString(u.ApproveFg), "Y", StringComparison.OrdinalIgnoreCase))
                            unapprovedStaticItems.Add(("Unit", Convert.ToInt32(u.StaticId), Convert.ToInt32(u.CatalogId), Convert.ToString(u.Value) ?? ""));
                    }

                    if (unapprovedStaticItems.Count > 0)
                    {
                        if (!approveNewStaticValues)
                        {
                            tx.Rollback();
                            return (true, true, unapprovedStaticItems, product);
                        }

                        var idsToApprove = unapprovedStaticItems.Select(x => x.StaticId).Distinct().ToList();
                        await _db.ExecuteAsync(
                            "UPDATE dbo.static_value SET approve_fg = 'Y' WHERE static_id IN @Ids",
                            new { Ids = idsToApprove }, tx);
                    }

                    await ApproveProductAsync(id, product.CompanyId ?? actorCompanyId, actorEmail, remarks ?? "Approved", tx);
                    await AddProductCreditAsync(product.CompanyId ?? actorCompanyId, product.Id, remarks ?? "Approved", actorEmail, tx);
                }
                else if (action == "Rejected")
                {
                    await RejectProductAsync(id, product.CompanyId ?? actorCompanyId, actorEmail, remarks ?? "Rejected", tx);
                }

                tx.Commit();
                return (true, false, new List<(string, int, int, string)>(), product);
            }
            catch
            {
                tx.Rollback();
                throw;
            }
        }

        public async Task<List<(long UserId, long? CompanyId, string? Email, string? FmcToken)>> GetProductApprovalRecipientsAsync(long companyId, string? createdBy)
        {
            var rows = await _db.QueryAsync<(long UserId, long? CompanyId, string? Email, string? FmcToken)>(@"
                SELECT id AS UserId, company_id AS CompanyId, email AS Email, fmc_token AS FmcToken
                FROM dbo.users
                WHERE company_id = @CompanyId
                  AND (email = @CreatedBy OR UPPER(ISNULL(role, '')) = 'CADMIN')",
                new { CompanyId = companyId, CreatedBy = createdBy ?? string.Empty });
            return rows.ToList();
        }

        public async Task<List<(long OrderId, string OrderNumber)>> ReleasePendingOrdersForApprovedProductAsync(int productId)
        {
            const string releaseSql = @"
                SELECT DISTINCT o.id AS OrderId, o.order_number AS OrderNumber
                FROM dbo.orders o
                JOIN dbo.order_items oi ON o.id = oi.order_id
                WHERE oi.product_id = @ProductId
                  AND LOWER(ISNULL(o.status, '')) = 'pending'
                  AND NOT EXISTS (
                      SELECT 1
                      FROM dbo.order_items oi2
                      JOIN dbo.products p2 ON oi2.product_id = p2.id
                      WHERE oi2.order_id = o.id
                        AND UPPER(ISNULL(p2.status, 'PENDING')) <> 'APPROVED'
                  );";

            var ordersToRelease = (await _db.QueryAsync<(long OrderId, string OrderNumber)>(releaseSql, new { ProductId = productId })).ToList();
            foreach (var ord in ordersToRelease)
            {
                await _db.ExecuteAsync(
                    "UPDATE dbo.orders SET status = 'processing' WHERE id = @OrderId;",
                    new { ord.OrderId });
            }
            return ordersToRelease;
        }
    }
}