using System.ComponentModel.DataAnnotations;
using AutoGarage.Domain.Enums;

namespace AutoGarage.Application.Features.Backups;

public sealed class CreateBackupRequest
{
    public bool IsProtected { get; set; }
}
