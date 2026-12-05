# SupplyIQ
SupplyIQ - Smart Inventory &amp; Procurement Intelligence Platform. A .NET Full Stack MVP for inventory management, procurement workflows, supplier scoring, and explainable reorder recommendations.

## Local Setup — JWT Secret
`Jwt:Key` is intentionally excluded from `appsettings.json` and `appsettings.Development.json`. Before running the API locally in Development, set a signing key (at least 32 characters) in .NET User Secrets:

```bash
cd Backend/SupplyIQ/SupplyIQ.API
dotnet user-secrets set "Jwt:Key" "<your-32-plus-char-secret-key>"
```
