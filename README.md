# CarShowroom (جهان خودرو)

ASP.NET Core 8 MVC app for managing a car showroom: cars, customers, documents, notes, and Excel reports.

## Requirements

- .NET 8 SDK
- SQL Server (LocalDB or full instance)
- Connection string in `CarShowroom/appsettings.json` (`DefaultConnection`)

## Run

```bash
cd CarShowroom
dotnet restore
dotnet ef database update
dotnet run
```

Open the URL shown in the console (typically `https://localhost:7xxx`).

## Default admin

- Username: `jahankhodro`
- Password: `4070`

Create additional users from **کاربران** (Admin only). Do not use public registration.

## Roles

| Role | Access |
|------|--------|
| **Admin** | Full access + user management |
| **Manager** | Create/edit/delete cars, customers, documents; notes; reports |
| **User** | View cars/customers/documents/reports; full notes access |

## Main features

- Car inventory with parking / exit status (`SoldAt` set on exit)
- Customers as Seller/Buyer linked via `CustomerCar` (legacy one-to-one kept in sync)
- Power-of-attorney documents
- Due-note reminders (browser alarm)
- Filtered reports with Excel export

## Security notes

- Login is required for all business pages
- Public registration is disabled
- Admin creates accounts and assigns roles
