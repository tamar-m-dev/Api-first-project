using AutoMapper;
using Controllers;
using DTOs;
using entiti;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using service;

namespace my_shop.Tests.Controllers;

[Trait("Category", "Unit")]
public class UsersControllerTests
{
    // xUnit creates a new instance of this class for every test, so each test gets fresh mocks.
    private readonly Mock<IUserService> _userServiceMock = new();
    private readonly Mock<IPasswordService> _passwordServiceMock = new();
    private readonly Mock<IMapper> _mapperMock = new();
    private readonly UsersController _usersController;

    public UsersControllerTests()
    {
        _usersController = CreateController(minimumScore: "3");
    }

    private UsersController CreateController(string? minimumScore)
    {
        var settings = new Dictionary<string, string?>();
        if (minimumScore != null)
            settings["PasswordPolicy:MinimumScore"] = minimumScore;
        IConfiguration configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        return new UsersController(_userServiceMock.Object, _mapperMock.Object, _passwordServiceMock.Object,
            configuration, NullLogger<UsersController>.Instance);
    }

    private void SetupPasswordScore(int score) =>
        _passwordServiceMock.Setup(p => p.CheckPassword(It.IsAny<string?>())).ReturnsAsync(score);

    private void SetupMapForCreate(User mappedUser) =>
        _mapperMock.Setup(m => m.Map<DtoUserForCreate, User>(It.IsAny<DtoUserForCreate>())).Returns(mappedUser);

    // ---------- GET api/Users/{id} ----------

    [Fact]
    public async Task Get_UserExists_ReturnsOkWithPresentationDto()
    {
        var user = new User { Id = 4, Name = "Dana", Email = "dana@example.com" };
        var dto = new DtoUserPresentation(4, "Dana", "dana@example.com");
        _userServiceMock.Setup(s => s.GetUsersById(4)).ReturnsAsync(user);
        _mapperMock.Setup(m => m.Map<User, DtoUserPresentation>(user)).Returns(dto);

        ActionResult<DtoUserPresentation> result = await _usersController.Get(4);

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Same(dto, ok.Value);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(999)]
    public async Task Get_UserDoesNotExist_ReturnsNotFoundWithoutMapping(int id)
    {
        _userServiceMock.Setup(s => s.GetUsersById(id)).ReturnsAsync((User)null!);

        ActionResult<DtoUserPresentation> result = await _usersController.Get(id);

        Assert.IsType<NotFoundResult>(result.Result);
        _mapperMock.Verify(m => m.Map<User, DtoUserPresentation>(It.IsAny<User>()), Times.Never);
    }

