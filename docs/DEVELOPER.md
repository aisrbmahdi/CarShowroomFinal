# Developer notes

How the code is organized for anyone cloning this repository.

## Request path

```
Browser
  → Program.cs (auth + route {controller}/{action}/{id?})
  → Controller
  → Helper / EF Core
  → SQL Server (CarShowroomDB1)
  → Views/*.cshtml
```

Login is required on almost every page (`AuthorizeFilter` in `Program.cs`). Role checks use `AppRoles`.

## Where to change what

| If you want to change… | Open |
|------------------------|------|
| Login, dashboard, quick search | `Controllers/HomeController.cs` |
| Cars | `Controllers/CarsController.cs`, `Models/Car.cs` |
| Customers / seller-buyer links | `Controllers/CustomersController.cs`, `Models/CustomerCar.cs`, `Helpers/CustomerCarHelper.cs` |
| Power of attorney | `Controllers/DocumentsController.cs` |
| Notes / reminders | `Controllers/NotesController.cs` |
| Excel reports, insights, ML | `Controllers/ReportsController.cs`, `Helpers/BusinessInsightsService.cs`, `Helpers/MlPredictionService.cs` |
| Staff accounts | `Controllers/UsersController.cs` |
| Telegram | `Controllers/SocialNetworksController.cs`, `Helpers/TelegramSocialService.cs` |
| Entertainment | `Controllers/EntertainmentController.cs` |
| Database backup | `Controllers/BackupController.cs`, `Helpers/BackupService.cs` |
| Roles | `Helpers/AppRoles.cs` |
| Schema | `Data/ApplicationDbContext.cs`, `Migrations/` |
| Persian dates | `Helpers/PersianDateHelper.cs` |

## Database

On startup `DbInitializer` runs migrations, creates roles, and seeds `jahankhodro` if missing.

Do not edit `Migrations/*.Designer.cs` by hand. Add a new migration:

```bash
cd CarShowroom
dotnet ef migrations add YourChangeName
dotnet ef database update
```

## Comments in code

Public controllers, models, and services use XML `/// <summary>` comments. Scaffolded Identity pages under `Areas/Identity` and EF Designer files are generated — leave them alone.

## Secrets (do not commit)

- Telegram session files: `App_Data/telegram/` (gitignored)
- Real API hash / production passwords
- SQL `.bak` files

Keep `appsettings.json` connection string on local SQL with Windows auth, or override with user secrets / environment variables on a real server.
