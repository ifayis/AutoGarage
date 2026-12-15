using System.ComponentModel.DataAnnotations;
using AutoGarage.Domain.Enums;

namespace AutoGarage.Application.Features.Backups;

public sealed class RestoreBackupRequest : IValidatableObject
{
    public bool ConfirmRestore { get; set; }
    [MaxLength(1024)] public string? RecoveryPassphrase { get; set; }
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (!ConfirmRestore)
            yield return new ValidationResult("Explicit restore confirmation is required.", [nameof(ConfirmRestore)]);
    }
}