    // ---------- POST api/Users ----------

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public async Task Post_PasswordScoreBelowThree_ReturnsBadRequestAndDoesNotCreate(int score)
    {
        SetupMapForCreate(new User { Password = "weak" });
        SetupPasswordScore(score);

        ActionResult<DtoUserPresentation> result = await _usersController.Post(new DtoUserForCreate("Dana", "dana@example.com", "weak"));

        Assert.IsType<BadRequestObjectResult>(result.Result);
        _userServiceMock.Verify(s => s.CreateUser(It.IsAny<User>()), Times.Never);
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public async Task Post_PasswordScoreThreeOrMore_ReturnsCreatedAtGetWithNewId(int score)
    {
        var mapped = new User { Name = "Dana", Email = "dana@example.com", Password = "Strong!Pass123" };
        var created = new User { Id = 10, Name = "Dana", Email = "dana@example.com" };
        var dto = new DtoUserPresentation(10, "Dana", "dana@example.com");
        SetupMapForCreate(mapped);
        SetupPasswordScore(score);
        _userServiceMock.Setup(s => s.CreateUser(mapped)).ReturnsAsync(created);
        _mapperMock.Setup(m => m.Map<User, DtoUserPresentation>(created)).Returns(dto);

        ActionResult<DtoUserPresentation> result = await _usersController.Post(new DtoUserForCreate("Dana", "dana@example.com", "Strong!Pass123"));

        var createdAt = Assert.IsType<CreatedAtActionResult>(result.Result);
        Assert.Equal(nameof(UsersController.Get), createdAt.ActionName);
        Assert.Equal(10, createdAt.RouteValues!["id"]);
        Assert.Same(dto, createdAt.Value);
    }

    [Fact]
    public async Task Post_EmptyPassword_IsCheckedAndRejected()
    {
        SetupMapForCreate(new User { Password = "" });
        SetupPasswordScore(0);

        ActionResult<DtoUserPresentation> result = await _usersController.Post(new DtoUserForCreate("Dana", "dana@example.com", ""));

        Assert.IsType<BadRequestObjectResult>(result.Result);
        _passwordServiceMock.Verify(p => p.CheckPassword(""), Times.Once);
    }

    // ---------- POST api/Users/login ----------

    [Fact]
    public async Task Login_CorrectCredentials_ReturnsOkWithUserId()
    {
        var found = new User { Id = 2, Name = "Dana", Email = "dana@example.com" };
        var dto = new DtoUserPresentation(2, "Dana", "dana@example.com");
        _mapperMock.Setup(m => m.Map<DtoLoginUser, User>(It.IsAny<DtoLoginUser>())).Returns(new User());
        _userServiceMock.Setup(s => s.LoginUser(It.IsAny<User>())).ReturnsAsync(found);
        _mapperMock.Setup(m => m.Map<User, DtoUserPresentation>(found)).Returns(dto);

        ActionResult<DtoUserPresentation> result = await _usersController.Post(new DtoLoginUser("dana@example.com", "pw"));

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(2, Assert.IsType<DtoUserPresentation>(ok.Value).Id);
    }

    [Fact]
    public async Task Login_WrongCredentials_ReturnsNoContentWithoutMapping()
    {
        _mapperMock.Setup(m => m.Map<DtoLoginUser, User>(It.IsAny<DtoLoginUser>())).Returns(new User());
        _userServiceMock.Setup(s => s.LoginUser(It.IsAny<User>())).ReturnsAsync((User)null!);

        ActionResult<DtoUserPresentation> result = await _usersController.Post(new DtoLoginUser("dana@example.com", "wrong"));

        Assert.IsType<NoContentResult>(result.Result);
        _mapperMock.Verify(m => m.Map<User, DtoUserPresentation>(It.IsAny<User>()), Times.Never);
    }

    // ---------- PUT api/Users/{id} ----------

    [Fact]
    public async Task Put_StrongPassword_UsesIdFromRouteAndReturnsNoContent()
    {
        var mapped = new User { Id = 0, Name = "New name", Password = "Strong!Pass123" };
        _mapperMock.Setup(m => m.Map<DtoUserForUpdate, User>(It.IsAny<DtoUserForUpdate>())).Returns(mapped);
        SetupPasswordScore(4);

        ActionResult result = await _usersController.Put(7, new DtoUserForUpdate("New name", "dana@example.com", "Strong!Pass123"));

        Assert.IsType<NoContentResult>(result);
        _userServiceMock.Verify(s => s.ChangeUser(It.Is<User>(u => u.Id == 7)), Times.Once);
    }

    [Fact]
    public async Task Put_WeakPassword_ReturnsBadRequestAndDoesNotUpdate()
    {
        _mapperMock.Setup(m => m.Map<DtoUserForUpdate, User>(It.IsAny<DtoUserForUpdate>())).Returns(new User { Password = "123" });
        SetupPasswordScore(1);

        ActionResult result = await _usersController.Put(7, new DtoUserForUpdate("Dana", "dana@example.com", "123"));

        Assert.IsType<BadRequestObjectResult>(result);
        _userServiceMock.Verify(s => s.ChangeUser(It.IsAny<User>()), Times.Never);
    }

    // ---------- Minimum score comes from configuration ----------

    [Fact]
    public async Task Post_MinimumScoreFourInConfiguration_RejectsScoreThree()
    {
        UsersController strictController = CreateController(minimumScore: "4");
        SetupMapForCreate(new User { Password = "Good!Pass1" });
        SetupPasswordScore(3);

        ActionResult<DtoUserPresentation> result = await strictController.Post(new DtoUserForCreate("Dana", "dana@example.com", "Good!Pass1"));

        Assert.IsType<BadRequestObjectResult>(result.Result);
        _userServiceMock.Verify(s => s.CreateUser(It.IsAny<User>()), Times.Never);
    }

    [Fact]
    public async Task Put_MinimumScoreOneInConfiguration_AcceptsScoreOne()
    {
        UsersController lenientController = CreateController(minimumScore: "1");
        _mapperMock.Setup(m => m.Map<DtoUserForUpdate, User>(It.IsAny<DtoUserForUpdate>())).Returns(new User { Password = "abc" });
        SetupPasswordScore(1);

        ActionResult result = await lenientController.Put(7, new DtoUserForUpdate("Dana", "dana@example.com", "abc"));

        Assert.IsType<NoContentResult>(result);
    }

    [Fact]
    public void Constructor_MinimumScoreMissingFromConfiguration_Throws()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => CreateController(minimumScore: null));

        Assert.Contains("PasswordPolicy:MinimumScore", exception.Message);
    }
}
