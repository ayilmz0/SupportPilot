using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.WebAPI.Controllers;
using Xunit;

namespace SupportPilot.Tests.WebAPI;

public class RedisTestControllerTests
{
    private readonly IRedisService _redisService;
    private readonly RedisTestController _controller;

    public RedisTestControllerTests()
    {
        _redisService = Substitute.For<IRedisService>();

        _controller = new RedisTestController(_redisService)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext()
            }
        };
    }

    [Fact]
    public async Task Set_ShouldSaveValueToRedis_AndReturnOk()
    {
        // Act
        var result = await _controller.Set();

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);

        Assert.Equal(200, okResult.StatusCode);

        await _redisService.Received(1).SetAsync(
            "supportpilot:test",
            "Redis is working!",
            TimeSpan.FromMinutes(5));
    }

    [Fact]
    public async Task Get_WhenKeyExists_ShouldReturnOkWithValue()
    {
        // Arrange
        _redisService
            .GetAsync("supportpilot:test")
            .Returns("Redis is working!");

        // Act
        var result = await _controller.Get();

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);

        Assert.Equal(200, okResult.StatusCode);

        await _redisService.Received(1)
            .GetAsync("supportpilot:test");
    }

    [Fact]
    public async Task Get_WhenKeyDoesNotExist_ShouldReturnNotFound()
    {
        // Arrange
        _redisService
            .GetAsync("supportpilot:test")
            .Returns((string?)null);

        // Act
        var result = await _controller.Get();

        // Assert
        var notFoundResult = Assert.IsType<NotFoundObjectResult>(result);

        Assert.Equal(404, notFoundResult.StatusCode);

        await _redisService.Received(1)
            .GetAsync("supportpilot:test");
    }

    [Fact]
    public async Task Delete_ShouldRemoveKeyFromRedis_AndReturnOk()
    {
        // Act
        var result = await _controller.Delete();

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);

        Assert.Equal(200, okResult.StatusCode);

        await _redisService.Received(1)
            .RemoveAsync("supportpilot:test");
    }

    [Fact]
    public async Task Exists_ShouldReturnOkWithExistenceResult()
    {
        // Arrange
        _redisService
            .ExistsAsync("supportpilot:test")
            .Returns(true);

        // Act
        var result = await _controller.Exists();

        // Assert
        var okResult = Assert.IsType<OkObjectResult>(result);

        Assert.Equal(200, okResult.StatusCode);

        await _redisService.Received(1)
            .ExistsAsync("supportpilot:test");
    }

    [Fact]
    public void RedisTestController_ShouldRequireAuthorization()
    {
        // Arrange
        var attributes = typeof(RedisTestController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), true);

        // Assert
        Assert.NotEmpty(attributes);
    }
}
