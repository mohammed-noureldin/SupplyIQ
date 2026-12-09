using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using SupplyIQ.API.Data;
using SupplyIQ.API.Data.Purchasing; // Team 2
using SupplyIQ.API.Entities;
using SupplyIQ.API.Entities.Enums;
using SupplyIQ.API.Localization;
using SupplyIQ.API.Services;
using SupplyIQ.API.Settings;

var builder = WebApplication.CreateBuilder(args);

// 1. Multi-Tenancy & Application Services
builder.Services.AddHttpContextAccessor();
// Language of the current request (header "X-Language"). Used to pick Arabic or English names.
builder.Services.AddScoped<ILanguageContext, LanguageContext>();
builder.Services.AddScoped<ITenantProvider, TenantProvider>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IUserService, UserService>();
builder.Services.AddScoped<IStockService, StockService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<IWarehouseService, WarehouseService>();
builder.Services.AddScoped<IStockManagementService, StockManagementService>();
builder.Services.AddScoped<ISupplierService, SupplierService>();
builder.Services.AddScoped<IRecommendationService, RecommendationService>();
builder.Services.AddScoped<IPurchaseRequestService, PurchaseRequestService>();
builder.Services.AddScoped<IPurchaseOrderService, PurchaseOrderService>();
builder.Services.AddScoped<IGoodsReceiptService, GoodsReceiptService>();

// 2. Database Context (EF Core + SQL Server)
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// 3. ASP.NET Core Identity (int keys)
builder.Services.AddIdentity<ApplicationUser, IdentityRole<int>>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequiredLength = 8;

    options.User.RequireUniqueEmail = true;

    options.Lockout.AllowedForNewUsers = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
})
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();

// 4. JWT Settings & Bearer Authentication (MUST come AFTER AddIdentity to override Cookie defaults)
var jwtSection = builder.Configuration.GetSection(JwtSettings.SectionName);
builder.Services.Configure<JwtSettings>(jwtSection);

var jwtSettings = jwtSection.Get<JwtSettings>()
    ?? throw new InvalidOperationException("JWT configuration section 'Jwt' is missing in appsettings.json.");

if (string.IsNullOrWhiteSpace(jwtSettings.Key) || jwtSettings.Key.Length < 32)
{
    throw new InvalidOperationException(
        "Jwt:Key is missing or shorter than 32 characters. Run inside Backend/SupplyIQ/SupplyIQ.API: dotnet user-secrets set \"Jwt:Key\" \"<your-32-char-secret-key>\"");
}

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,

        ValidIssuer = jwtSettings.Issuer,
        ValidAudience = jwtSettings.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.Key)),
        ClockSkew = TimeSpan.Zero
    };

    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var userIdClaim = context.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value
                ?? context.Principal?.FindFirst(JwtRegisteredClaimNames.Sub)?.Value;
            var companyIdClaim = context.Principal?.FindFirst("CompanyId")?.Value;

            if (!int.TryParse(userIdClaim, out var userId) || !int.TryParse(companyIdClaim, out var companyId))
            {
                context.Fail("Invalid token claims.");
                return;
            }

            // CRITICAL: Do NOT resolve the scoped AppDbContext here.
            // HttpContext.User is assigned AFTER OnTokenValidated completes, so resolving the
            // scoped AppDbContext here would lock _tenantFilterId = 0 for the entire request.
            // Adds 1 lightweight indexed query per authenticated request; can be cached
            // for 30-60s via IMemoryCache later if traffic grows.
            var dbOptions = context.HttpContext.RequestServices
                .GetRequiredService<DbContextOptions<AppDbContext>>();
            await using var db = new AppDbContext(dbOptions);

            var isActive = await db.Users
                .IgnoreQueryFilters()
                .AsNoTracking()
                .AnyAsync(u => u.Id == userId
                            && u.CompanyId == companyId
                            && u.IsActive
                            && u.Company.Status == CompanyStatus.Active);

            if (!isActive)
            {
                context.Fail("User account or company is no longer active.");
            }
        }
    };
});

builder.Services.AddAuthorization();

// 5. Controllers & Swagger with HTTP Bearer Authorize Button
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "SupplyIQ API",
        Version = "v1",
        Description = "Multi-Tenant Inventory & Purchasing Management API"
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste ONLY your raw JWT token (Swagger automatically adds 'Bearer ')."
    });

    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? new[] { "http://localhost:5173" };

builder.Services.AddCors(options =>
{
    options.AddPolicy("front", policy =>
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod());
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("auth", httpContext =>
    {
        // NOTE: Behind a reverse proxy or Docker in production, configure UseForwardedHeaders()
        // so clients do not all share the proxy's single RemoteIpAddress.
        var clientIp = httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";

        return RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: clientIp,
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 15,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0
            });
    });
});

var app = builder.Build();

// 6. Middleware Pipeline (UseCors before UseRateLimiter & UseHttpsRedirection; UseAuthentication before UseAuthorization)
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseExceptionHandler(errorApp =>
    {
        errorApp.UseCors("front");
        errorApp.Run(async ctx =>
        {
            var exception = ctx.Features.Get<Microsoft.AspNetCore.Diagnostics.IExceptionHandlerFeature>()?.Error;
            if (exception is not null)
            {
                app.Logger.LogError(exception, "Unhandled exception occurred.");
            }

            ctx.Response.StatusCode = StatusCodes.Status500InternalServerError;
            ctx.Response.ContentType = "application/json";
            await ctx.Response.WriteAsJsonAsync(new { message = "Something went wrong." });
        });
    });
}

app.UseCors("front");
app.UseRateLimiter();
app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Seed fixed roles on startup before accepting requests
await DbSeeder.SeedRolesAsync(app.Services);

if (app.Environment.IsDevelopment())
{
    await DbSeeder.SeedDemoDataAsync(app.Services);
    await PurchasingSeeder.SeedPurchasingDemoDataAsync(app.Services); // Team 2
}

app.Run();