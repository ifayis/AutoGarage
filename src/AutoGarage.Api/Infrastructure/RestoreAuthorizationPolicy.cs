using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;

namespace AutoGarage.Api.Infrastructure;

public static class RestoreAuthorizationPolicy
{
    public const string PolicyName = "RestoreAdministrator";

    public static void Configure(
        AuthorizationOptions options,
        IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(configuration);

        options.AddPolicy(PolicyName, policy =>
        {
            policy.AddAuthenticationSchemes(
                JwtBearerDefaults.AuthenticationScheme);

            policy.RequireAuthenticatedUser();

            policy.RequireRole("Admin");

            policy.RequireAssertion(context =>
            {
                var configuredId =
                    configuration[
                        "RestoreAuthorization:AdminUserId"];

                if (!long.TryParse(
                        configuredId,
                        NumberStyles.None,
                        CultureInfo.InvariantCulture,
                        out var administratorId) ||
                    administratorId <= 0)
                {
                    return false;
                }

                var identities = context.User.Identities
                    .Where(x => x.IsAuthenticated)
                    .ToArray();

                if (identities.Length != 1)
                {
                    return false;
                }

                var identity = identities[0];

                var identifierClaims = identity.Claims
                    .Where(x =>
                        x.Type == ClaimTypes.NameIdentifier ||
                        x.Type == "sub")
                    .Select(x => x.Value)
                    .ToArray();

                if (identifierClaims.Length == 0)
                {
                    return false;
                }

                foreach (var identifier in identifierClaims)
                {
                    if (!long.TryParse(
                            identifier,
                            NumberStyles.None,
                            CultureInfo.InvariantCulture,
                            out var authenticatedId) ||
                        authenticatedId != administratorId)
                    {
                        return false;
                    }
                }

                var usernames = identity.Claims
                    .Where(x => x.Type == ClaimTypes.Name)
                    .Select(x => x.Value)
                    .Distinct(StringComparer.Ordinal)
                    .ToArray();

                if (usernames.Length != 1 ||
                    string.IsNullOrWhiteSpace(usernames[0]))
                {
                    return false;
                }

                return identity.HasClaim(
                    ClaimTypes.Role,
                    "Admin");
            });
        });
    }
}