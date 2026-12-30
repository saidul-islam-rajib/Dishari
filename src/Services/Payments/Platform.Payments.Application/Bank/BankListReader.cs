using System.Globalization;
using Microsoft.VisualBasic.FileIO;
using Platform.Domain;
using Platform.Payments.Domain.Bank;
using Platform.Payments.Domain.Book;

namespace Platform.Payments.Application.Bank;

public sealed record BankFormat(
    string Separator, string Day, IReadOnlyList<string> DayFormats, string Number, string Text, string In, string Out);

public interface IBankRules
{
    string ReferencePrefix { get; }

    IReadOnlyList<BankFormat> Formats { get; }
}

public sealed record ReadLine(string BankNumber, DateOnly Day, string Text, long Paisa);

public sealed class BankListReader(IBankRules rules)
{
    public const int MostRows = 5_000;
    public const int LongestNumber = 100;
    public const int LongestText = 500;

    public Result<IReadOnlyList<ReadLine>> Read(string content)
    {
        foreach (var format in rules.Formats)
        {
            using var parser = new TextFieldParser(new StringReader(content.TrimStart('\uFEFF')));
            parser.SetDelimiters(format.Separator);
            parser.HasFieldsEnclosedInQuotes = true;

            if (ReadFields(parser) is { } headings && Columns.Find(format, headings) is { } columns)
            {
                return ReadRows(parser, format, columns);
            }
        }

        return new Error(BankErrorCodes.UnknownFormat, ErrorKind.Invalid);
    }

    private static Result<IReadOnlyList<ReadLine>> ReadRows(TextFieldParser parser, BankFormat format, Columns columns)
    {
        var lines = new Dictionary<string, ReadLine>(StringComparer.Ordinal);

        for (var row = 1; !parser.EndOfData; row++)
        {
            if (row > MostRows)
            {
                return new Error(BankErrorCodes.TooManyRows, ErrorKind.Invalid);
            }

            if (ReadFields(parser) is not { } fields || ReadLine(fields, format, columns) is not { } line)
            {
                return new Error(BankErrorCodes.BrokenRow, ErrorKind.Invalid, RowOf(row));
            }

            if (lines.TryGetValue(line.BankNumber, out var known) && known != line)
            {
                return new Error(BankErrorCodes.ChangedRow, ErrorKind.Conflict, RowOf(row));
            }

            lines[line.BankNumber] = line;
        }

        return lines.Values.ToArray();
    }

    private static ReadLine? ReadLine(string[] fields, BankFormat format, Columns columns)
    {
        if (fields.Length <= columns.Last
            || !DateOnly.TryParseExact(
                fields[columns.Day], [.. format.DayFormats], CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            || fields[columns.Number] is not { Length: > 0 and <= LongestNumber } number
            || fields[columns.Text] is not { Length: <= LongestText } text
            || ReadPaisa(fields[columns.In]) is not { } comes
            || ReadPaisa(fields[columns.Out]) is not { } goes
            || (comes == 0) == (goes == 0))
        {
            return null;
        }

        return new ReadLine(number, day, text, comes - goes);
    }

    private static long? ReadPaisa(string text)
    {
        if (text.Length == 0)
        {
            return 0;
        }

        const NumberStyles style = NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands;
        return decimal.TryParse(text, style, CultureInfo.InvariantCulture, out var taka)
            && taka <= Booking.Most
            && taka * Money.PaisaInTaka is var paisa
            && paisa == decimal.Truncate(paisa)
            && paisa <= Booking.Most
                ? (long)paisa
                : null;
    }

    private static string[]? ReadFields(TextFieldParser parser)
    {
        try
        {
            return parser.ReadFields();
        }
        catch (MalformedLineException)
        {
            return null;
        }
    }

    private static string RowOf(int row) => row.ToString(CultureInfo.InvariantCulture);

    private sealed record Columns(int Day, int Number, int Text, int In, int Out)
    {
        public int Last => new[] { Day, Number, Text, In, Out }.Max();

        public static Columns? Find(BankFormat format, string[] headings)
        {
            int At(string title) => Array.FindIndex(headings, heading => heading.Equals(title, StringComparison.OrdinalIgnoreCase));
            var columns = new Columns(At(format.Day), At(format.Number), At(format.Text), At(format.In), At(format.Out));
            return new[] { columns.Day, columns.Number, columns.Text, columns.In, columns.Out }.Min() < 0 ? null : columns;
        }
    }
}
