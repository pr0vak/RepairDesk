using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using RepairDesk.Api.Models;
using RepairDesk.Api.Options;

namespace RepairDesk.Api.Services;

public class JwtTokenService(IOptions<JwtOptions> options)
{
    public string CreateToken(User user)
    {
        var jwtOptions = options.Value;

        var bytes = Convert.FromBase64String(jwtOptions.SigningKey);

        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(bytes), SecurityAlgorithms.HmacSha256
        );

        var securityToken = new JwtSecurityToken(
            issuer: jwtOptions.Issuer,
            audience: jwtOptions.Audience,
            expires: DateTime.UtcNow.AddMinutes(jwtOptions.AccessTokenMinutes),
            claims:
            [
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim("role", user.Role.ToString())
            ],
            signingCredentials: credentials
        );

        return new JwtSecurityTokenHandler().WriteToken(securityToken);
    }
}
