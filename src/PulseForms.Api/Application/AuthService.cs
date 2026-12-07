using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PulseForms.Domain;
namespace PulseForms.Api;

public sealed partial class AuthService(ApiDb db, IPasswordHasher<User> hasher, TimeProvider clock)
{
    [GeneratedRegex("^[a-zA-Z0-9_.-]{3,40}$")] private static partial Regex LoginPattern();
    private static readonly Lazy<string> DummyHash = new(() => new PasswordHasher<User>().HashPassword(new User(), Guid.NewGuid().ToString()));
    public static void Validate(Credentials input, bool registration = true)
    {
        if (input.Login is null || !LoginPattern().IsMatch(input.Login) || input.Password is null || input.Password.Length > 128
            || input.Password.Length < (registration ? 10 : 1))
            throw new DomainException("Логин: 3–40 латинских букв, цифр, ._-; пароль: 10–128 символов.");
    }

    public async Task<UserDto> Register(Credentials input, CancellationToken ct)
    {
        Validate(input); var normalized = input.Login.ToUpperInvariant();
        if (await db.Users.AnyAsync(u => u.NormalizedLogin == normalized, ct)) throw new DomainException("Этот логин уже занят.", 409);
        var user = new User { Login = input.Login, NormalizedLogin = normalized, CreatedAt = clock.GetUtcNow() };
        user.PasswordHash = hasher.HashPassword(user, input.Password); db.Users.Add(user); await db.SaveChangesAsync(ct); return ToDto(user);
    }
    public async Task<UserDto> Login(Credentials input, CancellationToken ct)
    {
        Validate(input, false); var user = await db.Users.SingleOrDefaultAsync(u => u.NormalizedLogin == input.Login.ToUpperInvariant(), ct);
        var candidate = user ?? new User { PasswordHash = DummyHash.Value };
        var result = hasher.VerifyHashedPassword(candidate, candidate.PasswordHash, input.Password);
        if (user is null || result == PasswordVerificationResult.Failed) throw new DomainException("Неверный логин или пароль.", 401);
        if (result == PasswordVerificationResult.SuccessRehashNeeded) { user.PasswordHash = hasher.HashPassword(user, input.Password); await db.SaveChangesAsync(ct); }
        return ToDto(user);
    }
    public async Task<UserDto> Me(Guid id, CancellationToken ct) => ToDto(await db.Users.FindAsync([id], ct) ?? throw new DomainException("Аккаунт не найден.", 401));
    private static UserDto ToDto(User u) => new(u.Id, u.Login, u.Role);
}
