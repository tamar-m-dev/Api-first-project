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
        IUserService userService;
        IMapper mapper;
        IPasswordService passwordService;
        public UsersController(IUserService userService, IMapper mapper, IPasswordService passwordService)
        {
            this.userService = userService;
            this.mapper = mapper;
            this.passwordService = passwordService;
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<DtoUserPresentation>> Get(int id)
        {
            User user = await userService.GetUsersById(id);
            if (user == null)
                return NotFound();
            return Ok(mapper.Map<User, DtoUserPresentation>(user));
        }

        [HttpPost]
        public async Task<ActionResult<DtoUserPresentation>> Post([FromBody] DtoUserForCreate dtoUser)
        {
            User user = mapper.Map<DtoUserForCreate, User>(dtoUser);
            int passwordScore = await passwordService.CheckPassword(user.Password);
            if (passwordScore < 3)
                return BadRequest("the password is not strong enough");
            User createdUser = await userService.CreateUser(user);
            DtoUserPresentation dtoUserPresentation = mapper.Map<User, DtoUserPresentation>(createdUser);
            return CreatedAtAction(nameof(Get), new { id = createdUser.Id }, dtoUserPresentation);
        }

        [HttpPost("login")]
        public async Task<ActionResult<DtoUserPresentation>> Post([FromBody] DtoLoginUser dtoLoginUser)
        {
            User logUser = mapper.Map<DtoLoginUser, User>(dtoLoginUser);
            User user = await userService.LoginUser(logUser);
            if (user == null)
                return NoContent();
            return Ok(mapper.Map<User, DtoUserPresentation>(user));
        }

        [HttpPut("{id}")]
        public async Task<ActionResult> Put(int id, [FromBody] DtoUserForUpdate dtoUser)
        {
            User user = mapper.Map<DtoUserForUpdate, User>(dtoUser);
            user.Id = id;
            int passwordScore = await passwordService.CheckPassword(user.Password);
            if (passwordScore < 3)
                return BadRequest("the password is not strong enough");
            await userService.ChangeUser(user);
            return NoContent();
        }
    }
}