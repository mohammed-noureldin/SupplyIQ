# SupplyIQ

Smart inventory and procurement platform for small and medium companies. A multi-tenant SaaS MVP: every company sees only its own data. Graduation project (DEPI, Full Stack .NET).

**Stack:** ASP.NET Core Web API (.NET 10) · EF Core · SQL Server · ASP.NET Core Identity + JWT · React 19 + Vite + Tailwind

## What it does

1. **Inventory:** categories, products, warehouses, stock balances, and an append-only stock ledger (IN / OUT / TRANSFER). Stock can never go negative.
2. **Purchasing cycle:** suppliers and their prices, then a purchase request, manager approval, a purchase order, and goods receipt that increases stock.
3. **Reorder recommendations:** average daily usage over the last 30 days, days until stockout, suggested quantity, and the cheapest supplier. Every number comes with a readable reason.
4. **Multi-tenancy:** a global query filter on every company table, `CompanyId` stamped automatically on insert, and a hard stop if code tries to change it.
5. **Bilingual UI:** Arabic / English toggle. The API reads the `X-Language` header (`ar` or `en`).

## Repository layout

```
Backend/SupplyIQ/SupplyIQ.API   ASP.NET Core Web API
  Controllers/ Services/ DTOs/ Entities/ Data/ Migrations/ Localization/
  Controllers/Purchasing, Services/Purchasing, Entities/Purchasing: procurement module
Frontend/                       React dashboard (Vite)
```

The project was built by two teams on one codebase and one database: Team 1 owns tables 1 to 9 (foundation and inventory), Team 2 owns tables 10 to 18 (procurement and recommendations). Foreign keys point from Team 2 to Team 1 only, never the other way. Receiving goods raises stock through `IStockService`, never by editing balances directly.

## Run it locally

### Requirements
.NET 10 SDK, SQL Server (the default connection string uses `.\SQLEXPRESS`), Node.js 18+.

### 1. Backend

```bash
cd Backend/SupplyIQ/SupplyIQ.API

# JWT signing key (not stored in git). At least 32 characters, local development only.
dotnet user-secrets set "Jwt:Key" "<your-32-plus-char-secret-key>"

# Create the database (SupplyIQDb) and apply all migrations
dotnet ef database update
# or, in Visual Studio's Package Manager Console (Default project = SupplyIQ.API): Update-Database

dotnet run --launch-profile https
```

Swagger: `https://localhost:7123/swagger` (the `http` profile runs on `http://localhost:5272`).

If your SQL Server instance has a different name, edit `ConnectionStrings:DefaultConnection` in `appsettings.json`.

In Development the app seeds the three roles and demo data for two companies. The seed is idempotent: running the app again never creates duplicates.

### 2. Frontend

```bash
cd Frontend
cp .env.example .env     # VITE_API_BASE_URL defaults to https://localhost:7123
npm install
npm run dev              # http://localhost:5173
```

The API allows CORS from `http://localhost:5173` by default (`Cors:AllowedOrigins` in `appsettings.json`).

## Demo accounts

Password for all accounts: `Password123`

| Email | Role | Company |
|---|---|---|
| `manager@demo.supplyiq.local` | Manager | SupplyIQ Demo Corp |
| `buyer@demo.supplyiq.local` | PurchasingOfficer | SupplyIQ Demo Corp |
| `keeper@demo.supplyiq.local` | WarehouseKeeper | SupplyIQ Demo Corp |
| `manager@nile.supplyiq.local` | Manager | Nile Trade Co (to test company isolation) |

Demo data (Demo Corp): 5 products, 2 warehouses, stock history, 3 suppliers with 10 supplier prices, 3 recommendations, 3 purchase requests (pending, rejected, approved), and one purchase order in `Sent` status, ready to be received.

## Roles and permissions

