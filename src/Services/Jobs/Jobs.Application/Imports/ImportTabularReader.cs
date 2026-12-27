using System.Globalization;
using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Text;
using System.Xml;

namespace Jobs.Application.Imports;

public interface IImportRowReader : IAsyncDisposable
{
    IReadOnlyList<string> Headers { get; }
    IAsyncEnumerable<ImportRawRow> ReadRowsAsync(CancellationToken cancellationToken = default);
}

public static class ImportTabularReader
{
    public static async Task<IImportRowReader> OpenAsync(
        Stream input,
        string format,
        CancellationToken cancellationToken = default) => format switch
        {
            "csv" => await CsvImportRowReader.OpenAsync(input, cancellationToken),
            "xlsx" => await XlsxImportRowReader.OpenAsync(input, cancellationToken),
            _ => throw new InvalidDataException("Unsupported import format.")
        };
}

internal sealed class CsvImportRowReader : IImportRowReader
{
    private readonly CsvRecordReader reader;

    private CsvImportRowReader(CsvRecordReader reader, IReadOnlyList<string> headers)
    {
        this.reader = reader;
        Headers = headers;
    }

    public IReadOnlyList<string> Headers { get; }

    public static async Task<CsvImportRowReader> OpenAsync(
        Stream input,
        CancellationToken cancellationToken)
    {
        var reader = new CsvRecordReader(input);
        var headers = await reader.ReadRecordAsync(cancellationToken)
            ?? throw new InvalidDataException("Import file is empty.");
        return new CsvImportRowReader(reader, headers.Select(ImportRowParser.NormalizeHeader).ToArray());
    }

    public async IAsyncEnumerable<ImportRawRow> ReadRowsAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        long rowNumber = 1;
        while (await reader.ReadRecordAsync(cancellationToken) is { } values)
        {
            rowNumber++;
            if (values.All(string.IsNullOrWhiteSpace)) continue;
            yield return MapRow(Headers, values, rowNumber);
        }
    }

    public ValueTask DisposeAsync() => reader.DisposeAsync();

    internal static ImportRawRow MapRow(
        IReadOnlyList<string> headers,
        IReadOnlyList<string> values,
        long rowNumber)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < Math.Min(headers.Count, values.Count); index++)
            map[headers[index]] = values[index] ?? string.Empty;
        if (values.Count == headers.Count) return new ImportRawRow(rowNumber, map);
        return new ImportRawRow(rowNumber, map,
        [
            new ImportRowIssue(
                rowNumber,
                "column_count_mismatch",
                "row",
                $"Row contains {values.Count} columns but the template defines {headers.Count}.")
        ]);
    }

    private sealed class CsvRecordReader : IAsyncDisposable
    {
        private readonly StreamReader reader;
        private readonly char[] buffer = new char[8192];
        private int offset;
        private int count;
        private int pushed = -1;

        public CsvRecordReader(Stream input) =>
            reader = new StreamReader(input, new UTF8Encoding(false, true), true, 65536, leaveOpen: true);

        public async Task<IReadOnlyList<string>?> ReadRecordAsync(CancellationToken cancellationToken)
        {
            var fields = new List<string>();
            var field = new StringBuilder();
            var quoted = false;
            var hasContent = false;
            while (true)
            {
                var value = await ReadCharAsync(cancellationToken);
                if (value < 0)
                {
                    if (quoted) throw new InvalidDataException("CSV contains an unterminated quoted field.");
                    if (!hasContent && fields.Count == 0 && field.Length == 0) return null;
                    fields.Add(field.ToString());
                    return fields;
                }

                var character = (char)value;
                hasContent = true;
                if (quoted)
                {
                    if (character != '"')
                    {
                        field.Append(character);
                        continue;
                    }
                    var next = await ReadCharAsync(cancellationToken);
                    if (next == '"')
                    {
                        field.Append('"');
                        continue;
                    }
                    quoted = false;
                    pushed = next;
                    continue;
                }

                if (character == '"' && field.Length == 0)
                {
                    quoted = true;
                    continue;
                }
                if (character == ',')
                {
                    fields.Add(field.ToString());
                    field.Clear();
                    continue;
                }
                if (character is '\r' or '\n')
                {
                    if (character == '\r')
                    {
                        var next = await ReadCharAsync(cancellationToken);
                        if (next != '\n') pushed = next;
                    }
                    fields.Add(field.ToString());
                    return fields;
                }
                field.Append(character);
            }
        }

        public ValueTask DisposeAsync()
        {
            reader.Dispose();
            return ValueTask.CompletedTask;
        }

        private async ValueTask<int> ReadCharAsync(CancellationToken cancellationToken)
        {
            if (pushed >= 0)
            {
                var value = pushed;
                pushed = -1;
                return value;
            }
            if (offset < count) return buffer[offset++];
            count = await reader.ReadAsync(buffer.AsMemory(), cancellationToken);
            offset = 0;
            return count == 0 ? -1 : buffer[offset++];
        }
    }
}

