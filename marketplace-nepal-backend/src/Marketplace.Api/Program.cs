using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using Marketpalce.Repository.Repositories.ComponyRepo;
using Marketpalce.Repository.Repositories.OrderRepo;
using Marketpalce.Repository.Repositories.ProductRepo;
using Marketpalce.Repository.Repositories.StaticValueReop;
using Marketpalce.Repository.Repositories.UserReop;
using Marketpalce.Repository.Repositories.FeedbackRepo;
using Marketpalce.Repository.Repositories.AdvertisementRepo;
using Marketpalce.Repository.Repositories.CreditRequestRepo;
using Marketpalce.Repository.Repositories.DashboardRepo;
using Marketpalce.Repository.Repositories.HomepageRepo;
using Marketpalce.Repository.Repositories.ImportRepo;
using Marketplace.Api.Services.AdvertisementService;
using Marketplace.Api.Services.Company;
using Marketplace.Api.Services.CreditRequestService;
using Marketplace.Api.Services.DashboardService;
using Marketplace.Api.Services.EmailService;
using Marketplace.Api.Services.FacebookToken;
using Marketplace.Api.Services.FcmNotificationService;
using Marketplace.Api.Services.GoogleTokenVerifier;
using Marketplace.Api.Services.Hassing;
using Marketplace.Api.Services.Helper;
using Marketplace.Api.Services.HomepageService;
using Marketplace.Api.Services.ImportService;
using Marketplace.Api.Services.Order;
using Marketplace.Api.Services.FeedbackService;
using Marketplace.Api.Services.ProductService;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.Data.SqlClient;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System;
using System.Data;
using System.Reflection;
using System.Security.Claims;
using System.Text;

var builder = WebApplication.CreateBuilder(args);
var configuration = builder.Configuration;

// --- DB Connection (SCOPED so same connection + transaction can be shared per request) ---
var connectionString = configuration.GetConnectionString("DefaultConnection")
                       ?? throw new InvalidOperationException("DefaultConnection not configured");
builder.Services.AddScoped<IDbConnection>(_ => new SqlConnection(connectionString));


// --- Password hasher: register custom PBKDF2+SHA256 hasher (or swap to default if desired) ---
builder.Services.AddSingleton(typeof(IPasswordHasher<>), typeof(CustomPasswordHasher<>));

// --- Repositories ---
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IStaticValueRepository, StaticValueRepository>();
builder.Services.AddScoped<ICompanyRepository, CompanyRepository>();
builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<ICompanyTypeRepository, CompanyTypeRepository>();
builder.Services.AddScoped<IFeedbackRepository, FeedbackRepository>();
builder.Services.AddScoped<IAdvertisementRepository, AdvertisementRepository>();
builder.Services.AddScoped<ICreditRequestRepository, CreditRequestRepository>();
builder.Services.AddScoped<IDashboardRepository, DashboardRepository>();
builder.Services.AddScoped<IHomepageRepository, HomepageRepository>();
builder.Services.AddScoped<IImportRepository, ImportRepository>();

// --- Services ---
builder.Services.AddScoped<IJwtService, JwtService>();
builder.Services.AddScoped<IGoogleTokenVerifier, GoogleTokenVerifier>();
// Register Facebook verifier
builder.Services.AddScoped<IFcmNotificationService, FcmNotificationService>();
builder.Services.AddScoped<IFacebookTokenVerifier, FacebookTokenVerifier>();
builder.Services.AddScoped<ICompanyTypeService, CompanyTypeService>();
builder.Services.AddTransient<IEmailService, EmailService>();
builder.Services.AddTransient<IOrderService, OrderService>();
builder.Services.AddTransient<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IFeedbackService, FeedbackService>();
builder.Services.AddScoped<IAdvertisementService, AdvertisementService>();
builder.Services.AddScoped<ICreditRequestService, CreditRequestService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IHomepageService, HomepageService>();
builder.Services.AddScoped<IImportService, ImportService>();
builder.Services.AddScoped<IProductService, ProductService>();

// --- HttpClient for Facebook Graph API ---
builder.Services.AddHttpClient("facebook", client =>
{
    client.BaseAddress = new Uri("https://graph.facebook.com/");
    client.Timeout = TimeSpan.FromSeconds(10);
});

// --- Authentication (JWT) configuration ---
var jwtSection = configuration.GetSection("Jwt");
var jwtKey = jwtSection.GetValue<string>("Key") ?? throw new InvalidOperationException("Jwt:Key not configured");
var jwtIssuer = jwtSection.GetValue<string>("Issuer");
var jwtAudience = jwtSection.GetValue<string>("Audience");

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false;
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = !string.IsNullOrEmpty(jwtIssuer),
        ValidIssuer = jwtIssuer,
        ValidateAudience = !string.IsNullOrEmpty(jwtAudience),
        ValidAudience = jwtAudience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromMinutes(1),
        RoleClaimType = ClaimTypes.Role,
    };
});

// --- Require authentication globally by default (AuthController endpoints should use [AllowAnonymous]) ---
var requireAuthenticatedPolicy = new AuthorizationPolicyBuilder()
    .RequireAuthenticatedUser()
    .Build();

if (FirebaseApp.DefaultInstance == null)
{
    FirebaseApp.Create(new AppOptions()
    {
        Credential = GoogleCredential.FromFile("nepaldesc-firebase-adminsdk-fbsvc-5f2603813e.json")
    });
}
builder.Services.AddControllers(options =>
{
    // Apply global authorize filter - controllers can opt-out using [AllowAnonymous]
    options.Filters.Add(new AuthorizeFilter(requireAuthenticatedPolicy));
})
.AddJsonOptions(options =>
{
    // Use camelCase for all JSON responses (e.g., 'data' instead of 'Data', 'totalCount' instead of 'TotalCount')
    options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    options.JsonSerializerOptions.DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull;
});

// --- Swagger/OpenAPI with JWT support ---
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "Marketplace API", Version = "v1" });

    var jwtSecurityScheme = new OpenApiSecurityScheme
    {
        Scheme = "bearer",
        BearerFormat = "JWT",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Description = "Enter 'Bearer {token}'",
        Reference = new OpenApiReference
        {
            Id = JwtBearerDefaults.AuthenticationScheme,
            Type = ReferenceType.SecurityScheme
        }
    };

    c.AddSecurityDefinition(jwtSecurityScheme.Reference.Id, jwtSecurityScheme);
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        { jwtSecurityScheme, Array.Empty<string>() }
    });

    // Include XML comments if available
    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (System.IO.File.Exists(xmlPath)) c.IncludeXmlComments(xmlPath);
});

// --- CORS (adjust for production origins) ---
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

var app = builder.Build();

// Developer exception page & Swagger (only in Development)
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "Marketplace API v1");
        c.DocExpansion(Swashbuckle.AspNetCore.SwaggerUI.DocExpansion.None);
    });
}

// Add DelegateHaldelerMiddleware early so it wraps the rest of the pipeline.
// This middleware captures response and can wrap into ApiResponse or log, timing, etc.
app.UseMiddleware<DelegateHaldelerMiddleware>();

// CORS, Routing, Auth
app.UseCors();

app.UseRouting();

// Authentication & Authorization
app.UseAuthentication();
app.UseAuthorization();

// Map controllers (controllers can use [AllowAnonymous] for endpoints that don't require auth)
app.MapControllers();

app.Run();