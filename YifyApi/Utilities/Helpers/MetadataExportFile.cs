using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using YifyApi.Models.Transit.Request;

namespace YifyApi.Utilities.Helpers;

public sealed record MetadataExportFile(byte[] Bytes, string ContentType, string FileName)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    public static readonly string[] MovieColumns =
        ["id", "movieId", "isActive", "deletedAt", "createdAt", "updatedAt", "url", "longTitle",
         "title", "englishTitle", "imdbCode", "year", "rating", "runtime", "genres", "language"];
    public static readonly string[] TorrentColumns =
        ["id", "movieId", "isActive", "deletedAt", "deletedByMovie", "createdAt", "updatedAt", "url",
         "hash", "quality", "type"];

    public static MetadataExportFile Create<T>(IReadOnlyList<T> rows, ExportFormat format, string resource,
        string[] columns, CancellationToken token)
    {
        var timestamp = DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);
        var name = $"{resource}-{timestamp}.{format.ToString().ToLowerInvariant()}";
        token.ThrowIfCancellationRequested();
        if (format == ExportFormat.Json)
            return new(JsonSerializer.SerializeToUtf8Bytes(rows, JsonOptions), "application/json", name);

        if (format == ExportFormat.Csv)
        {
            var csv = new StringBuilder(string.Join(",", columns)).Append("\r\n");
            foreach (var row in rows)
            {
                token.ThrowIfCancellationRequested();
                var element = JsonSerializer.SerializeToElement(row, JsonOptions);
                csv.AppendJoin(",", columns.Select(column => CsvCell(element.GetProperty(column)))).Append("\r\n");
            }
            return new(Encoding.UTF8.GetBytes(csv.ToString()), "text/csv; charset=utf-8", name);
        }

        if (format != ExportFormat.Xml) throw new ArgumentOutOfRangeException(nameof(format));
        var root = new XElement(resource);
        foreach (var row in rows)
        {
            token.ThrowIfCancellationRequested();
            var element = JsonSerializer.SerializeToElement(row, JsonOptions);
            root.Add(new XElement("record", columns.Select(column =>
            {
                var value = element.GetProperty(column);
                return value.ValueKind == JsonValueKind.Null
                    ? new XElement(column, new XAttribute("null", "true"))
                    : new XElement(column, XmlConvert.VerifyXmlChars(CellValue(value)));
            })));
        }
        using var stream = new MemoryStream();
        using (var writer = XmlWriter.Create(stream, new XmlWriterSettings { Encoding = new UTF8Encoding(false), Indent = true }))
            new XDocument(root).Save(writer);
        return new(stream.ToArray(), "application/xml", name);
    }

    private static string CellValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null => string.Empty,
        JsonValueKind.String => value.GetString()!,
        _ => value.GetRawText()
    };

    private static string CsvCell(JsonElement value)
    {
        var text = CellValue(value);
        // Quoting does not neutralize spreadsheet formulas. Prefix risky text, not numeric values.
        if (value.ValueKind == JsonValueKind.String && text.Length > 0)
        {
            var trimmed = text.TrimStart();
            if (text[0] is '\t' or '\r' or '\n' || (trimmed.Length > 0 && trimmed[0] is '=' or '+' or '-' or '@'))
                text = "'" + text;
        }
        return "\"" + text.Replace("\"", "\"\"") + "\"";
    }
}
