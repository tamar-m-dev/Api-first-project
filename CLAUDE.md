# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

## Commands

Solution file is `api.slnx` (new XML solution format). All projects target **.NET 10**.

```bash
dotnet build api.slnx                       # build everything
dotnet run --project api                    # run the web API (http://localhost:5000, https://localhost:7280 with --launch-profile https)
```

There is no test project in the solution yet.

The API needs a SQL Server database `my_shop`; the connection string `DefaultConnection` is in `api/appsettings.json` (points at a local machine name with Integrated Security, so adjust it on other machines). There are no EF migrations: the schema lives in the database and the context was reverse-engineered with **EF Core Power Tools** (`repository/efpt.config.json`).

In Development, Swagger UI is at `/swagger` and the OpenAPI document at `/openapi/v1.json`. The launch profiles open `home.html` from `wwwroot`.

## Architecture

Layered ASP.NET Core Web API (controllers, not minimal APIs). Project references flow one way:

```
api ──► service ──► repository ──► entiti
 │                                   ▲
 └──► DTOs, entiti ──────────────────┘
```

- **entiti/**: EF entity classes (`User`, `Product`, `Category`, `Order`, `OrderItem`), namespace `entiti`.
- **repository/**: `my_shopContext` plus one `I…Repository`/`…Repository` pair per aggregate. Repositories talk to EF directly and return entities.
- **service/**: `I…Service`/`…Service` pairs, mostly thin pass-throughs to repositories. `PasswordService` scores passwords with `zxcvbn-core` (0 to 4).
- **DTOs/**: C# `record` types used at the API boundary, named `Dto<Entity><Purpose>` (e.g. `DtoOrderForCreate`, `DtoOrderPresentation`). Validation uses data annotations on record parameters.
- **api/**: controllers (namespace `Controllers`, route `api/[controller]`), `Program.cs` for DI, and `AutoMapper.cs`, the single AutoMapper `Profile` that maps entities to and from DTOs.

Adding an endpoint for a new entity usually touches all five projects: entity + `DbSet`, repository interface/impl, service interface/impl, DTO records, a mapping in `api/AutoMapper.cs`, the `AddScoped` registrations in `api/Program.cs`, and the controller.

### Things that matter across files

- **Controllers take DTOs and map them to entities with `IMapper`** before calling services; services and repositories only see entities. Every new DTO↔entity pair needs a `CreateMap` in `api/AutoMapper.cs` or mapping fails at runtime.
- **Navigation properties are loaded through `AutoInclude()`** in `my_shopContext.OnModelCreating` (Order→User, Order→OrderItems, OrderItem→Product, Product→Category), not through `.Include()` in repositories. Keep this in mind when adding queries or new navigations.
- Table and column names are mapped explicitly in `OnModelCreating` (e.g. `order`, `order_item`, `user_id`, `category_id`). `my_shopContext.cs` carries an "auto-generated" header but has been hand-edited, so regenerating it with EF Core Power Tools would overwrite those changes.
- `DbContext` is registered with `ServiceLifetime.Transient`; repositories and services are `Scoped`.
- Password strength is checked in `UsersController` (create and update reject a score below 3), and the front end also calls `POST api/passwords` for live feedback.
- Some names are misspelled and must be kept consistent: the project/namespace `entiti`, and `ICategoryRepositpry`/`CategoryRepositpry`.

### Front end

`api/wwwroot` is a static HTML/JS front end served by `UseStaticFiles` (`Home.html` for register/login via `reg&log.js`, `Update.html` via `update.js`, product images under `Images/` with Hebrew file names). It calls the API with relative paths such as `api/Users` and `api/Users/login`.

### Logging

`api/nlog.config` defines a JSON file target (`c:\temp\logger-*.json`) and an email target for errors, but NLog is **not wired up**: the NLog packages are not referenced and `builder.Host.UseNLog()` is commented out in `Program.cs`.
