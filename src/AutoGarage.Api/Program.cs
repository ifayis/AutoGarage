using AutoGarage.Api.Infrastructure;
using AutoGarage.Application.Features.Backups;
using AutoGarage.Application.Features.Customers;
using AutoGarage.Application.Features.Dashboard;
using AutoGarage.Application.Features.ExpenseCategories;
using AutoGarage.Application.Features.Expenses;
using AutoGarage.Application.Features.Finance;
using AutoGarage.Application.Features.Payables;
using AutoGarage.Application.Features.Purchases;
using AutoGarage.Application.Features.Receivables;
using AutoGarage.Application.Features.Reports;
using AutoGarage.Application.Features.Sales;
using AutoGarage.Application.Features.StockBalances;
using AutoGarage.Application.Features.StockMovements;
using AutoGarage.Application.Interfaces.Data;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Security;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Infrastructure.Backups;
using AutoGarage.Infrastructure.Backups.Options;
using AutoGarage.Infrastructure.Backups.Restore;
using AutoGarage.Infrastructure.Backups.Scheduling;
using AutoGarage.Infrastructure.Backups.Security;
using AutoGarage.Infrastructure.Backups.SqlServer;
using AutoGarage.Infrastructure.Backups.Storage;
using AutoGarage.Infrastructure.Data;
using AutoGarage.Infrastructure.Documents.Invoices;
using AutoGarage.Infrastructure.Repositories;
using AutoGarage.Infrastructure.Security;
using AutoGarage.Infrastructure.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using System.Text;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendDev", policy =>
    {
        policy.WithOrigins(
                "http://localhost:5173",
                "http://127.0.0.1:5173")
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "AutoGarage API",
        Version = "v1",
        Description = "API for AutoGarage billing and inventory management."
    });

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter your JWT access token."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

builder.Services.AddDbContext<AutoGarageDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("AutoGarageDb"), sqlOptions => sqlOptions.CommandTimeout(180)));

builder.Services.AddScoped<IDbConnectionFactory, SqlConnectionFactory>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IRestoreAdminAuthorizationService, RestoreAdminAuthorizationService>();
builder.Services.AddSingleton<RestoreAuthorizationAttemptGuard>();
builder.Services.AddSingleton<RestoreAuthorizationStore>();
builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<ISupplierRepository, SupplierRepository>();
builder.Services.AddScoped<ISupplierService, SupplierService>();
builder.Services.AddScoped<IPurchaseRepository, PurchaseRepository>();
builder.Services.AddScoped<IPurchaseService, PurchaseService>();
builder.Services.AddScoped<ISaleRepository, SaleRepository>();
builder.Services.AddScoped<ISaleService, SaleService>();
builder.Services.AddScoped<ICustomerRepository, CustomerRepository>();
builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<IStockMovementRepository, StockMovementRepository>();
builder.Services.AddScoped<IStockMovementService, StockMovementService>();
builder.Services.AddScoped<IStockBalanceRepository, StockBalanceRepository>();
builder.Services.AddScoped<IStockBalanceService, StockBalanceService>();
builder.Services.AddScoped<IStoreRoomRepository, StoreRoomRepository>();
builder.Services.AddScoped<IStoreRoomService, StoreRoomService>();
builder.Services.AddScoped<IStoreRoomLocationRepository, StoreRoomLocationRepository>();
builder.Services.AddScoped<IStoreRoomLocationService, StoreRoomLocationService>();
builder.Services.AddScoped<IProductLocationRepository, ProductLocationRepository>();
builder.Services.AddScoped<IProductLocationService, ProductLocationService>();
builder.Services.AddScoped<IExpenseCategoryRepository, ExpenseCategoryRepository>();
builder.Services.AddScoped<IExpenseCategoryService, ExpenseCategoryService>();
builder.Services.AddScoped<IExpenseRepository, ExpenseRepository>();
builder.Services.AddScoped<IExpenseService, ExpenseService>();
builder.Services.AddScoped<IReceivableRepository, ReceivableRepository>();
builder.Services.AddScoped<IReceivableService, ReceivableService>();
builder.Services.AddScoped<IPayableRepository, PayableRepository>();
builder.Services.AddScoped<IPayableService, PayableService>();
builder.Services.AddScoped<IFinanceRepository, FinanceRepository>();
builder.Services.AddScoped<IFinanceService, FinanceService>();
builder.Services.AddScoped<IDashboardRepository, DashboardRepository>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IReportRepository, ReportRepository>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddScoped<IReportExportService, ReportExportService>();
builder.Services.AddScoped<ICompanySettingsRepository, CompanySettingsRepository>();
builder.Services.AddScoped<ICompanySettingsService, CompanySettingsService>();
builder.Services.AddScoped<ICompanyLogoService, CompanyLogoService>();
builder.Services.AddScoped<IInvoiceSettingsRepository, InvoiceSettingsRepository>();
builder.Services.AddScoped<IInvoiceSettingsService, InvoiceSettingsService>();
builder.Services.AddScoped<INumberSequenceRepository, NumberSequenceRepository>();
builder.Services.AddScoped<INumberSequenceService, NumberSequenceService>();
builder.Services.AddScoped<IVatSettingsRepository, VatSettingsRepository>();
builder.Services.AddScoped<IVatSettingsService, VatSettingsService>();
builder.Services.AddScoped<ISystemSettingsRepository, SystemSettingsRepository>();
builder.Services.AddScoped<ISystemSettingsService, SystemSettingsService>();
builder.Services.AddScoped<ISettingsSummaryService, SettingsSummaryService>();
builder.Services.AddScoped<ISaleInvoiceSnapshotService, SaleInvoiceSnapshotService>();
builder.Services.AddScoped<ISaleInvoiceRepository, SaleInvoiceRepository>();
builder.Services.AddScoped<ISaleInvoiceService, SaleInvoiceService>();
builder.Services.AddScoped<ISaleInvoicePdfService, SaleInvoicePdfService>();
builder.Services.AddScoped<ISaleReceiptPdfService, SaleReceiptPdfService>();
builder.Services.AddScoped<IVehicleRepository, VehicleRepository>();
builder.Services.AddScoped<IVehicleService, VehicleService>();

