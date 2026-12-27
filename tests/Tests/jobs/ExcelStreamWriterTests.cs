using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Xml.Linq;
using Jobs.Application.Exports;

namespace Tests;

public sealed class ExcelStreamWriterTests
{
    private static readonly XNamespace Spreadsheet = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";

    [Fact]
    public async Task Creates_real_xlsx_and_keeps_unicode_ids_and_formula_like_values_as_text()
    {
        await using var output = new MemoryStream();
        var count = await ExcelStreamWriter.WriteAsync(output, ["Id", "Name", "Description"], Rows(
            ["9223372036854775807", "Quản trị <&> nội dung", "=SUM(1)"],
            ["2", " leading and trailing ", "line 1\nline 2"]), _ => { }, default);
        Assert.Equal(2, count);
        output.Position = 0;
        using var archive = new ZipArchive(output, ZipArchiveMode.Read);
        Assert.NotNull(archive.GetEntry("[Content_Types].xml"));
        Assert.NotNull(archive.GetEntry("_rels/.rels"));
        Assert.NotNull(archive.GetEntry("xl/_rels/workbook.xml.rels"));
        var worksheet = ReadXml(archive, "xl/worksheets/sheet1.xml");
        var cells = worksheet.Descendants(Spreadsheet + "c").ToList();
        Assert.Equal(9, cells.Count);
        Assert.All(cells, cell => Assert.Equal("inlineStr", cell.Attribute("t")?.Value));
        Assert.Contains(cells, cell => cell.Value == "9223372036854775807");
        Assert.Contains(cells, cell => cell.Value == "Quản trị <&> nội dung");
        Assert.Contains(cells, cell => cell.Value == "=SUM(1)");
        Assert.Contains(cells, cell => cell.Value == " leading and trailing ");
        Assert.Empty(worksheet.Descendants(Spreadsheet + "f"));
        Assert.Equal("1", cells[0].Attribute("s")?.Value);
        Assert.Equal("frozen", worksheet.Descendants(Spreadsheet + "pane").Single().Attribute("state")?.Value);
        Assert.Equal("A1:C3", worksheet.Descendants(Spreadsheet + "autoFilter").Single().Attribute("ref")?.Value);
        Assert.Equal(2, ReadXml(archive, "xl/styles.xml").Descendants(Spreadsheet + "cellXfs").Single().Elements().Count());
    }

    [Fact]
    public async Task Splits_sheets_at_row_limit_with_repeated_headers()
    {
        await using var output = new MemoryStream();
        var count = await ExcelStreamWriter.WriteAsync(output, ["Name"], Rows(["a"], ["b"], ["c"], ["d"], ["e"]),
            _ => { }, default, maxRowsPerSheet: 3);
        Assert.Equal(5, count);
        output.Position = 0;
        using var archive = new ZipArchive(output, ZipArchiveMode.Read);
        var workbook = ReadXml(archive, "xl/workbook.xml");
        Assert.Equal(3, workbook.Descendants(Spreadsheet + "sheet").Count());
        Assert.Equal(3, ReadXml(archive, "xl/worksheets/sheet1.xml").Descendants(Spreadsheet + "row").Count());
        Assert.Equal(3, ReadXml(archive, "xl/worksheets/sheet2.xml").Descendants(Spreadsheet + "row").Count());
        Assert.Equal(2, ReadXml(archive, "xl/worksheets/sheet3.xml").Descendants(Spreadsheet + "row").Count());
        for (var sheet = 1; sheet <= 3; sheet++)
            Assert.Equal("Name", ReadXml(archive, $"xl/worksheets/sheet{sheet}.xml").Descendants(Spreadsheet + "t").First().Value);
    }

    [Fact]
    public async Task Empty_export_contains_header_sheet()
    {
        await using var output = new MemoryStream();
        Assert.Equal(0, await ExcelStreamWriter.WriteAsync(output, ["Name"], Rows(), _ => { }, default));
        output.Position = 0;
        using var archive = new ZipArchive(output, ZipArchiveMode.Read);
        Assert.Single(ReadXml(archive, "xl/worksheets/sheet1.xml").Descendants(Spreadsheet + "row"));
    }

    [Fact]
    public async Task Writes_rows_incrementally_instead_of_buffering_entire_workbook()
    {
        await using var output = new MemoryStream();
        long progress = 0;
        async IAsyncEnumerable<IReadOnlyList<string?>> Source()
        {
            for (var index = 0; index < 2000; index++)
            {
                Assert.Equal(index, progress);
                if (index == 1000) Assert.True(output.Length > 100);
                yield return [Guid.NewGuid().ToString()];
                await Task.Yield();
            }
        }
        Assert.Equal(2000, await ExcelStreamWriter.WriteAsync(output, ["Name"], Source(), value => progress = value, default));
    }

    [Fact]
    public async Task Rejects_oversized_cells_instead_of_silently_truncating_data()
    {
        await using var output = new MemoryStream();
        await Assert.ThrowsAsync<InvalidOperationException>(() => ExcelStreamWriter.WriteAsync(output,
            ["Name"], Rows([new string('a', 32768)]), _ => { }, default));
    }

    private static XDocument ReadXml(ZipArchive archive, string path)
    {
        using var stream = archive.GetEntry(path)!.Open();
        return XDocument.Load(stream);
    }

    private static async IAsyncEnumerable<IReadOnlyList<string?>> Rows(params string?[][] rows)
    {
        foreach (var row in rows)
        {
            yield return row;
            await Task.Yield();
        }
    }
}
