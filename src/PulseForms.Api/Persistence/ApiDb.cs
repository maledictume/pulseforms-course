using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using PulseForms.Domain;

namespace PulseForms.Api;

public sealed class ApiDb(DbContextOptions<ApiDb> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Survey> Surveys => Set<Survey>();
    public DbSet<Submission> Submissions => Set<Submission>();
    public DbSet<Upload> Uploads => Set<Upload>();
    protected override void OnModelCreating(ModelBuilder model)
    {
        model.HasDefaultSchema("api");
        model.ApplyConfigurationsFromAssembly(typeof(ApiDb).Assembly);
        model.AddInboxStateEntity(); model.AddOutboxMessageEntity(); model.AddOutboxStateEntity();
    }
}
