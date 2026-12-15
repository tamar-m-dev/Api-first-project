using entiti;
using Moq;
using Moq.EntityFrameworkCore;
using repository;

namespace my_shop.Tests.Repositories.Unit;

[Trait("Category", "Unit")]
public class OrderRepositoryTests
{
    // xUnit creates a new instance of this class for every test, so each test gets a fresh, empty mock.
    private readonly Mock<my_shopContext> _contextMock = new();
    private readonly OrderRepository _orderRepository;

    public OrderRepositoryTests()
    {
        _orderRepository = new OrderRepository(_contextMock.Object);
    }

    [Fact]
    public async Task GetOrderById_OrderExists_ReturnsIt()
    {
        var order = new Order { Id = 11, UserId = 1, Sum = 227 };
        _contextMock.Setup(c => c.Orders).ReturnsDbSet([new Order { Id = 12 }, order]);

        Order result = await _orderRepository.GetOrderById(11);

        Assert.Same(order, result);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1)]
    public async Task GetOrderById_OrderDoesNotExist_ReturnsNull(int id)
    {
        _contextMock.Setup(c => c.Orders).ReturnsDbSet([new Order { Id = 11 }]);

        Order result = await _orderRepository.GetOrderById(id);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetOrderById_EmptyTable_ReturnsNull()
    {
        _contextMock.Setup(c => c.Orders).ReturnsDbSet([]);

        Order result = await _orderRepository.GetOrderById(11);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetOrderById_OrderWithItems_ReturnsItemsWithIt()
    {
        var order = new Order { Id = 11, OrderItems = [new OrderItem { Id = 5, Quantity = 2 }, new OrderItem { Id = 6, Quantity = 1 }] };
        _contextMock.Setup(c => c.Orders).ReturnsDbSet([order]);

        Order result = await _orderRepository.GetOrderById(11);

        Assert.Equal(2, result.OrderItems.Count);
    }

    [Fact]
    public async Task CreateOrder_ValidOrder_AddsOrderToSet()
    {
        _contextMock.Setup(c => c.Orders).ReturnsDbSet([]);
        var newOrder = new Order { UserId = 1, Sum = 0 };

        await _orderRepository.CreateOrder(newOrder);

        Mock.Get(_contextMock.Object.Orders).Verify(s => s.Add(newOrder), Times.Once);
    }

    [Fact]
    public async Task CreateOrder_ValidOrder_SavesChangesOnce()
    {
        _contextMock.Setup(c => c.Orders).ReturnsDbSet([]);

        await _orderRepository.CreateOrder(new Order { UserId = 1, Sum = 0 });

        _contextMock.Verify(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CreateOrder_OrderSaved_ReturnsOrderReReadById()
    {
        var savedOrder = new Order { Id = 20, UserId = 1, Sum = 118 };
        _contextMock.Setup(c => c.Orders).ReturnsDbSet([savedOrder]);

        Order result = await _orderRepository.CreateOrder(new Order { Id = 20, UserId = 1, Sum = 118 });

        Assert.Same(savedOrder, result);
    }

    [Fact]
    public async Task CreateOrder_SavedOrderCannotBeReadBack_ReturnsNull()
    {
        _contextMock.Setup(c => c.Orders).ReturnsDbSet([]);

        Order result = await _orderRepository.CreateOrder(new Order { Id = 30, UserId = 1 });

        Assert.Null(result);
    }

    [Fact]
    public async Task CreateOrder_SaveFails_ExceptionPropagates()
    {
        _contextMock.Setup(c => c.Orders).ReturnsDbSet([]);
        _contextMock.Setup(c => c.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("foreign key: user does not exist"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _orderRepository.CreateOrder(new Order { UserId = 999 }));
    }
}
