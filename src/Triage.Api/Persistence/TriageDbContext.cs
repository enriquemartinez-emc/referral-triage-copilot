using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Triage.Core.Letters;

namespace Triage.Api.Persistence;

public sealed class TriageDbContext(DbContextOptions<TriageDbContext> options) : DbContext(options)
{
    public DbSet<Referral> Referrals => Set<Referral>();

    public DbSet<LetterPdf> Pdfs => Set<LetterPdf>();

    public DbSet<TriageEvent> Events => Set<TriageEvent>();

    public DbSet<WorkflowCheckpoint> Checkpoints => Set<WorkflowCheckpoint>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Referral>(referral =>
        {
            referral.Property(r => r.Id).HasMaxLength(40);
            referral.Property(r => r.PatientId).HasMaxLength(40);
            referral.Property(r => r.Subject).HasMaxLength(200);
            referral.Property(r => r.From).HasMaxLength(200);
            referral.Property(r => r.Status).HasConversion<string>().HasMaxLength(40);
            referral.Property(r => r.Outcome).HasConversion<string>().HasMaxLength(40);
            referral.Property(r => r.Urgency).HasConversion<string>().HasMaxLength(40);
            referral.Property(r => r.SessionId).HasMaxLength(40);
            StoreAsJson(referral.Property(r => r.Review));
            StoreAsJson(referral.Property(r => r.Decision));
            referral.HasIndex(r => r.ReceivedAt);
        });

        modelBuilder.Entity<LetterPdf>(pdf =>
        {
            pdf.HasKey(p => p.ReferralId);
            pdf.HasOne<Referral>().WithOne().HasForeignKey<LetterPdf>(p => p.ReferralId);
            pdf.Property(p => p.Words)
                .HasColumnType("jsonb")
                .HasConversion(
                    words => JsonSerializer.Serialize(words, JsonSerializerOptions.Web),
                    json =>
                        JsonSerializer.Deserialize<List<LetterWord>>(
                            json,
                            JsonSerializerOptions.Web
                        )!,
                    // Words are written once and never changed, so comparing references is enough.
                    new ValueComparer<IReadOnlyList<LetterWord>>(
                        (a, b) => ReferenceEquals(a, b),
                        words => words.Count,
                        words => words
                    )
                );
        });

        modelBuilder.Entity<TriageEvent>(triageEvent =>
        {
            triageEvent.Property(e => e.Status).HasConversion<string>().HasMaxLength(40);
            triageEvent.Property(e => e.Model).HasMaxLength(200);
            triageEvent.Property(e => e.Error).HasMaxLength(200);
            StoreAsJson(triageEvent.Property(e => e.Review));
            StoreAsJson(triageEvent.Property(e => e.Decision));
            triageEvent.HasOne<Referral>().WithMany().HasForeignKey(e => e.ReferralId);
        });

        modelBuilder.Entity<WorkflowCheckpoint>(checkpoint =>
        {
            checkpoint.Property(c => c.SessionId).HasMaxLength(40);
            checkpoint.Property(c => c.CheckpointId).HasMaxLength(40);
            checkpoint.Property(c => c.ParentId).HasMaxLength(40);
            // Plain json, not jsonb: jsonb reorders properties, which breaks polymorphic type markers.
            checkpoint.Property(c => c.State).HasColumnType("json");
            checkpoint.HasIndex(c => new { c.SessionId, c.CheckpointId }).IsUnique();
        });
    }

    private static void StoreAsJson<T>(PropertyBuilder<T?> property)
        where T : class =>
        property
            .HasColumnType("jsonb")
            .HasConversion(
                value => JsonSerializer.Serialize(value, JsonSerializerOptions.Web),
                json => JsonSerializer.Deserialize<T>(json, JsonSerializerOptions.Web)
            );
}
