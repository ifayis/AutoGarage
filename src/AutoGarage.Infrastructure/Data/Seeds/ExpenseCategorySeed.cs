using AutoGarage.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace AutoGarage.Infrastructure.Data.Seeds;

public static class ExpenseCategorySeed
{
    public static void Seed(ModelBuilder modelBuilder)
    {
        var createdAt = new DateTime(
            2026, 1, 1, 0, 0, 0,
            DateTimeKind.Utc);

        var categories = new[]
        {
            "Rent",
            "Electricity",
            "Water",
            "Internet & Telephone",
            "Salaries & Wages",
            "Transportation",
            "Fuel",
            "Maintenance & Repairs",
            "Office Supplies",
            "Marketing & Advertising",
            "Bank Charges",
            "Cleaning",
            "Other Expenses"
        };

        var seedData = categories
            .Select((name, index) => new ExpenseCategory
            {
                ExpenseCategoryId = Guid.Parse(
                    $"10000000-0000-4000-8000-{index + 1:D12}"),

                CategoryName = name,

                IsActive = true,

                IsDeleted = false,

                CreatedAt = createdAt,

                UpdatedAt = createdAt
            })
            .ToArray();

        modelBuilder.Entity<ExpenseCategory>()
            .HasData(seedData);
    }
}