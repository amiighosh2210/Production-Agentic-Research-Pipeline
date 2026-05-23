using Microsoft.EntityFrameworkCore;
using Core.Entities;
using Core.Enums;
using Core.Interfaces;

namespace Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    private readonly ITenantContext? _tenantContext;

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    // Constructor with tenant context for multi-tenancy support
    public AppDbContext(
        DbContextOptions<AppDbContext> options,
        ITenantContext tenantContext) : base(options)
    {
        _tenantContext = tenantContext;
    }

    public DbSet<ResearchTask> Tasks { get; set; } = null!;
    public DbSet<Subtask> Subtasks { get; set; } = null!;
    public DbSet<SubtaskDependency> SubtaskDependencies { get; set; } = null!;
    public DbSet<OutboxEvent> OutboxEvents { get; set; } = null!;
    public DbSet<DeadLetterEvent> DeadLetterQueue { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Global query filter for multi-tenancy (if tenant context is available)
        if (_tenantContext != null)
        {
            modelBuilder.Entity<ResearchTask>()
                .HasQueryFilter(t => t.TenantId == _tenantContext.GetTenantId());
            
            // Note: Subtasks inherit tenant filtering through the Task foreign key relationship
            // But we can add explicit filter for performance:
            modelBuilder.Entity<Subtask>()
                .HasQueryFilter(s => s.Task.TenantId == _tenantContext.GetTenantId());
            
            // Dead letter events also need tenant filtering
            modelBuilder.Entity<DeadLetterEvent>()
                .HasQueryFilter(d => EF.Property<ResearchTask>(
                    EF.Property<Subtask>(d, "Subtask"), "Task").TenantId == _tenantContext.GetTenantId());
        }

        // Configure ResearchTask
        modelBuilder.Entity<ResearchTask>(entity =>
        {
            entity.ToTable("tasks");
            entity.HasKey(t => t.TaskId);
            
            entity.Property(t => t.TaskId)
                .HasColumnName("task_id");
            
            entity.Property(t => t.TenantId)
                .HasColumnName("tenant_id")
                .IsRequired();
            
            entity.Property(t => t.Query)
                .HasColumnName("query")
                .IsRequired();
            
            entity.Property(t => t.Status)
                .HasColumnName("status")
                .HasConversion<string>()
                .IsRequired();
            
            entity.Property(t => t.CreatedAt)
                .HasColumnName("created_at")
                .HasDefaultValueSql("NOW()");
            
            entity.Property(t => t.CompletedAt)
                .HasColumnName("completed_at");
            
            entity.Property(t => t.Metadata)
                .HasColumnName("metadata")
                .HasColumnType("jsonb");

            entity.HasIndex(t => t.TenantId)
                .HasDatabaseName("idx_tasks_tenant");
            
            entity.HasIndex(t => t.Status)
                .HasDatabaseName("idx_tasks_status");
            
            entity.HasIndex(t => t.CreatedAt)
                .HasDatabaseName("idx_tasks_created_at")
                .IsDescending();
        });

        // Configure Subtask
        modelBuilder.Entity<Subtask>(entity =>
        {
            entity.ToTable("subtasks");
            entity.HasKey(s => s.SubtaskId);
            
            entity.Property(s => s.SubtaskId)
                .HasColumnName("subtask_id");
            
            entity.Property(s => s.TaskId)
                .HasColumnName("task_id")
                .IsRequired();
            
            entity.Property(s => s.AgentType)
                .HasColumnName("agent_type")
                .HasConversion<string>()
                .IsRequired();
            
            entity.Property(s => s.Status)
                .HasColumnName("status")
                .HasConversion<string>()
                .IsRequired();
            
            entity.Property(s => s.Description)
                .HasColumnName("description");
            
            entity.Property(s => s.Tools)
                .HasColumnName("tools")
                .HasColumnType("jsonb");
            
            entity.Property(s => s.Result)
                .HasColumnName("result")
                .HasColumnType("text");
            
            entity.Property(s => s.RetryCount)
                .HasColumnName("retry_count")
                .HasDefaultValue(0);
            
            entity.Property(s => s.CreatedAt)
                .HasColumnName("created_at")
                .HasDefaultValueSql("NOW()");
            
            entity.Property(s => s.StartedAt)
                .HasColumnName("started_at");
            
            entity.Property(s => s.CompletedAt)
                .HasColumnName("completed_at");
            
            entity.Property(s => s.ErrorMessage)
                .HasColumnName("error_message");

            // Foreign key to Task
            entity.HasOne(s => s.Task)
                .WithMany(t => t.Subtasks)
                .HasForeignKey(s => s.TaskId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(s => s.TaskId)
                .HasDatabaseName("idx_subtasks_task");
            
            entity.HasIndex(s => s.Status)
                .HasDatabaseName("idx_subtasks_status");
            
            entity.HasIndex(s => s.AgentType)
                .HasDatabaseName("idx_subtasks_agent_type");
        });

        // Configure SubtaskDependency
        modelBuilder.Entity<SubtaskDependency>(entity =>
        {
            entity.ToTable("subtask_dependencies");
            entity.HasKey(sd => new { sd.SubtaskId, sd.DependsOnSubtaskId });
            
            entity.Property(sd => sd.SubtaskId)
                .HasColumnName("subtask_id");
            
            entity.Property(sd => sd.DependsOnSubtaskId)
                .HasColumnName("depends_on_subtask_id");

            // Configure relationships
            entity.HasOne(sd => sd.Subtask)
                .WithMany(s => s.Dependencies)
                .HasForeignKey(sd => sd.SubtaskId)
                .OnDelete(DeleteBehavior.Cascade);
            
            entity.HasOne(sd => sd.DependsOnSubtask)
                .WithMany(s => s.DependentOn)
                .HasForeignKey(sd => sd.DependsOnSubtaskId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasIndex(sd => sd.SubtaskId)
                .HasDatabaseName("idx_deps_subtask");
            
            entity.HasIndex(sd => sd.DependsOnSubtaskId)
                .HasDatabaseName("idx_deps_depends_on");
        });

        // Configure OutboxEvent
        modelBuilder.Entity<OutboxEvent>(entity =>
        {
            entity.ToTable("outbox_events");
            entity.HasKey(e => e.EventId);
            
            entity.Property(e => e.EventId)
                .HasColumnName("event_id");
            
            entity.Property(e => e.EventType)
                .HasColumnName("event_type")
                .IsRequired();
            
            entity.Property(e => e.AggregateId)
                .HasColumnName("aggregate_id")
                .IsRequired();
            
            entity.Property(e => e.Payload)
                .HasColumnName("payload")
                .HasColumnType("jsonb")
                .IsRequired();
            
            entity.Property(e => e.CreatedAt)
                .HasColumnName("created_at")
                .HasDefaultValueSql("NOW()");
            
            entity.Property(e => e.ProcessedAt)
                .HasColumnName("processed_at");
            
            entity.Property(e => e.Processed)
                .HasColumnName("processed")
                .HasDefaultValue(false);

            entity.HasIndex(e => new { e.Processed, e.CreatedAt })
                .HasDatabaseName("idx_outbox_processed");
        });

        // Configure DeadLetterEvent
        modelBuilder.Entity<DeadLetterEvent>(entity =>
        {
            entity.ToTable("dead_letter_queue");
            entity.HasKey(d => d.Id);
            
            entity.Property(d => d.Id)
                .HasColumnName("id");
            
            entity.Property(d => d.SubtaskId)
                .HasColumnName("subtask_id")
                .IsRequired();
            
            entity.Property(d => d.TaskId)
                .HasColumnName("task_id")
                .IsRequired();
            
            entity.Property(d => d.AgentType)
                .HasColumnName("agent_type")
                .IsRequired();
            
            entity.Property(d => d.Description)
                .HasColumnName("description")
                .IsRequired();
            
            entity.Property(d => d.ErrorMessage)
                .HasColumnName("error_message");
            
            entity.Property(d => d.StackTrace)
                .HasColumnName("stack_trace");
            
            entity.Property(d => d.RetryCount)
                .HasColumnName("retry_count")
                .HasDefaultValue(0);
            
            entity.Property(d => d.FailedAt)
                .HasColumnName("failed_at")
                .HasDefaultValueSql("NOW()");
            
            entity.Property(d => d.OriginalPayload)
                .HasColumnName("original_payload");

            // Foreign key to Subtask
            entity.HasOne(d => d.Subtask)
                .WithMany()
                .HasForeignKey(d => d.SubtaskId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasIndex(d => d.TaskId)
                .HasDatabaseName("idx_dlq_task");
            
            entity.HasIndex(d => d.FailedAt)
                .HasDatabaseName("idx_dlq_failed_at")
                .IsDescending();
        });
    }

    // Override SaveChanges to set PostgreSQL session variable for RLS
    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        // Set PostgreSQL session variable for RLS (if tenant context is available)
        if (_tenantContext != null && _tenantContext.HasTenantId())
        {
            var tenantId = _tenantContext.GetTenantId();
            await Database.ExecuteSqlRawAsync(
                $"SET LOCAL app.current_tenant_id = '{tenantId}'",
                cancellationToken
            );
        }

        return await base.SaveChangesAsync(cancellationToken);
    }

    public override int SaveChanges()
    {
        // Set PostgreSQL session variable for RLS (if tenant context is available)
        if (_tenantContext != null && _tenantContext.HasTenantId())
        {
            var tenantId = _tenantContext.GetTenantId();
            Database.ExecuteSqlRaw($"SET LOCAL app.current_tenant_id = '{tenantId}'");
        }

        return base.SaveChanges();
    }
}
