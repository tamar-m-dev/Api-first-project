using entiti;
using Moq;
using Moq.EntityFrameworkCore;
using repository;

namespace Tests.Repositories.Unit;

public class ProductRepositoryTests
{
    // xUnit creates a new instance of this class for every test, so each test gets a fresh, empty mock.
    private readonly Mock<my_shopContext> _contextMock = new();
    private readonly ProductRepository _productRepository;

    public ProductRepositoryTests()
    {
        _productRepository = new ProductRepository(_contextMock.Object);
    }

    private static Product NewProduct(int id, decimal price, int categoryId = 1, string description = "יין") =>
        new() { Id = id, Name = $"Product {id}", Price = price, CategoryId = categoryId, Description = description };

    // ---------- Filtering ----------

    [Fact]
    public async Task GetProducts_NoFilters_ReturnsAllProductsSortedByPrice()
    {
        _contextMock.Setup(c => c.Products).ReturnsDbSet([NewProduct(1, 109), NewProduct(2, 37), NewProduct(3, 59)]);

        var (products, total) = await _productRepository.GetProducts(null, 0, 0, [], 1, 10);

        Assert.Equal([37m, 59m, 109m], products.Select(p => p.Price));
        Assert.Equal(3, total);
    }

    [Fact]
    public async Task GetProducts_EmptyTable_ReturnsEmptyListAndZeroTotal()
    {
        _contextMock.Setup(c => c.Products).ReturnsDbSet([]);

        var (products, total) = await _productRepository.GetProducts(null, 0, 0, [], 1, 10);

        Assert.Empty(products);
        Assert.Equal(0, total);
    }

    [Fact]
    public async Task GetProducts_PriceRange_IncludesBothBoundaries()
    {
        _contextMock.Setup(c => c.Products).ReturnsDbSet([NewProduct(1, 49), NewProduct(2, 50), NewProduct(3, 100), NewProduct(4, 101)]);

        var (products, total) = await _productRepository.GetProducts(null, 50, 100, [], 1, 10);

        Assert.Equal([2, 3], products.Select(p => p.Id));
        Assert.Equal(2, total);
    }

    [Fact]
    public async Task GetProducts_MinPriceAboveMaxPrice_ReturnsNothing()
    {
        _contextMock.Setup(c => c.Products).ReturnsDbSet([NewProduct(1, 60), NewProduct(2, 80)]);

        var (products, total) = await _productRepository.GetProducts(null, 100, 10, [], 1, 10);

        Assert.Empty(products);
        Assert.Equal(0, total);
    }

    [Fact]
    public async Task GetProducts_ZeroMeansNoPriceLimit()
    {
        _contextMock.Setup(c => c.Products).ReturnsDbSet([NewProduct(1, 5), NewProduct(2, 5000)]);

        var (_, totalWithoutMax) = await _productRepository.GetProducts(null, 1, 0, [], 1, 10);
        var (_, totalWithoutMin) = await _productRepository.GetProducts(null, 0, 10000, [], 1, 10);

        Assert.Equal(2, totalWithoutMax);
        Assert.Equal(2, totalWithoutMin);
    }

    [Fact]
    public async Task GetProducts_CategoryFilter_ReturnsOnlyRequestedCategories()
    {
        _contextMock.Setup(c => c.Products).ReturnsDbSet([NewProduct(1, 10, categoryId: 1), NewProduct(2, 20, categoryId: 2), NewProduct(3, 30, categoryId: 3)]);

        var (products, _) = await _productRepository.GetProducts(null, 0, 0, [1, 3], 1, 10);

        Assert.Equal([1, 3], products.Select(p => p.Id));
    }

    [Fact]
    public async Task GetProducts_CategoryThatDoesNotExist_ReturnsNothing()
    {
        _contextMock.Setup(c => c.Products).ReturnsDbSet([NewProduct(1, 10, categoryId: 1)]);

        var (products, total) = await _productRepository.GetProducts(null, 0, 0, [99], 1, 10);

        Assert.Empty(products);
        Assert.Equal(0, total);
    }

