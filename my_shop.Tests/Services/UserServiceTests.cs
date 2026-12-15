using entiti;
using Moq;
using repository;
using service;

namespace my_shop.Tests.Services;

[Trait("Category", "Unit")]
public class UserServiceTests
{
    private readonly Mock<IUserRepository> _userRepositoryMock = new();
    private readonly UserService _userService;

    public UserServiceTests()
    {
        _userService = new UserService(_userRepositoryMock.Object);
    }

    [Fact]
    public async Task GetUsersById_UserDoesNotExist_ReturnsNull()
    {
        _userRepositoryMock.Setup(r => r.GetUsersById(999)).ReturnsAsync((User)null!);

        User user = await _userService.GetUsersById(999);

        Assert.Null(user);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(int.MaxValue)]
    public async Task GetUsersById_BoundaryIds_PassedToRepositoryUnchanged(int id)
    {
        await _userService.GetUsersById(id);

        _userRepositoryMock.Verify(r => r.GetUsersById(id), Times.Once);
    }

    [Fact]
    public async Task CreateUser_ValidUser_ReturnsUserCreatedByRepository()
    {
        var newUser = new User { Name = "Test", Email = "test@example.com", Password = "x" };
        var savedUser = new User { Id = 7, Name = "Test", Email = "test@example.com", Password = "x" };
        _userRepositoryMock.Setup(r => r.CreateUser(newUser)).ReturnsAsync(savedUser);

        User result = await _userService.CreateUser(newUser);

        Assert.Same(savedUser, result);
    }

    [Fact]
    public async Task LoginUser_WrongCredentials_ReturnsNull()
    {
        var loginAttempt = new User { Email = "nobody@example.com", Password = "wrong" };
        _userRepositoryMock.Setup(r => r.LoginUser(loginAttempt)).ReturnsAsync((User)null!);

        User result = await _userService.LoginUser(loginAttempt);

        Assert.Null(result);
    }

    [Fact]
    public async Task ChangeUser_ValidUser_CallsRepositoryOnce()
    {
        var user = new User { Id = 3, Name = "Updated" };

        await _userService.ChangeUser(user);

        _userRepositoryMock.Verify(r => r.ChangeUser(user), Times.Once);
    }

    [Fact]
    public async Task CreateUser_RepositoryThrows_ExceptionPropagates()
    {
        _userRepositoryMock.Setup(r => r.CreateUser(It.IsAny<User>()))
            .ThrowsAsync(new InvalidOperationException("duplicate email"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _userService.CreateUser(new User()));
    }
}
