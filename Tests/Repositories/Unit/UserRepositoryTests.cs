using entiti;
using Moq;
using Moq.EntityFrameworkCore;
using repository;

namespace Tests.Repositories.Unit;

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

    [Fact]
    public async Task LoginUser_CorrectEmailAndPassword_ReturnsMatchingUser()
    {
        var stored = new User { Id = 2, Email = "a@example.com", Password = "Secret!123" };
        _contextMock.Setup(c => c.Users).ReturnsDbSet([new User { Id = 1, Email = "b@example.com", Password = "x" }, stored]);

        User result = await _userRepository.LoginUser(new User { Email = "a@example.com", Password = "Secret!123" });

        Assert.Same(stored, result);
    }

    [Theory]
    [InlineData("a@example.com", "wrong")]
    [InlineData("other@example.com", "Secret!123")]
    [InlineData("", "")]
    public async Task LoginUser_WrongEmailOrPassword_ReturnsNull(string email, string password)
    {
        _contextMock.Setup(c => c.Users).ReturnsDbSet([new User { Id = 2, Email = "a@example.com", Password = "Secret!123" }]);

        User result = await _userRepository.LoginUser(new User { Email = email, Password = password });

        Assert.Null(result);
    }

    [Fact]
    public async Task LoginUser_NoUsersInDatabase_ReturnsNull()
    {
        _contextMock.Setup(c => c.Users).ReturnsDbSet([]);

        User result = await _userRepository.LoginUser(new User { Email = "a@example.com", Password = "x" });

        Assert.Null(result);
    }

    [Fact]
    public async Task CreateUser_AddsUserSavesOnceAndReturnsSameInstance()
    {
        _contextMock.Setup(c => c.Users).ReturnsDbSet([]);
        var newUser = new User { Name = "New", Email = "new@example.com", Password = "x" };

        User result = await _userRepository.CreateUser(newUser);

        Mock.Get(_contextMock.Object.Users).Verify(s => s.AddAsync(newUser, It.IsAny<CancellationToken>()), Times.Once);
        _contextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
        Assert.Same(newUser, result);
    }

    [Fact]
    public async Task ChangeUser_UpdatesUserAndSavesOnce()
    {
        _contextMock.Setup(c => c.Users).ReturnsDbSet([]);
        var user = new User { Id = 3, Name = "Changed" };

        await _userRepository.ChangeUser(user);

        Mock.Get(_contextMock.Object.Users).Verify(s => s.Update(user), Times.Once);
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