var backupStorageOptions =
    builder.Configuration
        .GetSection(BackupStorageOptions.SectionName)
        .Get<BackupStorageOptions>()
    ?? new BackupStorageOptions();

if (string.IsNullOrWhiteSpace(
        backupStorageOptions.RootDirectory) ||
    !Path.IsPathFullyQualified(
        backupStorageOptions.RootDirectory))
{
    throw new InvalidOperationException(
        "Backup storage must use a fully qualified path.");
}

backupStorageOptions.RootDirectory =
    Path.TrimEndingDirectorySeparator(
        Path.GetFullPath(
            backupStorageOptions.RootDirectory));

builder.Services.AddSingleton(backupStorageOptions);

builder.Services.AddSingleton(
    builder.Configuration
        .GetSection(SqlServerBackupOptions.SectionName)
        .Get<SqlServerBackupOptions>()
    ?? new SqlServerBackupOptions());

builder.Services.AddSingleton<SqlBackupPathValidator>();
builder.Services.AddSingleton<SqlBackupConnectionFactory>();
builder.Services.AddScoped<ISqlServerBackupService, SqlServerBackupService>();
builder.Services.AddSingleton<IBackupStorageService, BackupStorageService>();
builder.Services.AddSingleton<BackupKeyProtectionService>();
builder.Services.AddSingleton<BackupRecoveryKeyService>();
builder.Services.AddSingleton<IBackupEncryptionService, BackupEncryptionService>();
builder.Services.AddSingleton<BackupFileIntegrityService>();
builder.Services.AddScoped<IBackupHistoryRepository, BackupHistoryRepository>();
builder.Services.AddScoped<IBackupRetentionPreviewService, BackupRetentionPreviewService>();
builder.Services.AddScoped<BackupCatalogService>();

builder.Services.AddScoped<IBackupCatalogService>(
    sp => sp.GetRequiredService<BackupCatalogService>());

builder.Services.AddScoped<IBackupHistoryQueryService>(
    sp => sp.GetRequiredService<BackupCatalogService>()); builder.Services.AddScoped<IBackupSettingsRepository, BackupSettingsRepository>();

builder.Services.AddScoped<IBackupSettingsService, BackupSettingsService>();
builder.Services.AddSingleton<BackupMaintenanceState>();

builder.Services.AddSingleton<IBackupMaintenanceState>(
    sp => sp.GetRequiredService<BackupMaintenanceState>());

builder.Services
    .AddOptions<BackupSchedulerOptions>()
    .Bind(builder.Configuration.GetSection(
        BackupSchedulerOptions.SectionName))
    .Validate(
        options =>
            options.CheckIntervalSeconds >= 30 &&
            options.CheckIntervalSeconds <= 3600,
        "Backup scheduler interval must be between 30 and 3600 seconds.")
    .ValidateOnStart();

builder.Services.AddStagedBackupWorkflow();
builder.Services.AddSingleton<RestoreStartupGuard>();

var administrator = new AdministratorScope(builder.Configuration, builder.Environment.EnvironmentName);
builder.Services.AddSingleton(administrator);
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = administrator.Validation();
        options.Events = new JwtBearerEvents
        {
            OnTokenValidated = context =>
            {
                if (!administrator.Allows(context.Principal))
                    context.Fail("Administrator identity required.");
                return Task.CompletedTask;
            }
        };
    });

builder.Services.AddAuthorization(options =>
{
    options.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser().RequireRole("Admin").Build();
    RestoreAuthorizationPolicy.Configure(
        options,
        builder.Configuration);
});

QuestPDF.Settings.License =
    QuestPDF.Infrastructure.LicenseType.Community;

InvoicePdfFontConfiguration.Initialize();

var app = builder.Build();

