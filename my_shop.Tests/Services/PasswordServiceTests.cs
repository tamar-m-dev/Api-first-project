using service;

namespace my_shop.Tests.Services;

[Trait("Category", "Unit")]
public class PasswordServiceTests
{
    private readonly PasswordService _passwordService = new();

    [Fact]
    public async Task CheckPassword_EmptyString_ReturnsZero()
    {
        int score = await _passwordService.CheckPassword(string.Empty);

        Assert.Equal(0, score);
    }

    [Theory]
    [InlineData("password")]
    [InlineData("123456")]
    [InlineData("qwerty")]
    [InlineData("aaaaaaaa")]
    public async Task CheckPassword_CommonOrRepetitivePassword_IsBelowMinimumScore(string password)
    {
        int score = await _passwordService.CheckPassword(password);

        Assert.True(score < 3, $"'{password}' scored {score}, but common passwords must score below 3");
    }

    [Fact]
    public async Task CheckPassword_LongRandomPassword_ReturnsMaximumScore()
    {
        int score = await _passwordService.CheckPassword("vT9#qLz!4mWp@x2Rk8&");

        Assert.Equal(4, score);
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("          ")]
    [InlineData("סיסמה")]
    [InlineData("🔒🔑🔒🔑")]
    [InlineData("\t\n")]
    public async Task CheckPassword_UnusualCharacters_ReturnsScoreInValidRange(string password)
    {
        int score = await _passwordService.CheckPassword(password);

        Assert.InRange(score, 0, 4);
    }

    [Fact]
    public async Task CheckPassword_VeryLongPassword_ReturnsScoreInValidRange()
    {
        string password = new string('x', 500) + "Q7!z";

        int score = await _passwordService.CheckPassword(password);

        Assert.InRange(score, 0, 4);
    }

    [Fact]
    public async Task CheckPassword_Null_ReturnsZero()
    {
        int score = await _passwordService.CheckPassword(null);

        Assert.Equal(0, score);
    }
}
