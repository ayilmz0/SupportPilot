using Microsoft.Extensions.Options;
using SupportPilot.Infrastructure.Security;
using System.Security.Cryptography;
using System.Text;

namespace SupportPilot.Tests.Infrastructure.Security;

public sealed class RefreshTokenGeneratorTests
{
    private static RefreshTokenGenerator CreateGenerator(
        int expirationDays = 7)
    {
        var settings = new JwtSettings
        {
            RefreshTokenExpirationDays = expirationDays
        };

        return new RefreshTokenGenerator(
            Options.Create(settings));
    }

    [Fact]
    public void Generate_ShouldReturnNonEmptyToken()
    {
        // Arrange
        var generator = CreateGenerator();

        // Act
        var token = generator.Generate();

        // Assert
        Assert.False(string.IsNullOrWhiteSpace(token));
    }

    [Fact]
    public void Generate_ShouldReturn64RandomBytes()
    {
        // Arrange
        var generator = CreateGenerator();

        // Act
        var token = generator.Generate();
        var decodedBytes = Convert.FromBase64String(token);

        // Assert
        Assert.Equal(64, decodedBytes.Length);
    }

    [Fact]
    public void Generate_ShouldCreateDifferentTokens()
    {
        // Arrange
        var generator = CreateGenerator();

        // Act
        var firstToken = generator.Generate();
        var secondToken = generator.Generate();

        // Assert
        Assert.NotEqual(firstToken, secondToken);
    }

    [Fact]
    public void Hash_ShouldReturnExpectedSha256Hash()
    {
        // Arrange
        var generator = CreateGenerator();
        const string token = "sample-refresh-token";

        var expectedHash = Convert.ToHexString(
            SHA256.HashData(Encoding.UTF8.GetBytes(token)));

        // Act
        var actualHash = generator.Hash(token);

        // Assert
        Assert.Equal(expectedHash, actualHash);
    }

    [Fact]
    public void Hash_SameToken_ShouldReturnSameHash()
    {
        // Arrange
        var generator = CreateGenerator();
        const string token = "same-refresh-token";

        // Act
        var firstHash = generator.Hash(token);
        var secondHash = generator.Hash(token);

        // Assert
        Assert.Equal(firstHash, secondHash);
    }

    [Fact]
    public void Hash_DifferentTokens_ShouldReturnDifferentHashes()
    {
        // Arrange
        var generator = CreateGenerator();

        // Act
        var firstHash = generator.Hash("refresh-token-1");
        var secondHash = generator.Hash("refresh-token-2");

        // Assert
        Assert.NotEqual(firstHash, secondHash);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("   ")]
    public void Hash_EmptyOrWhitespaceToken_ShouldThrowArgumentException(
        string token)
    {
        // Arrange
        var generator = CreateGenerator();

        // Act & Assert
        Assert.Throws<ArgumentException>(
            () => generator.Hash(token));
    }

    [Fact]
    public void GetExpirationDateUtc_ShouldUseConfiguredExpiration()
    {
        // Arrange
        const int expirationDays = 7;
        var generator = CreateGenerator(expirationDays);

        var beforeGeneration = DateTime.UtcNow;

        // Act
        var expiration = generator.GetExpirationDateUtc();

        var afterGeneration = DateTime.UtcNow;

        // Assert
        Assert.InRange(
            expiration,
            beforeGeneration.AddDays(expirationDays),
            afterGeneration.AddDays(expirationDays));
    }
}
