using MassTransit;
using Microsoft.EntityFrameworkCore;
using PulseForms.Domain;

namespace PulseForms.Worker;

public sealed class WorkerDb(DbContextOptions<WorkerDb> options) : DbContext(options)
{
    public DbSet<SurveyProjection> Surveys => Set<SurveyProjection>();
    public DbSet<ProcessedEvent> Events => Set<ProcessedEvent>();
    public DbSet<Job> Jobs => Set<Job>();
    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasDefaultSchema("worker");
        model.ApplyConfigurationsFromAssembly(typeof(WorkerDb).Assembly);
        model.AddInboxStateEntity(); model.AddOutboxMessageEntity(); model.AddOutboxStateEntity();
    }
}
