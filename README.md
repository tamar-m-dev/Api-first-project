# my_shop API

A layered ASP.NET Core Web API for an online wine shop. Customers can register, log in, update their details, browse and filter products, and place orders. A small HTML/JavaScript front end is served by the same app.

## Tech stack

- **.NET 10**, ASP.NET Core Web API (controllers)
- **Entity Framework Core 10** with **SQL Server**
- **AutoMapper** for mapping between entities and DTOs
- **zxcvbn-core** for password strength scoring
- **Swagger / OpenAPI** for API documentation
- **NLog** for logging to a JSON file and emailing errors
- **Data API Builder (DAB)**, optional, used as a read-only MCP server for Claude Code

## Project structure

The solution (`api.slnx`) is split into layers. References go in one direction only:

```
api ──► service ──► repository ──► entiti
 │                                   ▲
 └──► DTOs, entiti ──────────────────┘
```

| Project | Responsibility |
|---|---|
| `api/` | Controllers, dependency injection (`Program.cs`), AutoMapper profile, static front end (`wwwroot/`) |
| `service/` | Business logic, such as password strength checks |
| `repository/` | Data access with EF Core (`my_shopContext`) |
| `entiti/` | Entity classes: `User`, `Product`, `Category`, `Order`, `OrderItem` |
| `DTOs/` | Request and response records used at the API boundary |

## Getting started

### Prerequisites

- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- SQL Server, with a database named `my_shop`

There are no EF migrations. The tables (`users`, `products`, `categories`, `order`, `order_item`) must already exist in the database.

### Configure the connection string

The connection string is kept only in a `.env` file in the project root (it is git-ignored). Copy `.env.example` to `.env` and set your server:

```
ConnectionStrings__DefaultConnection=Data Source=<your-server>;Initial Catalog=my_shop;Integrated Security=True;Trust Server Certificate=True
```

The API, the integration tests and Data API Builder all read this one variable.

### Build and run

```bash
dotnet build api.slnx
dotnet run --project api
```

The app runs on `http://localhost:5000` and opens the home page.
In Development, Swagger UI is available at `http://localhost:5000/swagger`.

## API endpoints

| Method | Route | Description |
|---|---|---|
| `GET` | `/api/Products` | List products. Optional query parameters: `description`, `minPrice`, `maxPrice`, `categoryIds`, `position` (page number), `skip` (page size). Sorted by price. |
| `GET` | `/api/Category` | List all categories |
| `GET` | `/api/Order/{id}` | Get an order with its items |
| `POST` | `/api/Order` | Create an order |
| `GET` | `/api/Users/{id}` | Get a user (id, name, email) |
| `POST` | `/api/Users` | Register a new user. Weak passwords are rejected. Returns `201` with the new user's id. |
| `POST` | `/api/Users/login` | Log in with email and password |
| `PUT` | `/api/Users/{id}` | Update a user's details. Returns `204`. |
| `POST` | `/api/Passwords` | Score a password from 0 to 4 |

Passwords are never returned by the API.

### Example: register a user

```http
POST /api/Users
Content-Type: application/json

{
  "name": "Example User",
  "email": "user@example.com",
  "password": "a-strong-password-123"
}
```

## Front end

The pages in `api/wwwroot` use plain HTML and JavaScript and have no build step:

- `Home.html`: registration and login, with live password strength feedback
- `Update.html`: update the logged-in user's details

## Optional: Data API Builder for Claude Code

`dab-config.json` and `.mcp.json` let Claude Code read the database through Data API Builder. Every table is **read-only**, the `password` column is hidden, and all changes to data go through the API.

To use it:

1. Install DAB: `dotnet tool install -g Microsoft.DataApiBuilder`
2. Make sure `.env` exists (see "Configure the connection string" above). DAB reads the same variable.
3. Start Claude Code in the project folder and approve the `dab` MCP server.

## Test protection for Claude Code

`.claude/hooks/protect_tests.py` is a hook that stops Claude Code from changing the tests without the user. It is registered in `.claude/settings.json` and runs before every file edit and shell command. It blocks changes to:

- `my_shop.Tests/`
- the hook itself, in `.claude/hooks/`
- the settings files that register or turn off hooks (`.claude/settings*.json`, `~/.claude/settings*.json`)

Reading and running the tests (`dotnet test`) still works. A merge or checkout that brings in changes to these files is blocked as well, so you run it yourself. To let Claude Code make an approved change, make it yourself or turn the hook off with `/hooks`.

Check the hook with:

```bash
python .claude/hooks/protect_tests.py --self-test
```

## Logging

Logging uses NLog, configured in `api/nlog.config`:

- `Info` and above goes to a JSON file, `c:\temp\logger-<date>.json`.
- `Error` and above is also sent by email.

The SMTP password is read from the `NLOG_SMTP_PASSWORD` environment variable, which you can add to `.env`. Never write it into `nlog.config`.
