using entiti;
using repository;

namespace my_shop.Tests.Repositories.Integration;

[Trait("Category", "Integration")]
public class ProductRepositoryIntegrationTests : IDisposable
{
    // xUnit runs the constructor and Dispose around every test, so each test gets its own new database.
    private readonly my_shopContext _context;
    private readonly ProductRepository _productRepository;

    public ProductRepositoryIntegrationTests()
    {
        _context = TestDatabase.CreateContext();
        _productRepository = new ProductRepository(_context);
    }

    public void Dispose() => TestDatabase.Delete(_context);

    private async Task<(Category white, Category rose)> SaveCategoriesAsync()
    {
        var white = new Category { Name = "יין לבן" };
        var rose = new Category { Name = "יין רוזה" };
        _context.Categories.AddRange(white, rose);
        await _context.SaveChangesAsync();
        return (white, rose);
    }

    private async Task SaveProductsAsync(params Product[] products)
    {
        _context.Products.AddRange(products);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
    }

    private static Product NewProduct(string name, decimal price, Category category, string? description = "יין") =>
        new() { Name = name, Price = price, Description = description!, Image = $"{name}.jpg", CategoryId = category.Id };

    [Fact]
    public async Task GetProducts_ProductWithCategory_LoadsCategoryThroughAutoInclude()
    {
        var (white, _) = await SaveCategoriesAsync();
        await SaveProductsAsync(NewProduct("מוסקטו", 37, white));

        var (products, _) = await _productRepository.GetProducts(null, 0, 0, [], 1, 10);

        Assert.Equal("יין לבן", Assert.Single(products).Category.Name);
    }

    [Fact]
    public async Task GetProducts_SeveralProducts_ReturnsThemSortedByPrice()
    {
        var (white, _) = await SaveCategoriesAsync();
        await SaveProductsAsync(NewProduct("C", 109, white), NewProduct("A", 37, white), NewProduct("B", 59, white));

        var (products, _) = await _productRepository.GetProducts(null, 0, 0, [], 1, 10);

        Assert.Equal(["A", "B", "C"], products.Select(p => p.Name));
    }

    [Fact]
    public async Task GetProducts_PriceRangeAndCategoryFilter_TranslatedToSqlCorrectly()
    {
        var (white, rose) = await SaveCategoriesAsync();
        await SaveProductsAsync(
            NewProduct("cheap white", 30, white),
            NewProduct("white in range", 60, white),
            NewProduct("rose in range", 60, rose),
            NewProduct("expensive white", 150, white));

        var (products, total) = await _productRepository.GetProducts(null, 50, 100, [white.Id], 1, 10);

        Assert.Equal("white in range", Assert.Single(products).Name);
        Assert.Equal(1, total);
    }

    [Fact]
    public async Task GetProducts_DescriptionFilter_IsCaseInsensitiveInSqlServer()
    {
        var (white, _) = await SaveCategoriesAsync();
        await SaveProductsAsync(NewProduct("Moscato", 37, white, description: "Sweet and Fruity"));

        var (_, total) = await _productRepository.GetProducts("fruity", 0, 0, [], 1, 10);

        Assert.Equal(1, total);
    }

    [Fact]
    public async Task GetProducts_ProductWithNullDescription_IsSkippedByDescriptionFilterWithoutError()
    {
        var (white, _) = await SaveCategoriesAsync();
        await SaveProductsAsync(NewProduct("no description", 40, white, description: null), NewProduct("described", 50, white, description: "פירותי"));

        var (products, total) = await _productRepository.GetProducts("פירותי", 0, 0, [], 1, 10);

        Assert.Equal("described", Assert.Single(products).Name);
        Assert.Equal(1, total);
    }

    [Fact]
    public async Task GetProducts_PagingInSql_ReturnsRequestedPageAndFullTotal()
    {
        var (white, _) = await SaveCategoriesAsync();
        await SaveProductsAsync(Enumerable.Range(1, 10).Select(i => NewProduct($"P{i:00}", i * 10, white)).ToArray());

        var (products, total) = await _productRepository.GetProducts(null, 0, 0, [], 2, 4);

        Assert.Equal(["P05", "P06", "P07", "P08"], products.Select(p => p.Name));
        Assert.Equal(10, total);
    }

    [Fact]
    public async Task GetProducts_DecimalPrice_KeepsTwoDecimalPlaces()
    {
        var (white, _) = await SaveCategoriesAsync();
        await SaveProductsAsync(NewProduct("precise", 59.99m, white));

        var (products, _) = await _productRepository.GetProducts(null, 0, 0, [], 1, 10);

        Assert.Equal(59.99m, Assert.Single(products).Price);
    }

    [Fact]
    public async Task GetProducts_EmptyDatabase_ReturnsEmptyListAndZeroTotal()
    {
        var (products, total) = await _productRepository.GetProducts(null, 0, 0, [], 1, 10);

        Assert.Empty(products);
        Assert.Equal(0, total);
    }
}
