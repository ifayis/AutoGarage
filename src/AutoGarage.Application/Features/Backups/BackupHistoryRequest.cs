using System.ComponentModel.DataAnnotations;
using AutoGarage.Domain.Enums;

namespace AutoGarage.Application.Features.Backups;

public sealed class BackupHistoryRequest : IValidatableObject
{
    [EnumDataType(typeof(BackupType))]
    public BackupType? BackupType { get; set; }
    [EnumDataType(typeof(BackupStatus))]
    public BackupStatus? Status { get; set; }
    public DateTimeOffset? FromDate { get; set; }
    public DateTimeOffset? ToDate { get; set; }
    [Range(1, int.MaxValue)]
    public int Page { get; set; } = 1;
    [Range(1, 100)]
    public int PageSize { get; set; } = 20;
    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (FromDate.HasValue && ToDate.HasValue && FromDate > ToDate)
            yield return new ValidationResult("FromDate must not exceed ToDate.", [nameof(FromDate), nameof(ToDate)]);
    }
}
