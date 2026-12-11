using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using NSubstitute;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Application.Features.Authentication.Login;
using SupportPilot.Application.Features.Authentication.Logout;
using SupportPilot.Application.Features.Authentication.Refresh;
using SupportPilot.Application.Features.Authentication.Register;
using SupportPilot.Core.Entities;
using SupportPilot.Core.Enums;
using SupportPilot.Infrastructure.Security;
using SupportPilot.WebAPI.Controllers;
using SupportPilot.WebAPI.Security;

namespace SupportPilot.Tests.WebAPI;

public class AuthenticationControllerTests
{
    [Fact]
    public async Task Register_WhenSuccessful_Returns201()
    {
        var context = CreateContext();

        context.UserRepository
            .ExistsByEmailAsync(
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(false);

        context.PasswordHasher
            .Hash(Arg.Any<string>())
            .Returns("hashed-password");

        var request = new RegisterUserRequest(
            "Test",
            "User",
            "test@example.com",
            "Password123");

        var result = await context.Controller.Register(
            request,
            CancellationToken.None);

        var statusCode = Assert.IsType<ObjectResult>(result);
        Assert.Equal(StatusCodes.Status201Created, statusCode.StatusCode);

        await context.UserRepository.Received(1).AddAsync(
            Arg.Is<User>(u => u.Email == "test@example.com"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Register_WhenEmailAlreadyExists_Returns400()
    {
        var context = CreateContext();

        context.UserRepository
            .ExistsByEmailAsync(
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(true);

        var request = new RegisterUserRequest(
            "Test",
            "User",
            "existing@example.com",
            "Password123");

        var result = await context.Controller.Register(
            request,
            CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(result);

        await context.UserRepository.DidNotReceive().AddAsync(
            Arg.Any<User>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Login_WhenSuccessful_Returns200AndSetsSecureCookies()
    {
        var context = CreateContext(isHttps: true);
        var user = CreateUser();

        context.UserRepository
            .GetByEmailAsync(
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(user);

        context.PasswordHasher
            .Verify(Arg.Any<string>(), Arg.Any<string>())
            .Returns(true);

        context.JwtTokenGenerator
            .GenerateAccessToken(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<string>())
            .Returns("access-token");

        context.RefreshTokenGenerator
            .Generate()
            .Returns("refresh-token");

        context.RefreshTokenGenerator
            .Hash(Arg.Any<string>())
            .Returns("hashed-refresh-token");

        context.RefreshTokenGenerator
            .GetExpirationDateUtc()
            .Returns(DateTime.UtcNow.AddDays(7));

        var request = new LoginUserRequest(
            "test@example.com",
            "Password123");

        var result = await context.Controller.Login(
            request,
            CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);

        var cookies = context.HttpContext.Response.Headers["Set-Cookie"].ToString();

        Assert.Contains("supportpilot.access_token", cookies);
        Assert.Contains("supportpilot.refresh_token", cookies);
        Assert.Contains("httponly", cookies, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookies, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", cookies, StringComparison.OrdinalIgnoreCase);

        await context.RefreshTokenRepository.Received(1).AddAsync(
            Arg.Any<RefreshToken>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Login_WhenCredentialsAreInvalid_Returns401()
    {
        var context = CreateContext();

        context.UserRepository
            .GetByEmailAsync(
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns((User?)null);

        var request = new LoginUserRequest(
            "wrong@example.com",
            "WrongPassword");

        var result = await context.Controller.Login(
            request,
            CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result);

        Assert.Empty(
            context.HttpContext.Response.Headers["Set-Cookie"].ToString());
    }

    [Fact]
    public async Task Refresh_WhenSuccessful_Returns200AndSetsCookies()
    {
        var context = CreateContext(isHttps: true);
        var user = CreateUser();

        var currentRefreshToken = new RefreshToken(
            user.Id,
            "old-hashed-token",
            DateTime.UtcNow.AddDays(5));

        context.HttpContext.Request.Headers["Cookie"] =
            "supportpilot.refresh_token=old-refresh-token";

        context.RefreshTokenGenerator
            .Hash("old-refresh-token")
            .Returns("old-hashed-token");

        context.RefreshTokenRepository
            .GetByTokenHashAsync(
                "old-hashed-token",
                Arg.Any<CancellationToken>())
            .Returns(currentRefreshToken);

        context.UserRepository
            .GetByIdAsync(
                user.Id,
                Arg.Any<CancellationToken>())
            .Returns(user);

        context.JwtTokenGenerator
            .GenerateAccessToken(
                Arg.Any<Guid>(),
                Arg.Any<string>(),
                Arg.Any<string>())
            .Returns("new-access-token");

        context.RefreshTokenGenerator
            .Generate()
            .Returns("new-refresh-token");

        context.RefreshTokenGenerator
            .Hash("new-refresh-token")
            .Returns("new-hashed-token");

        context.RefreshTokenGenerator
            .GetExpirationDateUtc()
            .Returns(DateTime.UtcNow.AddDays(7));

        var result = await context.Controller.Refresh(
            CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);

        var cookies = context.HttpContext.Response.Headers["Set-Cookie"].ToString();

        Assert.Contains("supportpilot.access_token", cookies);
        Assert.Contains("supportpilot.refresh_token", cookies);
        Assert.Contains("httponly", cookies, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", cookies, StringComparison.OrdinalIgnoreCase);

        await context.RefreshTokenRepository.Received(1).RotateAsync(
            currentRefreshToken,
            Arg.Any<RefreshToken>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Refresh_WhenTokenIsMissing_Returns401AndClearsCookies()
    {
        var context = CreateContext();

        var result = await context.Controller.Refresh(
            CancellationToken.None);

        Assert.IsType<UnauthorizedObjectResult>(result);

        var cookies = context.HttpContext.Response.Headers["Set-Cookie"].ToString();

        Assert.Contains("supportpilot.access_token", cookies);
        Assert.Contains("supportpilot.refresh_token", cookies);
    }

    [Fact]
    public async Task Logout_WithValidTokens_RevokesTokensAndBlacklistsAccessToken()
    {
        var context = CreateContext(isHttps: true);

        var accessToken = CreateJwtToken("test-jti");

        context.HttpContext.Request.Headers["Cookie"] =
            $"supportpilot.access_token={accessToken}; " +
            "supportpilot.refresh_token=refresh-token";

        context.RefreshTokenGenerator
            .Hash("refresh-token")
            .Returns("hashed-refresh-token");

        var result = await context.Controller.Logout(
            CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);

        await context.RefreshTokenRepository.Received(1).RevokeByTokenHashAsync(
            "hashed-refresh-token",
            Arg.Any<CancellationToken>());

        await context.RevokedAccessTokenRepository.Received(1).AddAsync(
            "test-jti",
            Arg.Is<DateTime>(date => date > DateTime.UtcNow),
            Arg.Any<CancellationToken>());

        await context.RedisService.Received(1).SetAsync(
            "blacklist:test-jti",
            "revoked",
            Arg.Is<TimeSpan>(duration => duration > TimeSpan.Zero),
            Arg.Any<CancellationToken>());

        var cookies = context.HttpContext.Response.Headers["Set-Cookie"].ToString();

        Assert.Contains("supportpilot.access_token", cookies);
        Assert.Contains("supportpilot.refresh_token", cookies);
    }

    [Fact]
    public async Task Logout_WithInvalidAccessToken_DoesNotAddRedisBlacklist()
    {
        var context = CreateContext();

        context.HttpContext.Request.Headers["Cookie"] =
            "supportpilot.access_token=invalid-token";

        var result = await context.Controller.Logout(
            CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);

        await context.RedisService.DidNotReceive().SetAsync(
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Any<TimeSpan>(),
            Arg.Any<CancellationToken>());
    }

    private static User CreateUser()
    {
        var user = new User(
            "Test",
            "User",
            "test@example.com",
            UserRole.Customer);

        user.SetPasswordHash("hashed-password");

        return user;
    }

    private static string CreateJwtToken(string tokenId)
    {
        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(
                "ThisIsATestSecretKeyWithMoreThan32Chars"));

        var credentials = new SigningCredentials(
            key,
            SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            claims: new[]
            {
                new Claim(JwtRegisteredClaimNames.Jti, tokenId)
            },
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    private static TestContext CreateContext(bool isHttps = false)
    {
        var userRepository = Substitute.For<IUserRepository>();
        var passwordHasher = Substitute.For<IPasswordHasher>();
        var jwtTokenGenerator = Substitute.For<IJwtTokenGenerator>();
        var refreshTokenGenerator = Substitute.For<IRefreshTokenGenerator>();
        var refreshTokenRepository = Substitute.For<IRefreshTokenRepository>();
        var revokedAccessTokenRepository =
            Substitute.For<IRevokedAccessTokenRepository>();
        var redisService = Substitute.For<IRedisService>();

        var registerService = new RegisterUserService(
            userRepository,
            passwordHasher);

        var loginService = new LoginUserService(
            userRepository,
            passwordHasher,
            jwtTokenGenerator,
            refreshTokenGenerator,
            refreshTokenRepository);

        var refreshService = new RefreshTokenService(
            userRepository,
            refreshTokenRepository,
            refreshTokenGenerator,
            jwtTokenGenerator);

        var logoutService = new LogoutUserService(
            refreshTokenRepository,
            refreshTokenGenerator,
            revokedAccessTokenRepository);

        var jwtSettings = new JwtSettings
        {
            AccessTokenExpirationMinutes = 15,
            RefreshTokenExpirationDays = 7
        };

        var cookieSettings = new CookieSettings
        {
            CookieSecurePolicy = CookieSecurePolicy.SameAsRequest
        };

        var controller = new AuthenticationController(
            registerService,
            loginService,
            refreshService,
            logoutService,
            Options.Create(jwtSettings),
            redisService,
            Options.Create(cookieSettings));

        var httpContext = new DefaultHttpContext();

        httpContext.Request.Scheme = isHttps ? "https" : "http";

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = httpContext
        };

        return new TestContext(
            controller,
            httpContext,
            userRepository,
            passwordHasher,
            jwtTokenGenerator,
            refreshTokenGenerator,
            refreshTokenRepository,
            revokedAccessTokenRepository,
            redisService);
    }

    private sealed record TestContext(
        AuthenticationController Controller,
        DefaultHttpContext HttpContext,
        IUserRepository UserRepository,
        IPasswordHasher PasswordHasher,
        IJwtTokenGenerator JwtTokenGenerator,
        IRefreshTokenGenerator RefreshTokenGenerator,
        IRefreshTokenRepository RefreshTokenRepository,
        IRevokedAccessTokenRepository RevokedAccessTokenRepository,
        IRedisService RedisService);
}
