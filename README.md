# CarShowroom — جهان خودرو

Internal web app for a car showroom: inventory, customers, power-of-attorney documents, notes, reports, and staff tools.

Persian UI, SQL Server, ASP.NET Core 8 MVC.

**Documents**

| File | Contents |
|------|----------|
| [DOCUMENT.md](DOCUMENT.md) | Full project description (modules, data model, architecture) |
| [docs/USER-GUIDE.md](docs/USER-GUIDE.md) | Staff guide (Persian) |
| [docs/DEVELOPER.md](docs/DEVELOPER.md) | Where the code lives |

## Features

- Car inventory with parking / exit (`SoldAt` on exit)
- Customers as seller or buyer, including several cars per person
- Power-of-attorney documents (کاری / قطعی)
- Due-note reminders
- Dashboard, business insights, ML dwell-time predictions
- Filtered reports with Excel export
- Quick search
- Telegram channel follow (optional)
- Staff entertainment hub
- Admin user management and SQL backup

## Tech stack

.NET 8 • ASP.NET Core MVC • Identity • EF Core • SQL Server • EPPlus • ML.NET • WTelegramClient

## Requirements

- .NET 8 SDK
- SQL Server (LocalDB or a full instance)

## Run

```bash
cd CarShowroom
dotnet restore
dotnet ef database update
dotnet run --launch-profile http
```

Open `http://localhost:5070` (HTTPS profile: `https://localhost:7003`).

Set `ConnectionStrings:DefaultConnection` in `CarShowroom/appsettings.json` if your SQL Server is not `Server=.`.

## Default admin

| | |
|--|--|
| Username | `jahankhodro` |
| Password | `4070` |

**Change this password** after first login. Public registration is off; Admin creates staff under **کاربران**.

## Roles

| Role | Access |
|------|--------|
| **Admin** | Full access, users, backup |
| **Manager** | Create/edit/delete cars, customers, documents; notes; reports |
| **User** | View cars/customers/documents/reports; notes |

## Project layout

```
CarShowroomFinal/
├── DOCUMENT.md
├── README.md
├── docs/
└── CarShowroom/          ← web application
    ├── Controllers/
    ├── Views/
    ├── Models/
    ├── Data/
    ├── Helpers/
    └── Areas/Identity/
```

## License

Course / final-year project. Not licensed for production use without changing the default admin password and reviewing security settings.
