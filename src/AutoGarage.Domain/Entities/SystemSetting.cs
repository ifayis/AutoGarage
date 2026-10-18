namespace AutoGarage.Domain.Entities;

public class SystemSetting
{
    public Guid SystemSettingId { get; set; }

    public string SettingKey { get; set; } = string.Empty;

    public string? SettingValue { get; set; }

    public string? Description { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime UpdatedAt { get; set; }
}