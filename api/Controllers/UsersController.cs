using AutoMapper;
using DTOs;
using entiti;
using Microsoft.AspNetCore.Mvc;
using service;
namespace Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class UsersController : ControllerBase
    {
        private const string MinimumPasswordScoreKey = "PasswordPolicy:MinimumScore";

        IUserService userService;
        IMapper mapper;
        IPasswordService passwordService;
        private readonly ILogger<UsersController> _logger;
        private readonly int _minimumPasswordScore;

        public UsersController(IUserService userService, IMapper mapper, IPasswordService passwordService,
            IConfiguration configuration, ILogger<UsersController> logger)
        {
            this.userService = userService;
            this.mapper = mapper;
            this.passwordService = passwordService;
            _logger = logger;
            _minimumPasswordScore = int.Parse(configuration[MinimumPasswordScoreKey]
                ?? throw new InvalidOperationException($"'{MinimumPasswordScoreKey}' is missing from appsettings.json"));
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<DtoUserPresentation>> Get(int id)
        {
            User user = await userService.GetUsersById(id);
            if (user == null)
            {
                _logger.LogInformation("User {UserId} was not found", id);
                return NotFound();
            }
            return Ok(mapper.Map<User, DtoUserPresentation>(user));
        }

        [HttpPost]
        public async Task<ActionResult<DtoUserPresentation>> Post([FromBody] DtoUserForCreate dtoUser)
        {
            User user = mapper.Map<DtoUserForCreate, User>(dtoUser);
            int passwordScore = await passwordService.CheckPassword(user.Password);
            if (passwordScore < _minimumPasswordScore)
            {
                _logger.LogInformation("Registration rejected for {Email}: password score {Score} is below {MinimumScore}",
                    dtoUser.Email, passwordScore, _minimumPasswordScore);
                return BadRequest("the password is not strong enough");
            }
            User createdUser = await userService.CreateUser(user);
            _logger.LogInformation("User {UserId} registered with {Email}", createdUser.Id, createdUser.Email);
            DtoUserPresentation dtoUserPresentation = mapper.Map<User, DtoUserPresentation>(createdUser);
            return CreatedAtAction(nameof(Get), new { id = createdUser.Id }, dtoUserPresentation);
        }

        [HttpPost("login")]
        public async Task<ActionResult<DtoUserPresentation>> Post([FromBody] DtoLoginUser dtoLoginUser)
        {
            User logUser = mapper.Map<DtoLoginUser, User>(dtoLoginUser);
            User user = await userService.LoginUser(logUser);
            if (user == null)
            {
                _logger.LogWarning("Failed login attempt for {Email}", dtoLoginUser.Email);
                return NoContent();
            }
            _logger.LogInformation("User {UserId} logged in", user.Id);
            return Ok(mapper.Map<User, DtoUserPresentation>(user));
        }

        [HttpPut("{id}")]
        public async Task<ActionResult> Put(int id, [FromBody] DtoUserForUpdate dtoUser)
        {
            User user = mapper.Map<DtoUserForUpdate, User>(dtoUser);
            user.Id = id;
            int passwordScore = await passwordService.CheckPassword(user.Password);
            if (passwordScore < _minimumPasswordScore)
            {
                _logger.LogInformation("Update of user {UserId} rejected: password score {Score} is below {MinimumScore}",
                    id, passwordScore, _minimumPasswordScore);
                return BadRequest("the password is not strong enough");
            }
            await userService.ChangeUser(user);
            _logger.LogInformation("User {UserId} was updated", id);
            return NoContent();
        }
    }
}
