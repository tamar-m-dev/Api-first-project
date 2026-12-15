using AutoMapper;
using Controllers;
using DTOs;
using entiti;
using Microsoft.AspNetCore.Mvc;
using Moq;
using service;

namespace my_shop.Tests.Controllers;

[Trait("Category", "Unit")]
public class ProductsControllerTests
{
    // xUnit creates a new instance of this class for every test, so each test gets fresh mocks.
    private readonly Mock<IProductService> _productServiceMock = new();
    private readonly Mock<IMapper> _mapperMock = new();
    private readonly ProductsController _productsController;

    public ProductsControllerTests()
    {
        _productsController = new ProductsController(_productServiceMock.Object, _mapperMock.Object);
    }

    private void SetupService(List<Product> products, int total) =>
        _productServiceMock
            .Setup(s => s.GetProducts(It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int[]>(), It.IsAny<int>(), It.IsAny<int>()))
            .ReturnsAsync((products, total));

    private void SetupMapping(List<DtoProductPresentation>? dtos) =>
        _mapperMock.Setup(m => m.Map<List<Product>, List<DtoProductPresentation>>(It.IsAny<List<Product>>())).Returns(dtos!);

    [Fact]
    public async Task Get_ProductsFound_ReturnsOkWithMappedList()
    {
        var dtos = new List<DtoProductPresentation> { new("הר חרמון מוסקטו", 37, "יין", "a.jpg", new DtoCategoryPresentation("יין לבן")) };
        SetupService([new Product { Id = 1 }], 1);
        SetupMapping(dtos);

        ActionResult<List<DtoProductPresentation>> result = await _productsController.Get(null, 0, 0, [], 1, 8);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(dtos, ok.Value);
    }

    [Fact]
    public async Task Get_NoProductsMatch_ReturnsOkWithEmptyList()
    {
        SetupService([], 0);
        SetupMapping([]);

        ActionResult<List<DtoProductPresentation>> result = await _productsController.Get("לא קיים", 0, 0, [], 1, 8);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Empty(Assert.IsType<List<DtoProductPresentation>>(ok.Value));
    }

    [Fact]
    public async Task Get_MappingReturnsNull_ReturnsNotFound()
    {
        SetupService([], 0);
        SetupMapping(null);

        ActionResult<List<DtoProductPresentation>> result = await _productsController.Get(null, 0, 0, [], 1, 8);

        Assert.IsType<NotFoundResult>(result.Result);
    }

    [Fact]
    public async Task Get_AllQueryParameters_PassedToServiceUnchanged()
    {
        int[] categoryIds = [1, 3];
        SetupService([], 0);
        SetupMapping([]);

        await _productsController.Get("לבן", 50, 100, categoryIds, 2, 4);

        _productServiceMock.Verify(s => s.GetProducts("לבן", 50, 100, categoryIds, 2, 4), Times.Once);
    }

    [Theory]
    [InlineData(0, 8)]
    [InlineData(-1, 8)]
    [InlineData(1, 0)]
    [InlineData(1, -1)]
    public async Task Get_InvalidPaging_IsNotRejectedByController(int position, int pageSize)
    {
        SetupService([], 0);
        SetupMapping([]);

        ActionResult<List<DtoProductPresentation>> result = await _productsController.Get(null, 0, 0, [], position, pageSize);

        Assert.IsType<OkObjectResult>(result.Result);
    }

    [Fact]
    public async Task Get_MinPriceAboveMaxPrice_IsNotRejectedByController()
    {
        SetupService([], 0);
        SetupMapping([]);

        ActionResult<List<DtoProductPresentation>> result = await _productsController.Get(null, 100, 10, [], 1, 8);

        Assert.IsType<OkObjectResult>(result.Result);
        _productServiceMock.Verify(s => s.GetProducts(null, 100, 10, It.IsAny<int[]>(), 1, 8), Times.Once);
    }

    [Fact]
    public async Task Get_ServiceThrows_ExceptionIsNotSwallowed()
    {
        _productServiceMock
            .Setup(s => s.GetProducts(It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<int>(), It.IsAny<int[]>(), It.IsAny<int>(), It.IsAny<int>()))
            .ThrowsAsync(new TimeoutException());

        await Assert.ThrowsAsync<TimeoutException>(() => _productsController.Get(null, 0, 0, [], 1, 8));
    }
}
