using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ManagerAttendance.Configuration;

public class AttendanceRecordConfiguration : IEntityTypeConfiguration<AttendanceRecord>
{
    public void Configure(EntityTypeBuilder<AttendanceRecord> builder)
    {
        builder.ToTable("AttendanceRecords");

        builder.HasKey(a => a.Id);

        builder.Property(a => a.ArrivalTime)
            .IsRequired();

        builder.Property(a => a.WorkingHours)
            .HasPrecision(5, 2);

        builder.Property(a => a.OvertimeHours)
            .HasPrecision(5, 2);

        builder.Property(a => a.Notes)
            .HasMaxLength(500);

        builder.Property(a => a.CheckInIp)
            .HasMaxLength(64);

        builder.Property(a => a.CheckOutIp)
            .HasMaxLength(64);

        builder.Property(a => a.LocationValidationStatus)
            .HasDefaultValue(LocationValidationStatus.NotRequired);

        builder.Property(a => a.CreatedAt)
            .HasDefaultValueSql("NOW()");

        builder.HasOne(a => a.Employee)
            .WithMany(e => e.AttendanceRecords)
            .HasForeignKey(a => a.EmployeeId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(a => a.WorkShift)
            .WithMany()
            .HasForeignKey(a => a.WorkShiftId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(a => new { a.EmployeeId, a.ArrivalTime });
        builder.HasIndex(a => a.ArrivalTime);
        builder.HasIndex(a => a.WorkShiftId);
    }
}
