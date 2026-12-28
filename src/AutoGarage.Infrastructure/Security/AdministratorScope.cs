using System.Globalization;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using AutoGarage.Domain.Entities;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace AutoGarage.Infrastructure.Security;

public sealed class AdministratorScope
{
    private readonly long _id;
    private readonly bool _test;
    public string Database { get; }
    public string Issuer { get; }
    public string Audience { get; }
    public int Minutes { get; }
    private readonly SymmetricSecurityKey _key;

    public AdministratorScope(IConfiguration config, string environment)
    {
        var cs = new SqlConnectionStringBuilder(config.GetConnectionString("AutoGarageDb"));
        Database = cs.InitialCatalog;
        _test = environment.Equals("Development", StringComparison.OrdinalIgnoreCase)
            && Database == "AutoGarage_RestoreTests"
            && config["AUTOGARAGE_ISOLATED_RESTORE_TEST"] == "1";
        var production = environment.Equals("Production", StringComparison.OrdinalIgnoreCase)
            && Database == "AutoGarageDb"
            && config["AUTOGARAGE_ISOLATED_RESTORE_TEST"] != "1";
        if (!_test && !production)
            throw new InvalidOperationException("Use the isolated Development launcher or the Production profile.");
        if (!long.TryParse(config["RestoreAuthorization:AdminUserId"], NumberStyles.None,
                CultureInfo.InvariantCulture, out var admin) || admin < 1)
            throw new InvalidOperationException("A valid single administrator ID is required.");
        _id = admin;
        if (string.IsNullOrWhiteSpace(config["Jwt:Issuer"]) || string.IsNullOrWhiteSpace(config["Jwt:Audience"]))
            throw new InvalidOperationException("JWT issuer and audience are required.");
        Issuer = config["Jwt:Issuer"] + ":" + Database;
        Audience = config["Jwt:Audience"] + ":" + Database;
        if (!int.TryParse(config["Jwt:ExpiryMinutes"] ?? "30", out var minutes) || minutes <= 0)
            throw new InvalidOperationException("Invalid JWT lifetime.");
        Minutes = minutes;
        if (_test)
        {
            var key = config["Jwt:Key"];
            if (string.IsNullOrWhiteSpace(key) || Encoding.UTF8.GetByteCount(key) < 32)
                throw new InvalidOperationException("Development signing key missing or too short.");
            _key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key));
        }
        else
        {
            if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException();
            var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "AutoGarage", "Security", "production-jwt-v1.dpapi");
            if (!File.Exists(path))
                throw new InvalidOperationException("Production signing key has not been provisioned for this Windows account.");
            var raw = ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser);
            try
            {
                if (raw.Length != 64) throw new InvalidOperationException("Invalid production signing key.");
                _key = new SymmetricSecurityKey(raw.ToArray());
            }
            finally { CryptographicOperations.ZeroMemory(raw); }
        }
    }

    private bool Matches(string? name) => !string.IsNullOrWhiteSpace(name)
        && string.Equals(name.Trim(), "integration_admin", StringComparison.OrdinalIgnoreCase) == _test;

    public bool Allows(User user) => user.UserId == _id && user.IsActive && !user.IsDeleted && Matches(user.Username);

    public bool Allows(ClaimsPrincipal? principal)
    {
        if (principal?.Identity?.IsAuthenticated != true || !principal.IsInRole("Admin")) return false;
        var ids = principal.Claims.Where(c => c.Type == ClaimTypes.NameIdentifier || c.Type == "sub").ToArray();
        var names = principal.FindAll(ClaimTypes.Name).ToArray();
        return ids.Length > 0 && ids.All(c => c.Value == _id.ToString(CultureInfo.InvariantCulture))
            && names.Length == 1 && Matches(names[0].Value);
    }

    internal SigningCredentials Credentials() => new(_key, SecurityAlgorithms.HmacSha256);

    public TokenValidationParameters Validation() => new()
    {
        ValidateIssuer = true, ValidIssuer = Issuer,
        ValidateAudience = true, ValidAudience = Audience,
        IgnoreTrailingSlashWhenValidatingAudience = false,
        RequireSignedTokens = true, ValidateIssuerSigningKey = true, IssuerSigningKey = _key,
        ValidAlgorithms = new[] { SecurityAlgorithms.HmacSha256 },
        RequireExpirationTime = true, ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = ClaimTypes.Name, RoleClaimType = ClaimTypes.Role
    };
}
