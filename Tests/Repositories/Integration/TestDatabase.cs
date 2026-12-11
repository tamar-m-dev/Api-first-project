using System.Text.Json;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using repository;

namespace Tests.Repositories.Integration;

// Builds a brand-new SQL Server database for one test, using the real my_shopContext.
// The server comes from api/appsettings.json, but the database name is always replaced
// with a unique test name, so the real my_shop database is never touched.
public static class TestDatabase
{
    private const string TestDatabasePrefix = "my_shop_test_";

    public static my_shopContext CreateContext()
    {
        var builder = new SqlConnectionStringBuilder(ReadApiConnectionString())
        {
            InitialCatalog = TestDatabasePrefix + Guid.NewGuid().ToString("N")
        };
        var options = new DbContextOptionsBuilder<my_shopContext>()
            .UseSqlServer(builder.ConnectionString)
            .Options;

        var context = new my_shopContext(options);
        context.Database.EnsureCreated();
        return context;
    }

    public static void Delete(my_shopContext context)
    {
        context.Database.EnsureDeleted();
        context.Dispose();
    }

    private static string ReadApiConnectionString()
    {
        string settingsPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        using JsonDocument settings = JsonDocument.Parse(File.ReadAllText(settingsPath));
        return settings.RootElement.GetProperty("ConnectionStrings").GetProperty("DefaultConnection").GetString()
            ?? throw new InvalidOperationException("DefaultConnection is missing from api/appsettings.json");
    }
}
