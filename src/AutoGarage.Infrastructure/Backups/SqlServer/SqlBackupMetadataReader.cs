using System.Data.Common;

namespace AutoGarage.Infrastructure.Backups.SqlServer;

internal static class SqlBackupMetadataReader
{
    public static string ReadString(
        DbDataReader reader,
        string column)
    {
        var value = ReadRequiredValue(reader, column);

        if (value is not string text ||
            string.IsNullOrWhiteSpace(text))
        {
            throw CreateInvalidMetadataException(column);
        }

        return text;
    }

    public static string? ReadNullableString(
        DbDataReader reader,
        string column)
    {
        var ordinal = GetOrdinal(reader, column);

        if (reader.IsDBNull(ordinal))
        {
            return null;
        }

        if (reader.GetValue(ordinal) is not string value)
        {
            throw CreateInvalidMetadataException(column);
        }

        return value;
    }

    public static int ReadInt32(
        DbDataReader reader,
        string column)
    {
        var value = ReadRequiredValue(reader, column);

        return value switch
        {
            byte number => number,
            short number => number,
            int number => number,

            _ => throw CreateInvalidMetadataException(column)
        };
    }

    public static decimal ReadBackupSize(
        DbDataReader reader,
        string column)
    {
        var value = ReadRequiredValue(reader, column);

        decimal size = value switch
        {
            byte number => number,
            short number => number,
            int number => number,
            long number => number,
            decimal number => number,

            _ => throw CreateInvalidMetadataException(column)
        };

        if (size <= 0 ||
            decimal.Truncate(size) != size)
        {
            throw new InvalidDataException(
                $"SQL backup metadata column '{column}' " +
                "must contain a positive whole number.");
        }

        return size;
    }

    public static bool ReadBoolean(
        DbDataReader reader,
        string column)
    {
        var value = ReadRequiredValue(reader, column);

        if (value is not bool result)
        {
            throw CreateInvalidMetadataException(column);
        }

        return result;
    }

    public static DateTime ReadDateTime(
        DbDataReader reader,
        string column)
    {
        var value = ReadRequiredValue(reader, column);

        if (value is not DateTime result)
        {
            throw CreateInvalidMetadataException(column);
        }

        return result;
    }

    public static Guid ReadGuid(
    DbDataReader reader,
    string column)
    {
        var value = ReadRequiredValue(reader, column);

        if (value is not Guid result ||
            result == Guid.Empty)
        {
            throw CreateInvalidMetadataException(column);
        }

        return result;
    }

    private static object ReadRequiredValue(
        DbDataReader reader,
        string column)
    {
        var ordinal = GetOrdinal(reader, column);

        if (reader.IsDBNull(ordinal))
        {
            throw new InvalidDataException(
                $"SQL backup metadata contains a NULL value " +
                $"for required column '{column}'.");
        }

        return reader.GetValue(ordinal);
    }

    private static int GetOrdinal(
        DbDataReader reader,
        string column)
    {
        ArgumentNullException.ThrowIfNull(reader);

        if (string.IsNullOrWhiteSpace(column))
        {
            throw new ArgumentException(
                "Metadata column name is required.",
                nameof(column));
        }

        try
        {
            return reader.GetOrdinal(column);
        }
        catch (IndexOutOfRangeException exception)
        {
            throw new InvalidDataException(
                $"Required SQL backup metadata column " +
                $"'{column}' is missing.",
                exception);
        }
        catch (ArgumentException exception)
        {
            throw new InvalidDataException(
                $"Required SQL backup metadata column " +
                $"'{column}' is missing.",
                exception);
        }
    }

    private static InvalidDataException
        CreateInvalidMetadataException(string column)
    {
        return new InvalidDataException(
            $"SQL backup metadata column '{column}' " +
            "contains an invalid or unsupported value.");
    }
}