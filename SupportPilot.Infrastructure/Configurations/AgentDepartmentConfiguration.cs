using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using SupportPilot.Core.Entities;

namespace SupportPilot.Infrastructure.Configurations;

public sealed class AgentDepartmentConfiguration
    : IEntityTypeConfiguration<AgentDepartment>
{
    public void Configure(EntityTypeBuilder<AgentDepartment> builder)
    {
        builder.ToTable("AgentDepartments");

        builder.HasKey(x => new { x.UserId, x.DepartmentId });

        builder.HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(x => x.Department)
            .WithMany()
            .HasForeignKey(x => x.DepartmentId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => x.DepartmentId);
    }
}
