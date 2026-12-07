using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
namespace PulseForms.Api;

public sealed class JwtTokenService(IConfiguration config, TimeProvider clock)
{
    public SessionToken Create(UserDto user)
    {
        var expiry = clock.GetUtcNow().UtcDateTime.AddHours(8);
        var jwt = new JwtSecurityToken("pulseforms", "pulseforms",
            [new Claim("sub", user.Id.ToString()), new Claim("name", user.Login), new Claim("role", user.Role)],
            expires: expiry, signingCredentials: new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!)), SecurityAlgorithms.HmacSha256));
        return new(new JwtSecurityTokenHandler().WriteToken(jwt), expiry);
    }
}
