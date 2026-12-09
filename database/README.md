# database/

| Folder | Purpose |
|---|---|
| `Migrations/` | Not used for C# migrations. EF Core migrations live with the DbContext in `server/LanguageQuest.Infrastructure/Persistence/Migrations` (Code First). |
| `Scripts/` | Generated, reviewable SQL for DBAs / production deploys (see below). |
| `Seed/` | Master/seed data (Phase 2+). |

Generate an idempotent deploy script from all migrations:

```powershell
cd server
dotnet ef migrations script --idempotent --project LanguageQuest.Infrastructure --startup-project LanguageQuest.Api -o ../database/Scripts/migrate-idempotent.sql
```
