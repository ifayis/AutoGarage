
namespace AutoGarage.Application.Features.Customers;

public sealed class CustomerUpdateRequest
{
    public string CustomerName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? MobileNumber { get; set; }
    public string? Address { get; set; }
    public string? VATIN { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; }
}
