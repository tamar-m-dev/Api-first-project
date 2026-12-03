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

        // GET api/<UsersController>/5
        [HttpGet("{id}")]
        public async Task<ActionResult<DtoUserById>> Get(int id)
        {
            //GET with an id that doesn't exist got no answer: what happens here when the user is null? The assignment asks for NotFound (or NoContent)
            User user = await userService.GetUsersById(id);
            DtoUserById dtoUser = mapper.Map<User, DtoUserById>(user);
            if (dtoUser != null)
            {
                return Ok(dtoUser);
            }
            return NotFound();
        }

        // POST api/<UsersController>
        [HttpPost]
        public async Task<ActionResult<DtoUserById>> Post([FromBody] DtoUserById dtoUser)
        {
            User user = mapper.Map<DtoUserById, User>(dtoUser);
            int passwordScore = await passwordService.CheckPassword(user.Password);
            //The assignment asks to keep the password strength parameter in appsettings and read it with IConfiguration, not to write it in the code
            if (passwordScore < 3)
                return BadRequest("the password is not strong enough");
            User createUser = await userService.CreateUser(user);
            DtoUserById dtoUserById = mapper.Map<User, DtoUserById>(createUser);
            return CreatedAtAction(nameof(Get), new { id = createUser.Id }, dtoUserById);
        }
        [HttpPost("login")]
        public async Task<ActionResult<DtoUser>> Post([FromBody] DtoLoginUser dtoLoginUser)
        {
            User logUser = mapper.Map<DtoLoginUser, User>(dtoLoginUser);
            User user = await userService.LoginUser(logUser);
            DtoUser dtoLogin = mapper.Map<User, DtoUser>(user);
            if (user != null)
            {
                return Ok(dtoLogin);
            }
            return NoContent();
        }

        [HttpPut("{id}")]
        public async Task<ActionResult> Put(int id, [FromBody] DtoUserById dtoUser)
        {
            User user = mapper.Map<DtoUser, User>(dtoUser);
            int passwordScore = await passwordService.CheckPassword(user.Password);
            //The assignment asks to keep the password strength parameter in appsettings and read it with IConfiguration, not to write it in the code
            if (passwordScore < 3)
                return BadRequest("the password is not strong enough");
            //fix: Keep the id from the route, otherwise the updated user is saved without it
            user.Id = id;
            await userService.ChangeUser(user);
            return Ok();
        }
    }
}