using entiti;
using Moq;
using repository;
using service;

namespace my_shop.Tests.Services;

[Trait("Category", "Unit")]
public class ProductServiceTests
{
    private readonly Mock<IProductRepository> _productRepositoryMock = new();
    private readonly ProductService _productService;

    public ProductServiceTests()
    {
        _productService = new ProductService(_productRepositoryMock.Object);
        _productRepositoryMock
            .Setup(r => r.GetProducts(It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int[]>(), It.IsAny<int>(), It.IsAny<int>()))
            .ReturnsAsync((new List<Product>(), 0));
    }

    [Fact]
    public async Task GetProducts_NoMatches_ReturnsEmptyListAndZeroTotal()
    {
        var (products, total) = await _productService.GetProducts(null, 0, 0, [], 1, 8);

        Assert.Empty(products);
        Assert.Equal(0, total);
    }

    [Fact]
    public async Task GetProducts_NullDescriptionAndNoCategories_PassedToRepositoryUnchanged()
    {
        int[] noCategories = [];

        await _productService.GetProducts(null, 0, 0, noCategories, 1, 8);

        _productRepositoryMock.Verify(r => r.GetProducts(null, 0, 0, noCategories, 1, 8), Times.Once);
    }

    [Fact]
    public async Task GetProducts_MinPriceGreaterThanMaxPrice_PassedToRepositoryUnchanged()
    {
        await _productService.GetProducts(null, 100, 10, [], 1, 8);

        _productRepositoryMock.Verify(r => r.GetProducts(null, 100, 10, It.IsAny<int[]>(), 1, 8), Times.Once);
    }

    [Theory]
    [InlineData(0, 8)]
    [InlineData(-1, 8)]
    [InlineData(1, 0)]
    [InlineData(1, -5)]
    public async Task GetProducts_InvalidPaging_IsNotValidatedByService(int position, int pageSize)
    {
        await _productService.GetProducts(null, 0, 0, [], position, pageSize);

        _productRepositoryMock.Verify(r => r.GetProducts(null, 0, 0, It.IsAny<int[]>(), position, pageSize), Times.Once);
    }

    [Fact]
    public async Task GetProducts_ReturnsTotalFromRepository_NotPageCount()
    {
        var onePage = new List<Product> { new() { Id = 1 }, new() { Id = 2 } };
        _productRepositoryMock
            .Setup(r => r.GetProducts(It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int[]>(), 1, 2))
            .ReturnsAsync((onePage, 25));

        var (products, total) = await _productService.GetProducts(null, 0, 0, [], 1, 2);

        Assert.Equal(2, products.Count);
        Assert.Equal(25, total);
    }

    [Fact]
    public async Task GetProducts_RepositoryThrows_ExceptionPropagates()
    {
        _productRepositoryMock
            .Setup(r => r.GetProducts(It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int[]>(), It.IsAny<int>(), It.IsAny<int>()))
            .ThrowsAsync(new TimeoutException());

        await Assert.ThrowsAsync<TimeoutException>(() => _productService.GetProducts(null, 0, 0, [], 1, 8));
    }
}
