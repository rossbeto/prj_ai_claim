using Microsoft.EntityFrameworkCore;

namespace ClaimsAssist.Infrastructure.Persistence;

/// <summary>PostgreSQL: the system of record (policies, claims, audit events). D-10.</summary>
internal sealed class ClaimsDbContext(DbContextOptions<ClaimsDbContext> options) : DbContext(options)
{
    public const string ClaimNumberSequence = "claim_number_seq";

    public DbSet<PolicyRow> Policies => Set<PolicyRow>();

    public DbSet<ClaimRow> Claims => Set<ClaimRow>();

    public DbSet<ClaimEventRow> ClaimEvents => Set<ClaimEventRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasSequence<long>(ClaimNumberSequence);

        modelBuilder.Entity<PolicyRow>(p =>
        {
            p.ToTable("policies");
            p.HasKey(x => x.Id);
            p.HasIndex(x => x.PolicyNumber).IsUnique();
            p.Property(x => x.PolicyNumber).HasMaxLength(32);
            p.Property(x => x.HolderName).HasMaxLength(200);
            p.Property(x => x.HolderEmail).HasMaxLength(200);
            p.Property(x => x.Product).HasMaxLength(16);
            p.Property(x => x.Status).HasMaxLength(16);
            p.Property(x => x.Currency).HasMaxLength(3).IsFixedLength();
            p.Property(x => x.CoverageLimit).HasPrecision(14, 2);
            p.Property(x => x.Deductible).HasPrecision(14, 2);
        });

        modelBuilder.Entity<ClaimRow>(c =>
        {
            c.ToTable("claims");
            c.HasKey(x => x.Id);
            c.HasIndex(x => x.ClaimNumber).IsUnique();
            c.HasIndex(x => new { x.Status, x.ReportedAt });
            c.HasOne<PolicyRow>().WithMany().HasForeignKey(x => x.PolicyId).OnDelete(DeleteBehavior.Restrict);
            c.Property(x => x.ClaimNumber).HasMaxLength(20);
            c.Property(x => x.Status).HasMaxLength(24);
            c.Property(x => x.TriageOutcome).HasMaxLength(16);
            c.Property(x => x.Suggestion).HasColumnType("jsonb");
            c.Property(x => x.Triage).HasColumnType("jsonb");
            c.Property(x => x.Final).HasColumnType("jsonb");
            c.Property(x => x.DecidedBy).HasMaxLength(120);
            c.Property(x => x.Version).IsRowVersion();   // Npgsql maps a uint row version to the system column xmin
        });

        modelBuilder.Entity<ClaimEventRow>(e =>
        {
            e.ToTable("claim_events");
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).UseIdentityAlwaysColumn();
            e.HasIndex(x => new { x.ClaimId, x.Id });
            e.HasOne<ClaimRow>().WithMany().HasForeignKey(x => x.ClaimId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Actor).HasMaxLength(120);
            e.Property(x => x.Type).HasMaxLength(40);
            e.Property(x => x.Data).HasColumnType("jsonb");
        });
    }
}
