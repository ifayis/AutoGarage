using System.Data;
using AutoGarage.Infrastructure.Backups.SqlServer;
using Xunit;

namespace AutoGarage.IntegrationTests.Backups.SqlServer;

public sealed class SqlBackupMetadataReaderTests
{
    private const string Column = "MetadataValue";

    private static DataTableReader CreateReader(
        Type type,
        object? value)
    {
        var table = new DataTable();

        table.Columns.Add(Column, type);

        table.Rows.Add(
            new object[]
            {
                value ?? DBNull.Value
            });

        var reader = table.CreateDataReader();

        Assert.True(reader.Read());

        return reader;
    }

    [Fact]
    public void SQL45_ValidRequiredString_IsAccepted()
    {
        using var reader = CreateReader(
            typeof(string),
            "AutoGarage_BackupTests");

        var result =
            SqlBackupMetadataReader.ReadString(
                reader,
                Column);

        Assert.Equal(
            "AutoGarage_BackupTests",
            result);
    }

    [Fact]
    public void SQL46_NullRequiredString_IsRejected()
    {
        using var reader = CreateReader(
            typeof(string),
            null);

        var exception =
            Assert.Throws<InvalidDataException>(() =>
                SqlBackupMetadataReader.ReadString(
                    reader,
                    Column));

        Assert.Contains(Column, exception.Message);
        Assert.Contains("NULL", exception.Message);
    }

    [Fact]
    public void SQL47_EmptyRequiredString_IsRejected()
    {
        using var reader = CreateReader(
            typeof(string),
            string.Empty);

        Assert.Throws<InvalidDataException>(() =>
            SqlBackupMetadataReader.ReadString(
                reader,
                Column));
    }

    [Fact]
    public void SQL48_WhitespaceRequiredString_IsRejected()
    {
        using var reader = CreateReader(
            typeof(string),
            "   ");

        Assert.Throws<InvalidDataException>(() =>
            SqlBackupMetadataReader.ReadString(
                reader,
                Column));
    }

    [Fact]
    public void SQL49_NullableString_AcceptsNull()
    {
        using var reader = CreateReader(
            typeof(string),
            null);

        var result =
            SqlBackupMetadataReader.ReadNullableString(
                reader,
                Column);

        Assert.Null(result);
    }

    [Fact]
    public void SQL50_MissingColumn_IsRejected()
    {
        using var reader = CreateReader(
            typeof(string),
            "Valid");

        var exception =
            Assert.Throws<InvalidDataException>(() =>
                SqlBackupMetadataReader.ReadString(
                    reader,
                    "MissingColumn"));

        Assert.Contains(
            "MissingColumn",
            exception.Message);
    }

    [Fact]
    public void SQL51_ValidInt32_IsAccepted()
    {
        using var reader = CreateReader(
            typeof(int),
            16);

        Assert.Equal(
            16,
            SqlBackupMetadataReader.ReadInt32(
                reader,
                Column));
    }

    [Fact]
    public void SQL52_NullInteger_IsRejected()
    {
        using var reader = CreateReader(
            typeof(int),
            null);

        Assert.Throws<InvalidDataException>(() =>
            SqlBackupMetadataReader.ReadInt32(
                reader,
                Column));
    }

    [Fact]
    public void SQL53_StringInteger_IsRejected()
    {
        using var reader = CreateReader(
            typeof(string),
            "16");

        Assert.Throws<InvalidDataException>(() =>
            SqlBackupMetadataReader.ReadInt32(
                reader,
                Column));
    }

    [Fact]
    public void SQL54_Int64BackupSize_IsAccepted()
    {
        using var reader = CreateReader(
            typeof(long),
            3760128L);

        Assert.Equal(
            3760128m,
            SqlBackupMetadataReader.ReadBackupSize(
                reader,
                Column));
    }

    [Fact]
    public void SQL55_DecimalBackupSize_IsAccepted()
    {
        using var reader = CreateReader(
            typeof(decimal),
            3760128m);

        Assert.Equal(
            3760128m,
            SqlBackupMetadataReader.ReadBackupSize(
                reader,
                Column));
    }

    [Fact]
    public void SQL56_LargeDecimalBackupSize_IsPreserved()
    {
        decimal size = (decimal)long.MaxValue + 1m;

        using var reader = CreateReader(
            typeof(decimal),
            size);

        Assert.Equal(
            size,
            SqlBackupMetadataReader.ReadBackupSize(
                reader,
                Column));
    }

    [Fact]
    public void SQL57_FractionalBackupSize_IsRejected()
    {
        using var reader = CreateReader(
            typeof(decimal),
            100.500m);

        Assert.Throws<InvalidDataException>(() =>
            SqlBackupMetadataReader.ReadBackupSize(
                reader,
                Column));
    }

