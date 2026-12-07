using FluentValidation;
using PrintLib.Application.Auth;
using PrintLib.Application.Common;

namespace PrintLib.UnitTests;

public class AuthServiceTests
{
    private readonly AuthFixture _fixture = new();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private async Task<Session> LoginAsync()
    {
        _fixture.Users.Add("a@example.org");
        return await _fixture.Auth.LoginAsync(new LoginRequest("a@example.org", "correct-password"), Ct);
    }

    private async Task RefreshShouldFail(string token) =>
        await _fixture.Auth.Invoking(a => a.RefreshAsync(token, Ct)).Should().ThrowAsync<AppException>();

    [Fact]
    public async Task RegistrationIsOffByDefault()
    {
        var register = () => _fixture.Auth.RegisterAsync(new RegisterRequest("a@example.org", "long-enough-password"), Ct);

        (await register.Should().ThrowAsync<AppException>()).Which.Kind.Should().Be(ErrorKind.Forbidden);
    }

    [Fact]
    public async Task RegistrationRejectsShortPasswords()
    {
        _fixture.Options.RegistrationEnabled = true;

        var register = () => _fixture.Auth.RegisterAsync(new RegisterRequest("a@example.org", "short"), Ct);

        await register.Should().ThrowAsync<ValidationException>();
    }

    [Theory]
    [InlineData("a@example.org", "wrong")]
    [InlineData("unknown@example.org", "correct-password")]
    public async Task LoginFailsWithoutRevealingWhy(string email, string password)
    {
        _fixture.Users.Add("a@example.org");

        var login = () => _fixture.Auth.LoginAsync(new LoginRequest(email, password), Ct);

        (await login.Should().ThrowAsync<AppException>()).Which.Kind.Should().Be(ErrorKind.Unauthorized);
    }

    [Fact]
    public async Task OnlyTheHashOfTheRefreshTokenIsStored()
    {
        var session = await LoginAsync();

        _fixture.Tokens.Tokens.Should().ContainSingle().Which.TokenHash.Should().NotBe(session.RefreshToken);
    }

    [Fact]
    public async Task RefreshReplacesTheToken()
    {
        var first = await LoginAsync();

        var second = await _fixture.Auth.RefreshAsync(first.RefreshToken, Ct);

        second.RefreshToken.Should().NotBe(first.RefreshToken);
        await RefreshShouldFail(first.RefreshToken);
    }

    [Fact]
    public async Task LateReuseOfAReplacedTokenEndsTheLogin()
    {
        var first = await LoginAsync();
        var second = await _fixture.Auth.RefreshAsync(first.RefreshToken, Ct);
        _fixture.Time.Now += TimeSpan.FromMinutes(1);

        await RefreshShouldFail(first.RefreshToken);

        await RefreshShouldFail(second.RefreshToken);
    }

    [Fact]
    public async Task ParallelRefreshKeepsTheLoginAlive()
    {
        var first = await LoginAsync();
        var second = await _fixture.Auth.RefreshAsync(first.RefreshToken, Ct);

        await RefreshShouldFail(first.RefreshToken);

        (await _fixture.Auth.RefreshAsync(second.RefreshToken, Ct)).Should().NotBeNull();
    }

    [Fact]
    public async Task RefreshTokenExpires()
    {
        var session = await LoginAsync();
        _fixture.Time.Now += TimeSpan.FromDays(15);

        await RefreshShouldFail(session.RefreshToken);
    }

    [Fact]
    public async Task LogoutEndsTheLogin()
    {
        var session = await LoginAsync();

        await _fixture.Auth.LogoutAsync(session.RefreshToken, Ct);

        await RefreshShouldFail(session.RefreshToken);
    }

    [Fact]
    public async Task ForgotPasswordSendsLinkBasedOnPublicUrl()
    {
        _fixture.Users.Add("a@example.org");

        await _fixture.Auth.ForgotPasswordAsync(new ForgotPasswordRequest("a@example.org"), Ct);

        _fixture.Mails.Should().ContainSingle().Which.Body.Should().Contain(
            "https://prints.example/passwort-zuruecksetzen#email=a%40example.org&token=reset%2Btoken");
    }

    [Fact]
    public async Task ForgotPasswordIsSilentForUnknownAddresses()
    {
        await _fixture.Auth.ForgotPasswordAsync(new ForgotPasswordRequest("nobody@example.org"), Ct);

        _fixture.Mails.Should().BeEmpty();
    }
}
