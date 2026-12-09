---
name: add-endpoint
description: Guides building a new API capability end to end in this layered ASP.NET Core project, covering the entity, DbContext mapping, repository, service, DTO records, AutoMapper profile, DI registration in Program.cs and the controller action. Use it any time the user wants the API to expose something new, such as a new resource, a new route, or a new read, create, update or delete operation on users, products, categories, orders or an entity that doesn't exist yet. This applies even when the request is phrased as a feature rather than an endpoint, for example "customers should be able to cancel an order", "show all products under 50 shekels" or "the admin needs to rename a category".
---

# Add an endpoint

Before you start, decide on the HTTP method, the route and the status codes, following the REST API Standards in CLAUDE.md. If the request is ambiguous (for example, whether the result is one item or a list), ask the user first.

Work through the layers in this order. Skip any step whose piece already exists.

1. **Entity** (`entiti/`): add or update the class in namespace `entiti`. Only needed for a new table or column.
2. **DbContext** (`repository/my_shopContext.cs`):
   - Add a `DbSet<T>` for a new entity.
   - Map table and column names explicitly (the database uses snake_case).
   - Set `HasPrecision(18, 2)` on every `decimal` property.
   - Load related data with `.Navigation(...).AutoInclude()`, and check for cycles first.
   - Never regenerate this file with EF Core Power Tools.
   - There are no migrations. Tell the user about any table or column they must create in SQL Server by hand.
3. **Repository** (`repository/`): add the method to `IXRepository` and `XRepository`.
   - Use `AsNoTracking()` for reads.
   - Return `null` when nothing is found.
   - After an insert, re-read the entity by id so its auto-included navigations come back loaded.
4. **Service** (`service/`): add the method to `IXService` and `XService`. Business rules go here, such as checking that an order belongs to the user. Data access does not.
5. **DTOs** (`DTOs/`): add positional `record` types named `Dto<Entity><Purpose>`, such as `DtoXForCreate` for input and `DtoXPresentation` for output.
   - Validate with data annotations on the parameters.
   - Never expose passwords.
6. **Mapping** (`api/AutoMapper.cs`): add a `CreateMap` for every DTO and entity pair the endpoint uses. Add `.ReverseMap()` only when the mapping is used in both directions.
7. **DI** (`api/Program.cs`): for a new repository or service, register both with `AddScoped`.
8. **Controller** (`api/Controllers/`):
   - Use namespace `Controllers` and `[ApiController]`.
   - New controllers use plural names and the route `api/v1/[controller]`. Don't rename existing routes unless the user asks.
   - Inject the service and `IMapper`, never a repository.
   - Check the entity for `null` *before* mapping it.
   - Status codes:
     - `200` for a read
     - `201` via `CreatedAtAction(nameof(Get), new { id }, dto)` for a create
     - `204` for an update or delete with no body
     - `404` when the resource is missing
     - `400` when a business rule rejects the request
   - Return errors as `ProblemDetails`, not plain strings.
9. **Front end**: if a page in `api/wwwroot` should call the new endpoint, update its `fetch` call with a relative URL.

## Finish

1. Run `dotnet build api.slnx` and fix every error and new warning.
2. Give the user the new method and route, a sample request body if there is one, and any manual database change they need to make.