    [Fact]
    public void SQL58_ValidBoolean_IsAccepted()
    {
        using var reader = CreateReader(
            typeof(bool),
            true);

        Assert.True(
            SqlBackupMetadataReader.ReadBoolean(
                reader,
                Column));
    }

    [Fact]
    public void SQL59_NullBoolean_IsRejected()
    {
        using var reader = CreateReader(
            typeof(bool),
            null);

        Assert.Throws<InvalidDataException>(() =>
            SqlBackupMetadataReader.ReadBoolean(
                reader,
                Column));
    }

    [Fact]
    public void SQL60_IntegerBoolean_IsRejected()
    {
        using var reader = CreateReader(
            typeof(int),
            1);

        Assert.Throws<InvalidDataException>(() =>
            SqlBackupMetadataReader.ReadBoolean(
                reader,
                Column));
    }

    [Fact]
    public void SQL61_ValidDateTime_IsAccepted()
    {
        var date = new DateTime(
            2026, 12, 16, 10, 30, 0);

        using var reader = CreateReader(
            typeof(DateTime),
            date);

        Assert.Equal(
            date,
            SqlBackupMetadataReader.ReadDateTime(
                reader,
                Column));
    }

    [Fact]
    public void SQL62_NullDateTime_IsRejected()
    {
        using var reader = CreateReader(
            typeof(DateTime),
            null);

        Assert.Throws<InvalidDataException>(() =>
            SqlBackupMetadataReader.ReadDateTime(
                reader,
                Column));
    }

    [Fact]
    public void SQL63_StringDateTime_IsRejected()
    {
        using var reader = CreateReader(
            typeof(string),
            "2026-12-16");

        Assert.Throws<InvalidDataException>(() =>
            SqlBackupMetadataReader.ReadDateTime(
                reader,
                Column));
    }

    [Fact]
    public void SQL64_ZeroBackupSize_IsRejected()
    {
        using var reader = CreateReader(
            typeof(decimal),
            0m);

        Assert.Throws<InvalidDataException>(() =>
            SqlBackupMetadataReader.ReadBackupSize(
                reader,
                Column));
    }

    [Fact]
    public void SQL65_NegativeBackupSize_IsRejected()
    {
        using var reader = CreateReader(
            typeof(decimal),
            -100m);

        Assert.Throws<InvalidDataException>(() =>
            SqlBackupMetadataReader.ReadBackupSize(
                reader,
                Column));
    }

    [Fact]
    public void SQL66_NullBackupSize_IsRejected()
    {
        using var reader = CreateReader(
            typeof(decimal),
            null);

        Assert.Throws<InvalidDataException>(() =>
            SqlBackupMetadataReader.ReadBackupSize(
                reader,
                Column));
    }

    [Fact]
    public void SQL67_StringBackupSize_IsRejected()
    {
        using var reader = CreateReader(
            typeof(string),
            "3760128");

        Assert.Throws<InvalidDataException>(() =>
            SqlBackupMetadataReader.ReadBackupSize(
                reader,
                Column));
    }

    [Fact]
    public void SQL68_Int16Metadata_IsAccepted()
    {
        using var reader = CreateReader(
            typeof(short),
            (short)1);

        Assert.Equal(
            1,
            SqlBackupMetadataReader.ReadInt32(
                reader,
                Column));
    }

    [Fact]
    public void SQL69_ByteMetadata_IsAccepted()
    {
        using var reader = CreateReader(
            typeof(byte),
            (byte)16);

        Assert.Equal(
            16,
            SqlBackupMetadataReader.ReadInt32(
                reader,
                Column));
    }

    [Fact]
    public void SQL70_NullableString_AcceptsValidString()
    {
        using var reader = CreateReader(
            typeof(string),
            "SQLEXPRESS");

        Assert.Equal(
            "SQLEXPRESS",
            SqlBackupMetadataReader.ReadNullableString(
                reader,
                Column));
    }

    [Fact]
    public void SQL71_NullableString_RejectsIncorrectType()
    {
        using var reader = CreateReader(
            typeof(int),
            123);

        Assert.Throws<InvalidDataException>(() =>
            SqlBackupMetadataReader.ReadNullableString(
                reader,
                Column));
    }

    [Fact]
    public void SQL72_ValidFalseBoolean_IsAccepted()
    {
        using var reader = CreateReader(
            typeof(bool),
            false);

        Assert.False(
            SqlBackupMetadataReader.ReadBoolean(
                reader,
                Column));
    }

    [Fact]
    public void SQL73_RequiredString_RejectsIncorrectType()
    {
        using var reader = CreateReader(
            typeof(int),
            123);

        Assert.Throws<InvalidDataException>(() =>
            SqlBackupMetadataReader.ReadString(
                reader,
                Column));
    }
}