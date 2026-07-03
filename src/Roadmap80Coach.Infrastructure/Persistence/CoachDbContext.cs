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
    public DbSet<DraftProposal> DraftProposals => Set<DraftProposal>();
    public DbSet<CommandProposal> CommandProposals => Set<CommandProposal>();
    public DbSet<WeightLog> WeightLogs => Set<WeightLog>();
    public DbSet<RunLog> RunLogs => Set<RunLog>();
    public DbSet<MealLog> MealLogs => Set<MealLog>();
    public DbSet<CaptureLog> CaptureLogs => Set<CaptureLog>();
    public DbSet<FrictionLog> FrictionLogs => Set<FrictionLog>();
    public DbSet<ReasoningSession> ReasoningSessions => Set<ReasoningSession>();
    public DbSet<ReasoningTraceEvent> ReasoningTraceEvents => Set<ReasoningTraceEvent>();
    public DbSet<ToolInvocation> ToolInvocations => Set<ToolInvocation>();
    public DbSet<ToolResult> ToolResults => Set<ToolResult>();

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
            entity.Property(x => x.Origin).HasMaxLength(32).IsRequired().HasDefaultValue(DataOrigins.RealUser);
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

        modelBuilder.Entity<DraftProposal>(entity =>
        {
            entity.ToTable("draft_proposals");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Capability).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Target).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.Property(x => x.StructuredFieldsJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.Narrative).HasMaxLength(2000);
            entity.Property(x => x.ResolvedContextJson).HasColumnType("jsonb");
            entity.Property(x => x.CompletionDiagnosticsJson).HasColumnType("jsonb");
            entity.Property(x => x.ValidationResultJson).HasColumnType("jsonb");
            entity.Property(x => x.ReasoningTraceJson).HasColumnType("jsonb").IsRequired();
            entity.HasOne<RawInput>()
                .WithMany()
                .HasForeignKey(x => x.RawInputId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<CommandProposal>()
                .WithMany()
                .HasForeignKey(x => x.CommandProposalId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<CommandProposal>(entity =>
        {
            entity.ToTable("command_proposals");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ToolName).HasMaxLength(128).IsRequired();
            entity.Property(x => x.PayloadJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.CanonicalProposalJson).HasColumnType("jsonb");
            entity.Property(x => x.PlannerSource).HasMaxLength(32).IsRequired().HasDefaultValue("rule_based");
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
            entity.Property(x => x.Origin).HasMaxLength(32).IsRequired().HasDefaultValue(DataOrigins.RealUser);
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired().HasDefaultValue("active");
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
            entity.Property(x => x.Origin).HasMaxLength(32).IsRequired().HasDefaultValue(DataOrigins.RealUser);
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired().HasDefaultValue("active");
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
            entity.Property(x => x.Origin).HasMaxLength(32).IsRequired().HasDefaultValue(DataOrigins.RealUser);
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired().HasDefaultValue("active");
            entity.Property(x => x.InferredFrom).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Confidence).HasPrecision(5, 4);
            entity.Property(x => x.Notes).HasMaxLength(1000);
        });

        modelBuilder.Entity<CaptureLog>(entity =>
        {
            entity.ToTable("capture_logs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.EntryType).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Title).HasMaxLength(128).IsRequired();
            entity.Property(x => x.Details).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.Amount).HasPrecision(10, 3);
            entity.Property(x => x.Unit).HasMaxLength(32);
            entity.Property(x => x.Source).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Origin).HasMaxLength(32).IsRequired().HasDefaultValue(DataOrigins.RealUser);
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired().HasDefaultValue("active");
            entity.Property(x => x.InferredFrom).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Confidence).HasPrecision(5, 4);
        });

        modelBuilder.Entity<FrictionLog>(entity =>
        {
            entity.ToTable("friction_logs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Type).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Title).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.Area).HasMaxLength(64);
            entity.Property(x => x.Severity).HasMaxLength(32).IsRequired().HasDefaultValue("medium");
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired().HasDefaultValue("open");
        });

        modelBuilder.Entity<ReasoningSession>(entity =>
        {
            entity.ToTable("reasoning_sessions");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.Property(x => x.EvidenceSummary).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.ProposalDecision).HasMaxLength(32);
            entity.Property(x => x.DiagnosticsJson).HasColumnType("jsonb");
            entity.HasOne<RawInput>()
                .WithMany()
                .HasForeignKey(x => x.RawInputId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<CommandProposal>()
                .WithMany()
                .HasForeignKey(x => x.CommandProposalId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ReasoningTraceEvent>(entity =>
        {
            entity.ToTable("reasoning_trace_events");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Stage).HasMaxLength(64).IsRequired();
            entity.Property(x => x.Capability).HasMaxLength(128).IsRequired();
            entity.Property(x => x.InputSummary).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.OutputSummary).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.Property(x => x.DiagnosticsJson).HasColumnType("jsonb");
            entity.Property(x => x.AiModel).HasMaxLength(128);
            entity.Property(x => x.Confidence).HasPrecision(5, 4);
            entity.Property(x => x.Error).HasMaxLength(2000);
            entity.HasOne<ReasoningSession>()
                .WithMany()
                .HasForeignKey(x => x.ReasoningSessionId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.ReasoningSessionId, x.Sequence });
        });

        modelBuilder.Entity<ToolInvocation>(entity =>
        {
            entity.ToTable("tool_invocations");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ToolName).HasMaxLength(128).IsRequired();
            entity.Property(x => x.ToolVersion).HasMaxLength(32).IsRequired();
            entity.Property(x => x.Capability).HasMaxLength(128).IsRequired();
            entity.Property(x => x.Actor).HasMaxLength(64).IsRequired();
            entity.Property(x => x.InputJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.InputSummary).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.Property(x => x.DiagnosticsJson).HasColumnType("jsonb");
            entity.Property(x => x.Error).HasMaxLength(2000);
            entity.HasOne<ReasoningSession>()
                .WithMany()
                .HasForeignKey(x => x.ReasoningSessionId)
                // Tool invocations are durable audit records, so deleting a reasoning session must not cascade-delete them.
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<DraftProposal>()
                .WithMany()
                .HasForeignKey(x => x.DraftProposalId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<CommandProposal>()
                .WithMany()
                .HasForeignKey(x => x.CommandProposalId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<RawInput>()
                .WithMany()
                .HasForeignKey(x => x.RawInputId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => new { x.ReasoningSessionId, x.Sequence });
            entity.HasIndex(x => x.ToolName);
            entity.HasIndex(x => x.Status);
            entity.HasIndex(x => x.StartedAtUtc);
        });

        modelBuilder.Entity<ToolResult>(entity =>
        {
            entity.ToTable("tool_results");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Status).HasMaxLength(32).IsRequired();
            entity.Property(x => x.OutputJson).HasColumnType("jsonb").IsRequired();
            entity.Property(x => x.OutputSummary).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.ObservationsJson).HasColumnType("jsonb");
            entity.Property(x => x.CreatedObjectType).HasMaxLength(64);
            entity.Property(x => x.UpdatedObjectType).HasMaxLength(64);
            entity.Property(x => x.ValidationErrorsJson).HasColumnType("jsonb");
            entity.Property(x => x.WarningsJson).HasColumnType("jsonb");
            entity.Property(x => x.DiagnosticsJson).HasColumnType("jsonb");
            entity.Property(x => x.Error).HasMaxLength(2000);
            entity.HasOne<ToolInvocation>()
                .WithMany()
                .HasForeignKey(x => x.ToolInvocationId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => x.ToolInvocationId)
                .IsUnique();
        });
    }
}
