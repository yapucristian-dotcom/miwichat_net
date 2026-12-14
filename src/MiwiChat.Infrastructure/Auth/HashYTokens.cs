using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using MiwiChat.Application.Abstractions;

namespace MiwiChat.Infrastructure.Auth;

public sealed class HashBcrypt : IHashContrasena
{
    public string Generar(string plana)
    {
        var hash = BCrypt.Net.BCrypt.HashPassword(plana, workFactor: 12);
        return hash.Replace("$2a$", "$2y$");
    }

    public bool Verificar(string plana, string hash)
    {
        var normalizado = hash.Replace("$2y$", "$2a$").Replace("$2b$", "$2a$");
        return BCrypt.Net.BCrypt.Verify(plana, normalizado);
    }
}

public sealed class EmisorJwt : IEmisorTokens
{
    private readonly IConfiguration _configuration;
    private readonly AuthInfraOptions _auth;

    public EmisorJwt(IConfiguration configuration, Microsoft.Extensions.Options.IOptions<AuthInfraOptions> auth)
    {
        _configuration = configuration;
        _auth = auth.Value;
    }

    public string Access(long usuarioId, string rol, string nombre)
    {
        var jwt = _configuration.GetSection("Jwt");
        var clave = jwt["SigningKey"];
        if (string.IsNullOrWhiteSpace(clave))
        {
            clave = "DEV_ONLY_DO_NOT_USE_IN_PRODUCTION_CHANGE_ME";
        }

        var credenciales = new SigningCredentials(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(clave)), SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: jwt["Issuer"],
            audience: jwt["Audience"],
            claims:
            [
                new Claim(JwtRegisteredClaimNames.Sub, usuarioId.ToString()),
                new Claim(ClaimTypes.NameIdentifier, usuarioId.ToString()),
                new Claim(ClaimTypes.Role, rol),
                new Claim("nombre_usuario", nombre)
            ],
            expires: DateTime.UtcNow.AddMinutes(_auth.AccessMinutos <= 0 ? 60 : _auth.AccessMinutos),
            signingCredentials: credenciales);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public string Refresh() => Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    public string HashRefresh(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(bytes);
    }

    public DateTimeOffset ExpiraRefresh() => DateTimeOffset.UtcNow.AddDays(_auth.RefreshDias <= 0 ? 30 : _auth.RefreshDias);
}
