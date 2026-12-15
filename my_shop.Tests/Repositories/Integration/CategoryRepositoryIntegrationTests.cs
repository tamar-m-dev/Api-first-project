using entiti;
using repository;

namespace my_shop.Tests.Repositories.Integration;

[Trait("Category", "Integration")]
public class CategoryRepositoryIntegrationTests : IDisposable
{
    // xUnit runs the constructor and Dispose around every test, so each test gets its own new database.
    private readonly my_shopContext _context;
    private readonly CategoryRepositpry _categoryRepository;

    public CategoryRepositoryIntegrationTests()
    {
        _context = TestDatabase.CreateContext();
        _categoryRepository = new CategoryRepositpry(_context);
    }

    public void Dispose() => TestDatabase.Delete(_context);

    [Fact]
    public async Task GetCategories_EmptyDatabase_ReturnsEmptyList()
    {
        List<Category> categories = await _categoryRepository.GetCategories();

        Assert.Empty(categories);
    }

    [Fact]
    public async Task GetCategories_SavedCategories_ReturnsAllWithGeneratedIds()
    {
        _context.Categories.AddRange(new Category { Name = "יין לבן" }, new Category { Name = "יין רוזה" });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        List<Category> categories = await _categoryRepository.GetCategories();

        Assert.Equal(2, categories.Count);
        Assert.All(categories, c => Assert.True(c.Id > 0));
    }

    [Fact]
    public async Task GetCategories_HebrewNames_RoundTripThroughDatabaseUnchanged()
    {
        _context.Categories.Add(new Category { Name = "יין אדום יבש" });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        List<Category> categories = await _categoryRepository.GetCategories();

        Assert.Equal("יין אדום יבש", Assert.Single(categories).Name);
    }

    [Fact]
    public async Task GetCategories_EmptyName_IsStoredAndReturned()
    {
        _context.Categories.Add(new Category { Name = "" });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        List<Category> categories = await _categoryRepository.GetCategories();

        Assert.Equal(string.Empty, Assert.Single(categories).Name);
    }

    [Fact]
    public async Task GetCategories_CategoryWithProducts_DoesNotLoadProducts()
    {
        var category = new Category { Name = "יין לבן" };
        _context.Products.Add(new Product { Name = "מוסקטו", Price = 37, Description = "מתוק", Image = "a.jpg", Category = category });
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        List<Category> categories = await _categoryRepository.GetCategories();

        Assert.Empty(Assert.Single(categories).Products);
    }
}
