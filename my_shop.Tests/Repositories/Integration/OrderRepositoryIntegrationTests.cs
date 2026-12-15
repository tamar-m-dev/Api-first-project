using entiti;
using Microsoft.EntityFrameworkCore;
using repository;

namespace my_shop.Tests.Repositories.Integration;

[Trait("Category", "Integration")]
public class OrderRepositoryIntegrationTests : IDisposable
{
    // xUnit runs the constructor and Dispose around every test, so each test gets its own new database.
    private readonly my_shopContext _context;
    private readonly OrderRepository _orderRepository;

    public OrderRepositoryIntegrationTests()
    {
        _context = TestDatabase.CreateContext();
        _orderRepository = new OrderRepository(_context);
    }

    public void Dispose() => TestDatabase.Delete(_context);

    private async Task<User> SaveUserAsync()
    {
        var user = new User { Name = "Dana", Email = "dana@example.com", Password = "Secret!123" };
        _context.Users.Add(user);
        await _context.SaveChangesAsync();
        return user;
    }

    [Fact]
    public async Task CreateOrder_ValidOrder_DatabaseGeneratesId()
    {
        User user = await SaveUserAsync();

        Order created = await _orderRepository.CreateOrder(new Order { UserId = user.Id, Date = new DateOnly(2026, 12, 1), Sum = 227 });

        Assert.True(created.Id > 0);
    }

    [Fact]
    public async Task CreateOrder_ValidOrder_ReturnsSavedSum()
    {
        User user = await SaveUserAsync();

        Order created = await _orderRepository.CreateOrder(new Order { UserId = user.Id, Date = new DateOnly(2026, 12, 1), Sum = 227 });

        Assert.Equal(227m, created.Sum);
    }

    [Fact]
    public async Task CreateOrder_ValidOrder_ReturnedOrderIncludesItsUser()
    {
        User user = await SaveUserAsync();

        Order created = await _orderRepository.CreateOrder(new Order { UserId = user.Id, Date = new DateOnly(2026, 12, 1), Sum = 0 });

        Assert.NotNull(created.User);
        Assert.Equal("dana@example.com", created.User.Email);
    }

    [Fact]
    public async Task CreateOrder_UserDoesNotExist_ForeignKeyRejectsIt()
    {
        await Assert.ThrowsAsync<DbUpdateException>(() =>
            _orderRepository.CreateOrder(new Order { UserId = 9999, Date = new DateOnly(2026, 12, 1), Sum = 10 }));
    }

    [Fact]
    public async Task GetOrderById_OrderExists_ReturnsItWithUser()
    {
        User user = await SaveUserAsync();
        var order = new Order { UserId = user.Id, Date = new DateOnly(2026, 12, 1), Sum = 118 };
        _context.Orders.Add(order);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        Order? fromDatabase = await _orderRepository.GetOrderById(order.Id);

        Assert.NotNull(fromDatabase);
        Assert.Equal(new DateOnly(2026, 12, 1), fromDatabase.Date);
        Assert.Equal("Dana", fromDatabase.User.Name);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(12345)]
    public async Task GetOrderById_OrderDoesNotExist_ReturnsNull(int id)
    {
        Order? order = await _orderRepository.GetOrderById(id);

        Assert.Null(order);
    }

    [Fact]
    public async Task GetOrderById_OrderExists_ResultIsNotTracked()
    {
        User user = await SaveUserAsync();
        var order = new Order { UserId = user.Id, Date = new DateOnly(2026, 12, 1), Sum = 50 };
        _context.Orders.Add(order);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        await _orderRepository.GetOrderById(order.Id);

        Assert.Empty(_context.ChangeTracker.Entries<Order>());
    }

    [Fact]
    public async Task CreateOrder_DecimalSum_KeepsTwoDecimalPlaces()
    {
        User user = await SaveUserAsync();

        Order created = await _orderRepository.CreateOrder(new Order { UserId = user.Id, Date = new DateOnly(2026, 12, 1), Sum = 118.50m });

        Assert.Equal(118.50m, created.Sum);
    }
}
