using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;

namespace AutoGarage.Infrastructure.Backups.Security;

[SupportedOSPlatform("windows")]
public sealed class BackupKeyProtectionService
{
    private static readonly byte[] AdditionalEntropy =
        Encoding.UTF8.GetBytes(
            "AutoGarage.Backup.KeyProtection.v1");

    public byte[] Protect(byte[] keyMaterial)
    {
        ArgumentNullException.ThrowIfNull(keyMaterial);

        EnsureWindows();

        if (keyMaterial.Length == 0)
        {
            throw new ArgumentException(
                "Key material cannot be empty.",
                nameof(keyMaterial));
        }

        return ProtectedData.Protect(
            keyMaterial,
            AdditionalEntropy,
            DataProtectionScope.CurrentUser);
    }

    public byte[] Unprotect(byte[] protectedKeyMaterial)
    {
        ArgumentNullException.ThrowIfNull(
            protectedKeyMaterial);

        EnsureWindows();

        if (protectedKeyMaterial.Length == 0)
        {
            throw new ArgumentException(
                "Protected key material cannot be empty.",
                nameof(protectedKeyMaterial));
        }

        return ProtectedData.Unprotect(
            protectedKeyMaterial,
            AdditionalEntropy,
            DataProtectionScope.CurrentUser);
    }

    private static void EnsureWindows()
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException(
                "AutoGarage backup key protection requires Windows.");
        }
    }
}