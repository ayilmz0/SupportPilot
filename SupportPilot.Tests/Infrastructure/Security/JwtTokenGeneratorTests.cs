using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using SupportPilot.Infrastructure.Security;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace SupportPilot.Tests.Infrastructure.Security;

public sealed class JwtTokenGeneratorTests
{
    private const string Secret =
        "ThisIsATestSecretKeyWithAtLeastThirtyTwoCharacters!";

    private const string Issuer = "SupportPilot";
    private const string Audience = "SupportPilotClient";

    private static JwtTokenGenerator CreateGenerator(
        int expirationMinutes = 15)
    {
        var settings = new JwtSettings
        {
            Secret = Secret,
            Issuer = Issuer,
            Audience = Audience,
            AccessTokenExpirationMinutes = expirationMinutes
        };

        return new JwtTokenGenerator(
            Options.Create(settings));
    }

    [Fact]
    public void GenerateAccessToken_ShouldReturnValidJwt()
    {
        // Arrange
        var generator = CreateGenerator();

        // Act
        var token = generator.GenerateAccessToken(
            Guid.NewGuid(),
            "customer@test.com",
            "Customer");

        // Assert
        Assert.False(string.IsNullOrWhiteSpace(token));

        var handler = new JwtSecurityTokenHandler();

        Assert.True(handler.CanReadToken(token));
    }

    [Fact]
    public void GenerateAccessToken_ShouldContainExpectedClaims()
    {
        // Arrange
        var generator = CreateGenerator();
        var userId = Guid.NewGuid();
        const string email = "customer@test.com";
        const string role = "Customer";

        // Act
        var token = generator.GenerateAccessToken(
            userId,
            email,
            role);

        var jwt = new JwtSecurityTokenHandler()
            .ReadJwtToken(token);

        // Assert
        Assert.Equal(
            userId.ToString(),
            jwt.Claims.First(x => x.Type == JwtRegisteredClaimNames.Sub).Value);

        Assert.Equal(
            email,
            jwt.Claims.First(x => x.Type == JwtRegisteredClaimNames.Email).Value);

        Assert.Equal(
            role,
            jwt.Claims.First(x => x.Type == ClaimTypes.Role).Value);

        Assert.False(string.IsNullOrWhiteSpace(
            jwt.Claims.First(x => x.Type == JwtRegisteredClaimNames.Jti).Value));
    }

    [Fact]
    public void GenerateAccessToken_ShouldContainExpectedIssuerAndAudience()
    {
        // Arrange
        var generator = CreateGenerator();

        // Act
        var token = generator.GenerateAccessToken(
            Guid.NewGuid(),
            "customer@test.com",
            "Customer");

        var jwt = new JwtSecurityTokenHandler()
            .ReadJwtToken(token);

        // Assert
        Assert.Equal(Issuer, jwt.Issuer);
        Assert.Contains(Audience, jwt.Audiences);
    }

    [Fact]
    public void GenerateAccessToken_ShouldUseConfiguredExpiration()
    {
        // Arrange
        const int expirationMinutes = 15;
        var generator = CreateGenerator(expirationMinutes);
        var beforeGeneration = DateTime.UtcNow;

        // Act
        var token = generator.GenerateAccessToken(
            Guid.NewGuid(),
            "customer@test.com",
            "Customer");

        var afterGeneration = DateTime.UtcNow;

        var jwt = new JwtSecurityTokenHandler()
            .ReadJwtToken(token);

        // Assert
        var expectedMinimum = beforeGeneration.AddMinutes(expirationMinutes);
        var expectedMaximum = afterGeneration.AddMinutes(expirationMinutes);

        Assert.InRange(
            jwt.ValidTo,
            expectedMinimum.AddSeconds(-1),
            expectedMaximum.AddSeconds(1));
    }

    [Fact]
    public void GenerateAccessToken_ShouldCreateDifferentJtiForEachToken()
    {
        // Arrange
        var generator = CreateGenerator();
        var userId = Guid.NewGuid();

        // Act
        var firstToken = generator.GenerateAccessToken(
            userId,
            "customer@test.com",
            "Customer");

        var secondToken = generator.GenerateAccessToken(
            userId,
            "customer@test.com",
            "Customer");

        var handler = new JwtSecurityTokenHandler();

        var firstJti = handler.ReadJwtToken(firstToken)
            .Claims.First(x => x.Type == JwtRegisteredClaimNames.Jti).Value;

        var secondJti = handler.ReadJwtToken(secondToken)
            .Claims.First(x => x.Type == JwtRegisteredClaimNames.Jti).Value;

        // Assert
        Assert.NotEqual(firstJti, secondJti);
    }

    [Fact]
    public void GenerateAccessToken_ShouldProduceValidSignature()
    {
        // Arrange
        var generator = CreateGenerator();

        var token = generator.GenerateAccessToken(
            Guid.NewGuid(),
            "customer@test.com",
            "Customer");

        var handler = new JwtSecurityTokenHandler();

        var validationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = Issuer,

            ValidateAudience = true,
            ValidAudience = Audience,

            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(Secret)),

            ValidateLifetime = true,
            ClockSkew = TimeSpan.Zero
        };

        // Act
        var principal = handler.ValidateToken(
            token,
            validationParameters,
            out var validatedToken);

        // Assert
        Assert.NotNull(principal);
        Assert.IsType<JwtSecurityToken>(validatedToken);
    }
}
