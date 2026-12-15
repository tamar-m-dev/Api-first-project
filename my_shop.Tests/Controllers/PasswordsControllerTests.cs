using Controllers;
using Microsoft.AspNetCore.Mvc;
using Moq;
using service;

namespace my_shop.Tests.Controllers;

[Trait("Category", "Unit")]
public class PasswordsControllerTests
{
    // xUnit creates a new instance of this class for every test, so each test gets a fresh mock.
    private readonly Mock<IPasswordService> _passwordServiceMock = new();
    private readonly PasswordsController _passwordsController;

    public PasswordsControllerTests()
    {
        _passwordsController = new PasswordsController(_passwordServiceMock.Object);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    [InlineData(4)]
    public async Task Post_AnyPassword_ReturnsOkWithScoreFromService(int score)
    {
        _passwordServiceMock.Setup(p => p.CheckPassword("some password")).ReturnsAsync(score);

        ActionResult<int> result = await _passwordsController.Post("some password");

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(score, ok.Value);
    }

    [Fact]
    public async Task Post_EmptyPassword_ReturnsOkWithZeroNotAnError()
    {
        _passwordServiceMock.Setup(p => p.CheckPassword("")).ReturnsAsync(0);

        ActionResult<int> result = await _passwordsController.Post("");

        var ok = Assert.IsType<OkObjectResult>(result.Result);
        Assert.Equal(0, ok.Value);
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("סיסמה")]
    [InlineData("🔒🔑")]
    public async Task Post_UnusualCharacters_PassedToServiceUnchanged(string password)
    {
        await _passwordsController.Post(password);

        _passwordServiceMock.Verify(p => p.CheckPassword(password), Times.Once);
    }

    [Fact]
    public async Task Post_VeryLongPassword_PassedToServiceUnchanged()
    {
        string password = new('x', 10_000);

        await _passwordsController.Post(password);

        _passwordServiceMock.Verify(p => p.CheckPassword(password), Times.Once);
    }

    [Fact]
    public async Task Post_WeakPassword_ReturnsOkNotBadRequest()
    {
        _passwordServiceMock.Setup(p => p.CheckPassword(It.IsAny<string?>())).ReturnsAsync(0);

        ActionResult<int> result = await _passwordsController.Post("123");

        Assert.IsType<OkObjectResult>(result.Result);
    }

    [Fact]
    public async Task Post_ServiceThrows_ExceptionIsNotSwallowed()
    {
        _passwordServiceMock.Setup(p => p.CheckPassword(It.IsAny<string?>())).ThrowsAsync(new InvalidOperationException());

        await Assert.ThrowsAsync<InvalidOperationException>(() => _passwordsController.Post("x"));
    }
}
