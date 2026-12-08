using Microsoft.EntityFrameworkCore;
using SupportPilot.Application.Common.Interfaces;
using SupportPilot.Core.Entities;
using SupportPilot.Core.Enums;
using SupportPilot.Infrastructure.Data;

namespace SupportPilot.Infrastructure.Data.Seed;

public static class DevelopmentDataSeeder
{
    public static async Task SeedAsync(
        AppDbContext context,
        IPasswordHasher passwordHasher,
        string adminPassword,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(adminPassword))
            throw new InvalidOperationException(
                "Development admin password is missing.");

        if (System.Text.Encoding.UTF8.GetByteCount(adminPassword) > 72)
            throw new InvalidOperationException(
                "Development admin password cannot exceed 72 UTF-8 bytes.");

        if (!await context.Departments.AnyAsync(cancellationToken))
        {
            var department = new Department(
                "Technical Support",
                "Technical support requests");

            await context.Departments.AddAsync(
                department,
                cancellationToken);
        }

        if (!await context.Users.AnyAsync(
            user => user.Email == "customer@supportpilot.local",
            cancellationToken))
        {
            var customer = new User(
                "Test",
                "Customer",
                "customer@supportpilot.local");

            await context.Users.AddAsync(
                customer,
                cancellationToken);
        }

        if (!await context.Users.AnyAsync(
            user => user.Email == "admin@supportpilot.local",
            cancellationToken))
        {
            var admin = new User(
                "Development",
                "Admin",
                "admin@supportpilot.local",
                UserRole.Admin);

            admin.SetPasswordHash(
                passwordHasher.Hash(adminPassword));

            await context.Users.AddAsync(
                admin,
                cancellationToken);
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