var startupConnectionFactory =
    app.Services.GetRequiredService<
        SqlBackupConnectionFactory>();

if (administrator.Database != startupConnectionFactory.DatabaseName)
    throw new InvalidOperationException("Authentication database mismatch.");

RestoreConfigurationGuard.Validate(
    backupStorageOptions,
    startupConnectionFactory,
    app.Environment.EnvironmentName);

app.Logger.LogInformation(
    "Backup and restore configuration validation passed.");

using var runtimeLock =
    AutoGarageRuntimeLock.Acquire(backupStorageOptions);

app.Logger.LogInformation(
    "AutoGarage runtime ownership acquired.");

var restoreStartupGuard = app.Services
    .GetRequiredService<RestoreStartupGuard>();

restoreStartupGuard.RequireSafeApiStartup();

app.Logger.LogInformation(
    "Offline restore startup validation passed.");

try
{
    var authorizationStore = app.Services
        .GetRequiredService<RestoreAuthorizationStore>();

    var cleanupResult =
        authorizationStore.CleanupExpiredAuthorizations();

    app.Logger.LogInformation(
        "Restore authorization cleanup completed. " +
        "Deleted: {Deleted}. Skipped: {Skipped}.",
        cleanupResult.Deleted,
        cleanupResult.Skipped);

    if (cleanupResult.Skipped > 0)
    {
        app.Logger.LogWarning(
            "Some restore authorization files require " +
            "inspection or were unavailable. Count: {Count}.",
            cleanupResult.Skipped);
    }
}
catch (Exception ex) when (
    ex is IOException or
          UnauthorizedAccessException or
          System.Security.Cryptography.CryptographicException or
          System.ComponentModel.Win32Exception)
{
    app.Logger.LogWarning(
        "Restore authorization cleanup could not complete. " +
        "Error type: {ErrorType}.",
        ex.GetType().Name);
}

if (Environment.GetEnvironmentVariable(
        "AUTOGARAGE_RUN_FAILED_BACKUP_CLEANUP") == "1")
{
    using var scope = app.Services.CreateScope();
    await IsolatedFailedBackupCleanup.ExecuteAsync(
        scope.ServiceProvider);

    Console.WriteLine(
        "Isolated failed-backup cleanup completed.");

    return;
}

if (app.Environment.IsDevelopment() &&
    Environment.GetEnvironmentVariable(
        "AUTOGARAGE_VALIDATE_BACKUP_CATALOG") == "1")
{
    using var scope = app.Services.CreateScope();

    var connectionFactory = scope.ServiceProvider
        .GetRequiredService<SqlBackupConnectionFactory>();

    var databaseName = connectionFactory.DatabaseName;

    if (!string.Equals(
            databaseName,
            "AutoGarageDb",
            StringComparison.OrdinalIgnoreCase))
    {
        throw new InvalidOperationException(
            "Backup target mismatch. Expected AutoGarageDb.");
    }

    app.Logger.LogInformation(
        "Verified backup target database: {DatabaseName}",
        databaseName);

    await app.Services
        .ValidateProductionBackupConsistencyAsync();

    app.Logger.LogInformation(
        "Production backup journal and catalog consistency validation succeeded.");

    if (!app.Services.IsBackupEncryptionKeyInitialized())
    {
        throw new InvalidOperationException(
            "Production backup recovery key is not initialized.");
    }

    app.Logger.LogInformation(
        "Production backup recovery key initialization verified.");
}


// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint(
            "/swagger/v1/swagger.json",
            "AutoGarage API v1");
    });
}

app.UseHttpsRedirection();

if (app.Environment.IsProduction())
{
    app.UseAutoGarageFrontend(Path.Combine(app.Environment.ContentRootPath, "wwwroot"));
}
else if (app.Environment.IsDevelopment() &&
         Environment.GetEnvironmentVariable("AUTOGARAGE_PREVIEW_WEB") == "1")
{
    app.UseAutoGarageFrontend(Path.GetFullPath(
        Path.Combine(app.Environment.ContentRootPath, "..", "..", "autogarage-frontend", "dist")));
}


if (app.Environment.IsDevelopment())
{
    app.UseCors("FrontendDev");
}

app.UseAuthentication();
app.UseAuthorization();

app.Use(async (context, next) =>
{
    if (!context.Request.Path.StartsWithSegments(
        "/api", StringComparison.OrdinalIgnoreCase))
    {
        await next(context);
        return;
    }

    var maintenance =
        context.RequestServices.GetRequiredService<
            BackupMaintenanceState>();

    if (!maintenance.TryEnterRequest())
    {
        context.Response.StatusCode =
            StatusCodes.Status503ServiceUnavailable;

        context.Response.Headers.RetryAfter = "60";

        await context.Response.WriteAsJsonAsync(new
        {
            message =
                "AutoGarage is temporarily unavailable " +
                "for database maintenance."
        });

        return;
    }

    try
    {
        await next(context);
    }
    finally
    {
        maintenance.ExitRequest();
    }
});

app.MapControllers();
app.Run();