| Action | Manager | PurchasingOfficer | WarehouseKeeper |
|---|:-:|:-:|:-:|
| Categories, products, warehouses (create / edit) | ✓ | | |
| Users (create, activate / deactivate) | ✓ | | |
| Stock IN / OUT / TRANSFER | ✓ | | ✓ |
| Suppliers and supplier prices (create / edit) | ✓ | ✓ | |
| Create and submit purchase requests | ✓ | ✓ | |
| Approve / reject purchase requests | ✓ | | |
| Generate recommendations | ✓ | ✓ | |
| Approve / dismiss recommendations | ✓ | | |
| View purchase orders and goods receipts | ✓ | ✓ | ✓ |
| Cancel purchase orders | ✓ | ✓ | |
| Receive goods (create goods receipt) | | | ✓ |

Roles are enforced on the API with `[Authorize(Roles = ...)]`, and mirrored in the UI.

## Procurement workflow

```
Recommendation (Open) ──approve──► PurchaseRequest (Approved) ──► PurchaseOrder (Sent)
PurchaseRequest: Draft → PendingApproval → Approved | Rejected
PurchaseOrder:   Sent → PartiallyReceived → FullyReceived   (or Cancelled)
GoodsReceipt:    one transaction: receipt + IN stock movement + balance update + order status
```

Rules worth knowing:

- Approving a request creates the purchase order in the same transaction. Unit cost is copied from the supplier price at that moment, and the expected delivery date is the order date plus the longest lead time among its items.
- A receipt is one database transaction. Valid quantity is `ReceivedQty - DamagedQty`; only that quantity increases stock. If anything fails, everything rolls back.
- Partial receipts are allowed. Receiving against a `FullyReceived` or `Cancelled` order is rejected.
- Concurrent edits on the same stock balance are caught by `RowVersion`; the service retries or returns a conflict.
- Any id coming from a request body (product, warehouse, supplier) is checked to belong to the caller's company; otherwise the API returns 404.

## Recommendation logic (explainable, rule-based)

```
AvgDailyUsage     = total OUT quantity in the last 30 days / 30        (TRANSFER is ignored)
DaysUntilStockout = total stock across warehouses / AvgDailyUsage
SuggestedQuantity = MinStockLevel + ceil(AvgDailyUsage * (LeadTimeDays + 7)) - current stock
Supplier choice   = lowest unit cost among suppliers of that product
```

## API overview

All endpoints are under `/api` and require a JWT except `auth/login` and `auth/register`. Full details in Swagger.

| Area | Endpoints |
|---|---|
| Auth | `POST auth/register` (new company), `POST auth/login`, `GET auth/me` |
| Users | `GET/POST users`, `PATCH users/{id}/status` |
| Inventory | `categories`, `products`, `warehouses`, `stock/balances`, `stock/low-stock`, `stock/movements`, `POST stock/in`, `stock/out`, `stock/transfer` |
| Suppliers | `suppliers`, `suppliers/{id}/products` |
| Recommendations | `GET recommendations`, `POST recommendations/generate`, `POST recommendations/{id}/approve`, `.../dismiss` |
| Purchase requests | `GET/POST purchaserequests`, `POST .../{id}/submit`, `.../approve`, `.../reject` |
| Purchase orders | `GET purchaseorders`, `POST purchaseorders/{id}/cancel` |
| Goods receipts | `GET/POST goodsreceipts` |

## Database

18 tables, SQL Server, EF Core Code First. Enums are stored as strings. Money is `decimal(18,2)`. Soft delete through `IsActive` for products, warehouses and suppliers. Constraints (`CHECK`, filtered unique indexes) live in the Fluent configurations under `Data/Configurations`.

Migrations: `InitialCreate` (foundation), `AddPurchasingTables` (procurement), `AddBilingualNames` (Arabic / English names). Never regenerate or edit an existing migration; add a new one.

## Contributing rules

- Work on a branch and open a pull request; another team member reviews before merge.
- One person creates each migration, then merges it to `main` before anyone else adds another (the model snapshot is a single file and conflicts cannot be resolved by hand).
- Do not use `IgnoreQueryFilters()` on company tables. It is allowed only for Identity lookups that must see across companies.
- Register every new service in `Program.cs`; entities and configurations are discovered automatically.