using entiti;
using Moq;
using Moq.EntityFrameworkCore;
using repository;

namespace my_shop.Tests.Repositories.Unit;

[Trait("Category", "Unit")]
public class UserRepositoryTests
{
    // xUnit creates a new instance of this class for every test, so each test gets a fresh, empty mock.
    private readonly Mock<my_shopContext> _contextMock = new();
    private readonly UserRepository _userRepository;

    public UserRepositoryTests()
    {
        _userRepository = new UserRepository(_contextMock.Object);
    }

    [Fact]
    public async Task GetUsersById_UserExists_ReturnsUserFromFind()
    {
        var user = new User { Id = 4, Name = "Dana", Email = "dana@example.com" };
        _contextMock.Setup(c => c.Users).ReturnsDbSet([user]);
        Mock.Get(_contextMock.Object.Users)
            .Setup(s => s.FindAsync(It.Is<object[]>(keys => (int)keys[0] == 4)))
            .ReturnsAsync(user);

        User result = await _userRepository.GetUsersById(4);

        Assert.Same(user, result);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(999)]
    public async Task GetUsersById_IdNotFound_ReturnsNull(int id)
    {
        _contextMock.Setup(c => c.Users).ReturnsDbSet([new User { Id = 1 }]);
        Mock.Get(_contextMock.Object.Users)
            .Setup(s => s.FindAsync(It.IsAny<object[]>()))
            .ReturnsAsync((User?)null);

        User result = await _userRepository.GetUsersById(id);

        Assert.Null(result);
    }

    // LoginUser is not unit-tested here: it compares the password with EF.Functions.Collate,
    // which only SQL Server can run. It is covered by Repositories/Integration/UserRepositoryIntegrationTests.

    [Fact]
    public async Task CreateUser_NewUser_AddsUserToSet()
    {
        _contextMock.Setup(c => c.Users).ReturnsDbSet([]);
        var newUser = new User { Name = "New", Email = "new@example.com", Password = "x" };

        await _userRepository.CreateUser(newUser);

        Mock.Get(_contextMock.Object.Users).Verify(s => s.AddAsync(newUser, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateUser_NewUser_SavesChangesOnce()
    {
        _contextMock.Setup(c => c.Users).ReturnsDbSet([]);

        await _userRepository.CreateUser(new User { Name = "New", Email = "new@example.com", Password = "x" });

        _contextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateUser_NewUser_ReturnsSameInstance()
    {
        _contextMock.Setup(c => c.Users).ReturnsDbSet([]);
        var newUser = new User { Name = "New", Email = "new@example.com", Password = "x" };

        User result = await _userRepository.CreateUser(newUser);

        Assert.Same(newUser, result);
    }

    [Fact]
    public async Task ChangeUser_ExistingUser_MarksUserAsUpdated()
    {
        _contextMock.Setup(c => c.Users).ReturnsDbSet([]);
        var user = new User { Id = 3, Name = "Changed" };

        await _userRepository.ChangeUser(user);

        Mock.Get(_contextMock.Object.Users).Verify(s => s.Update(user), Times.Once);
    }

    [Fact]
    public async Task ChangeUser_ExistingUser_SavesChangesOnce()
    {
        _contextMock.Setup(c => c.Users).ReturnsDbSet([]);

        await _userRepository.ChangeUser(new User { Id = 3, Name = "Changed" });

        _contextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ChangeUser_SaveFails_ExceptionPropagates()
    {
        _contextMock.Setup(c => c.Users).ReturnsDbSet([]);
        _contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("user no longer exists"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _userRepository.ChangeUser(new User { Id = 404 }));
    }
}
