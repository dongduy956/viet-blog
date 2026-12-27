using System.IO.Compression;
using System.Text;
using Jobs.Application.Exports;
using Jobs.Application.Imports;

namespace Tests;

public sealed class ImportTabularReaderTests
{
    [Fact]
    public async Task Csv_reader_streams_quoted_fields_newlines_and_reports_bad_column_counts()
    {
        const string csv = "\uFEFFcode,name,description\r\n" +
            "editor,\"Editor, senior\",\"line 1\r\nline 2\"\r\n" +
            "author,Author,description,unexpected\r\n";
        await using var input = new MemoryStream(Encoding.UTF8.GetBytes(csv));
        await using var reader = await ImportTabularReader.OpenAsync(input, "csv");

        var rows = await ReadAllAsync(reader);

        Assert.Equal(["code", "name", "description"], reader.Headers);
        Assert.Equal(2, rows.Count);
        Assert.Equal("Editor, senior", rows[0].Values["name"]);
        Assert.Equal("line 1\r\nline 2", rows[0].Values["description"]);
        var issue = Assert.Single(rows[1].ReaderIssues!);
        Assert.Equal("column_count_mismatch", issue.Code);
        Assert.Equal(3, issue.RowNumber);
    }

    [Fact]
    public async Task Xlsx_template_round_trips_through_the_streaming_reader()
    {
        await using var workbook = new MemoryStream();
        await ExcelStreamWriter.WriteAsync(
            workbook,
            ["code", "name", "description", "is_active"],
            Rows(["editor", "Editor", "Quản trị nội dung", "true"]),
            _ => { },
            default);
        workbook.Position = 0;

        await using var reader = await ImportTabularReader.OpenAsync(workbook, "xlsx");
        var row = Assert.Single(await ReadAllAsync(reader));

        Assert.Equal("editor", row.Values["code"]);
        Assert.Equal("Quản trị nội dung", row.Values["description"]);
        Assert.Equal("true", row.Values["is_active"]);
    }

    [Fact]
    public async Task Xlsx_reader_pads_sparse_trailing_cells_as_empty_values()
    {
        await using var workbook = new MemoryStream();
        using (var archive = new ZipArchive(workbook, ZipArchiveMode.Create, leaveOpen: true))
        {
            var sheet = archive.CreateEntry("xl/worksheets/sheet1.xml");
            await using var stream = sheet.Open();
            await using var writer = new StreamWriter(stream, new UTF8Encoding(false));
            await writer.WriteAsync("""
                <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
                  <sheetData>
                    <row r="1">
                      <c r="A1" t="inlineStr"><is><t>code</t></is></c>
                      <c r="B1" t="inlineStr"><is><t>name</t></is></c>
                      <c r="C1" t="inlineStr"><is><t>description</t></is></c>
                    </row>
                    <row r="2">
                      <c r="A2" t="inlineStr"><is><t>editor</t></is></c>
                      <c r="B2" t="inlineStr"><is><t>Editor</t></is></c>
                    </row>
                  </sheetData>
                </worksheet>
                """);
        }
        workbook.Position = 0;

        await using var reader = await ImportTabularReader.OpenAsync(workbook, "xlsx");
        var row = Assert.Single(await ReadAllAsync(reader));

        Assert.Empty(row.ReaderIssues ?? []);
        Assert.Equal(string.Empty, row.Values["description"]);
    }

