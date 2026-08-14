# Car Showroom (جهان خودرو) — Project Document

This document describes the **Car Showroom** application as it exists in this repository. The product name in the user interface is **جهان خودرو**.

Related files: [README.md](README.md) (quick start), [docs/USER-GUIDE.md](docs/USER-GUIDE.md) (staff), [docs/DEVELOPER.md](docs/DEVELOPER.md) (code map).

## Contents

1. [Purpose](#1-purpose)
2. [Product name and audience](#2-product-name-and-audience)
3. [Technology stack](#3-technology-stack)
4. [Requirements](#4-requirements)
5. [How to run](#5-how-to-run)
6. [Default admin account](#6-default-admin-account)
7. [Roles and permissions](#7-roles-and-permissions)
8. [Main modules](#8-main-modules-what-each-menu-does)
9. [Data model](#9-data-model)
10. [Architecture](#10-architecture)
11. [Machine learning](#11-machine-learning-predictions)
12. [Configuration](#12-configuration)
13. [Folder map](#13-folder-map)
14. [Security notes](#14-security-notes)
15. [Dates and locale](#15-dates-and-locale)
16. [Typical daily workflow](#16-typical-daily-workflow)
17. [Troubleshooting](#17-troubleshooting)
18. [Publishing to GitHub](#18-publishing-to-github)
19. [Document control](#19-document-control)

---

## 1. Purpose

The system is a web application for a car showroom. Staff use it to:

- Keep an inventory of cars (in parking or exited / sold)
- Register customers as **seller** or **buyer**
- Link customers to cars
- Record power-of-attorney documents
- Set due-date notes with reminders
- Search across cars, customers, documents, and notes
- View a dashboard and management reports (including Excel export)
- Review business insights and machine-learning forecasts
- Follow selected Telegram channels (social module)
- Use a staff entertainment hub (news, radio/TV, games)

It is not a public website. Every business page requires login. New staff accounts are created by an **Admin**, not by self-registration.

---

## 2. Product name and audience

| Item | Value |
|------|--------|
| UI name | جهان خودرو |
| Project folder | `CarShowroom` |
| Users | Showroom staff (admin, manager, regular user) |
| Language of the UI | Persian (RTL), with Persian calendar dates |
| Primary key for a car | Chassis number (`ChassisNumber`) |

---

## 3. Technology stack

| Layer | Technology |
|------|------------|
| Framework | ASP.NET Core 8 MVC |
| UI | Razor views, Bootstrap, Bootstrap Icons |
| Identity | ASP.NET Core Identity (cookie auth, 8-hour sliding session) |
| Database | SQL Server (`CarShowroomDB1`) via Entity Framework Core 8 |
| Excel | EPPlus 8 |
| Machine learning | ML.NET (FastTree + empirical averages) |
| Telegram | WTelegramClient |
| API docs package | Swashbuckle (present in the project file) |

Solution file: `CarShowroom/CarShowroom.sln`  
Web project: `CarShowroom/CarShowroom.csproj`

---

## 4. Requirements

- **.NET 8 SDK**
- **SQL Server** (full instance or LocalDB)
- Windows is the usual host (paths and backups are written for Windows)
- A connection string in `CarShowroom/appsettings.json`

Default connection:

```
Server=.;Database=CarShowroomDB1;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=true
```

Change `Server` if SQL Server is not the local default instance.

---

## 5. How to run

From the repository root:

```bash
cd CarShowroom
dotnet restore
dotnet ef database update
dotnet run
```

Or open `CarShowroom/CarShowroom.sln` in Visual Studio and run the **https** profile.

Typical URLs:

| Profile | URL |
|---------|-----|
| http | `http://localhost:5070` |
| https | `https://localhost:7003` |
| Production Kestrel | `http://0.0.0.0:5000` |

On first start, the app runs EF migrations and seeds roles, the admin user, parking positions, and power-of-attorney types.

---

## 6. Default admin account

| Field | Value |
|-------|--------|
| Username | `jahankhodro` |
| Password | `4070` |
| Role | Admin |

Public registration is disabled. Create other users from **کاربران** (Users), which only Admin can open.

Password rules are relaxed on purpose (minimum length 4, no complexity) so this existing admin password still works. After 8 failed logins, the account locks for 10 minutes.

**Change this password in production.**

---

## 7. Roles and permissions

Three roles are created at startup:

| Role (English) | Display name | What they can do |
|----------------|--------------|------------------|
| **Admin** | مدیر سیستم | Everything, plus user management and the Backup menu |
| **Manager** | مدیر نمایشگاه | Create / edit / delete cars, customers, documents; notes; reports; Telegram setup |
| **User** | کاربر (فقط مشاهده) | View cars, customers, documents, reports; full notes except bulk-delete of past notes |

`CanManageData` = Admin + Manager. Those roles may change inventory data. The **User** role is view-oriented for cars, customers, and documents.

Login is required globally (`AuthorizeFilter` in `Program.cs`). Login page: `/Home/Login`. Access denied: `/Home/AccessDenied`.

The built-in admin username `jahankhodro` is protected in user management (it should not be deleted like a normal staff account).

---

## 8. Main modules (what each menu does)

The top navigation (and mobile bar) matches these screens.

### 8.1 Home / Dashboard — خانه

Controller: `HomeController`  
Route: `/` or `/Home/Index`

Shows live showroom numbers:

- Total / parked / sold cars
- Customers (sellers vs buyers)
- Documents and today’s notes
- This month vs last month (Persian calendar)
- Cars parked a long time (45+ days)
- Sold cars without a document (90+ days)
- Overdue notes
- Recent activity
- Excel export of dashboard figures

Quick search: **جستجو** (`/Home/QuickSearch`) finds cars, customers, documents, and notes in one box.

### 8.2 Cars — خودروها

Controller: `CarsController`  
Key: chassis number

Each car has:

- Name, license plate, model, color, owner
- Entry date (Persian date + time on the form)
- Agent (intermediary)
- Position: **پارکینگ** (in parking) or **خروج از پارکینگ** (exited)
- `SoldAt` is set when the car leaves parking

Staff can search, page through the list, open details, and (Admin/Manager) create, edit, delete, toggle parking, and add an agent name.

### 8.3 Customers — مشتریان

Controller: `CustomersController`

Each customer has:

- National code (10 digits), first name, last name
- Mobile and optional landline
- Address
- Type: **فروشنده** (Seller) or **خریدار** (Buyer)
- Optional purchase date (`BuyAt`)

A customer can be linked to **more than one car** through `CustomerCar` (Seller or Buyer). Older data that used a one-to-one link (`Customer.CarChassisNumber` / `Car.CustomerId`) is still supported and kept in sync.

### 8.4 Documents — مدارک / وکالت‌نامه

Controller: `DocumentsController`

A document is a power of attorney tied to a **customer** and a **car**. Fields include:

- Type: **وکالت کاری** or **وکالت قطعی**
- Duration, recipient, description
- Signing, delivery, send, and registration dates

Create/edit forms look up the customer by national code and the car by chassis number, and check that the car belongs to that customer.

### 8.5 Notes — یادداشت‌ها

Controller: `NotesController`

Notes have a title, body, and due date/time (Persian date + time). The browser can alarm when a note is due (`GetDueNotes`). Filters: upcoming, past, all. Admin/Manager can delete all past notes.

### 8.6 Reports — گزارشات

Controller: `ReportsController`  
Hub page: `/Reports/Index`

| Report | What it is |
|--------|------------|
| Sales report | Customer–car relations in a date range; Excel export |
| Cars report | Cars by entry date / chassis / name; Excel export |
| Customers report | Customers by national code / name; Excel export |
| Sold cars report | Exited cars (`SoldAt`); can correct exit date; Excel export |
| Insights | Business dashboard: capacity, targets, slow stock, forecasts |
| Predictions | ML dwell-time and 30-day outlook; what-if form; Admin/Manager can retrain |

Insights use Persian year/month **business plan** settings: parking capacity and targets for entries, exits, and documents (`BusinessPlanSettings`).

### 8.7 Users — کاربران (Admin only)

Controller: `UsersController`

Create, edit, delete staff accounts and assign **Admin / Manager / User**.

### 8.8 Social networks — شبکه‌های اجتماعی

Controller: `SocialNetworksController`

Connects to Telegram (phone login + code). Staff can:

- Save API id/hash and optional HTTP proxy
- Pick channels to follow
- Search messages from the last window of time
- Save searches and alerts
- Hide a message, refresh channels, sync now

Background sync runs on a timer (`TelegramSocialSyncHostedService`, interval from `Telegram:AutoSyncMinutes`, default 1 minute).

### 8.9 Entertainment — سرگرمی

Controller: `EntertainmentController`

Staff-only extras: economic news, Iranian radio/TV catalog, short games (quiz, memory, typing, scramble, guess), language lessons, culture pages, calculator, leaderboard, and score tracking (`EntertainmentUserStats`).

### 8.10 Backup — پشتیبان (Admin only)

Controller: `BackupController`  
Services: `BackupService`, `BackupDailyHostedService`

Takes a SQL Server `.bak` of `CarShowroomDB1` into the folder in `Backup:FolderPath` (default `D:\CarShowroomBackups`). The SQL Server **service account** must be allowed to write to that folder.

- **Manual:** timestamped file `CarShowroom-yyyyMMdd-HHmmss.bak`
- **Daily:** overwrites `CarShowroom-daily.bak` at `Backup:DailyTime` (default 23:00)

---

## 9. Data model

### 9.1 Core tables

```
Car                (ChassisNumber PK)
Customer           (Id PK, NationalCode indexed)
CustomerCar        (CustomerId + CarChassisNumber + RelationType unique)
Document           → Customer, Car, PowerOfAttorneyType
Note
Agent              (unique name)
CarPosition        seeded: پارکینگ ، خروج از پارکینگ
PowerOfAttorneyType seeded: وکالت کاری ، وکالت قطعی
BusinessPlanSettings  (single row of monthly targets)
```

### 9.2 Identity

Standard Identity tables plus `ApplicationUser` (extends `IdentityUser`).

### 9.3 Social / entertainment

- `SocialTelegramSettings`, `SocialTelegramChannel`, `SocialTelegramMessage`, `SocialTelegramSavedSearch`
- `EntertainmentUserStats`, `EntertainmentScoreLog`

### 9.4 Car ↔ customer (important)

There are **two** relationship styles:

1. **Legacy one-to-one:** `Car.CustomerId` and `Customer.CarChassisNumber`
2. **Current many-to-many:** `CustomerCar` with `RelationType` = `Seller` or `Buyer`

On startup (unless there are more than 20,000 cars), the app:

- Fills `SoldAt` for cars already marked as exited
- Backfills `CustomerCar` from the legacy columns (`CustomerCarHelper.SyncLegacyRelationsAsync`)

---

## 10. Architecture

```
Browser (Persian UI)
    → ASP.NET Core MVC + Identity cookie
        → Controllers
            → Helpers / services (dashboard, insights, ML, Telegram, entertainment, backup)
            → ApplicationDbContext (EF Core, SQL Server)
                → CarShowroomDB1
```

Notable design choices:

- **Global authorization** — anonymous only where allowed (login, error).
- **DbContext factory** — used by background and long-running services (insights, ML, Telegram) so they do not share a request-scoped context.
- **Memory cache** — dashboard (~5 min), insights (~20 min), list counts, parked-car counter.
- **Persian dates** — `PersianDateHelper` converts form fields to `DateTime`.
- **Pagination** — `PaginatedList<T>` on large lists.
- **Response compression** enabled (including HTTPS).
- **SQL retries** — 3 retries, 60-second command timeout.

Main service classes (under `Helpers/`):

| Service | Role |
|---------|------|
| `DashboardStatsService` | Home dashboard numbers and alerts |
| `BusinessInsightsService` | Insights page, goals, forecasts |
| `MlPredictionService` | Train/predict dwell time and outlook |
| `TelegramSocialService` | Telegram login, channels, search, sync |
| `EntertainmentHubService` | Entertainment home and scores |
| `ParkedCarsCounter` | Cached parked-car count |
| `BackupService` | SQL Server `.bak` files (admin) |
| `PersianDateHelper` | Jalali ↔ Gregorian |

Startup seed: `Data/DbInitializer.cs`.

---

## 11. Machine learning (predictions)

`MlPredictionService` stores models under `CarShowroom/App_Data/ml/`.

Behavior:

- Uses **empirical averages** always
- Uses **FastTree** only when it beats the baseline MAE
- Daily forecasts use **weekday-seasonal averages** (not a fragile time-series file)
- Caps training rows (40,000) and looks back 180 days
- Forecast horizon: 30 days
- Admin/Manager can click train (`Reports/TrainPredictions`)
- What-if: `Reports/PredictWhatIf`

This is a decision-support tool, not a guarantee of sales.

---

## 12. Configuration

### `appsettings.json`

| Key | Meaning |
|-----|---------|
| `ConnectionStrings:DefaultConnection` | SQL Server database |
| `Backup:FolderPath` | Folder for `.bak` files (SQL Server must be able to write here) |
| `Backup:AutoDaily` | Daily overwrite backup on/off |
| `Backup:DailyTime` | Clock time for the daily file (`23:00`) |
| `Telegram:HttpProxy` | Optional proxy for Telegram |
| `Telegram:AutoSyncMinutes` | Channel sync interval |

### `appsettings.Production.json`

Kestrel listens on `http://0.0.0.0:5000` so other machines on the LAN can open the site.

---

## 13. Folder map

```
CarShowroomFinal/
├── README.md                 GitHub landing page
├── DOCUMENT.md               Full project description
├── docs/                     User + developer guides
└── CarShowroom/
    ├── Program.cs            App startup, auth, DI
    ├── CarShowroom.csproj
    ├── appsettings.json
    ├── Controllers/          MVC endpoints
    ├── Views/                Razor pages (Persian UI)
    ├── Models/               Entities and view models
    ├── Data/                 DbContext, initializer, migrations
    ├── Helpers/              Business logic and background services
    ├── Areas/Identity/       Login / Identity UI
    ├── App_Data/             ML files, entertainment content
    └── wwwroot/              CSS, JS, libraries
```

Do not treat `_build24h` or `_buildsocial` as source. Those are build output folders.

---

## 14. Security notes

- Login is required for business pages.
- Registration from the public login page is not used; Admin creates users.
- Roles separate **view** from **edit/delete** on cars, customers, and documents.
- Cookies expire after 8 hours (sliding).
- HTTPS redirection and HSTS are on outside Development.
- Default admin password is well-known in this project — change it before real use.
- Telegram API id/hash are secrets; do not commit real keys.

---

## 15. Dates and locale

The showroom works in the **Persian (Jalali) calendar**. Forms accept Persian date strings; the database stores `DateTime`. Dashboard months (فروردین … اسفند) and weekdays are Persian.

---

## 16. Typical daily workflow

1. Staff log in at `/Home/Login`.
2. Dashboard shows parked cars, overdue notes, and alerts.
3. A car arrives → **خودروها** → create, position **پارکینگ**.
4. Seller/buyer is recorded → **مشتریان**, linked to the chassis number.
5. Power of attorney → **مدارک**.
6. When the car leaves → toggle parking (sets **خروج** and `SoldAt`).
7. Manager prints or exports Excel from **گزارشات**.
8. Reminders live in **یادداشت‌ها**.

---

## 17. Troubleshooting

| Problem | What to check |
|---------|----------------|
| App will not start | SQL Server running? Connection string `Server=` correct? |
| Login fails | Username `jahankhodro`, password `4070` (unless changed); lockout after 8 tries |
| Empty parking positions | Restart the app once so `DbInitializer` can seed |
| Insights/dashboard feel stale | Cache lasts a few minutes; use refresh on those pages if offered |
| Telegram will not connect | API id/hash, phone code, proxy, and firewall |
| Excel will not download | EPPlus is licensed in code as non-commercial personal for this app |
| Backup fails | SQL Server service account needs write access to `Backup:FolderPath` |

---

## 18. Publishing to GitHub

This repository is meant to be pushed as a **final course project**.

1. Confirm `.gitignore` excludes `bin/`, `obj/`, `_build24h/`, `_buildsocial/`, Telegram sessions, and `.bak` files.
2. Do not commit real Telegram API hashes or production passwords.
3. Create an empty GitHub repository, then from this folder:

```bash
git add .
git status
git commit -m "Add CarShowroom (جهان خودرو) final project."
git remote add origin https://github.com/YOUR-USER/YOUR-REPO.git
git push -u origin HEAD
```

Use your real GitHub user and repository name. Do not force-push to `main` if the remote already has commits you do not want to overwrite.

Change the default admin password before any real showroom use.

## 19. Document control

| Field | Value |
|-------|--------|
| System | Car Showroom / جهان خودرو |
| Platform | ASP.NET Core 8 MVC + SQL Server |
| This file | `DOCUMENT.md` |
| Staff guide | `docs/USER-GUIDE.md` |
| Developer map | `docs/DEVELOPER.md` |
| Quick start | `README.md` |

This file is the full project description. `README.md` is the GitHub landing page.
