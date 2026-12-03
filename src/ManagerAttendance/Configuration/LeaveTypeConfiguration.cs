using ManagerAttendance.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ManagerAttendance.Configuration;

public class LeaveTypeConfiguration : IEntityTypeConfiguration<LeaveType>
{
    public void Configure(EntityTypeBuilder<LeaveType> builder)
    {
        builder.ToTable("LeaveTypes");

        builder.HasKey(lt => lt.Id);

        builder.Property(lt => lt.Code)
            .IsRequired()
            .HasMaxLength(30);

        builder.Property(lt => lt.Name)
            .IsRequired()
            .HasMaxLength(150);

        builder.Property(lt => lt.Description)
            .HasMaxLength(500);

        builder.Property(lt => lt.IsPaid)
            .HasDefaultValue(true);

        builder.Property(lt => lt.RequiresBalance)
            .HasDefaultValue(true);

        builder.Property(lt => lt.IsActive)
            .HasDefaultValue(true);

        builder.Property(lt => lt.CreatedAt)
            .HasDefaultValueSql("NOW()");

        builder.HasIndex(lt => lt.Code)
            .IsUnique();
    }
}