    [Fact]
    public async Task Xlsx_reader_supports_shared_strings_across_multiple_worksheets()
    {
        await using var workbook = new MemoryStream();
        using (var archive = new ZipArchive(workbook, ZipArchiveMode.Create, leaveOpen: true))
        {
            await WriteEntryAsync(archive, "xl/sharedStrings.xml", """
                <sst xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
                  <si><t>code</t></si><si><t>name</t></si>
                  <si><t>editor</t></si><si><t>Editor</t></si>
                  <si><t>author</t></si><si><t>Author</t></si>
                </sst>
                """);
            await WriteEntryAsync(archive, "xl/worksheets/sheet1.xml", SharedStringSheet(2, 3));
            await WriteEntryAsync(archive, "xl/worksheets/sheet2.xml", SharedStringSheet(4, 5));
        }
        workbook.Position = 0;

        await using var reader = await ImportTabularReader.OpenAsync(workbook, "xlsx");
        var rows = await ReadAllAsync(reader);

        Assert.Equal(2, rows.Count);
        Assert.Equal("editor", rows[0].Values["code"]);
        Assert.Equal("author", rows[1].Values["code"]);
        Assert.Equal(3, rows[1].RowNumber);
    }

    [Fact]
    public void Header_validation_rejects_duplicates_unknowns_and_missing_required_columns()
    {
        var definition = new ImportDefinitionRegistry().Get("roles");

        var issues = ImportRowParser.ValidateHeaders(definition, ["code", "code", "extra"]);

        Assert.Contains(issues, issue => issue.Code == "duplicate_header" && issue.Field == "code");
        Assert.Contains(issues, issue => issue.Code == "unknown_header" && issue.Field == "extra");
        Assert.Contains(issues, issue => issue.Code == "missing_header" && issue.Field == "name");
    }

    [Theory]
    [InlineData("roles")]
    [InlineData("users")]
    [InlineData("categories")]
    [InlineData("series")]
    [InlineData("tags")]
    [InlineData("posts")]
    public void Import_templates_contain_three_complete_parseable_sample_rows(string resourceType)
    {
        var definition = new ImportDefinitionRegistry().Get(resourceType);

        Assert.Equal(3, definition.TemplateRows.Count);
        for (var index = 0; index < definition.TemplateRows.Count; index++)
        {
            var values = definition.TemplateRows[index];
            Assert.Equal(definition.Headers.Count, values.Count);
            var raw = new ImportRawRow(
                index + 2,
                definition.Headers.Zip(values, (header, value) => (header, value: value ?? string.Empty))
                    .ToDictionary(item => item.header, item => item.value));

            Assert.Empty(ImportRowParser.Parse(resourceType, raw).Issues);
        }
    }

    [Fact]
    public void Checkpoint_restore_requires_progress_to_match_rows_read()
    {
        var checkpoint = new ImportCheckpoint(25, 3, 10, 5, 7, 3);
        var job = new Jobs.Domain.Entities.JobEntity
        {
            Progress = 25,
            ResultJson = checkpoint.Serialize()
        };

        Assert.Equal(checkpoint, ImportCheckpoint.Restore(job));
        job.Progress = 24;
        Assert.Throws<InvalidDataException>(() => ImportCheckpoint.Restore(job));
    }

    private static async Task<List<ImportRawRow>> ReadAllAsync(IImportRowReader reader)
    {
        var rows = new List<ImportRawRow>();
        await foreach (var row in reader.ReadRowsAsync()) rows.Add(row);
        return rows;
    }

    private static async IAsyncEnumerable<IReadOnlyList<string?>> Rows(
        params IReadOnlyList<string?>[] rows)
    {
        foreach (var row in rows)
        {
            yield return row;
            await Task.Yield();
        }
    }

    private static string SharedStringSheet(int codeIndex, int nameIndex) => $"""
        <worksheet xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">
          <sheetData>
            <row r="1"><c r="A1" t="s"><v>0</v></c><c r="B1" t="s"><v>1</v></c></row>
            <row r="2"><c r="A2" t="s"><v>{codeIndex}</v></c><c r="B2" t="s"><v>{nameIndex}</v></c></row>
          </sheetData>
        </worksheet>
        """;

    private static async Task WriteEntryAsync(ZipArchive archive, string path, string content)
    {
        await using var stream = archive.CreateEntry(path).Open();
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false));
        await writer.WriteAsync(content);
    }
}
