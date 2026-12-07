---
name: add-endpoint
description: Add a new entity or a new endpoint to this layered ASP.NET Core API, touching entiti, repository, service, DTOs and api in the right order. Use when asked to add an entity, a controller, a CRUD action, or a new API route.
---

# Add an entity or endpoint

Work through the layers in this order. Skip any step whose piece already exists.

1. **Entity** (`entiti/`): add or update the class in namespace `entiti`.
2. **DbContext** (`repository/my_shopContext.cs`):
   - Add a `DbSet<T>` for a new entity.
   - Map table and column names explicitly in `OnModelCreating` (the database uses snake_case, e.g. `order_item`, `user_id`).
   - Set `HasPrecision(18, 2)` on every `decimal` property.
   - Load related data with `.Navigation(...).AutoInclude()` here, not with `.Include()` in repositories.
   - This file has been edited by hand, so never regenerate it with EF Core Power Tools.
3. **Repository** (`repository/`): add an `IXRepository` interface and an `XRepository` class that take `my_shopContext` in the constructor. Use `AsNoTracking()` for reads. After an insert, re-read the entity by id so the auto-included navigations come back loaded.
4. **Service** (`service/`): add an `IXService` interface and an `XService` class that call the repository. Put business rules here, not in the repository.
5. **DTOs** (`DTOs/`): add `record` types named `Dto<Entity><Purpose>`, such as `DtoXForCreate` for input and `DtoXPresentation` for output. Validate with data annotations on the record parameters. Never expose passwords or internal ids that the client doesn't need.
6. **Mapping** (`api/AutoMapper.cs`): add a `CreateMap` for every DTO and entity pair you use, with `.ReverseMap()` when mapping both ways. A missing map fails only when the app runs, not at build time.
7. **DI** (`api/Program.cs`): register both the repository and the service with `AddScoped`.
8. **Controller** (`api/Controllers/`): use namespace `Controllers`, `[ApiController]` and `[Route("api/[controller]")]`. Inject the service and `IMapper`, map DTO to entity before calling the service, and map entity to DTO before returning. Return `NotFound()` for a missing entity and `CreatedAtAction(nameof(Get), ...)` after a POST.

Then run `dotnet build api.slnx` and fix any errors before you finish.
