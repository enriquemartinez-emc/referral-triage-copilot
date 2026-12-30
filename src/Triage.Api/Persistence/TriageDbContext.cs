using Microsoft.EntityFrameworkCore;

namespace Triage.Api.Persistence;

public sealed class TriageDbContext(DbContextOptions<TriageDbContext> options) : DbContext(options)
{
    public DbSet<Referral> Referrals => Set<Referral>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<Referral>(referral =>
        {
            referral.Property(r => r.Id).HasMaxLength(40);
            referral.Property(r => r.PatientId).HasMaxLength(40);
            referral.Property(r => r.Subject).HasMaxLength(200);
            referral.Property(r => r.From).HasMaxLength(200);
            referral.Property(r => r.Status).HasConversion<string>().HasMaxLength(40);
            referral.HasIndex(r => r.ReceivedAt);
        });
}
