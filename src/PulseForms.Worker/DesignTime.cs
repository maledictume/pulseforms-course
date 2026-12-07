using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PulseForms.Worker;

public sealed class WorkerDesignTimeFactory : IDesignTimeDbContextFactory<WorkerDb>
{
    public WorkerDb CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<WorkerDb>().UseNpgsql(
        Environment.GetEnvironmentVariable("ConnectionStrings__Database") ?? "Host=localhost;Database=pf_worker;Username=pf_worker",
        p => p.MigrationsHistoryTable("__EFMigrationsHistory", "worker")).Options);
}
