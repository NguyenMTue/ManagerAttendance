using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ManagerAttendance.Configuration;

public class LeaveBalanceConfiguration : IEntityTypeConfiguration<LeaveBalance>
{
    public void Configure(EntityTypeBuilder<LeaveBalance> builder)
    {
        builder.ToTable("LeaveBalances");

        builder.HasKey(lb => lb.Id);

        builder.Property(lb => lb.EntitledDays)
            .HasPrecision(5, 2);

        builder.Property(lb => lb.CarriedOverDays)
            .HasPrecision(5, 2)
            .HasDefaultValue(0m);

        builder.Property(lb => lb.UsedDays)
            .HasPrecision(5, 2);

        builder.Ignore(lb => lb.RemainingDays);

        builder.Property(lb => lb.UpdatedAt)
            .HasDefaultValueSql("NOW()");

        builder.HasOne(lb => lb.Employee)
            .WithMany(e => e.LeaveBalances)
            .HasForeignKey(lb => lb.EmployeeId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(lb => lb.LeaveType)
            .WithMany()
            .HasForeignKey(lb => lb.LeaveTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(lb => new { lb.EmployeeId, lb.LeaveTypeId, lb.Year })
            .IsUnique();
    }
}
