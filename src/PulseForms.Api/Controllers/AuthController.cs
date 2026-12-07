using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using PulseForms.Domain;
using PulseForms.Infrastructure;
namespace PulseForms.Api;

[ApiController, Route("api/auth")]
public sealed class AuthController(AuthService service, JwtTokenService tokens) : ControllerBase
{

    [HttpPost("register"), EnableRateLimiting("auth")] public async Task<IActionResult> Register(Credentials input, CancellationToken ct) => SignIn(await service.Register(input, ct));
    [HttpPost("login"), EnableRateLimiting("auth")] public async Task<IActionResult> Login(Credentials input, CancellationToken ct) => SignIn(await service.Login(input, ct));
    [HttpPost("logout"), EnableRateLimiting("auth")] public IActionResult Logout() { Response.Cookies.Delete("pf_session", SessionCookie.Auth(HttpContext)); return NoContent(); }
    [HttpGet("me"), Authorize] public async Task<IActionResult> Me(CancellationToken ct) => Ok(await service.Me(User.UserId(), ct));
    private IActionResult SignIn(UserDto user)
    {
        var token = tokens.Create(user); Response.Cookies.Append("pf_session", token.Value, SessionCookie.Auth(HttpContext));
        return Ok(new SignInResponse(user, token.ExpiresAt));
    }

}
