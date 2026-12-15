using entiti;
using Moq;
using repository;
using service;

namespace my_shop.Tests.Services;

[Trait("Category", "Unit")]
public class OrderServiceTests
{
    private readonly Mock<IOrderRepository> _orderRepositoryMock = new();
    private readonly OrderService _orderService;

    public OrderServiceTests()
    {
        _orderService = new OrderService(_orderRepositoryMock.Object);
    }

    [Fact]
    public async Task GetOrderById_OrderDoesNotExist_ReturnsNull()
    {
        _orderRepositoryMock.Setup(r => r.GetOrderById(1)).ReturnsAsync((Order)null!);

        Order order = await _orderService.GetOrderById(1);

        Assert.Null(order);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public async Task GetOrderById_InvalidId_PassedToRepositoryUnchanged(int id)
    {
        await _orderService.GetOrderById(id);

        _orderRepositoryMock.Verify(r => r.GetOrderById(id), Times.Once);
    }

    [Fact]
    public async Task CreateOrder_ValidOrder_ReturnsOrderWithIdFromRepository()
    {
        var newOrder = new Order { UserId = 1, Sum = 227 };
        var savedOrder = new Order { Id = 11, UserId = 1, Sum = 227 };
        _orderRepositoryMock.Setup(r => r.CreateOrder(newOrder)).ReturnsAsync(savedOrder);

        Order result = await _orderService.CreateOrder(newOrder);

        Assert.Equal(11, result.Id);
    }

    [Fact]
    public async Task CreateOrder_OrderWithoutItems_PassedToRepositoryUnchanged()
    {
        var emptyOrder = new Order { UserId = 1, Sum = 0 };

        await _orderService.CreateOrder(emptyOrder);

        _orderRepositoryMock.Verify(r => r.CreateOrder(It.Is<Order>(o => o.OrderItems.Count == 0 && o.Sum == 0)), Times.Once);
    }

    [Fact]
    public async Task CreateOrder_SumDoesNotMatchItems_IsNotValidatedByService()
    {
        var order = new Order
        {
            UserId = 1,
            Sum = 1,
            OrderItems = [new OrderItem { ProductId = 2, Quantity = 2, Product = new Product { Price = 59 } }]
        };

        await _orderService.CreateOrder(order);

        _orderRepositoryMock.Verify(r => r.CreateOrder(It.Is<Order>(o => o.Sum == 1)), Times.Once);
    }

    [Fact]
    public async Task CreateOrder_RepositoryThrows_ExceptionPropagates()
    {
        _orderRepositoryMock.Setup(r => r.CreateOrder(It.IsAny<Order>()))
            .ThrowsAsync(new InvalidOperationException("user does not exist"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _orderService.CreateOrder(new Order { UserId = 999 }));
    }
}
