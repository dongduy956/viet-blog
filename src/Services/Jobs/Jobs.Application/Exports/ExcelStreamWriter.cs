using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;

namespace Jobs.Application.Exports;

public static class ExcelStreamWriter
{
    public const string ContentType = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet";
    private const string SpreadsheetNamespace = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
    private const string RelationshipNamespace = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    public const int MaxRowsPerSheet = 1_048_576;

    public static async Task<long> WriteAsync(
        Stream output,
        IReadOnlyList<string> headers,
        IAsyncEnumerable<IReadOnlyList<string?>> rows,
        Action<long> reportProgress,
        CancellationToken cancellationToken,
        int maxRowsPerSheet = MaxRowsPerSheet)
    {
        if (headers.Count is < 1 or > 16_384) throw new ArgumentOutOfRangeException(nameof(headers));
        if (maxRowsPerSheet is < 2 or > MaxRowsPerSheet) throw new ArgumentOutOfRangeException(nameof(maxRowsPerSheet));
        using var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true);
        await using var enumerator = rows.GetAsyncEnumerator(cancellationToken);
        var hasRow = await enumerator.MoveNextAsync();
        var sheetCount = 0;
        long totalRows = 0;
        do
        {
            cancellationToken.ThrowIfCancellationRequested();
            sheetCount++;
            await using var stream = archive.CreateEntry($"xl/worksheets/sheet{sheetCount}.xml", CompressionLevel.Fastest).Open();
            using var writer = XmlWriter.Create(stream, new XmlWriterSettings
            {
                Async = true,
                Encoding = new UTF8Encoding(false),
                CloseOutput = false
            });
            await writer.WriteStartDocumentAsync();
            await writer.WriteStartElementAsync(null, "worksheet", SpreadsheetNamespace);
            await writer.WriteRawAsync("<sheetViews><sheetView workbookViewId=\"0\"><pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/></sheetView></sheetViews>");
            await writer.WriteRawAsync($"<cols><col min=\"1\" max=\"{headers.Count}\" width=\"26\" customWidth=\"1\"/></cols>");
            await writer.WriteStartElementAsync(null, "sheetData", SpreadsheetNamespace);
            await WriteRowAsync(writer, headers, 1, isHeader: true);
            var rowIndex = 1;
            while (hasRow && rowIndex < maxRowsPerSheet)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (enumerator.Current.Count != headers.Count)
                    throw new InvalidOperationException("Export row does not match the Excel columns.");
                await WriteRowAsync(writer, enumerator.Current, ++rowIndex, isHeader: false);
                reportProgress(++totalRows);
                if (totalRows % 256 == 0)
                {
                    await writer.FlushAsync();
                    await stream.FlushAsync(cancellationToken);
                }
                hasRow = await enumerator.MoveNextAsync();
            }
            await writer.WriteEndElementAsync();
            await writer.WriteStartElementAsync(null, "autoFilter", SpreadsheetNamespace);
            await writer.WriteAttributeStringAsync(null, "ref", null, $"A1:{ColumnName(headers.Count)}{rowIndex}");
            await writer.WriteEndElementAsync();
            await writer.WriteEndElementAsync();
            await writer.WriteEndDocumentAsync();
            await writer.FlushAsync();
        } while (hasRow);

        await WritePackageAsync(archive, sheetCount, cancellationToken);
        return totalRows;
    }

    private static async Task WriteRowAsync(XmlWriter writer, IReadOnlyList<string?> values, int rowIndex, bool isHeader)
    {
        await writer.WriteStartElementAsync(null, "row", SpreadsheetNamespace);
        await writer.WriteAttributeStringAsync(null, "r", null, rowIndex.ToString(CultureInfo.InvariantCulture));
        for (var columnIndex = 0; columnIndex < values.Count; columnIndex++)
        {
            var text = values[columnIndex] ?? "";
            if (text.Length > 32_767)
                throw new InvalidOperationException("An Excel cell exceeds 32767 characters. Use CSV for this export.");
            await writer.WriteStartElementAsync(null, "c", SpreadsheetNamespace);
            await writer.WriteAttributeStringAsync(null, "r", null, $"{ColumnName(columnIndex + 1)}{rowIndex}");
            await writer.WriteAttributeStringAsync(null, "t", null, "inlineStr");
            if (isHeader) await writer.WriteAttributeStringAsync(null, "s", null, "1");
            await writer.WriteStartElementAsync(null, "is", SpreadsheetNamespace);
            await writer.WriteStartElementAsync(null, "t", SpreadsheetNamespace);
            await writer.WriteAttributeStringAsync("xml", "space", "http://www.w3.org/XML/1998/namespace", "preserve");
            await writer.WriteStringAsync(text);
            await writer.WriteEndElementAsync();
            await writer.WriteEndElementAsync();
            await writer.WriteEndElementAsync();
        }
        await writer.WriteEndElementAsync();
    }

    private static string ColumnName(int column)
    {
        var name = "";
        while (column > 0)
        {
            column--;
            name = (char)('A' + column % 26) + name;
            column /= 26;
        }
        return name;
    }

    private static async Task WritePackageAsync(ZipArchive archive, int sheetCount, CancellationToken cancellationToken)
    {
        var contentTypes = new StringBuilder("<Types xmlns=\"http://schemas.openxmlformats.org/package/2006/content-types\"><Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/><Default Extension=\"xml\" ContentType=\"application/xml\"/><Override PartName=\"/xl/workbook.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml\"/><Override PartName=\"/xl/styles.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.styles+xml\"/>");
        var workbook = new StringBuilder($"<workbook xmlns=\"{SpreadsheetNamespace}\" xmlns:r=\"{RelationshipNamespace}\"><sheets>");
        var relationships = new StringBuilder("<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\">");
        for (var sheet = 1; sheet <= sheetCount; sheet++)
        {
            contentTypes.Append($"<Override PartName=\"/xl/worksheets/sheet{sheet}.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml\"/>");
            workbook.Append($"<sheet name=\"Export {sheet}\" sheetId=\"{sheet}\" r:id=\"sheet{sheet}\"/>");
            relationships.Append($"<Relationship Id=\"sheet{sheet}\" Type=\"{RelationshipNamespace}/worksheet\" Target=\"worksheets/sheet{sheet}.xml\"/>");
        }
        contentTypes.Append("</Types>");
        workbook.Append("</sheets></workbook>");
        relationships.Append($"<Relationship Id=\"styles\" Type=\"{RelationshipNamespace}/styles\" Target=\"styles.xml\"/></Relationships>");
        await WriteEntryAsync(archive, "[Content_Types].xml", contentTypes.ToString(), cancellationToken);
        await WriteEntryAsync(archive, "xl/workbook.xml", workbook.ToString(), cancellationToken);
        await WriteEntryAsync(archive, "xl/_rels/workbook.xml.rels", relationships.ToString(), cancellationToken);
        await WriteEntryAsync(archive, "_rels/.rels", $"<Relationships xmlns=\"http://schemas.openxmlformats.org/package/2006/relationships\"><Relationship Id=\"workbook\" Type=\"{RelationshipNamespace}/officeDocument\" Target=\"xl/workbook.xml\"/></Relationships>", cancellationToken);
        await WriteEntryAsync(archive, "xl/styles.xml", $"<styleSheet xmlns=\"{SpreadsheetNamespace}\"><fonts count=\"2\"><font><sz val=\"11\"/><name val=\"Calibri\"/></font><font><b/><sz val=\"11\"/><name val=\"Calibri\"/></font></fonts><fills count=\"2\"><fill><patternFill patternType=\"none\"/></fill><fill><patternFill patternType=\"gray125\"/></fill></fills><borders count=\"1\"><border/></borders><cellStyleXfs count=\"1\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\"/></cellStyleXfs><cellXfs count=\"2\"><xf numFmtId=\"0\" fontId=\"0\" fillId=\"0\" borderId=\"0\" xfId=\"0\"/><xf numFmtId=\"0\" fontId=\"1\" fillId=\"0\" borderId=\"0\" xfId=\"0\" applyFont=\"1\"/></cellXfs><cellStyles count=\"1\"><cellStyle name=\"Normal\" xfId=\"0\" builtinId=\"0\"/></cellStyles></styleSheet>", cancellationToken);
    }

    private static async Task WriteEntryAsync(ZipArchive archive, string path, string content, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var stream = archive.CreateEntry(path, CompressionLevel.Fastest).Open();
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false));
        await writer.WriteAsync(content.AsMemory(), cancellationToken);
    }
}
