using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Application.Features.Authentication.Login;
using SupportPilot.Application.Features.Authentication.Refresh;
using SupportPilot.Application.Features.Authentication.Register;
using SupportPilot.Application.Features.Authentication.Logout;
using SupportPilot.Infrastructure.Security;
using SupportPilot.WebAPI.Security;
using Microsoft.AspNetCore.Http;

namespace SupportPilot.WebAPI.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AuthenticationController : ControllerBase
{
    private readonly RegisterUserService _registerUserService;
    private readonly LoginUserService _loginUserService;
    private readonly JwtSettings _jwtSettings;
    private readonly RefreshTokenService _refreshTokenService;
    private readonly LogoutUserService _logoutUserService;
    private readonly IRedisService _redisService;
    private readonly CookieSettings _cookieSettings;

    public AuthenticationController(
        RegisterUserService registerUserService,
        LoginUserService loginUserService,
        RefreshTokenService refreshTokenService,
        LogoutUserService logoutUserService,
        IOptions<JwtSettings> jwtOptions,
        IRedisService redisService,
        IOptions<CookieSettings> cookieOptions)
    {
        _registerUserService = registerUserService;
        _loginUserService = loginUserService;
        _refreshTokenService = refreshTokenService;
        _logoutUserService = logoutUserService;
        _jwtSettings = jwtOptions.Value;
        _redisService = redisService;
        _cookieSettings = cookieOptions.Value;
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register(
        [FromBody] RegisterUserRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _registerUserService.ExecuteAsync(
            request,
            cancellationToken);

        if (result.IsFailure)
            return BadRequest(new { error = result.Error });

        return StatusCode(
            StatusCodes.Status201Created,
            new
            {
                id = result.Value,
                message = "User registered successfully."
            });
    }

    [HttpPost("login")]
    public async Task<IActionResult> Login(
        [FromBody] LoginUserRequest request,
        CancellationToken cancellationToken)
    {
        var result = await _loginUserService.ExecuteAsync(
            request,
            cancellationToken);

        if (result.IsFailure)
            return Unauthorized(new { error = result.Error });

        var loginResponse = result.Value!;

        Response.Cookies.Append(
            "supportpilot.access_token",
            loginResponse.AccessToken,
            CreateAuthCookieOptions(
                DateTimeOffset.UtcNow.AddMinutes(
                    _jwtSettings.AccessTokenExpirationMinutes)));

        Response.Cookies.Append(
            "supportpilot.refresh_token",
            loginResponse.RefreshToken,
            CreateAuthCookieOptions(
                DateTimeOffset.UtcNow.AddDays(
                    _jwtSettings.RefreshTokenExpirationDays)));

        return Ok(new
        {
            id = loginResponse.Id,
            firstName = loginResponse.FirstName,
            lastName = loginResponse.LastName,
            email = loginResponse.Email,
            role = loginResponse.Role,
            message = "Login successful."
        });
    }

    [HttpPost("refresh")]
    public async Task<IActionResult> Refresh(
        CancellationToken cancellationToken)
    {
        var refreshTokenValue = Request.Cookies[
            "supportpilot.refresh_token"];

        var result = await _refreshTokenService.ExecuteAsync(
            new RefreshTokenRequest(refreshTokenValue ?? string.Empty),
            cancellationToken);

        if (result.IsFailure)
        {
            ClearAuthCookies();

            return Unauthorized(new
            {
                error = result.Error
            });
        }

        var tokens = result.Value!;

        Response.Cookies.Append(
            "supportpilot.access_token",
            tokens.AccessToken,
            CreateAuthCookieOptions(
                DateTimeOffset.UtcNow.AddMinutes(
                    _jwtSettings.AccessTokenExpirationMinutes)));

        Response.Cookies.Append(
            "supportpilot.refresh_token",
            tokens.RefreshToken,
            CreateAuthCookieOptions(
                DateTimeOffset.UtcNow.AddDays(
                    _jwtSettings.RefreshTokenExpirationDays)));

        return Ok(new
        {
            message = "Tokens refreshed successfully."
        });
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(
        CancellationToken cancellationToken)
    {
        var accessToken = Request.Cookies[
            "supportpilot.access_token"];

        var refreshToken = Request.Cookies[
            "supportpilot.refresh_token"];

        string? accessTokenId = null;
        DateTime? accessTokenExpiresAtUtc = null;

        if (!string.IsNullOrWhiteSpace(accessToken))
        {
            var handler = new JwtSecurityTokenHandler();

            if (handler.CanReadToken(accessToken))
            {
                var jwtToken = handler.ReadJwtToken(accessToken);

                accessTokenId = jwtToken.Id;
                accessTokenExpiresAtUtc = jwtToken.ValidTo;
            }
        }

        await _logoutUserService.ExecuteAsync(
            refreshToken,
            accessTokenId,
            accessTokenExpiresAtUtc,
            cancellationToken);

        await BlacklistAccessTokenAsync(
            accessToken,
            cancellationToken);

        ClearAuthCookies();

        return Ok(new
        {
            message = "Logged out successfully."
        });
    }


    private CookieOptions CreateAuthCookieOptions(
        DateTimeOffset? expiresAt = null)
    {
        var secure = _cookieSettings.CookieSecurePolicy switch
        {
            CookieSecurePolicy.Always => true,
            CookieSecurePolicy.SameAsRequest => Request.IsHttps,
            CookieSecurePolicy.None => false,
            _ => throw new InvalidOperationException(
                "Unsupported cookie secure policy.")
        };

        return new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = SameSiteMode.Lax,
            Path = "/",
            Expires = expiresAt,
            IsEssential = true
        };
    }


    private async Task BlacklistAccessTokenAsync(
        string? accessToken,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (string.IsNullOrWhiteSpace(accessToken))
            return;

        var handler = new JwtSecurityTokenHandler();

        if (!handler.CanReadToken(accessToken))
            return;

        var jwtToken = handler.ReadJwtToken(accessToken);

        var jti = jwtToken.Id;
        var remainingLifetime = jwtToken.ValidTo - DateTime.UtcNow;

        if (string.IsNullOrWhiteSpace(jti) ||
            remainingLifetime <= TimeSpan.Zero)
        {
            return;
        }

        var blacklistKey = $"blacklist:{jti}";

        await _redisService.SetAsync(
            blacklistKey,
            "revoked",
            remainingLifetime,
            cancellationToken);
    }

    private void ClearAuthCookies()
    {
        Response.Cookies.Delete(
            "supportpilot.access_token",
            CreateAuthCookieOptions());

        Response.Cookies.Delete(
            "supportpilot.refresh_token",
            CreateAuthCookieOptions());
    }
}
