using System.ComponentModel.DataAnnotations;

namespace AutoGarage.Application.Features.Backups;

public sealed class RestoreAuthorizationRequest
{
    [Required]
    public Guid BackupHistoryId { get; set; }

    [Required]
    [StringLength(256)]
    public string Password { get; set; } = string.Empty;

    [Required]
    [StringLength(128)]
    public string ConfirmDatabaseName { get; set; } =
        string.Empty;

    public bool ConfirmRestore { get; set; }
}