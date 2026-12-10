using SupportPilot.Infrastructure.Security;

namespace SupportPilot.Tests.Infrastructure.Security;

public sealed class BCryptPasswordHasherTests
{
    private readonly BCryptPasswordHasher _hasher = new();

    [Fact]
    public void Hash_ValidPassword_ShouldReturnHashedPassword()
    {
        // Arrange
        const string password = "StrongPassword123!";

        // Act
        var hash = _hasher.Hash(password);

        // Assert
        Assert.False(string.IsNullOrWhiteSpace(hash));
        Assert.NotEqual(password, hash);
    }

    [Fact]
    public void Verify_CorrectPassword_ShouldReturnTrue()
    {
        // Arrange
        const string password = "StrongPassword123!";
        var hash = _hasher.Hash(password);

        // Act
        var result = _hasher.Verify(password, hash);

        // Assert
        Assert.True(result);
    }

    [Fact]
    public void Verify_IncorrectPassword_ShouldReturnFalse()
    {
        // Arrange
        var hash = _hasher.Hash("StrongPassword123!");

        // Act
        var result = _hasher.Verify("WrongPassword123!", hash);

        // Assert
        Assert.False(result);
    }

    [Fact]
    public void Hash_SamePassword_ShouldGenerateDifferentHashes()
    {
        // Arrange
        const string password = "StrongPassword123!";

        // Act
        var firstHash = _hasher.Hash(password);
        var secondHash = _hasher.Hash(password);

        // Assert
        Assert.NotEqual(firstHash, secondHash);

        Assert.True(_hasher.Verify(password, firstHash));
        Assert.True(_hasher.Verify(password, secondHash));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("   ")]
    public void Hash_EmptyOrWhitespacePassword_ShouldThrowArgumentException(
        string password)
    {
        // Arrange & Act & Assert
        Assert.Throws<ArgumentException>(
            () => _hasher.Hash(password));
    }

    [Theory]
    [InlineData("", "some-password-hash")]
    [InlineData(" ", "some-password-hash")]
    [InlineData("some-password", "")]
    [InlineData("some-password", " ")]
    public void Verify_EmptyOrWhitespaceArguments_ShouldThrowArgumentException(
        string password,
        string passwordHash)
    {
        // Arrange & Act & Assert
        Assert.Throws<ArgumentException>(
            () => _hasher.Verify(password, passwordHash));
    }
}
