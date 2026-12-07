using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using MAMO.Core.Entities;
using MAMO.Core.Enums;
using MAMO.Infrastructure.Security;
using Microsoft.IdentityModel.Tokens;

namespace MAMO.Server.Security;

public sealed class JwtTokenService
{
    private readonly LocalSecretStore _secretStore;

    public JwtTokenService(LocalSecretStore secretStore)
    {
        _secretStore = secretStore;
    }

    public string CreateToken(User user, IReadOnlyList<PermissionModule> modules, string? deviceIdentifier = null)
    {
        var key = new SymmetricSecurityKey(_secretStore.GetOrCreateJwtSigningKey());
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.Username),
            new("display_name", user.DisplayName),
            new(ClaimTypes.Role, user.Role.ToString())
        };

        if (!string.IsNullOrWhiteSpace(deviceIdentifier))
        {
            claims.Add(new Claim("device_id", deviceIdentifier));
        }

        foreach (var module in modules)
        {
            claims.Add(new Claim("perm", module.ToString()));
        }

        var token = new JwtSecurityToken(
            issuer: "MAMO.ERP.Local",
            audience: "MAMO.ERP.Clients",
            claims: claims,
            notBefore: DateTime.UtcNow.AddMinutes(-1),
            expires: DateTime.UtcNow.AddHours(16),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
