using ManagerAttendance.Enums;
using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ManagerAttendance.Configuration;

public class LeaveRequestConfiguration : IEntityTypeConfiguration<LeaveRequest>
{
    public void Configure(EntityTypeBuilder<LeaveRequest> builder)
    {
        builder.ToTable("LeaveRequests");

        builder.HasKey(lr => lr.Id);

        builder.Property(lr => lr.TotalDays)
            .HasPrecision(5, 2);

        builder.Property(lr => lr.Session)
            .HasDefaultValue(LeaveSession.FullDay);

        builder.Property(lr => lr.Reason)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(lr => lr.ApproverNotes)
            .HasMaxLength(500);

        builder.Property(lr => lr.CreatedAt)
            .HasDefaultValueSql("NOW()");

        builder.HasOne(lr => lr.Employee)
            .WithMany(e => e.LeaveRequests)
            .HasForeignKey(lr => lr.EmployeeId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(lr => lr.LeaveType)
            .WithMany()
            .HasForeignKey(lr => lr.LeaveTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(lr => lr.ManagerApprover)
            .WithMany()
            .HasForeignKey(lr => lr.ManagerApproverId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(lr => lr.DirectorApprover)
            .WithMany()
            .HasForeignKey(lr => lr.DirectorApproverId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(lr => new { lr.EmployeeId, lr.Status, lr.StartDate, lr.EndDate });
    }
}
