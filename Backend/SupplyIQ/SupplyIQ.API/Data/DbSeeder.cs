using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using SupplyIQ.API.Constants;

namespace SupplyIQ.API.Data;

/// <summary>
/// Idempotent startup seeder ensuring all 3 SupplyIQ roles exist in AspNetRoles (Table 3)
/// before any registration, login, or role-protected endpoint runs.
/// </summary>
public static class DbSeeder
{
    public static async Task SeedRolesAsync(IServiceProvider serviceProvider)
    {
        // Manual DI scope is required outside an HTTP request because RoleManager
        // depends on Scoped AppDbContext. 'using' disposes both immediately after seeding.
        using var scope = serviceProvider.CreateScope();

        var roleManager = scope.ServiceProvider
            .GetRequiredService<RoleManager<IdentityRole<int>>>();

        foreach (var roleName in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                var result = await roleManager.CreateAsync(new IdentityRole<int>(roleName));

                if (!result.Succeeded)
                {
                    var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                    throw new InvalidOperationException(
                        $"Failed to seed role '{roleName}': {errors}");
                }
            }
        }
    }
}

