using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ManagerAttendance.Configuration;

public class WorkShiftConfiguration : IEntityTypeConfiguration<WorkShift>
{
    public void Configure(EntityTypeBuilder<WorkShift> builder)
    {
        builder.ToTable("WorkShifts");

        builder.HasKey(w => w.Id);

        builder.Property(w => w.Code)
            .IsRequired()
            .HasMaxLength(30);

        builder.Property(w => w.Name)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(w => w.GracePeriodMinutes)
            .HasDefaultValue(15);

        builder.Property(w => w.IsOvernight)
            .HasDefaultValue(false);

        builder.Property(w => w.IsActive)
            .HasDefaultValue(true);

        builder.Property(w => w.CreatedAt)
            .HasDefaultValueSql("NOW()");

        builder.HasIndex(w => w.Code)
            .IsUnique();
    }
}
