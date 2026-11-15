# LMS-Online-Exams

A Learning Management System for online exams, built with ASP.NET Core MVC.

## Summary

This repository contains an LMS-style online exam system built with ASP.NET Core MVC, Entity Framework Core and ASP.NET Identity. The solution file (`examss.sln`) is at the repository root, and the web project is in the `examss` folder. It targets .NET 8.

## Features

**Admin** (role `Admin`)
- Dashboard listing registered users, with search and pagination
- Create, edit and delete exams
- Add, edit and delete questions, with an optional image for each question
- Question types: **Single MCQ**, **Multiple MCQ**, **True/False**, **Short Answer**, **Long Answer**
- View each user's exams and answers, and grade answers manually

**User** (role `User`, assigned automatically when someone registers)
- Browse available exams, with search and pagination
- Take exams. Long-answer questions accept file uploads.

## Tech

- .NET 8 (`net8.0`)
- ASP.NET Core MVC with Razor views and Bootstrap
- Entity Framework Core 9.0.7 (SQL Server provider)
- ASP.NET Core Identity (`Microsoft.AspNetCore.Identity.EntityFrameworkCore` 8.0.18)
- ADO.NET (`SqlConnection`) for most data access in the controllers

## Project structure

```
examss.sln
examss/
├── Program.cs              # App startup, services, Identity config, seeding
├── examss.csproj           # Project file and NuGet package references
├── appsettings.json        # Connection strings and logging
├── Properties/launchSettings.json  # Local URLs and ports
├── Controllers/            # Account, Admin, Home, User
├── Data/AppDbContext.cs    # EF Core IdentityDbContext and DbSets
├── Models/                 # Exam, Questions, Options, Answer, Takes, User, Users, ...
├── ViewModels/             # Login, Register, ChangePassword, VerifyEmail
├── Services/SeedServices.cs  # Seeds roles and the initial Admin user
├── Migrations/             # EF Core migrations
├── Views/                  # Razor views (Account, Admin, Home, User, Shared)
└── wwwroot/                # Static files, client libraries, uploaded images
```

## Prerequisites

- [.NET 8 SDK](https://dotnet.microsoft.com/)
- SQL Server LocalDB (installed with Visual Studio on Windows), or any SQL Server instance
- (Optional) EF Core CLI: `dotnet tool install --global dotnet-ef --version 9.0.7`

## Setup & Run (local)

1. Restore and build:

   ```powershell
   cd examss
   dotnet restore
   dotnet build
   ```

2. (Optional) Configure the database. The default connection string in `examss/appsettings.json` is:

   ```
   Server=(localdb)\mssqllocaldb;Database=examss;Trusted_Connection=True;MultipleActiveResultSets=true
   ```

   To use another server, change `ConnectionStrings:DefaultConnection`.

3. Run the app:

   ```powershell
   dotnet run                      # http://localhost:5056
   dotnet run --launch-profile https   # https://localhost:7057
   ```

   These ports are set in `Properties/launchSettings.json`. IIS Express uses `http://localhost:5110` or `https://localhost:44316`.

### About the database and migrations

At startup, `SeedService` calls `Database.EnsureCreatedAsync()`. If the database doesn't exist yet, this creates it straight from the current model, so you don't need to run `dotnet ef database update` first.

Note: `EnsureCreated` doesn't record any migration history. If you created the database by running the app, a later `dotnet ef database update` will fail because the tables already exist. Use one approach or the other:
- **Simplest:** just run the app and let it create the database.
- **Migrations:** run `dotnet ef database update` *before* the first run, then use migrations for every schema change.

## Seed & Admin credentials

On startup the app calls `SeedService.SeedDatabase` (see `Program.cs`). If they don't already exist, it creates:

- The `Admin` and `User` roles
- An initial admin user:
  - **Email:** `admin@email.com`
  - **Password:** `Admin@123`

You can change these in `examss/Services/SeedServices.cs`. Change them before deploying anywhere public.

## Notes & Behaviors

- Identity password rules: at least 6 characters, with an uppercase letter, a lowercase letter and a digit. Emails must be unique. Email confirmation is turned off.
- The app uses server-side sessions (`AddSession()` / `UseSession()`) to store the logged-in user's `UserId` from the custom `[User]` table.
- There are two user tables: the Identity table `AspNetUsers` (`Users` model) and a custom `[User]` table (`User` model). Registration writes to both.
- Uploaded files are saved under `wwwroot/` and the folders are created when first needed:
  - `wwwroot/question-images/`: question images uploaded by the admin
  - `wwwroot/uploads/`: long-answer files uploaded by users

## Known issues / security

- **Plain-text passwords:** registration also saves the password as plain text in the custom `[User]` table (`AccountController.Register`). Remove that column or stop writing to it.
- Build output (`examss/obj/`, `examss/bin/`) and sample uploaded images in `wwwroot/question-images/` are committed to the repository. Consider adding them to `.gitignore`, together with `wwwroot/uploads/`.
- `Views/Account/db1.zip` is committed inside the Views folder.

## Development tips

- To inspect or reset the database, use SQL Server Management Studio, the Visual Studio SQL Server Object Explorer, or the `sqllocaldb` CLI.
- When you change models (if you use migrations):

  ```powershell
  dotnet ef migrations add YourMigrationName
  dotnet ef database update
  ```
