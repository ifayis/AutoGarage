using System.ComponentModel.DataAnnotations;
using AutoGarage.Domain.Enums;

namespace AutoGarage.Application.Features.Backups;

public sealed class BackupProtectionRequest
{
    [Required] public bool? IsProtected { get; set; }
}
