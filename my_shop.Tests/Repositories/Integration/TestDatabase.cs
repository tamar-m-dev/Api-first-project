using DotNetEnv;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using repository;

namespace my_shop.Tests.Repositories.Integration;

// Builds a brand-new SQL Server database for one test, using the real my_shopContext.
// The server comes from the .env file, but the database name is always replaced
// with a unique test name, so the real my_shop database is never touched.
public static class TestDatabase
{
    private const string TestDatabasePrefix = "my_shop_test_";
    private const string ConnectionStringVariable = "ConnectionStrings__DefaultConnection";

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
        // Same .env file as the API; TraversePath searches up from the test output folder to the project root.
        Env.TraversePath().Load();
        return Environment.GetEnvironmentVariable(ConnectionStringVariable)
            ?? throw new InvalidOperationException(
                $"{ConnectionStringVariable} is missing. Add it to the .env file in the project root (see .env.example).");
    }
}
