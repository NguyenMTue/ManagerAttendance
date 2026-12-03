using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ManagerAttendance.Configuration;

public class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.ToTable("Employees");

        builder.HasKey(e => e.Id);

        // TPH (Table-Per-Hierarchy) Strategy
        builder.HasDiscriminator<string>("EmployeeType")
            .HasValue<Developer>("Developer")
            .HasValue<QA>("QA")
            .HasValue<Manager>("Manager");

        builder.Property(e => e.EmployeeCode)
            .HasMaxLength(30);

        builder.Property(e => e.FirstName)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(e => e.LastName)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(e => e.Email)
            .IsRequired()
            .HasMaxLength(256);

        builder.Property(e => e.PhoneNumber)
            .HasMaxLength(30);

        builder.Property(e => e.Address)
            .HasMaxLength(500);

        builder.Property(e => e.AvatarUrl)
            .HasMaxLength(500);

        builder.Property(e => e.EmploymentStatus)
            .HasDefaultValue(EmploymentStatus.Active);

        builder.Property(e => e.IsActive)
            .HasDefaultValue(true);

        builder.Property(e => e.CreatedAt)
            .HasDefaultValueSql("NOW()");

        builder.HasOne(e => e.DepartmentEntity)
            .WithMany(d => d.Employees)
            .HasForeignKey(e => e.DepartmentId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(e => e.Position)
            .WithMany(p => p.Employees)
            .HasForeignKey(e => e.PositionId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(e => e.DirectManager)
            .WithMany(e => e.Subordinates)
            .HasForeignKey(e => e.DirectManagerId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(e => e.Email)
            .IsUnique();

        builder.HasIndex(e => e.EmployeeCode)
            .IsUnique();

        builder.HasIndex(e => e.UserId);
        builder.HasIndex(e => e.DepartmentId);
        builder.HasIndex(e => e.PositionId);
        builder.HasIndex(e => e.DirectManagerId);
        builder.HasIndex(e => new { e.Department, e.IsActive });
    }
}
