using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AutoGarage.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class EnsureUsersTable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
        IF OBJECT_ID(N'dbo.Users', N'U') IS NULL
        BEGIN
            CREATE TABLE dbo.Users
            (
                UserId BIGINT IDENTITY(1,1) NOT NULL,
                Username NVARCHAR(100) NOT NULL,
                PasswordHash NVARCHAR(500) NOT NULL,
                DisplayName NVARCHAR(150) NOT NULL,
                Email NVARCHAR(254) NULL,
                IsActive BIT NOT NULL
                    CONSTRAINT DF_Users_IsActive DEFAULT (1),
                LastLoginAt DATETIME2(7) NULL,
                CreatedAt DATETIME2(7) NOT NULL
                    CONSTRAINT DF_Users_CreatedAt
                    DEFAULT (SYSUTCDATETIME()),
                UpdatedAt DATETIME2(7) NULL,
                IsDeleted BIT NOT NULL
                    CONSTRAINT DF_Users_IsDeleted DEFAULT (0),
                DeletedAt DATETIME2(7) NULL,

                CONSTRAINT PK_Users
                    PRIMARY KEY (UserId)
            );

            CREATE UNIQUE INDEX UQ_Users_Username
                ON dbo.Users(Username);

            CREATE INDEX IX_Users_Email
                ON dbo.Users(Email);

            CREATE INDEX IX_Users_IsActive_IsDeleted
                ON dbo.Users(IsActive, IsDeleted);
        END;
        """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
