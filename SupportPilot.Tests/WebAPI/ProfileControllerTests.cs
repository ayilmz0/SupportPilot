using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SupportPilot.WebAPI.Controllers;
using Xunit;

namespace SupportPilot.Tests.WebAPI;

public class ProfileControllerTests
{
    private static ProfileController CreateController(
        params Claim[] claims)
    {
        var identity = new ClaimsIdentity(
            claims,
            authenticationType: "Test");

        var controller = new ProfileController
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new Microsoft.AspNetCore.Http.DefaultHttpContext
                {
                    User = new ClaimsPrincipal(identity)
                }
            }
        };

        return controller;
    }

    [Fact]
    public void GetMyProfile_WhenStandardClaimsExist_ReturnsProfile()
    {
        // Arrange
        var controller = CreateController(
            new Claim(ClaimTypes.NameIdentifier, "user-123"),
            new Claim(ClaimTypes.Email, "customer@test.com"),
            new Claim(ClaimTypes.Role, "Customer"));

        // Act
        var result = controller.GetMyProfile();

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);

        Assert.Equal(200, okResult.StatusCode);

        var value = okResult.Value!;

        Assert.Equal(
            "user-123",
            value.GetType().GetProperty("UserId")!.GetValue(value));

        Assert.Equal(
            "customer@test.com",
            value.GetType().GetProperty("Email")!.GetValue(value));

        Assert.Equal(
            "Customer",
            value.GetType().GetProperty("Role")!.GetValue(value));

        Assert.Equal(
            "Authenticated successfully.",
            value.GetType().GetProperty("Message")!.GetValue(value));
    }

    [Fact]
    public void GetMyProfile_WhenAlternativeClaimsExist_UsesFallbackClaims()
    {
        // Arrange
        var controller = CreateController(
            new Claim("sub", "user-456"),
            new Claim("email", "agent@test.com"),
            new Claim(ClaimTypes.Role, "SupportAgent"));

        // Act
        var result = controller.GetMyProfile();

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);
        var value = okResult.Value!;

        Assert.Equal(
            "user-456",
            value.GetType().GetProperty("UserId")!.GetValue(value));

        Assert.Equal(
            "agent@test.com",
            value.GetType().GetProperty("Email")!.GetValue(value));

        Assert.Equal(
            "SupportAgent",
            value.GetType().GetProperty("Role")!.GetValue(value));
    }

    [Fact]
    public void GetMyProfile_WhenBothClaimTypesExist_PrefersStandardClaims()
    {
        // Arrange
        var controller = CreateController(
            new Claim(ClaimTypes.NameIdentifier, "standard-id"),
            new Claim("sub", "fallback-id"),
            new Claim(ClaimTypes.Email, "standard@test.com"),
            new Claim("email", "fallback@test.com"),
            new Claim(ClaimTypes.Role, "Admin"));

        // Act
        var result = controller.GetMyProfile();

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);
        var value = okResult.Value!;

        Assert.Equal(
            "standard-id",
            value.GetType().GetProperty("UserId")!.GetValue(value));

        Assert.Equal(
            "standard@test.com",
            value.GetType().GetProperty("Email")!.GetValue(value));
    }

    [Fact]
    public void GetMyProfile_WhenClaimsAreMissing_ReturnsNullClaimValues()
    {
        // Arrange
        var controller = CreateController();

        // Act
        var result = controller.GetMyProfile();

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);
        var value = okResult.Value!;

        Assert.Null(
            value.GetType().GetProperty("UserId")!.GetValue(value));

        Assert.Null(
            value.GetType().GetProperty("Email")!.GetValue(value));

        Assert.Null(
            value.GetType().GetProperty("Role")!.GetValue(value));
    }

    [Fact]
    public void ProfileController_ShouldRequireAuthorization()
    {
        // Arrange
        var attribute = typeof(ProfileController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), true);

        // Assert
        Assert.NotEmpty(attribute);
    }
}
