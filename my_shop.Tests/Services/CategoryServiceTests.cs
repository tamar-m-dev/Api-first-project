using entiti;
using Moq;
using repository;
using service;

namespace my_shop.Tests.Services;

[Trait("Category", "Unit")]
public class CategoryServiceTests
{
    private readonly Mock<ICategoryRepositpry> _categoryRepositoryMock = new();
    private readonly CategoryService _categoryService;

    public CategoryServiceTests()
    {
        _categoryService = new CategoryService(_categoryRepositoryMock.Object);
    }

    [Fact]
    public async Task GetCategories_NoCategories_ReturnsEmptyList()
    {
        _categoryRepositoryMock.Setup(r => r.GetCategories()).ReturnsAsync([]);

        List<Category> categories = await _categoryService.GetCategories();

        Assert.NotNull(categories);
        Assert.Empty(categories);
    }

    [Fact]
    public async Task GetCategories_RepositoryHasCategories_ReturnsSameList()
    {
        List<Category> fromRepository = [new() { Id = 1, Name = "יין לבן" }, new() { Id = 2, Name = "יין רוזה" }];
        _categoryRepositoryMock.Setup(r => r.GetCategories()).ReturnsAsync(fromRepository);

        List<Category> categories = await _categoryService.GetCategories();

        Assert.Same(fromRepository, categories);
    }

    [Fact]
    public async Task GetCategories_CategoryWithEmptyName_IsReturnedAsIs()
    {
        _categoryRepositoryMock.Setup(r => r.GetCategories()).ReturnsAsync([new() { Id = 1, Name = "" }]);

        List<Category> categories = await _categoryService.GetCategories();

        Assert.Equal(string.Empty, Assert.Single(categories).Name);
    }

    [Fact]
    public async Task GetCategories_RepositoryReturnsNull_ReturnsNull()
    {
        _categoryRepositoryMock.Setup(r => r.GetCategories()).ReturnsAsync((List<Category>)null!);

        List<Category> categories = await _categoryService.GetCategories();

        Assert.Null(categories);
    }

    [Fact]
    public async Task GetCategories_CalledTwice_QueriesRepositoryEachTime()
    {
        _categoryRepositoryMock.Setup(r => r.GetCategories()).ReturnsAsync([]);

        await _categoryService.GetCategories();
        await _categoryService.GetCategories();

        _categoryRepositoryMock.Verify(r => r.GetCategories(), Times.Exactly(2));
    }

    [Fact]
    public async Task GetCategories_RepositoryThrows_ExceptionPropagates()
    {
        _categoryRepositoryMock.Setup(r => r.GetCategories()).ThrowsAsync(new TimeoutException());

        await Assert.ThrowsAsync<TimeoutException>(() => _categoryService.GetCategories());
    }
}
