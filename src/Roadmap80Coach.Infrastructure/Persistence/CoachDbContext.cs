using Microsoft.EntityFrameworkCore;
using Roadmap80Coach.Domain.Entities;

namespace Roadmap80Coach.Infrastructure.Persistence;

public sealed class CoachDbContext : DbContext
{
    public CoachDbContext(DbContextOptions<CoachDbContext> options) : base(options)
    {
    }

    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();
    public DbSet<RawInput> RawInputs => Set<RawInput>();
    public DbSet<RawInputAttachment> RawInputAttachments => Set<RawInputAttachment>();
    public DbSet<CommandProposal> CommandProposals => Set<CommandProposal>();
    public DbSet<WeightLog> WeightLogs => Set<WeightLog>();
    public DbSet<RunLog> RunLogs => Set<RunLog>();
    public DbSet<MealLog> MealLogs => Set<MealLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ChatMessage>(entity =>
        {
            entity.ToTable("chat_messages");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Role).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Content).HasMaxLength(4000).IsRequired();
        });

        modelBuilder.Entity<RawInput>(entity =>
        {
            entity.ToTable("raw_inputs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.SourceType).HasMaxLength(32).IsRequired();
            entity.Property(x => x.RawMessage).HasMaxLength(4000).IsRequired();
            entity.Property(x => x.CorrelationId).IsRequired();
        });

        modelBuilder.Entity<RawInputAttachment>(entity =>
        {
            entity.ToTable("raw_input_attachments");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.AttachmentType).HasMaxLength(32).IsRequired();
            entity.Property(x => x.ContentType).HasMaxLength(128).IsRequired();
            entity.Property(x => x.OriginalFileName).HasMaxLength(255).IsRequired();
            entity.Property(x => x.StorageUri).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.StorageProvider).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Sha256Hash).HasColumnName("sha256_hash").HasMaxLength(64).IsRequired();
            entity.HasOne<RawInput>()
                .WithMany()
                .HasForeignKey(x => x.RawInputId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CommandProposal>(entity =>
        {
            entity.ToTable("command_proposals");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ToolName).HasMaxLength(128).IsRequired();
            entity.Property(x => x.PayloadJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.Status).HasConversion<int>();
            entity.HasOne<RawInput>()
                .WithMany()
                .HasForeignKey(x => x.RawInputId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<WeightLog>(entity =>
        {
            entity.ToTable("weight_logs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.WeightKg).HasPrecision(6, 3);
            entity.Property(x => x.EnteredValue).HasPrecision(6, 3);
            entity.Property(x => x.EnteredUnit).HasMaxLength(8).IsRequired();
            entity.Property(x => x.Source).HasMaxLength(32).IsRequired();
        });

        modelBuilder.Entity<RunLog>(entity =>
        {
            entity.ToTable("run_logs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.EnteredDistance).HasPrecision(8, 3);
            entity.Property(x => x.EnteredDistanceUnit).HasMaxLength(12).IsRequired();
            entity.Property(x => x.EnteredDuration).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Notes).HasMaxLength(1000);
            entity.Property(x => x.Source).HasMaxLength(32).IsRequired();
            entity.Property(x => x.InferredFrom).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Confidence).HasPrecision(5, 4);
        });

        modelBuilder.Entity<MealLog>(entity =>
        {
            entity.ToTable("meal_logs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.MealType).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.ProteinG).HasPrecision(7, 2);
            entity.Property(x => x.CarbsG).HasPrecision(7, 2);
            entity.Property(x => x.FatG).HasPrecision(7, 2);
            entity.Property(x => x.Source).HasMaxLength(32).IsRequired();
            entity.Property(x => x.InferredFrom).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Confidence).HasPrecision(5, 4);
            entity.Property(x => x.Notes).HasMaxLength(1000);
        });
    }
}
