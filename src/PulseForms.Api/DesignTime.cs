using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace PulseForms.Api;

public sealed class ApiDesignTimeFactory : IDesignTimeDbContextFactory<ApiDb>
{
    public ApiDb CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<ApiDb>().UseNpgsql(
        Environment.GetEnvironmentVariable("ConnectionStrings__Database") ?? "Host=localhost;Database=pf_api;Username=pf_api",
        p => p.MigrationsHistoryTable("__EFMigrationsHistory", "api")).Options);
}
