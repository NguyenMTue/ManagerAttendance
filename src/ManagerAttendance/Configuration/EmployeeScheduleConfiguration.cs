using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ManagerAttendance.Configuration;

public class EmployeeScheduleConfiguration : IEntityTypeConfiguration<EmployeeSchedule>
{
    public void Configure(EntityTypeBuilder<EmployeeSchedule> builder)
    {
        builder.ToTable("EmployeeSchedules");

        builder.HasKey(s => s.Id);

        builder.Property(s => s.IsWorkingDay)
            .HasDefaultValue(true);

        builder.Property(s => s.Notes)
            .HasMaxLength(500);

        builder.Property(s => s.CreatedAt)
            .HasDefaultValueSql("NOW()");

        builder.HasOne(s => s.Employee)
            .WithMany(e => e.EmployeeSchedules)
            .HasForeignKey(s => s.EmployeeId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(s => s.WorkShift)
            .WithMany(w => w.EmployeeSchedules)
            .HasForeignKey(s => s.WorkShiftId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(s => new { s.EmployeeId, s.EffectiveFrom, s.EffectiveTo });
    }
}
