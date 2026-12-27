using System.Text;

namespace Jobs.Application.Exports;

public static class CsvStreamWriter
{
    public static async Task<long> WriteAsync(
        Stream output,
        IReadOnlyList<string> headers,
        IAsyncEnumerable<IReadOnlyList<string?>> rows,
        Action<long> reportProgress,
        CancellationToken cancellationToken)
    {
        await using var writer = new StreamWriter(output, new UTF8Encoding(true), 65536, leaveOpen: true)
        {
            NewLine = "\r\n"
        };
        await WriteRowAsync(writer, headers, cancellationToken);
        long count = 0;
        await foreach (var row in rows.WithCancellation(cancellationToken))
        {
            if (row.Count != headers.Count)
                throw new InvalidOperationException("Export row does not match the CSV columns.");
            await WriteRowAsync(writer, row, cancellationToken);
            reportProgress(++count);
        }
        await writer.FlushAsync(cancellationToken);
        return count;
    }

    public static string Escape(string? value)
    {
        var text = value ?? "";
        var trimmed = text.AsSpan().TrimStart();
        if (text.Length > 0 && (text[0] is '\t' or '\r' or '\n' ||
            !trimmed.IsEmpty && trimmed[0] is '=' or '+' or '-' or '@'))
            text = "'" + text;
        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }

    private static Task WriteRowAsync(
        StreamWriter writer, IReadOnlyList<string?> values, CancellationToken cancellationToken) =>
        writer.WriteLineAsync(string.Join(",", values.Select(Escape)).AsMemory(), cancellationToken);
}
