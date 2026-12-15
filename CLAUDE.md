# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Commands

The solution file is `api.slnx`, which uses the new XML solution format. All projects target **.NET 10**.

```bash
dotnet build api.slnx          # build all projects
dotnet run --project api       # run the API on http://localhost:5000
dotnet run --project api --launch-profile https   # also serves https://localhost:7280
```

### Tests

`my_shop.Tests/` is an xUnit project (Moq, Moq.EntityFrameworkCore). Every test class has `[Trait("Category", "Unit")]` or `[Trait("Category", "Integration")]`.

```bash
dotnet test                                                   # everything
dotnet test --filter Category=Unit                            # fast, no database needed
dotnet test --filter Category=Integration                     # needs SQL Server and .env
dotnet test --filter "FullyQualifiedName~UserRepositoryTests" # one class
```

- `Services/` and `Controllers/`: unit tests with the layer below mocked.
- `Repositories/Unit/`: `my_shopContext` is mocked and filled separately in every test. SQL-only code (such as `EF.Functions.Collate` in `LoginUser`) can't run here.
- `Repositories/Integration/`: each test creates its own database `my_shop_test_<guid>` on the server from `.env` (`TestDatabase.cs`), using the real `my_shopContext`, and deletes it in `Dispose`. The real `my_shop` database is never touched.
- Test names follow `MethodName_Scenario_ExpectedBehavior`, one behaviour per test (see the `csharp-xunit` skill).
- **Never change tests without asking first.** When you change production code and a test fails or needs updating, stop and tell the user which test and why. Fixing the code is fine; editing `my_shop.Tests/` is the user's decision. The `protect_tests` hook blocks such edits anyway, so don't look for a way around it.

In Development, Swagger UI is at `/swagger` and the OpenAPI document is at `/openapi/v1.json`. The launch profiles open `home.html` from `wwwroot`.

### Database

- The API needs a SQL Server database named `my_shop`. The connection string is **only in `.env`** in the project root, as `ConnectionStrings__DefaultConnection` (not in `appsettings.json`). `Program.cs` loads `.env` with `DotNetEnv` (`Env.TraversePath().Load()`), and ASP.NET maps the `__` to `ConnectionStrings:DefaultConnection`. The app stops at startup with a clear error if it is missing. The integration tests read the same variable.
- There are **no EF migrations**. The schema lives in the database, and the DbContext was reverse-engineered with EF Core Power Tools (`repository/efpt.config.json`). A schema change has to be made in SQL Server by hand.
- `.mcp.json` runs **Data API Builder (DAB)** as an MCP server (`dab`), configured in `dab-config.json`. It exposes `User` (the `password` column is excluded), `Product`, `Category`, `Order` and `OrderItem`, all **read-only**, and the create, update and delete tools are turned off. **Use DAB only to read data. Every change to data goes through the API's controllers** (HTTP requests to the running app), so validation and business rules are applied. Field names in DAB are the database column names (lowercase, e.g. `id`, `password`), not the C# property names. New entities need an MCP reconnect (`/mcp`) to show up. To expose another table, use `dab add <Entity> --source dbo.<table> --permissions "anonymous:read"`, then run `dab validate`.
- DAB reads the same `ConnectionStrings__DefaultConnection` variable from `.env` (`@env(...)` in `dab-config.json`), so the connection string is written once for the API, the tests and DAB. `.env` is git-ignored, Claude is denied from reading it, and `.env.example` is the template to copy.

## Architecture

This is a layered ASP.NET Core Web API built with controllers, not minimal APIs. Project references go in one direction only:

```
api ──► service ──► repository ──► entiti
 │                                   ▲
 └──► DTOs, entiti ──────────────────┘
```

| Project | Contains |
|---|---|
| `entiti/` | EF entity classes: `User`, `Product`, `Category`, `Order`, `OrderItem` |
| `repository/` | `my_shopContext`, plus one `I…Repository` / `…Repository` pair per aggregate. Uses EF directly and returns entities. |
| `service/` | `I…Service` / `…Service` pairs, mostly thin pass-throughs to repositories. `PasswordService` scores passwords from 0 to 4 with `zxcvbn-core`. |
| `DTOs/` | Positional `record` types for the API boundary, named `Dto<Entity><Purpose>` (for example `DtoOrderForCreate`, `DtoOrderPresentation`), validated with data annotations |
| `api/` | Controllers (namespace `Controllers`, route `api/[controller]`), DI setup in `Program.cs`, and the single AutoMapper profile in `AutoMapper.cs` |

### Things that span several files

- **Controllers map DTOs to entities with `IMapper`** before calling services, so services and repositories only ever see entities. Every DTO and entity pair needs a `CreateMap` in `api/AutoMapper.cs`, or the mapping fails at runtime.
- **Related data is loaded with `AutoInclude()`** in `my_shopContext.OnModelCreating` (Order→User, Order→OrderItems, OrderItem→Product, Product→Category). Repositories don't use `.Include()`, and any query on these entities loads the related data automatically.
- **Table and column names are mapped by hand** in `OnModelCreating`, because the database uses snake_case (`order`, `order_item`, `user_id`). The file says "auto-generated" but has been edited by hand. **Never regenerate it** with EF Core Power Tools.
- The **DbContext is `Transient`**. Repositories and services are `Scoped`. A new repository or service needs an `AddScoped` line in `Program.cs`.
- **Password strength** is checked in `UsersController`: create and update reject a score below `PasswordPolicy:MinimumScore` from `appsettings.json` (currently 3), read through `IConfiguration`. The front end also calls `POST api/passwords` for live feedback while the user types.
- **Misspelled names are part of the code**: the `entiti` project and namespace, and `ICategoryRepositpry` / `CategoryRepositpry`. Use them exactly as they are spelled.

### Front end

`api/wwwroot` holds plain HTML and JavaScript pages with no build step, served by `UseStaticFiles`:
- `Home.html` with `reg&log.js` handles registration and login.
- `Update.html` with `update.js` handles updating a user.
- Product images are in `Images/` with Hebrew file names.

The pages call the API with relative URLs (`api/Users`, `api/Users/login`, `api/passwords`), so **renaming a route breaks them** unless the matching `fetch` call is updated in the same change.

### Logging

`api/nlog.config` defines two targets: a JSON log file (`c:\temp\logger-*.json`) and an email for errors. The SMTP password is read from the `NLOG_SMTP_PASSWORD` environment variable and must never be written into the file. NLog is **not wired up yet**: the NLog packages aren't referenced, and `builder.Host.UseNLog()` is commented out in `Program.cs`.

## Claude configuration

- `.claude/rules/clean-code.md`: C# naming and clean-code standards, loaded for all work.
- `.claude/rules/rest-api.md`: REST standards (routes, methods, status codes, `ProblemDetails`, versioning), loaded for `api/` and `DTOs/`. It also lists where the existing code doesn't follow them yet.
- `.claude/skills/add-endpoint/`: step-by-step workflow for adding an endpoint through every layer.
- `.claude/skills/csharp-xunit/`: xUnit testing guidelines used by `my_shop.Tests`.
- `.claude/hooks/protect_tests.py`: a `PreToolUse` hook, registered in `settings.json`, that denies any Edit/Write or file-changing shell command on `my_shop.Tests/`. It uses `deny` rather than `ask` because the VS Code session doesn't show the `ask` prompt. To let an approved test change through, the user makes it or switches the hook off in `/hooks`.
