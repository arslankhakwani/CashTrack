# CashTrack

A mobile-first personal expense tracker built with **ASP.NET Core MVC (.NET 10)**, **Entity Framework Core**, **SQL Server (LocalDB)**, **ASP.NET Core Identity**, **Bootstrap 5**, **Chart.js**, and **QuestPDF**.

## Features

- **Accounts & Security:** Individual user accounts (`FirstName`, `LastName`, `Email`) with ASP.NET Core Identity, `[Authorize]` protection, anti-forgery tokens on all forms, and strict per-user (`UserId`) query scoping.
- **Dashboard:** Mobile-first home page with spending hero card, month stepper, Today / This Week / This Year stats, Chart.js spending-by-category bar chart, category budget limit bars, and recent expenses.
- **Categories:** Create, edit, and soft-delete (`IsActive = false`) categories with custom colors, icons, PKR (`Rs.`) monthly limits, duplicate-name prevention, and one-click starter defaults.
- **Expenses:** Add, edit, delete, search by note, filter by category/date range, and switch between Today / This Month / This Year tabs, with automatic 80% warning and 100% over-limit alerts.
- **Compare:** Month-over-month spending comparison per category with a Chart.js grouped bar chart and breakdown table highlighting increases and decreases.
- **PDF Reports:** Export Monthly or Yearly reports (All or Selected categories) as downloadable PDFs powered by QuestPDF.
- **SMTP Email Notifications:** Branded HTML emails for registration, profile updates, password changes, and password resets, with email changes locked to support contact.
- **Light & Dark Mode:** CSS-variable design system with Bootstrap 5 `[data-bs-theme="dark"]` toggle and responsive sidebar / mobile bottom navigation.

## Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/) (or Visual Studio 2022/2026 with ASP.NET workload)
- SQL Server LocalDB (`(localdb)\mssqllocaldb`)

## Getting Started

1. **Apply database migrations:**
   ```powershell
   dotnet ef database update --project CashTrack/CashTrack.csproj
   ```
   *(Or run `Update-Database` in Visual Studio Package Manager Console.)*

2. **Configure SMTP credentials via User Secrets** *(optional, for live emails — never store passwords in `appsettings.json`)*:
   ```powershell
   dotnet user-secrets set "Smtp:Host" "smtp.gmail.com" --project CashTrack/CashTrack.csproj
   dotnet user-secrets set "Smtp:Port" "587" --project CashTrack/CashTrack.csproj
   dotnet user-secrets set "Smtp:Username" "your-email@gmail.com" --project CashTrack/CashTrack.csproj
   dotnet user-secrets set "Smtp:Password" "your-16-char-app-password" --project CashTrack/CashTrack.csproj
   dotnet user-secrets set "Smtp:FromEmail" "your-email@gmail.com" --project CashTrack/CashTrack.csproj
   dotnet user-secrets set "Smtp:SupportEmail" "your-support-email@gmail.com" --project CashTrack/CashTrack.csproj
   ```

3. **Run the application:**
   ```powershell
   dotnet run --project CashTrack/CashTrack.csproj --launch-profile https
   ```
   Then open `https://localhost:7121`.
