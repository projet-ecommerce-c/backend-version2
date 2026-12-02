using System.Security.Claims;
using System.Text;
using Ecommerce.Api.Models;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Ecommerce.Api.Services;

public class JwtService(IConfiguration config)
{
    public string GenerateToken(Utilisateur user, string role)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(config["Jwt:Key"]!));
        var descriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(new[]
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, role)
            }),
            Expires = DateTime.UtcNow.AddHours(int.Parse(config["Jwt:ExpireHours"] ?? "8")),
            Issuer = config["Jwt:Issuer"] ?? "EcommerceApi",
Audience = config["Jwt:Audience"] ?? "EcommerceClient",
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256)
        };
        return new JsonWebTokenHandler().CreateToken(descriptor);
    }
}