    [Theory]
    [InlineData("מרענן", 1)]
    [InlineData("פירות", 1)]
    [InlineData("לא קיים", 0)]
    [InlineData("", 2)]
    public async Task GetProducts_DescriptionFilter_MatchesSubstring(string description, int expectedCount)
    {
        _contextMock.Setup(c => c.Products).ReturnsDbSet([
            NewProduct(1, 10, description: "יין מרענן ופרחוני"),
            NewProduct(2, 20, description: "טעמי פירות יער")]);

        var (_, total) = await _productRepository.GetProducts(description, 0, 0, [], 1, 10);

        Assert.Equal(expectedCount, total);
    }

    [Fact]
    public async Task GetProducts_AllFiltersCombined_AppliesEveryCondition()
    {
        _contextMock.Setup(c => c.Products).ReturnsDbSet([
            NewProduct(1, 40, categoryId: 1, description: "לבן יבש"),
            NewProduct(2, 60, categoryId: 1, description: "לבן יבש"),
            NewProduct(3, 60, categoryId: 2, description: "לבן יבש"),
            NewProduct(4, 60, categoryId: 1, description: "אדום")]);

        var (products, _) = await _productRepository.GetProducts("לבן", 50, 100, [1], 1, 10);

        Assert.Equal(2, Assert.Single(products).Id);
    }

    // ---------- Paging ----------

    // Products 1..count, priced 10, 20, 30, ... so price order equals id order.
    private static List<Product> ProductsNumbered(int count) =>
        Enumerable.Range(1, count)
            .Select(i => new Product { Id = i, Name = $"Product {i}", Price = i * 10, CategoryId = 1, Description = "יין" })
            .ToList();

    [Fact]
    public async Task GetProducts_FirstPage_ReturnsFirstItemsByPrice()
    {
        _contextMock.Setup(c => c.Products).ReturnsDbSet(ProductsNumbered(20));

        var (products, total) = await _productRepository.GetProducts(null, 0, 0, [], 1, 8);

        Assert.Equal(Enumerable.Range(1, 8), products.Select(p => p.Id));
        Assert.Equal(20, total);
    }

    [Fact]
    public async Task GetProducts_LastPartialPage_ReturnsRemainingItems()
    {
        _contextMock.Setup(c => c.Products).ReturnsDbSet(ProductsNumbered(20));

        var (products, total) = await _productRepository.GetProducts(null, 0, 0, [], 3, 8);

        Assert.Equal([17, 18, 19, 20], products.Select(p => p.Id));
        Assert.Equal(20, total);
    }

    [Fact]
    public async Task GetProducts_PageAfterTheLast_ReturnsEmptyButKeepsTotal()
    {
        _contextMock.Setup(c => c.Products).ReturnsDbSet(ProductsNumbered(5));

        var (products, total) = await _productRepository.GetProducts(null, 0, 0, [], 10, 8);

        Assert.Empty(products);
        Assert.Equal(5, total);
    }

    [Fact]
    public async Task GetProducts_PageSizeLargerThanTable_ReturnsEverything()
    {
        _contextMock.Setup(c => c.Products).ReturnsDbSet(ProductsNumbered(3));

        var (products, _) = await _productRepository.GetProducts(null, 0, 0, [], 1, 100);

        Assert.Equal(3, products.Count);
    }

    [Fact]
    public async Task GetProducts_PageSizeZero_ReturnsNoItemsButKeepsTotal()
    {
        _contextMock.Setup(c => c.Products).ReturnsDbSet(ProductsNumbered(5));

        var (products, total) = await _productRepository.GetProducts(null, 0, 0, [], 1, 0);

        Assert.Empty(products);
        Assert.Equal(5, total);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public async Task GetProducts_PositionBelowOne_BehavesLikeFirstPage(int position)
    {
        _contextMock.Setup(c => c.Products).ReturnsDbSet(ProductsNumbered(10));

        var (products, _) = await _productRepository.GetProducts(null, 0, 0, [], position, 4);

        Assert.Equal([1, 2, 3, 4], products.Select(p => p.Id));
    }

    [Fact]
    public async Task GetProducts_TotalCountsAllMatches_NotJustTheCurrentPage()
    {
        _contextMock.Setup(c => c.Products).ReturnsDbSet(ProductsNumbered(30));

        var (products, total) = await _productRepository.GetProducts(null, 100, 200, [], 1, 5);

        Assert.Equal(5, products.Count);
        Assert.Equal(11, total);
    }
}
