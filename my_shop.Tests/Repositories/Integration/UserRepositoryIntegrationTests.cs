using entiti;
using Microsoft.EntityFrameworkCore;
using repository;

namespace my_shop.Tests.Repositories.Integration;

[Trait("Category", "Integration")]
public class UserRepositoryIntegrationTests : IDisposable
{
    // xUnit runs the constructor and Dispose around every test, so each test gets its own new database.
    private readonly my_shopContext _context;
    private readonly UserRepository _userRepository;

    public UserRepositoryIntegrationTests()
    {
        _context = TestDatabase.CreateContext();
        _userRepository = new UserRepository(_context);
    }

    public void Dispose() => TestDatabase.Delete(_context);

    private async Task<User> SaveUserAsync(string email = "dana@example.com", string password = "Secret!123")
    {
        var user = new User { Name = "Dana", Email = email, Password = password };
        _context.Users.Add(user);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        return user;
    }

    [Fact]
    public async Task CreateUser_ValidUser_DatabaseGeneratesId()
    {
        User created = await _userRepository.CreateUser(new User { Name = "Dana", Email = "dana@example.com", Password = "Secret!123" });

        Assert.True(created.Id > 0);
    }

    [Fact]
    public async Task CreateUser_ValidUser_CanBeReadBackById()
    {
        User created = await _userRepository.CreateUser(new User { Name = "Dana", Email = "dana@example.com", Password = "Secret!123" });
        _context.ChangeTracker.Clear();

        User? fromDatabase = await _userRepository.GetUsersById(created.Id);

        Assert.Equal("dana@example.com", fromDatabase?.Email);
    }

    [Fact]
    public async Task CreateUser_TwoUsers_GetDifferentIds()
    {
        User first = await _userRepository.CreateUser(new User { Name = "A", Email = "a@example.com", Password = "x" });
        User second = await _userRepository.CreateUser(new User { Name = "B", Email = "b@example.com", Password = "x" });

        Assert.NotEqual(first.Id, second.Id);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(999)]
    public async Task GetUsersById_IdNotInDatabase_ReturnsNull(int id)
    {
        await SaveUserAsync();

        User? user = await _userRepository.GetUsersById(id);

        Assert.Null(user);
    }

    [Fact]
    public async Task LoginUser_CorrectCredentials_ReturnsUser()
    {
        User saved = await SaveUserAsync();

        User? user = await _userRepository.LoginUser(new User { Email = "dana@example.com", Password = "Secret!123" });

        Assert.NotNull(user);
        Assert.Equal(saved.Id, user.Id);
    }

    [Fact]
    public async Task LoginUser_EmailInDifferentCase_StillLogsIn()
    {
        await SaveUserAsync(email: "dana@example.com");

        User? user = await _userRepository.LoginUser(new User { Email = "DANA@Example.com", Password = "Secret!123" });

        Assert.NotNull(user);
    }

    [Fact]
    public async Task LoginUser_PasswordInDifferentCase_IsRejected()
    {
        await SaveUserAsync(password: "Secret!123");

        User? user = await _userRepository.LoginUser(new User { Email = "dana@example.com", Password = "SECRET!123" });

        Assert.Null(user);
    }

    [Fact]
    public async Task LoginUser_WrongPassword_ReturnsNull()
    {
        await SaveUserAsync();

        User? user = await _userRepository.LoginUser(new User { Email = "dana@example.com", Password = "wrong" });

        Assert.Null(user);
    }

    [Fact]
    public async Task ChangeUser_ExistingUser_IsUpdatedInDatabase()
    {
        User saved = await SaveUserAsync();

        await _userRepository.ChangeUser(new User { Id = saved.Id, Name = "Dana Levi", Email = "dana@example.com", Password = "New!Pass456" });
        _context.ChangeTracker.Clear();

        User? fromDatabase = await _context.Users.FindAsync(saved.Id);
        Assert.Equal("Dana Levi", fromDatabase!.Name);
        Assert.Equal("New!Pass456", fromDatabase.Password);
    }

    [Fact]
    public async Task ChangeUser_UserDoesNotExist_ThrowsConcurrencyException()
    {
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() =>
            _userRepository.ChangeUser(new User { Id = 12345, Name = "Ghost", Email = "ghost@example.com", Password = "x" }));
    }
}
