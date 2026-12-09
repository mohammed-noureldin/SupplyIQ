using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SupplyIQ.API.Constants;
using SupplyIQ.API.Entities;
using SupplyIQ.API.Entities.Enums;

namespace SupplyIQ.API.Data;

/// <summary>
/// Idempotent startup seeder ensuring all 3 SupplyIQ roles exist in AspNetRoles (Table 3)
/// and providing Development demo data for two isolated tenant companies.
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

    public static async Task SeedDemoDataAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();

        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole<int>>>();

        if (await db.Companies.IgnoreQueryFilters().AnyAsync(c => c.Email == "demo@supplyiq.local"))
        {
            return;
        }

        await using var tx = await db.Database.BeginTransactionAsync();
        try
        {
            foreach (var roleName in AppRoles.All)
            {
                if (!await roleManager.RoleExistsAsync(roleName))
                {
                    var roleResult = await roleManager.CreateAsync(new IdentityRole<int>(roleName));
                    EnsureIdentitySucceeded(roleResult, $"create role '{roleName}'");
                }
            }

            var now = DateTime.UtcNow;

            // =========================================================================
            // Company 1: SupplyIQ Demo Corp
            // =========================================================================
            var demoCompany = new Company
            {
                Name = "SupplyIQ Demo Corp",
                Email = "demo@supplyiq.local",
                Status = CompanyStatus.Active,
                CreatedAt = now.AddDays(-35)
            };
            db.Companies.Add(demoCompany);
            await db.SaveChangesAsync();

            var demoManager = await CreateUserWithRoleAsync(
                userManager, demoCompany.CompanyId, "Demo Manager", "manager@demo.supplyiq.local", AppRoles.Manager, now.AddDays(-35));
            var demoBuyer = await CreateUserWithRoleAsync(
                userManager, demoCompany.CompanyId, "Demo Buyer", "buyer@demo.supplyiq.local", AppRoles.PurchasingOfficer, now.AddDays(-34));
            var demoKeeper = await CreateUserWithRoleAsync(
                userManager, demoCompany.CompanyId, "Demo Keeper", "keeper@demo.supplyiq.local", AppRoles.WarehouseKeeper, now.AddDays(-34));

            var electronics = new Category
            {
                CompanyId = demoCompany.CompanyId,
                Name = "إلكترونيات",
                NameEn = "Electronics",
                Description = "أجهزة وملحقات وشبكات",
                DescriptionEn = "Hardware, peripherals, and networking gear",
                IsActive = true,
                CreatedAt = now.AddDays(-34)
            };
            var officeSupplies = new Category
            {
                CompanyId = demoCompany.CompanyId,
                Name = "ورقيات ومستلزمات مكتبية",
                NameEn = "Office Supplies",
                Description = "ورق وأدوات مكتبية ومستهلكات يومية",
                DescriptionEn = "Paper, stationery, and daily office consumables",
                IsActive = true,
                CreatedAt = now.AddDays(-34)
            };
            db.Categories.AddRange(electronics, officeSupplies);

            var mainWarehouse = new Warehouse
            {
                CompanyId = demoCompany.CompanyId,
                Name = "المخزن الرئيسي",
                NameEn = "Main Warehouse",
                Location = "المنطقة الصناعية العاشرة من رمضان",
                LocationEn = "10th of Ramadan Industrial Zone",
                IsActive = true,
                CreatedAt = now.AddDays(-34)
            };
            var secondaryWarehouse = new Warehouse
            {
                CompanyId = demoCompany.CompanyId,
                Name = "المخزن الفرعي",
                NameEn = "Secondary Warehouse",
                Location = "فرع شرق القاهرة",
                LocationEn = "Cairo East Branch",
                IsActive = true,
                CreatedAt = now.AddDays(-34)
            };
            db.Warehouses.AddRange(mainWarehouse, secondaryWarehouse);
            await db.SaveChangesAsync();

            var p1 = new Product
            {
                CompanyId = demoCompany.CompanyId,
                CategoryId = electronics.CategoryId,
                Code = "ELC-001",
                Barcode = "6221000000011",
                Name = "ماوس لاسلكي بصري",
                NameEn = "Wireless Optical Mouse",
                Unit = "قطعة",
                UnitEn = "Piece",
                Price = 24.50m,
                MinStockLevel = 15, // Final total: 10 (below MinStockLevel)
                IsActive = true,
                CreatedAt = now.AddDays(-33)
            };
            var p2 = new Product
            {
                CompanyId = demoCompany.CompanyId,
                CategoryId = electronics.CategoryId,
                Code = "ELC-002",
                Barcode = "6221000000028",
                Name = "قاعدة توصيل USB-C",
                NameEn = "USB-C Docking Station",
                Unit = "قطعة",
                UnitEn = "Piece",
                Price = 89.99m,
                MinStockLevel = 20, // Final total: 40 (above MinStockLevel)
                IsActive = true,
                CreatedAt = now.AddDays(-33)
            };
            var p3 = new Product
            {
                CompanyId = demoCompany.CompanyId,
                CategoryId = electronics.CategoryId,
                Code = "ELC-003",
                Barcode = "6221000000035",
                Name = "كابل شبكة Cat6 بطول 5 متر",
                NameEn = "Cat6 Ethernet Patch Cable 5m",
                Unit = "قطعة",
                UnitEn = "Piece",
                Price = 8.75m,
                MinStockLevel = 10, // Final total: 48 (above MinStockLevel)
                IsActive = true,
                CreatedAt = now.AddDays(-33)
            };
            var p4 = new Product
            {
                CompanyId = demoCompany.CompanyId,
                CategoryId = officeSupplies.CategoryId,
                Code = "OFF-001",
                Barcode = "6221000000042",
                Name = "كرتونة ورق تصوير A4 (5 رزم)",
                NameEn = "A4 Copy Paper Box (5 Reams)",
                Unit = "كرتونة",
                UnitEn = "Box",
                Price = 32.00m,
                MinStockLevel = 25, // Final total: 20 (below MinStockLevel)
                IsActive = true,
                CreatedAt = now.AddDays(-33)
            };
            var p5 = new Product
            {
                CompanyId = demoCompany.CompanyId,
                CategoryId = officeSupplies.CategoryId,
                Code = "OFF-002",
                Barcode = "6221000000059",
                Name = "رول استيكرات شحن حراري",
                NameEn = "Thermal Shipping Label Roll",
                Unit = "رول",
                UnitEn = "Roll",
                Price = 14.00m,
                MinStockLevel = 12, // Final total: 8 (below MinStockLevel)
                IsActive = true,
                CreatedAt = now.AddDays(-33)
            };
            db.Products.AddRange(p1, p2, p3, p4, p5);
            await db.SaveChangesAsync();

            var demoMovements = new List<StockMovement>
            {
                // Initial IN movements (30 days ago). Note: p1 and p5 intentionally have NO stock in Secondary Warehouse.
                CreateIn(demoCompany.CompanyId, p1.ProductId, mainWarehouse.WarehouseId, 30, demoKeeper.Id, now.AddDays(-30), "Initial stock load"),
                CreateIn(demoCompany.CompanyId, p2.ProductId, mainWarehouse.WarehouseId, 35, demoKeeper.Id, now.AddDays(-30), "Initial stock load"),
                CreateIn(demoCompany.CompanyId, p2.ProductId, secondaryWarehouse.WarehouseId, 20, demoKeeper.Id, now.AddDays(-30), "Initial branch load"),
                CreateIn(demoCompany.CompanyId, p3.ProductId, mainWarehouse.WarehouseId, 40, demoKeeper.Id, now.AddDays(-30), "Initial stock load"),
                CreateIn(demoCompany.CompanyId, p3.ProductId, secondaryWarehouse.WarehouseId, 25, demoKeeper.Id, now.AddDays(-30), "Initial branch load"),
                CreateIn(demoCompany.CompanyId, p4.ProductId, mainWarehouse.WarehouseId, 30, demoKeeper.Id, now.AddDays(-30), "Initial stock load"),
                CreateIn(demoCompany.CompanyId, p4.ProductId, secondaryWarehouse.WarehouseId, 15, demoKeeper.Id, now.AddDays(-30), "Initial branch load"),
                CreateIn(demoCompany.CompanyId, p5.ProductId, mainWarehouse.WarehouseId, 20, demoKeeper.Id, now.AddDays(-30), "Initial stock load"),

                // 18 historical OUT movements (28 days ago to 1 day ago) with non-negative running balances
                CreateOut(demoCompany.CompanyId, p1.ProductId, mainWarehouse.WarehouseId, 6, demoKeeper.Id, now.AddDays(-28), "Department issue"),
                CreateOut(demoCompany.CompanyId, p2.ProductId, mainWarehouse.WarehouseId, 4, demoKeeper.Id, now.AddDays(-26), "IT workstation rollout"),
                CreateOut(demoCompany.CompanyId, p3.ProductId, mainWarehouse.WarehouseId, 5, demoKeeper.Id, now.AddDays(-25), "Network rack cabling"),
                CreateOut(demoCompany.CompanyId, p4.ProductId, mainWarehouse.WarehouseId, 8, demoKeeper.Id, now.AddDays(-24), "Admin paper issue"),
                CreateOut(demoCompany.CompanyId, p2.ProductId, secondaryWarehouse.WarehouseId, 3, demoKeeper.Id, now.AddDays(-22), "Branch desk setup"),
                CreateOut(demoCompany.CompanyId, p1.ProductId, mainWarehouse.WarehouseId, 5, demoKeeper.Id, now.AddDays(-20), "Sales team kits"),
                CreateOut(demoCompany.CompanyId, p3.ProductId, secondaryWarehouse.WarehouseId, 4, demoKeeper.Id, now.AddDays(-18), "Branch patch panel"),
                CreateOut(demoCompany.CompanyId, p2.ProductId, mainWarehouse.WarehouseId, 3, demoKeeper.Id, now.AddDays(-17), "New hire onboarding"),
                CreateOut(demoCompany.CompanyId, p4.ProductId, secondaryWarehouse.WarehouseId, 6, demoKeeper.Id, now.AddDays(-15), "Branch printing supplies"),
                CreateOut(demoCompany.CompanyId, p1.ProductId, mainWarehouse.WarehouseId, 4, demoKeeper.Id, now.AddDays(-12), "Replacement units"),
                CreateOut(demoCompany.CompanyId, p3.ProductId, mainWarehouse.WarehouseId, 5, demoKeeper.Id, now.AddDays(-11), "Floor switch upgrade"),
                CreateOut(demoCompany.CompanyId, p4.ProductId, mainWarehouse.WarehouseId, 7, demoKeeper.Id, now.AddDays(-10), "Quarterly report batch"),
                CreateOut(demoCompany.CompanyId, p2.ProductId, secondaryWarehouse.WarehouseId, 2, demoKeeper.Id, now.AddDays(-9), "Hot-desk expansion"),
                CreateOut(demoCompany.CompanyId, p2.ProductId, mainWarehouse.WarehouseId, 3, demoKeeper.Id, now.AddDays(-7), "Engineering team issue"),
                CreateOut(demoCompany.CompanyId, p1.ProductId, mainWarehouse.WarehouseId, 5, demoKeeper.Id, now.AddDays(-4), "Fulfillment desk issue"),
                CreateOut(demoCompany.CompanyId, p3.ProductId, secondaryWarehouse.WarehouseId, 3, demoKeeper.Id, now.AddDays(-3), "Branch maintenance"),
                CreateOut(demoCompany.CompanyId, p4.ProductId, secondaryWarehouse.WarehouseId, 4, demoKeeper.Id, now.AddDays(-2), "Weekly office issue"),
                CreateOut(demoCompany.CompanyId, p5.ProductId, mainWarehouse.WarehouseId, 12, demoKeeper.Id, now.AddDays(-1), "Dispatch label consumption")
            };

            db.StockMovements.AddRange(demoMovements);
            db.StockBalances.AddRange(BuildDerivedBalances(demoCompany.CompanyId, demoMovements));

            // =========================================================================
            // Company 2: Nile Trade Co
            // =========================================================================
            var nileCompany = new Company
            {
                Name = "Nile Trade Co",
                Email = "nile@supplyiq.local",
                Status = CompanyStatus.Active,
                CreatedAt = now.AddDays(-35)
            };
            db.Companies.Add(nileCompany);
            await db.SaveChangesAsync();

            var nileManager = await CreateUserWithRoleAsync(
                userManager, nileCompany.CompanyId, "Nile Manager", "manager@nile.supplyiq.local", AppRoles.Manager, now.AddDays(-35));

            var nileCategory = new Category
            {
                CompanyId = nileCompany.CompanyId,
                Name = "مستلزمات عامة",
                NameEn = "General Supplies",
                Description = "مستلزمات التغليف والمخازن الأساسية",
                DescriptionEn = "Core packaging and warehouse consumables",
                IsActive = true,
                CreatedAt = now.AddDays(-34)
            };
            db.Categories.Add(nileCategory);

            var nileWarehouse = new Warehouse
            {
                CompanyId = nileCompany.CompanyId,
                Name = "مخزن الإسكندرية",
                NameEn = "Alexandria Depot",
                Location = "المنطقة اللوجستية ببرج العرب",
                LocationEn = "Borg El Arab Logistics Park",
                IsActive = true,
                CreatedAt = now.AddDays(-34)
            };
            db.Warehouses.Add(nileWarehouse);
            await db.SaveChangesAsync();

            var nileProduct = new Product
            {
                CompanyId = nileCompany.CompanyId,
                CategoryId = nileCategory.CategoryId,
                Code = "NIL-001",
                Barcode = "6222000000018",
                Name = "شريط لاصق تغليف صناعي",
                NameEn = "Industrial Packaging Tape",
                Unit = "رول",
                UnitEn = "Roll",
                Price = 12.50m,
                MinStockLevel = 10,
                IsActive = true,
                CreatedAt = now.AddDays(-33)
            };
            db.Products.Add(nileProduct);
            await db.SaveChangesAsync();

            var nileMovements = new List<StockMovement>
            {
                CreateIn(nileCompany.CompanyId, nileProduct.ProductId, nileWarehouse.WarehouseId, 50, nileManager.Id, now.AddDays(-30), "Initial stock load")
            };
            db.StockMovements.AddRange(nileMovements);
            db.StockBalances.AddRange(BuildDerivedBalances(nileCompany.CompanyId, nileMovements));

            // Keep references explicit for clarity that all demo users are active.
            _ = demoManager;
            _ = demoBuyer;

            await db.SaveChangesAsync();
            await tx.CommitAsync();
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    private static async Task<ApplicationUser> CreateUserWithRoleAsync(
        UserManager<ApplicationUser> userManager,
        int companyId,
        string fullName,
        string email,
        string role,
        DateTime createdAt)
    {
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            FullName = fullName,
            CompanyId = companyId,
            IsActive = true,
            CreatedAt = createdAt
        };

        var createResult = await userManager.CreateAsync(user, "Password123");
        EnsureIdentitySucceeded(createResult, $"create user '{email}'");

        var roleResult = await userManager.AddToRoleAsync(user, role);
        EnsureIdentitySucceeded(roleResult, $"assign role '{role}' to '{email}'");

        return user;
    }

    private static void EnsureIdentitySucceeded(IdentityResult result, string action)
    {
        if (!result.Succeeded)
        {
            var errors = string.Join(", ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"Demo seeding failed to {action}: {errors}");
        }
    }

    private static StockMovement CreateIn(
        int companyId,
        int productId,
        int toWarehouseId,
        int quantity,
        int createdByUserId,
        DateTime movementDate,
        string reason) => new()
    {
        CompanyId = companyId,
        ProductId = productId,
        MovementType = MovementType.IN,
        Quantity = quantity,
        FromWarehouseId = null,
        ToWarehouseId = toWarehouseId,
        Reason = reason,
        CreatedByUserId = createdByUserId,
        MovementDate = movementDate
    };

    private static StockMovement CreateOut(
        int companyId,
        int productId,
        int fromWarehouseId,
        int quantity,
        int createdByUserId,
        DateTime movementDate,
        string reason) => new()
    {
        CompanyId = companyId,
        ProductId = productId,
        MovementType = MovementType.OUT,
        Quantity = quantity,
        FromWarehouseId = fromWarehouseId,
        ToWarehouseId = null,
        Reason = reason,
        CreatedByUserId = createdByUserId,
        MovementDate = movementDate
    };

    private static List<StockBalance> BuildDerivedBalances(int companyId, IEnumerable<StockMovement> movements)
    {
        var deltas = new Dictionary<(int ProductId, int WarehouseId), (int Quantity, DateTime LastUpdated)>();

        foreach (var m in movements.OrderBy(m => m.MovementDate))
        {
            if (m.ToWarehouseId.HasValue)
            {
                var key = (m.ProductId, m.ToWarehouseId.Value);
                var current = deltas.GetValueOrDefault(key);
                deltas[key] = (current.Quantity + m.Quantity, m.MovementDate > current.LastUpdated ? m.MovementDate : current.LastUpdated);
            }

            if (m.FromWarehouseId.HasValue)
            {
                var key = (m.ProductId, m.FromWarehouseId.Value);
                var current = deltas.GetValueOrDefault(key);
                var nextQty = current.Quantity - m.Quantity;
                if (nextQty < 0)
                {
                    throw new InvalidOperationException(
                        $"Seed ledger produced negative balance for Product {m.ProductId} in Warehouse {m.FromWarehouseId.Value}.");
                }
                deltas[key] = (nextQty, m.MovementDate > current.LastUpdated ? m.MovementDate : current.LastUpdated);
            }
        }

        return deltas.Select(kvp => new StockBalance
        {
            CompanyId = companyId,
            ProductId = kvp.Key.ProductId,
            WarehouseId = kvp.Key.WarehouseId,
            QuantityOnHand = kvp.Value.Quantity,
            LastUpdated = kvp.Value.LastUpdated
        }).ToList();
    }
}
