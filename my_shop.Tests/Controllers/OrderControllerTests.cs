using AutoMapper;
using Controllers;
using DTOs;
using entiti;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using service;

namespace my_shop.Tests.Controllers;

[Trait("Category", "Unit")]
public class OrderControllerTests
{
    // xUnit creates a new instance of this class for every test, so each test gets fresh mocks.
    private readonly Mock<IOrderService> _orderServiceMock = new();
    private readonly Mock<IMapper> _mapperMock = new();
    private readonly OrderController _orderController;

    public OrderControllerTests()
    {
        _orderController = new OrderController(_orderServiceMock.Object, _mapperMock.Object, NullLogger<OrderController>.Instance);
    }

    private static DtoOrderPresentation PresentationFor(int sum) =>
        new(new DtoUser("Dana", "dana@example.com"), new DateOnly(2026, 12, 1), sum, []);

    // ---------- GET api/Order/{id} ----------

    [Fact]
    public async Task Get_OrderExists_ReturnsOkWithDto()
    {
        var order = new Order { Id = 11, Sum = 227 };
        var dto = PresentationFor(227);
        _orderServiceMock.Setup(s => s.GetOrderById(11)).ReturnsAsync(order);
        _mapperMock.Setup(m => m.Map<Order, DtoOrderPresentation>(order)).Returns(dto);

        ActionResult<DtoOrderPresentation> result = await _orderController.Get(11);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(dto, ok.Value);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1)]
    public async Task Get_OrderDoesNotExist_ReturnsNotFound(int id)
    {
        _orderServiceMock.Setup(s => s.GetOrderById(id)).ReturnsAsync((Order)null!);

        ActionResult<DtoOrderPresentation> result = await _orderController.Get(id);

        Assert.IsType<NotFoundResult>(result.Result);
    }

    // ---------- POST api/Order ----------

    [Fact]
    public async Task Post_OrderCreated_ReturnsCreatedAtGetWithNewId()
    {
        var input = new DtoOrderForCreate(1, new DateOnly(2026, 12, 1), 227, [new DtoOrderItemForOrder(2, 2)]);
        var mapped = new Order { UserId = 1, Sum = 227 };
        var created = new Order { Id = 11, UserId = 1, Sum = 227 };
        var dto = PresentationFor(227);
        _mapperMock.Setup(m => m.Map<DtoOrderForCreate, Order>(input)).Returns(mapped);
        _orderServiceMock.Setup(s => s.CreateOrder(mapped)).ReturnsAsync(created);
        _mapperMock.Setup(m => m.Map<Order, DtoOrderPresentation>(created)).Returns(dto);

        ActionResult<DtoOrderPresentation> result = await _orderController.Post(input);

        var createdAt = Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal(nameof(OrderController.Get), createdAt.ActionName);
        Assert.Equal(11, createdAt.RouteValues!["id"]);
        Assert.Same(dto, createdAt.Value);
    }

    [Fact]
    public async Task Post_ServiceReturnsNull_ReturnsBadRequestWithoutMappingResult()
    {
        _mapperMock.Setup(m => m.Map<DtoOrderForCreate, Order>(It.IsAny<DtoOrderForCreate>())).Returns(new Order());
        _orderServiceMock.Setup(s => s.CreateOrder(It.IsAny<Order>())).ReturnsAsync((Order)null!);

        ActionResult<DtoOrderPresentation> result = await _orderController.Post(new DtoOrderForCreate(1, new DateOnly(2026, 12, 1), 0, []));

        Assert.IsType<BadRequestObjectResult>(result.Result);
        _mapperMock.Verify(m => m.Map<Order, DtoOrderPresentation>(It.IsAny<Order>()), Times.Never);
    }

    [Fact]
    public async Task Post_OrderWithoutItems_IsStillSentToService()
    {
        var emptyInput = new DtoOrderForCreate(1, new DateOnly(2026, 12, 1), 0, []);
        var mapped = new Order { UserId = 1, Sum = 0 };
        _mapperMock.Setup(m => m.Map<DtoOrderForCreate, Order>(emptyInput)).Returns(mapped);
        _orderServiceMock.Setup(s => s.CreateOrder(mapped)).ReturnsAsync(new Order { Id = 12 });

        await _orderController.Post(emptyInput);

        _orderServiceMock.Verify(s => s.CreateOrder(mapped), Times.Once);
    }

    [Fact]
    public async Task Post_ServiceThrows_ExceptionIsNotSwallowed()
    {
        _mapperMock.Setup(m => m.Map<DtoOrderForCreate, Order>(It.IsAny<DtoOrderForCreate>())).Returns(new Order { UserId = 999 });
        _orderServiceMock.Setup(s => s.CreateOrder(It.IsAny<Order>())).ThrowsAsync(new InvalidOperationException("user does not exist"));

        await Assert.ThrowsAsync<InvalidOperationException>(() => _orderController.Post(new DtoOrderForCreate(999, new DateOnly(2026, 12, 1), 10, [])));
    }
}
