using entiti;
using Moq;
using Moq.EntityFrameworkCore;
using repository;

namespace my_shop.Tests.Repositories.Unit;

[Trait("Category", "Unit")]
public class CategoryRepositoryTests
{
    // xUnit creates a new instance of this class for every test, so each test gets a fresh, empty mock.
    private readonly Mock<my_shopContext> _contextMock = new();
    private readonly CategoryRepositpry _categoryRepository;

    public CategoryRepositoryTests()
    {
        _categoryRepository = new CategoryRepositpry(_contextMock.Object);
    }

    [Fact]
    public async Task GetCategories_EmptyTable_ReturnsEmptyListNotNull()
    {
        _contextMock.Setup(c => c.Categories).ReturnsDbSet([]);

        List<Category> categories = await _categoryRepository.GetCategories();

        Assert.NotNull(categories);
        Assert.Empty(categories);
    }

    [Fact]
    public async Task GetCategories_SingleCategory_ReturnsIt()
    {
        var category = new Category { Id = 1, Name = "יין לבן" };
        _contextMock.Setup(c => c.Categories).ReturnsDbSet([category]);

        List<Category> categories = await _categoryRepository.GetCategories();

        Assert.Same(category, Assert.Single(categories));
    }

    [Fact]
    public async Task GetCategories_ManyCategories_ReturnsAllOfThem()
    {
        var all = Enumerable.Range(1, 50).Select(i => new Category { Id = i, Name = $"Category {i}" }).ToList();
        _contextMock.Setup(c => c.Categories).ReturnsDbSet(all);

        List<Category> categories = await _categoryRepository.GetCategories();

        Assert.Equal(50, categories.Count);
    }

    [Fact]
    public async Task GetCategories_HebrewAndEmptyNames_ReturnedUnchanged()
    {
        _contextMock.Setup(c => c.Categories).ReturnsDbSet([new Category { Id = 1, Name = "יין רוזה" }, new Category { Id = 2, Name = "" }]);

        List<Category> categories = await _categoryRepository.GetCategories();

        Assert.Equal(["יין רוזה", ""], categories.Select(c => c.Name));
    }

    [Fact]
    public async Task GetCategories_CalledTwice_ReturnsANewListEachTime()
    {
        _contextMock.Setup(c => c.Categories).ReturnsDbSet([new Category { Id = 1, Name = "יין לבן" }]);

        List<Category> first = await _categoryRepository.GetCategories();
        List<Category> second = await _categoryRepository.GetCategories();

        Assert.NotSame(first, second);
        Assert.Equal(first.Select(c => c.Id), second.Select(c => c.Id));
    }

    [Fact]
    public async Task GetCategories_ContextFails_ExceptionPropagates()
    {
        _contextMock.Setup(c => c.Categories).Throws(new InvalidOperationException("database unavailable"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _categoryRepository.GetCategories());
    }
}
