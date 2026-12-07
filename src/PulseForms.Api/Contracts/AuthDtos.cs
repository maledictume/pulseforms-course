namespace PulseForms.Api;

public sealed record Credentials(string Login, string Password);
public sealed record UserDto(Guid Id, string Login, string Role);
public sealed record SignInResponse(UserDto User, DateTime ExpiresAt);
public sealed record SessionToken(string Value, DateTime ExpiresAt);
