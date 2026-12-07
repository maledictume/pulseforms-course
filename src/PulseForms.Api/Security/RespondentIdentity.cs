using System.Security.Cryptography;
using System.Text;
namespace PulseForms.Api;
// HTTP identity/cookies stay at the transport boundary; application services receive only a survey-scoped key.
public sealed class RespondentIdentity(IHttpContextAccessor accessor, IConfiguration config)
{
    public string? Key(Guid surveyId, bool create)
    {
        var http = accessor.HttpContext ?? throw new InvalidOperationException("HTTP request required.");
        var identity = http.User.FindFirst("sub")?.Value;
        if (identity is null)
        {
            identity = http.Request.Cookies["pf_guest"];
            if (identity is null || !Guid.TryParseExact(identity, "N", out _))
            {
                if (!create) return null;
                identity = Guid.NewGuid().ToString("N");
                http.Response.Cookies.Append("pf_guest", identity, SessionCookie.Guest(http));
            }
            identity = "guest:" + identity;
        }
        return Convert.ToHexString(HMACSHA256.HashData(Encoding.UTF8.GetBytes(config["Privacy:Key"]!), Encoding.UTF8.GetBytes($"{surveyId}:{identity}")));
    }
}
