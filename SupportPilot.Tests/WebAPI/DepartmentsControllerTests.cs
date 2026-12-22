using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using NSubstitute;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Application.Features.Departments.Deactivate;
using SupportPilot.Application.Features.Departments.GetAll;
using SupportPilot.Application.Features.Departments.Update;
using SupportPilot.Core.Entities;
using SupportPilot.WebAPI.Controllers;
using SupportPilot.Application.Features.Departments.Create;

namespace SupportPilot.Tests.WebAPI;

public class DepartmentsControllerTests
{
    [Fact]
    public async Task GetAll_WhenCalled_Returns200AndDepartments()
    {
        var context = CreateContext();

        var departments = new List<Department>
        {
            new("Technical Support", "Technical issues"),
            new("Billing", "Payment issues")
        };

        context.RedisService
            .GetAsync(
                "departments:active",
                Arg.Any<CancellationToken>())
            .Returns((string?)null);

        context.DepartmentRepository
            .GetAllActiveAsync(Arg.Any<CancellationToken>())
            .Returns(departments);

        var result = await context.Controller.GetAll(
            CancellationToken.None);

        var okResult = Assert.IsType<OkObjectResult>(result);

        var items = Assert.IsAssignableFrom<IReadOnlyList<object>>(
            okResult.Value);

        Assert.Equal(2, items.Count);

        await context.DepartmentRepository.Received(1)
            .GetAllActiveAsync(Arg.Any<CancellationToken>());

        await context.RedisService.Received(1).SetAsync(
            "departments:active",
            Arg.Any<string>(),
            Arg.Any<TimeSpan>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_WhenSuccessful_Returns200()
    {
        var context = CreateContext();
        var department = new Department(
            "Technical Support",
            "Old description");

        context.DepartmentRepository
            .GetByIdAsync(
                department.Id,
                Arg.Any<CancellationToken>())
            .Returns(department);

        var request = new UpdateDepartmentRequest(
            "Customer Support",
            "New description");

        var result = await context.Controller.Update(
            department.Id,
            request,
            CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);

        Assert.Equal("Customer Support", department.Name);
        Assert.Equal("New description", department.Description);

        await context.DepartmentRepository.Received(1).UpdateAsync(
            department,
            Arg.Any<CancellationToken>());

        await context.DepartmentRepository.Received(1)
            .SaveChangesAsync(Arg.Any<CancellationToken>());

        await context.RedisService.Received(1).RemoveAsync(
            "departments:active",
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_WhenDepartmentDoesNotExist_Returns404()
    {
        var context = CreateContext();
        var departmentId = Guid.NewGuid();

        context.DepartmentRepository
            .GetByIdAsync(
                departmentId,
                Arg.Any<CancellationToken>())
            .Returns((Department?)null);

        var request = new UpdateDepartmentRequest(
            "Customer Support",
            "Description");

        var result = await context.Controller.Update(
            departmentId,
            request,
            CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result);

        Assert.Equal("Department not found.", notFound.Value);

        await context.DepartmentRepository.DidNotReceive().UpdateAsync(
            Arg.Any<Department>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_WhenNameIsInvalid_Returns400()
    {
        var context = CreateContext();
        var department = new Department(
            "Technical Support",
            "Description");

        context.DepartmentRepository
            .GetByIdAsync(
                department.Id,
                Arg.Any<CancellationToken>())
            .Returns(department);

        var request = new UpdateDepartmentRequest(
            "",
            "New description");

        var result = await context.Controller.Update(
            department.Id,
            request,
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);

        Assert.Contains(
            "Department name cannot be empty.",
            badRequest.Value!.ToString());
    }

    [Fact]
    public async Task Deactivate_WhenSuccessful_Returns200()
    {
        var context = CreateContext();
        var department = new Department(
            "Technical Support",
            "Description");

        context.DepartmentRepository
            .GetByIdAsync(
                department.Id,
                Arg.Any<CancellationToken>())
            .Returns(department);

        var result = await context.Controller.Deactivate(
            department.Id,
            CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);

        Assert.False(department.IsActive);

        await context.DepartmentRepository.Received(1).UpdateAsync(
            department,
            Arg.Any<CancellationToken>());

        await context.DepartmentRepository.Received(1)
            .SaveChangesAsync(Arg.Any<CancellationToken>());

        await context.RedisService.Received(1).RemoveAsync(
            "departments:active",
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Deactivate_WhenDepartmentDoesNotExist_Returns404()
    {
        var context = CreateContext();
        var departmentId = Guid.NewGuid();

        context.DepartmentRepository
            .GetByIdAsync(
                departmentId,
                Arg.Any<CancellationToken>())
            .Returns((Department?)null);

        var result = await context.Controller.Deactivate(
            departmentId,
            CancellationToken.None);

        var notFound = Assert.IsType<NotFoundObjectResult>(result);

        Assert.Equal("Department not found.", notFound.Value);

        await context.DepartmentRepository.DidNotReceive().UpdateAsync(
            Arg.Any<Department>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Deactivate_WhenAlreadyInactive_Returns400()
    {
        var context = CreateContext();
        var department = new Department(
            "Technical Support",
            "Description");

        department.Deactivate();

        context.DepartmentRepository
            .GetByIdAsync(
                department.Id,
                Arg.Any<CancellationToken>())
            .Returns(department);

        var result = await context.Controller.Deactivate(
            department.Id,
            CancellationToken.None);

        var badRequest = Assert.IsType<BadRequestObjectResult>(result);

        Assert.Equal("Department is already inactive.", badRequest.Value);

        await context.DepartmentRepository.DidNotReceive().UpdateAsync(
            Arg.Any<Department>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Controller_HasAuthorizeAttribute()
    {
        var attribute = typeof(DepartmentsController)
            .GetCustomAttributes(typeof(AuthorizeAttribute), true)
            .FirstOrDefault();

        Assert.NotNull(attribute);
    }

    private static TestContext CreateContext()
    {
        var departmentRepository =
            Substitute.For<IDepartmentRepository>();

        var redisService =
            Substitute.For<IRedisService>();

        var logger =
            Substitute.For<ILogger<DepartmentService>>();

        var getAllService = new DepartmentService(
            departmentRepository,
            redisService,
            logger);

        var updateService = new UpdateDepartmentService(
            departmentRepository,
            redisService);

        var deactivateService = new DeactivateDepartmentService(
            departmentRepository,
            redisService);

        var createService = new CreateDepartmentService(
            departmentRepository,
            redisService);

        var controller = new DepartmentsController(
            getAllService,
            updateService,
            deactivateService,
            createService);

        controller.ControllerContext = new ControllerContext
        {
            HttpContext = new DefaultHttpContext()
        };

        return new TestContext(
            controller,
            departmentRepository,
            redisService);
    }

    private sealed record TestContext(
        DepartmentsController Controller,
        IDepartmentRepository DepartmentRepository,
        IRedisService RedisService);
}
