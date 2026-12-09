using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using RepairDesk.Api.Options;

namespace RepairDesk.Api.Extensions;

public static class JwtSettingsExtension
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddJwtAuthenticateConfiguration()
        {
            services.AddOptions<JwtOptions>().BindConfiguration("Jwt");

            services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
                .AddJwtBearer();

            services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
                .Configure<IOptions<JwtOptions>>((bearer, options) =>
                {
                    var jwt = options.Value;

                    bearer.MapInboundClaims = false;
                    bearer.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = new SymmetricSecurityKey(
                            Convert.FromBase64String(jwt.SigningKey)
                        ),
                        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],

                        ValidateIssuer = true,
                        ValidIssuer = jwt.Issuer,
                        ValidateAudience = true,
                        ValidAudience = jwt.Audience,
                        ValidateLifetime = true,

                        RoleClaimType = "role"
                    };
                });

            return services;
        }
    }
}
