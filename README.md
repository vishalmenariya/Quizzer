# Quizzer CLI

A multi-tier console-based quiz and assessment application built with **.NET 10**, **Entity Framework Core (SQL Server)**, **Domain-Driven Design (DDD)**, and **Clean Architecture**, featuring role-based workflows (`Student`, `Teacher`, `Admin`) and optional **Google Gemini AI** multiple-choice question generation.

---

## Architecture

Quizzer follows a 4-project modular structure with strict inward dependency inversion:

| Project | Responsibility |
| :--- | :--- |
| **`Quizzer.Core`** | Domain entities (`User`, `Topic`, `Test`, `Question`, `Option`, `TestAttempt`, `StudentAnswer`, `AuditLog`), value objects, enums, `DomainException` hierarchy, interfaces, and business services. Zero external package dependencies. |
| **`Quizzer.Data`** | EF Core `AppDbContext`, SQL Server entity configurations and migrations, repository implementations, `Pbkdf2PasswordHasher`, `DatabaseSeeder`, and the `GeminiQuestionGenerator` HTTP adapter. |
| **`Quizzer.ConsoleUI`** | Interactive CLI menus, `ConsolePrompt` validation and `/cancel` handling, `ReportPrinter`, `ServiceRegistration` (DI container), and non-secret `appsettings.json`. |
| **`Quizzer.Tests`** | xUnit unit and boundary tests using in-memory repositories, fake clock/hasher, and stubbed HTTP handlers (191 tests, zero network calls). |

---

## Features by Role

* **Authentication & Profile**
  * Student self-registration, login, PBKDF2-SHA256 password hashing, name updates, and password changes.
  * Global `/cancel` command supported across console prompts.
* **Teacher**
  * Create topics and tests with scheduling windows, durations, editing, rescheduling, and archiving.
  * Add, update, and remove manual multiple-choice questions (2–6 unique options, 1 correct answer).
  * Generate draft MCQs via **Gemini AI** (`gemini-3.1-flash-lite`) with **preview → save all / select specific / discard** before persisting.
  * View test reports with score statistics, average time, weakest-topic accuracy, hardest-question accuracy, and leaderboards.
* **Student**
  * Browse upcoming and live tests, start or resume attempts with real-time deadline tracking, auto-save answers, and submit manually or automatically on timeout.
  * View immediate score/status feedback with detailed question review, topic accuracy, and leaderboards unlocked after the test closes.
* **Admin**
  * List/filter users, create accounts, change roles, and activate/deactivate users (with self-action and last-admin protections).
  * View reports, leaderboards, and archive tests across all teachers.
  * View recent or filtered `AuditLogs` by actor email, action, entity type, and date range.

---

## Prerequisites

* **.NET 10 SDK**
* **SQL Server** (local instance, Developer, or Express edition)
* **Google Gemini API Key** *(optional — required only for AI question generation)*

---

## Setup & Configuration

### 1. Clone the Repository

```powershell
git clone <repository-url>
cd Quizzer
```

### 2. Configure the Database Connection

Verify `ConnectionStrings:DefaultConnection` in `Quizzer.ConsoleUI/appsettings.json`:

```json
{
  "ConnectionStrings": {
    "DefaultConnection": "Server=localhost;Database=QuizzerDb;Trusted_Connection=True;TrustServerCertificate=True;"
  },
  "Gemini": {
    "Model": "gemini-3.1-flash-lite",
    "BaseUrl": "https://generativelanguage.googleapis.com",
    "TimeoutSeconds": 60
  }
}
```

> **Note:** No API keys or passwords are stored in `appsettings.json`.

### 3. Apply EF Core Migrations

```powershell
dotnet ef database update --project Quizzer.Data --startup-project Quizzer.ConsoleUI
```

### 4. Configure Environment Variables

Set your Gemini API key in the terminal session before running AI question generation:

```powershell
$env:GEMINI_API_KEY = "YOUR_GEMINI_API_KEY"
```

*(Optional)* Override the initial seeded admin password in non-development environments before the first run:

```powershell
$env:QUIZZER_ADMIN_PASSWORD = "YourStrong!Password1"
```

---

## Running the Application

```powershell
dotnet run --project Quizzer.ConsoleUI
```

On first startup, `DatabaseSeeder` automatically creates the default administrator account if it does not already exist:

* **Email:** `admin@quizzer.local`
* **Password:** `QUIZZER_ADMIN_PASSWORD` if set (otherwise the local dev fallback in `DatabaseSeeder.cs`)

### Running Multiple Users Locally

Build once to avoid file-lock conflicts, then launch separate PowerShell terminals (each running its own signed-in user session against `QuizzerDb`):

```powershell
dotnet build Quizzer.ConsoleUI

# In Terminal 1, Terminal 2, etc.
dotnet run --no-build --project Quizzer.ConsoleUI
```

---

## Running Tests & Formatting Checks

```powershell
# Run all 191 unit & boundary tests (no SQL Server or Gemini API key required)
dotnet test

# Verify formatting
dotnet format --verify-no-changes
```

---

## Project Conventions

* **Service Contracts:** `actorId`-first parameters, explicit methods instead of boolean flag arguments, and `DomainException` subclasses for domain rule failures.
* **Auditing:** All state-changing actions emit centralized `AuditActions.*` constants recorded via `IAuditService`.
* **Security:** Secrets are read from environment variables (`GEMINI_API_KEY` is sent via the `x-goog-api-key` HTTP header, never in URLs or committed config). Database integrity is backed by unique indexes on `Users(Email)`, `Topics(NormalizedName)`, `TestAttempts(TestId, StudentId)`, and `StudentAnswers(AttemptId, QuestionId)`.