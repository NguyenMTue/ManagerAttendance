using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ManagerAttendance.Configuration;

public class OvertimeRequestConfiguration : IEntityTypeConfiguration<OvertimeRequest>
{
    public void Configure(EntityTypeBuilder<OvertimeRequest> builder)
    {
        builder.ToTable("OvertimeRequests");

        builder.HasKey(ot => ot.Id);

        builder.Property(ot => ot.PlannedHours)
            .HasPrecision(5, 2);

        builder.Property(ot => ot.ActualHours)
            .HasPrecision(5, 2);

        builder.Property(ot => ot.Reason)
            .IsRequired()
            .HasMaxLength(500);

        builder.Property(ot => ot.ApproverNotes)
            .HasMaxLength(500);

        builder.Property(ot => ot.CreatedAt)
            .HasDefaultValueSql("NOW()");

        builder.HasOne(ot => ot.Employee)
            .WithMany(e => e.OvertimeRequests)
            .HasForeignKey(ot => ot.EmployeeId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(ot => ot.Approver)
            .WithMany()
            .HasForeignKey(ot => ot.ApproverId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(ot => new { ot.EmployeeId, ot.WorkDate, ot.Status });
    }
}