internal sealed class XlsxImportRowReader : IImportRowReader
{
    private const string SpreadsheetNamespace = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private readonly ZipArchive archive;
    private readonly IReadOnlyList<ZipArchiveEntry> sheets;
    private readonly IReadOnlyList<string> sharedStrings;

    private XlsxImportRowReader(
        ZipArchive archive,
        IReadOnlyList<ZipArchiveEntry> sheets,
        IReadOnlyList<string> sharedStrings,
        IReadOnlyList<string> headers)
    {
        this.archive = archive;
        this.sheets = sheets;
        this.sharedStrings = sharedStrings;
        Headers = headers;
    }

    public IReadOnlyList<string> Headers { get; }

    public static async Task<XlsxImportRowReader> OpenAsync(
        Stream input,
        CancellationToken cancellationToken)
    {
        ZipArchive archive;
        try { archive = new ZipArchive(input, ZipArchiveMode.Read, leaveOpen: true); }
        catch (InvalidDataException exception)
        {
            throw new InvalidDataException("Excel import file is invalid.", exception);
        }

        var sheets = archive.Entries
            .Where(entry => entry.FullName.StartsWith("xl/worksheets/sheet", StringComparison.OrdinalIgnoreCase) &&
                entry.FullName.EndsWith(".xml", StringComparison.OrdinalIgnoreCase))
            .OrderBy(entry => SheetNumber(entry.FullName))
            .ToArray();
        if (sheets.Length == 0)
        {
            archive.Dispose();
            throw new InvalidDataException("Excel import contains no worksheets.");
        }
        var sharedStrings = await ReadSharedStringsAsync(archive, cancellationToken);
        var first = await ReadFirstRowAsync(sheets[0], sharedStrings, cancellationToken)
            ?? throw new InvalidDataException("Excel import is empty.");
        return new XlsxImportRowReader(
            archive,
            sheets,
            sharedStrings,
            first.Select(ImportRowParser.NormalizeHeader).ToArray());
    }

