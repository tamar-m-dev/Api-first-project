using AutoMapper;
using DTOs;
using entiti;
using Microsoft.AspNetCore.Mvc;
using service;

namespace Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class OrderController : ControllerBase
    {
        IOrderService orderService;
        IMapper mapper;
        private readonly ILogger<OrderController> _logger;

        public OrderController(IOrderService orderService, IMapper mapper, ILogger<OrderController> logger)
        {
            this.orderService = orderService;
            this.mapper = mapper;
            _logger = logger;
        }
        // GET api/<OrderController>/5
        [HttpGet("{id}")]
        public async Task<ActionResult<DtoOrderPresentation>> Get(int id)
        {
            Order order = await orderService.GetOrderById(id);
            DtoOrderPresentation dtoOrder = mapper.Map<Order, DtoOrderPresentation>(order);
            if (dtoOrder != null)
            {
                return Ok(dtoOrder);
            }
            _logger.LogInformation("Order {OrderId} was not found", id);
            return NotFound();
        }
        // POST api/<OrderController>
        [HttpPost]
        public async Task<ActionResult<DtoOrderPresentation>> Post([FromBody] DtoOrderForCreate dtoOrder)
        {
            Order order = mapper.Map<DtoOrderForCreate, Order>(dtoOrder);
            Order createOrder = await orderService.CreateOrder(order);
            if (createOrder == null)
            {
                _logger.LogWarning("Order for user {UserId} could not be created", dtoOrder.UserId);
                return BadRequest("the order could not be created");
            }
            _logger.LogInformation("Order {OrderId} created for user {UserId} with sum {Sum}",
                createOrder.Id, createOrder.UserId, createOrder.Sum);
            DtoOrderPresentation dtoOrderPresentation = mapper.Map<Order, DtoOrderPresentation>(createOrder);
            return CreatedAtAction(nameof(Get), new { id = createOrder.Id }, dtoOrderPresentation);
        }
    }
}
