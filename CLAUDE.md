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

### Database

- The API needs a SQL Server database named `my_shop`. The connection string is **only in `.env`** (git-ignored, and Claude may not read it), shared by the API, the integration tests and DAB. Never put it in `appsettings.json`.
- There are **no EF migrations**. The schema lives in the database, and the DbContext was reverse-engineered with EF Core Power Tools (`repository/efpt.config.json`). A schema change has to be made in SQL Server by hand.
- The `dab` MCP server (Data API Builder, `dab-config.json`) gives **read-only** access to the tables. **Use it only to read data; every change goes through the API's controllers**, so validation and business rules apply. Its field names are the database column names (lowercase).

## Architecture

This is a layered ASP.NET Core Web API built with controllers, not minimal APIs. A request goes down through the layers, and each layer calls only the one below it:

**Controllers → Services → Repositories → Database**

| Layer | Folder | Contains |
|---|---|---|
| Controllers | `api/` | Controllers (route `api/[controller]`), DI setup in `Program.cs`, and the AutoMapper profile in `AutoMapper.cs`. |
| Services | `service/` | Business logic, mostly thin pass-throughs to the repositories. `PasswordService` scores passwords from 0 to 4 with `zxcvbn-core`. |
| Repositories | `repository/` | Data access with EF Core through `my_shopContext`. Returns entities. |
| Entities | `entiti/` | The EF classes for the tables: `User`, `Product`, `Category`, `Order`, `OrderItem`. |
| DTOs | `DTOs/` | The `record` types that the API receives and returns, named `Dto<Entity><Purpose>` (for example `DtoOrderForCreate`), validated with data annotations. Used only by the controllers. |

The entities folder and namespace are really spelled `entiti` in the code.

### Things that span several files

- **Controllers map DTOs to entities with `IMapper`** before calling services, so services and repositories only ever see entities. Every DTO and entity pair needs a `CreateMap` in `api/AutoMapper.cs`, or the mapping fails at runtime.
- **Related data is loaded with `AutoInclude()`** in `my_shopContext.OnModelCreating` (Order→User, Order→OrderItems, OrderItem→Product, Product→Category). Repositories don't use `.Include()`, and any query on these entities loads the related data automatically.
- **Table and column names are mapped by hand** in `OnModelCreating`, because the database uses snake_case (`order`, `order_item`, `user_id`). The file says "auto-generated" but has been edited by hand. **Never regenerate it** with EF Core Power Tools.
- **Password strength** is checked in `UsersController`: create and update reject a score below `PasswordPolicy:MinimumScore` from `appsettings.json` (currently 3), read through `IConfiguration`. The front end also calls `POST api/passwords` for live feedback while the user types.
- **Misspelled names are part of the code**: the `entiti` project and namespace, and `ICategoryRepositpry` / `CategoryRepositpry`. Use them exactly as they are spelled.

### REST API

The API follows the REST standards in `.claude/rules/rest-api.md`: resources as plural nouns, HTTP methods by meaning, the matching status codes, and DTOs (never entities) in requests and responses. Some existing code doesn't follow them yet (the rule file lists where); apply them to new code, and don't change existing routes unless asked, because the front end calls them.

### Endpoints

| Method and route | What it does | Success |
|---|---|---|
| `GET api/Users/{id}` | One user | 200, or 404 |
| `POST api/Users` | Register; rejects a weak password (400) | 201 |
| `POST api/Users/login` | Log in with email and password | 200 with the user, or 204 when it fails |
| `PUT api/Users/{id}` | Update a user; rejects a weak password (400) | 204 |
| `POST api/Passwords` | Score a password from 0 to 4 | 200 |
| `GET api/Products` | Products, filtered by `description`, `minPrice`, `maxPrice`, `categoryIds`, and paged with `position`/`skip` | 200, or 404 |
| `GET api/Category` | All categories | 200, or 404 |
| `GET api/Order/{id}` | One order with its items | 200, or 404 |
| `POST api/Order` | Create an order | 201 |