    public async IAsyncEnumerable<ImportRawRow> ReadRowsAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        long outputRow = 1;
        foreach (var sheet in sheets)
        {
            var sheetRow = 0;
            await foreach (var values in ReadSheetAsync(sheet, sharedStrings, cancellationToken))
            {
                sheetRow++;
                if (sheetRow == 1)
                {
                    var headers = values.Select(ImportRowParser.NormalizeHeader).ToArray();
                    if (!headers.SequenceEqual(Headers, StringComparer.OrdinalIgnoreCase))
                        throw new InvalidDataException($"Worksheet '{sheet.Name}' uses different import headers.");
                    continue;
                }
                if (values.All(string.IsNullOrWhiteSpace)) continue;
                outputRow++;
                if (values.Count >= Headers.Count)
                {
                    yield return CsvImportRowReader.MapRow(Headers, values, outputRow);
                    continue;
                }

                var padded = new string[Headers.Count];
                Array.Fill(padded, string.Empty);
                for (var index = 0; index < values.Count; index++) padded[index] = values[index];
                yield return CsvImportRowReader.MapRow(Headers, padded, outputRow);
            }
        }
    }

    public ValueTask DisposeAsync()
    {
        archive.Dispose();
        return ValueTask.CompletedTask;
    }

    private static async Task<IReadOnlyList<string>?> ReadFirstRowAsync(
        ZipArchiveEntry sheet,
        IReadOnlyList<string> sharedStrings,
        CancellationToken cancellationToken)
    {
        await foreach (var row in ReadSheetAsync(sheet, sharedStrings, cancellationToken)) return row;
        return null;
    }

    private static async IAsyncEnumerable<IReadOnlyList<string>> ReadSheetAsync(
        ZipArchiveEntry sheet,
        IReadOnlyList<string> sharedStrings,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        await using var stream = sheet.Open();
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            Async = true,
            IgnoreComments = true,
            IgnoreWhitespace = true,
            DtdProcessing = DtdProcessing.Prohibit
        });
        while (await reader.ReadAsync())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (reader.NodeType != XmlNodeType.Element || reader.LocalName != "row" ||
                reader.NamespaceURI != SpreadsheetNamespace) continue;
            using var subtree = reader.ReadSubtree();
            var cells = new SortedDictionary<int, string>();
            while (await subtree.ReadAsync())
            {
                if (subtree.NodeType != XmlNodeType.Element || subtree.LocalName != "c") continue;
                var reference = subtree.GetAttribute("r") ?? string.Empty;
                var type = subtree.GetAttribute("t") ?? string.Empty;
                var column = ColumnIndex(reference);
                if (column <= 0) continue;
                using var cell = subtree.ReadSubtree();
                var text = new StringBuilder();
                string? raw = null;
                while (await cell.ReadAsync())
                {
                    if (cell.NodeType != XmlNodeType.Element) continue;
                    if (cell.LocalName == "v") raw = await cell.ReadElementContentAsStringAsync();
                    else if (cell.LocalName == "t") text.Append(await cell.ReadElementContentAsStringAsync());
                }
                var value = type switch
                {
                    "s" when int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var index) &&
                        index >= 0 && index < sharedStrings.Count => sharedStrings[index],
                    "b" => raw == "1" ? "true" : "false",
                    "inlineStr" => text.ToString(),
                    _ => raw ?? text.ToString()
                };
                cells[column] = value;
            }
            var width = cells.Count == 0 ? 0 : cells.Keys.Max();
            var values = new string[width];
            Array.Fill(values, string.Empty);
            foreach (var (column, value) in cells) values[column - 1] = value;
            yield return values;
        }
    }

    private static async Task<IReadOnlyList<string>> ReadSharedStringsAsync(
        ZipArchive archive,
        CancellationToken cancellationToken)
    {
        var entry = archive.GetEntry("xl/sharedStrings.xml");
        if (entry == null) return [];
        const int maxStrings = 2_000_000;
        const long maxCharacters = 64L * 1024 * 1024;
        var result = new List<string>();
        long characters = 0;
        await using var stream = entry.Open();
        using var reader = XmlReader.Create(stream, new XmlReaderSettings
        {
            Async = true,
            IgnoreComments = true,
            IgnoreWhitespace = true,
            DtdProcessing = DtdProcessing.Prohibit
        });
        while (await reader.ReadAsync())
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (reader.NodeType != XmlNodeType.Element || reader.LocalName != "si") continue;
            using var subtree = reader.ReadSubtree();
            var value = new StringBuilder();
            while (await subtree.ReadAsync())
                if (subtree.NodeType == XmlNodeType.Element && subtree.LocalName == "t")
                    value.Append(await subtree.ReadElementContentAsStringAsync());
            result.Add(value.ToString());
            characters += value.Length;
            if (result.Count > maxStrings || characters > maxCharacters)
                throw new InvalidDataException("Excel shared string table is too large. Use CSV for this import.");
        }
        return result;
    }

    private static int ColumnIndex(string reference)
    {
        var index = 0;
        foreach (var character in reference)
        {
            if (!char.IsAsciiLetter(character)) break;
            index = checked(index * 26 + char.ToUpperInvariant(character) - 'A' + 1);
        }
        return index;
    }

    private static int SheetNumber(string name)
    {
        var fileName = Path.GetFileNameWithoutExtension(name);
        return int.TryParse(fileName.AsSpan("sheet".Length), out var number) ? number : int.MaxValue;
    }
}
