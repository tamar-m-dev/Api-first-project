---
paths:
  - "api/**"
  - "DTOs/**"
---

# REST API Standards

- **Resources are plural nouns**: `/api/products`, `/api/orders`. No verbs in paths, except for real actions that aren't CRUD (such as `POST /api/users/login`).
- **HTTP methods:** `GET` reads, `POST` creates, `PUT` replaces, `PATCH` partially updates, `DELETE` removes. `GET` never changes state.
- **Status codes:**
  - `200 OK`: a successful read, or an update that returns a body.
  - `201 Created`: a successful POST create, via `CreatedAtAction` so the response has a `Location` header.
  - `204 No Content`: a successful update or delete with no body.
  - `400 Bad Request`: validation failed or the request breaks a business rule.
  - `404 Not Found`: the resource doesn't exist.
  - `500 Internal Server Error`: an unexpected failure, from the global handler only.
  - Don't use `204` to mean "not found" or "login failed". A failed login is `401 Unauthorized`.
- **Consistent JSON responses:** return DTOs, never entities. Use camelCase properties (the ASP.NET default). For lists, return a JSON array of the same presentation DTO used for a single item.
- **Consistent error format:** return errors as RFC 7807 `ProblemDetails`. Register them with `builder.Services.AddProblemDetails()`, and return them with `Problem(...)`, `ValidationProblem(...)`, or `BadRequest`/`NotFound` with a `ProblemDetails` body. Don't return plain strings such as `BadRequest("the password is not strong enough")`.
- **Versioning:** put the version in the URL: `api/v1/[controller]`.

**Where the current code differs.** The following existing code doesn't follow these standards yet:
- `CategoryController` and `OrderController` produce the singular routes `/api/Category` and `/api/Order`.
- No route is versioned.
- Errors are returned as plain strings.
- Login returns `204` when it fails.

Apply the standards to new code. Don't change existing routes or response shapes unless the user asks, because the `wwwroot` pages call those URLs directly. A route change has to update the `fetch` calls in `api/wwwroot/*.js` in the same change.
