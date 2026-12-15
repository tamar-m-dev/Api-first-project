using api.Controllers;
using AutoMapper;
using DTOs;
using entiti;
using Microsoft.AspNetCore.Mvc;
using Moq;
using service;

namespace my_shop.Tests.Controllers;

[Trait("Category", "Unit")]
public class CategoryControllerTests
{
    // xUnit creates a new instance of this class for every test, so each test gets fresh mocks.
    private readonly Mock<ICategoryService> _categoryServiceMock = new();
    private readonly Mock<IMapper> _mapperMock = new();
    private readonly CategoryController _categoryController;

    public CategoryControllerTests()
    {
        _categoryController = new CategoryController(_categoryServiceMock.Object, _mapperMock.Object);
    }

    private void SetupMapping(List<DtoCategoryPresentation>? dtos) =>
        _mapperMock.Setup(m => m.Map<List<Category>, List<DtoCategoryPresentation>>(It.IsAny<List<Category>>())).Returns(dtos!);

    [Fact]
    public async Task Get_CategoriesExist_ReturnsOkWithMappedList()
    {
        var categories = new List<Category> { new() { Id = 1, Name = "יין לבן" }, new() { Id = 2, Name = "יין רוזה" } };
        var dtos = new List<DtoCategoryPresentation> { new("יין לבן"), new("יין רוזה") };
        _categoryServiceMock.Setup(s => s.GetCategories()).ReturnsAsync(categories);
        _mapperMock.Setup(m => m.Map<List<Category>, List<DtoCategoryPresentation>>(categories)).Returns(dtos);

        ActionResult<IEnumerable<DtoCategoryPresentation>> result = await _categoryController.Get();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(dtos, ok.Value);
    }

    [Fact]
    public async Task Get_NoCategories_ReturnsOkWithEmptyListNotNotFound()
    {
        _categoryServiceMock.Setup(s => s.GetCategories()).ReturnsAsync([]);
        SetupMapping([]);

        ActionResult<IEnumerable<DtoCategoryPresentation>> result = await _categoryController.Get();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Empty(Assert.IsType<List<DtoCategoryPresentation>>(ok.Value));
    }

    [Fact]
    public async Task Get_MappingReturnsNull_ReturnsNotFound()
    {
        _categoryServiceMock.Setup(s => s.GetCategories()).ReturnsAsync((List<Category>)null!);
        SetupMapping(null);

        ActionResult<IEnumerable<DtoCategoryPresentation>> result = await _categoryController.Get();

        Assert.IsType<NotFoundResult>(result.Result);
    }

    [Fact]
    public async Task Get_CategoryWithEmptyName_IsReturnedAsIs()
    {
        _categoryServiceMock.Setup(s => s.GetCategories()).ReturnsAsync([new Category { Id = 1, Name = "" }]);
        SetupMapping([new DtoCategoryPresentation("")]);

        ActionResult<IEnumerable<DtoCategoryPresentation>> result = await _categoryController.Get();

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(string.Empty, Assert.Single(Assert.IsType<List<DtoCategoryPresentation>>(ok.Value)).Name);
    }

    [Fact]
    public async Task Get_AnyRequest_CallsServiceOnce()
    {
        _categoryServiceMock.Setup(s => s.GetCategories()).ReturnsAsync([]);
        SetupMapping([]);

        await _categoryController.Get();

        _categoryServiceMock.Verify(s => s.GetCategories(), Times.Once);
    }

    [Fact]
    public async Task Get_AnyRequest_CallsMapperOnce()
    {
        _categoryServiceMock.Setup(s => s.GetCategories()).ReturnsAsync([]);
        SetupMapping([]);

        await _categoryController.Get();

        _mapperMock.Verify(m => m.Map<List<Category>, List<DtoCategoryPresentation>>(It.IsAny<List<Category>>()), Times.Once);
    }

    [Fact]
    public async Task Get_ServiceThrows_ExceptionIsNotSwallowed()
    {
        _categoryServiceMock.Setup(s => s.GetCategories()).ThrowsAsync(new TimeoutException());

        await Assert.ThrowsAsync<TimeoutException>(() => _categoryController.Get());
    }
}
