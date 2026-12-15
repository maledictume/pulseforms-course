using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
namespace PulseForms.Api;

public static class AdminSeeder
{
    public static async Task Initialize(this WebApplication app)
    {
        var login = app.Configuration["Admin:Login"];
        var password = app.Configuration["Admin:Password"];
        if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password)) return;
        AuthService.Validate(new(login, password));
        await using var scope = app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<ApiDb>();
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(7391201)");
        if (await db.Users.AnyAsync(u => u.NormalizedLogin == login.ToUpperInvariant())) return;
        var user = new User { Login = login, NormalizedLogin = login.ToUpperInvariant(), Role = "Admin" };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, password);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        await tx.CommitAsync();
    }
}