To add an endpoint, use the `add-endpoint` skill.

### Dependency injection

Every class gets what it needs through its constructor, as an interface (`IUserService`, `IUserRepository`, `IMapper`, `ILogger<T>`, `IConfiguration`), never with `new`. Registrations are in `Program.cs`: repositories and services are `Scoped` (one per request), and the DbContext is `Transient`. A new repository or service needs its `AddScoped<IX, X>()` line there, or the app fails when the class is first requested.

### Async/await and scalability

All database work is async from top to bottom: controller actions return `Task<ActionResult<T>>`, services and repositories return `Task<T>`, and repositories use EF's async methods (`ToListAsync`, `FirstOrDefaultAsync`, `SaveChangesAsync`). While a request waits for SQL Server, its thread goes back to the pool and serves other requests, so the API can handle many more requests at once with the same threads. Keep it that way: never block with `.Result`, `.Wait()` or `.GetAwaiter().GetResult()` (there are none today), and never use `async void`.

### Swagger

In Development, Swagger UI is at `/swagger` and the OpenAPI document at `/openapi/v1.json`, for trying the endpoints by hand. Both are turned off in other environments. Note that the `http` launch profile runs as IISExpress, so `dotnet run --launch-profile http` starts in Production without Swagger; use the `https` profile.

### Front end

`api/wwwroot` holds plain HTML and JavaScript pages with no build step, served by `UseStaticFiles`:
- `Home.html` with `reg&log.js` handles registration and login. After login, the user returned by the API is kept in `sessionStorage` (`logUser`).
- `Update.html` with `update.js` handles updating a user, using the `id` from `sessionStorage`.
- Product images are in `Images/` with Hebrew file names. `Product.Image` holds the file name.
- The UI text is Hebrew. Keep it that way.

The pages call the API with relative URLs (`api/Users`, `api/Users/login`, `api/passwords`), so **renaming a route, or a property of the user DTOs, breaks them** unless the page is updated in the same change.

### Logging

Logging uses **NLog** (`NLog.Web.AspNetCore`, `NLog.MailKit`), turned on with `builder.Host.UseNLog()` in `Program.cs`. Write logs through the normal `ILogger<T>` in the constructor; NLog decides where they go. Never log passwords.

`api/nlog.config` (copied to the build output) sends:
- `Info` and above to a JSON file, `c:\temp\logger-<date>.json`. Microsoft's own `Info` messages are skipped.
- `Error` and above also by email. The SMTP password comes from the `NLOG_SMTP_PASSWORD` environment variable, which can go in `.env`. Never write it into the file.

## Claude configuration

- `.claude/rules/clean-code.md`: C# naming and clean-code standards, loaded for all work.
- `.claude/rules/rest-api.md`: REST standards (routes, methods, status codes, `ProblemDetails`, versioning), loaded for `api/` and `DTOs/`. It also lists where the existing code doesn't follow them yet.
- `.claude/skills/add-endpoint/`: step-by-step workflow for adding an endpoint through every layer.
- `.claude/skills/csharp-xunit/`: xUnit testing guidelines used by `my_shop.Tests`.
- `.claude/hooks/protect_tests.py`: a `PreToolUse` hook, registered in `settings.json`, that denies changes to `my_shop.Tests/`, to `.claude/hooks/` (itself) and to the settings files that register or disable hooks. It uses `deny` rather than `ask` because the VS Code session doesn't show the `ask` prompt. File tools are checked by real path; shell commands that can reach a protected path may only use read-only commands, and git commands that rewrite files are checked with git itself. Side effects: `cd` into the test folder is blocked (use `dotnet test my_shop.Tests`), and a merge, pull or checkout that brings in test changes is blocked, so the user runs it. To let an approved change through, the user makes it or switches the hook off in `/hooks`. Run `python .claude/hooks/protect_tests.py --self-test` to check it.
