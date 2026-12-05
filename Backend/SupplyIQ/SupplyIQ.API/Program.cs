using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using SupplyIQ.API.Data;
using SupplyIQ.API.Entities;
using SupplyIQ.API.Services;

var builder = WebApplication.CreateBuilder(args);

// Registers IHttpContextAccessor so TenantProvider can safely read JWT claims
// from the current HTTP request outside of controllers.
builder.Services.AddHttpContextAccessor();

// Registers TenantProvider as Scoped (1 instance per HTTP request) to supply
// the active user's CompanyId to AppDbContext's Global Query Filters.
builder.Services.AddScoped<ITenantProvider, TenantProvider>();

// Registers AppDbContext as Scoped and connects it to SQL Server using
// "ConnectionStrings:DefaultConnection" from appsettings.json.
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

// Activates UserManager<ApplicationUser>, RoleManager<IdentityRole<int>>, and password hashing
// backed by AppDbContext (Tables 2, 3, and 4 using int primary keys).
builder.Services.AddIdentity<ApplicationUser, IdentityRole<int>>(options =>
{
    // Practical production password rules
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequiredLength = 8;

    // Keep global Identity unique-email validation OFF because SupplyIQ enforces
    // tenant-scoped uniqueness via SQL Server's UNIQUE (CompanyId, Email) index
    // defined in ApplicationUserConfiguration.cs.
    options.User.RequireUniqueEmail = false;

    // Brute-force lockout protection: lock account for 5 minutes after 5 wrong passwords
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
    options.Lockout.MaxFailedAccessAttempts = 5;
})
.AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

// Authentication MUST always run before Authorization:
// 1. UseAuthentication() identifies WHO the user is (reads token / sets HttpContext.User).
// 2. UseAuthorization() checks WHAT they are allowed to access ([Authorize(Roles = "...")]).
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
