using entiti;
using Microsoft.EntityFrameworkCore;
using repository;

namespace my_shop.Tests.Repositories.Integration;

// There is no OrderItem repository: order items are saved and loaded through OrderRepository.
[Trait("Category", "Integration")]
public class OrderItemRepositoryIntegrationTests : IDisposable
{
    // xUnit runs the constructor and Dispose around every test, so each test gets its own new database.
    private readonly my_shopContext _context;
    private readonly OrderRepository _orderRepository;

    public OrderItemRepositoryIntegrationTests()
    {
        _context = TestDatabase.CreateContext();
        _orderRepository = new OrderRepository(_context);
    }

    public void Dispose() => TestDatabase.Delete(_context);

    private async Task<(User user, Product moscato, Product sauvignon)> SaveUserAndProductsAsync()
    {
        var user = new User { Name = "Dana", Email = "dana@example.com", Password = "Secret!123" };
        var white = new Category { Name = "יין לבן" };
        var moscato = new Product { Name = "מוסקטו", Price = 59, Description = "מתוק", Image = "m.jpg", Category = white };
        var sauvignon = new Product { Name = "סובינייון", Price = 109, Description = "יבש", Image = "s.jpg", Category = white };
        _context.AddRange(user, moscato, sauvignon);
        await _context.SaveChangesAsync();
        return (user, moscato, sauvignon);
    }

    private static Order NewOrder(int userId, params OrderItem[] items) =>
        new() { UserId = userId, Date = new DateOnly(2026, 12, 1), Sum = 0, OrderItems = items };

    [Fact]
    public async Task CreateOrder_WithItems_SavesItemsLinkedToTheNewOrder()
    {
        var (user, moscato, sauvignon) = await SaveUserAndProductsAsync();

        Order created = await _orderRepository.CreateOrder(NewOrder(user.Id,
            new OrderItem { ProductId = moscato.Id, Quantity = 2 },
            new OrderItem { ProductId = sauvignon.Id, Quantity = 1 }));
        _context.ChangeTracker.Clear();

        List<OrderItem> savedItems = await _context.OrderItems.Where(i => i.OrderId == created.Id).ToListAsync();
        Assert.Equal(2, savedItems.Count);
    }

    [Fact]
    public async Task GetOrderById_OrderWithItems_LoadsItemsWithProductAndCategory()
    {
        var (user, moscato, _) = await SaveUserAndProductsAsync();
        Order created = await _orderRepository.CreateOrder(NewOrder(user.Id, new OrderItem { ProductId = moscato.Id, Quantity = 2 }));
        _context.ChangeTracker.Clear();

        Order? order = await _orderRepository.GetOrderById(created.Id);

        OrderItem item = Assert.Single(order!.OrderItems);
        Assert.Equal("מוסקטו", item.Product.Name);
        Assert.Equal("יין לבן", item.Product.Category.Name);
    }

    [Fact]
    public async Task CreateOrder_WithoutItems_IsSavedWithEmptyItemList()
    {
        var (user, _, _) = await SaveUserAndProductsAsync();

        Order created = await _orderRepository.CreateOrder(NewOrder(user.Id));
        _context.ChangeTracker.Clear();

        Order? order = await _orderRepository.GetOrderById(created.Id);
        Assert.Empty(order!.OrderItems);
    }

    [Fact]
    public async Task CreateOrder_ItemWithProductThatDoesNotExist_ForeignKeyRejectsWholeOrder()
    {
        var (user, _, _) = await SaveUserAndProductsAsync();

        await Assert.ThrowsAsync<DbUpdateException>(() =>
            _orderRepository.CreateOrder(NewOrder(user.Id, new OrderItem { ProductId = 9999, Quantity = 1 })));

        _context.ChangeTracker.Clear();
        Assert.Empty(await _context.Orders.ToListAsync());
    }

    [Fact]
    public async Task CreateOrder_SameProductTwice_SavesTwoSeparateItems()
    {
        var (user, moscato, _) = await SaveUserAndProductsAsync();

        Order created = await _orderRepository.CreateOrder(NewOrder(user.Id,
            new OrderItem { ProductId = moscato.Id, Quantity = 1 },
            new OrderItem { ProductId = moscato.Id, Quantity = 3 }));

        Assert.Equal(2, created.OrderItems.Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-2)]
    public async Task CreateOrder_ZeroOrNegativeQuantity_IsNotRejectedByDatabase(int quantity)
    {
        var (user, moscato, _) = await SaveUserAndProductsAsync();

        Order created = await _orderRepository.CreateOrder(NewOrder(user.Id, new OrderItem { ProductId = moscato.Id, Quantity = quantity }));

        Assert.Equal(quantity, Assert.Single(created.OrderItems).Quantity);
    }
}
