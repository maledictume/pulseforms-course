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
        if (await db.Users.AnyAsync(u => u.NormalizedLogin == login.ToUpperInvariant())) return;
        var user = new User { Login = login, NormalizedLogin = login.ToUpperInvariant(), Role = "Admin" };
        user.PasswordHash = new PasswordHasher<User>().HashPassword(user, password);
        db.Users.Add(user);
        await db.SaveChangesAsync();
    }
}
