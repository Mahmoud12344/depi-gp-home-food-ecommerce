using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using depiR5gp.Models.Support;

namespace depiR5gp.Configurations.Support;

public class SupportCaseStatusHistoryConfiguration : IEntityTypeConfiguration<SupportCaseStatusHistory>
{
    public void Configure(EntityTypeBuilder<SupportCaseStatusHistory> builder)
    {
        builder.ToTable("SupportCaseStatusHistories");
        builder.HasKey(h => h.Id);
        builder.Property(h => h.Id).HasColumnName("id");
        builder.Property(h => h.SupportCaseId).HasColumnName("support_case_id").IsRequired();
        builder.Property(h => h.Status).HasColumnName("status").HasMaxLength(30).IsRequired();
        builder.Property(h => h.ChangedByUserId).HasColumnName("changed_by_user_id");
        builder.Property(h => h.Note).HasColumnName("note").HasMaxLength(2000);
        builder.Property(h => h.ChangedAt).HasColumnName("changed_at").HasColumnType("datetime2");

        builder.HasOne(h => h.SupportCase).WithMany(s => s.StatusHistory)
            .HasForeignKey(h => h.SupportCaseId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne(h => h.ChangedByUser).WithMany()
            .HasForeignKey(h => h.ChangedByUserId).OnDelete(DeleteBehavior.Restrict);
    }
}