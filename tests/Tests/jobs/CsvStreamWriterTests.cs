using System.Runtime.CompilerServices;
using System.Text;
using Jobs.Application.Exports;

namespace Tests;

public sealed class CsvStreamWriterTests
{
    [Theory]
    [InlineData("a,b", "\"a,b\"")]
    [InlineData("a\"b", "\"a\"\"b\"")]
    [InlineData("a\r\nb", "\"a\r\nb\"")]
    [InlineData(null, "\"\"")]
    [InlineData("=1+1", "\"'=1+1\"")]
    [InlineData(" +SUM(1)", "\"' +SUM(1)\"")]
    [InlineData("-1", "\"'-1\"")]
    [InlineData("@SUM(1)", "\"'@SUM(1)\"")]
    [InlineData("\tcmd", "\"'\tcmd\"")]
    [InlineData("\n=cmd", "\"'\n=cmd\"")]
    [InlineData("Quản trị viên", "\"Quản trị viên\"")]
    public void Escapes_fields_and_neutralizes_spreadsheet_formulas(string? value, string expected) =>
        Assert.Equal(expected, CsvStreamWriter.Escape(value));

    [Fact]
    public async Task Writes_bom_header_and_empty_export()
    {
        await using var output = new MemoryStream();
        var count = await CsvStreamWriter.WriteAsync(output, ["Id", "Name"], EmptyRows(), _ => { }, default);
        Assert.Equal(0, count);
        Assert.Equal(new byte[] { 239, 187, 191 }, output.ToArray()[..3]);
        Assert.Equal("\"Id\",\"Name\"\r\n", Encoding.UTF8.GetString(output.ToArray()[3..]));
    }

    [Fact]
    public async Task Writes_and_reports_progress_before_reading_all_rows()
    {
        await using var output = new MemoryStream();
        long progress = 0;
        async IAsyncEnumerable<IReadOnlyList<string?>> Rows()
        {
            for (var index = 0; index < 2000; index++)
            {
                Assert.Equal(index, progress);
                if (index == 500) Assert.True(output.Length > 0);
                yield return [new string('a', 1024)];
                await Task.Yield();
            }
        }
        var count = await CsvStreamWriter.WriteAsync(output, ["Name"], Rows(), value => progress = value, default);
        Assert.Equal(2000, count);
        Assert.Equal(count, progress);
    }

    [Fact]
    public async Task Cancels_source_enumeration()
    {
        using var cancellation = new CancellationTokenSource();
        await using var output = new MemoryStream();
        async IAsyncEnumerable<IReadOnlyList<string?>> Rows([EnumeratorCancellation] CancellationToken token = default)
        {
            while (true)
            {
                token.ThrowIfCancellationRequested();
                yield return ["role"];
                await Task.Yield();
            }
        }
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => CsvStreamWriter.WriteAsync(
            output, ["Name"], Rows(), count => { if (count == 10) cancellation.Cancel(); }, cancellation.Token));
    }

    private static async IAsyncEnumerable<IReadOnlyList<string?>> EmptyRows()
    {
        await Task.CompletedTask;
        yield break;
    }
}
