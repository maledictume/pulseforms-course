using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PulseForms.Realtime;

public sealed class RealtimeDesignTimeFactory : IDesignTimeDbContextFactory<RealtimeDb>
{
    public RealtimeDb CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<RealtimeDb>().UseNpgsql(
        Environment.GetEnvironmentVariable("ConnectionStrings__Database") ?? "Host=localhost;Database=pf_realtime;Username=pf_realtime",
        p => p.MigrationsHistoryTable("__EFMigrationsHistory", "realtime")).Options);
}
