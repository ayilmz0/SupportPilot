using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Application.Common.Results;
using SupportPilot.Core.Entities;

namespace SupportPilot.Application.Features.Departments.Create;

public sealed class CreateDepartmentService
{
    private const string CacheKey = "departments:active";

    private readonly IDepartmentRepository _departmentRepository;
    private readonly IRedisService _redisService;

    public CreateDepartmentService(
        IDepartmentRepository departmentRepository,
        IRedisService redisService)
    {
        _departmentRepository = departmentRepository;
        _redisService = redisService;
    }

    public async Task<Result<Guid>> ExecuteAsync(
        CreateDepartmentRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var department = new Department(
                request.Name,
                request.Description);

            await _departmentRepository.AddAsync(
                department,
                cancellationToken);

            await _departmentRepository.SaveChangesAsync(
                cancellationToken);

            try
            {
                await _redisService.RemoveAsync(
                    CacheKey,
                    cancellationToken);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                // Cache temizlenemezse department SQL Server'da kayıtlıdır.
                // Cache süresi dolduğunda güncel veri yeniden yüklenecektir.
            }

            return Result<Guid>.Success(department.Id);
        }
        catch (ArgumentException exception)
        {
            return Result<Guid>.Failure(exception.Message);
        }
    }
}