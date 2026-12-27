using System.Globalization;

namespace Jobs.Application.Imports;

public sealed record ImportRawRow(
    long RowNumber,
    IReadOnlyDictionary<string, string> Values,
    IReadOnlyList<ImportRowIssue>? ReaderIssues = null);

public abstract record ImportDataRow(long RowNumber);
public sealed record RoleImportDataRow(
    long RowNumber, string Code, string Name, string Description, bool? IsActive) : ImportDataRow(RowNumber);
public sealed record UserImportDataRow(
    long RowNumber, string Email, string Username, string DisplayName, string Password, string Bio,
    bool? IsActive, IReadOnlyList<string> RoleCodes) : ImportDataRow(RowNumber);
public sealed record CategoryImportDataRow(
    long RowNumber, string Name, string Slug, string Description, string ParentSlug, int? SortOrder,
    bool? IsActive) : ImportDataRow(RowNumber);
public sealed record SeriesImportDataRow(
    long RowNumber, string Title, string Slug, string Description, long? CoverMediaId,
    bool? IsActive) : ImportDataRow(RowNumber);
public sealed record TagImportDataRow(
    long RowNumber, string Name, string Slug, string Description, bool? IsActive) : ImportDataRow(RowNumber);
public sealed record PostImportDataRow(
    long RowNumber, string AuthorUsername, string CategorySlug, string Title, string Slug, string Summary,
    string Content, string ContentType, string Status, bool? IsFeatured, IReadOnlyList<string> TagSlugs,
    IReadOnlyList<string> SeriesSlugs) : ImportDataRow(RowNumber);

public sealed record ImportRowIssue(long RowNumber, string Code, string Field, string Message);
public sealed record ImportRowParseResult(ImportDataRow? Row, IReadOnlyList<ImportRowIssue> Issues);

public static class ImportRowParser
{
    public static ImportRowParseResult Parse(string resourceType, ImportRawRow raw)
    {
        if (raw.ReaderIssues is { Count: > 0 }) return new ImportRowParseResult(null, raw.ReaderIssues);
        return resourceType switch
        {
            "roles" => ParseRole(raw),
            "users" => ParseUser(raw),
            "categories" => ParseCategory(raw),
            "series" => ParseSeries(raw),
            "tags" => ParseTag(raw),
            "posts" => ParsePost(raw),
            _ => Invalid(raw, "unsupported_import_resource", "resourceType", "Unsupported import resource.")
        };
    }

    public static IReadOnlyList<ImportRowIssue> ValidateHeaders(
        ImportDefinition definition,
        IReadOnlyList<string> headers)
    {
        var issues = new List<ImportRowIssue>();
        var normalized = headers.Select(NormalizeHeader).ToArray();
        if (normalized.Any(string.IsNullOrEmpty))
            issues.Add(new ImportRowIssue(1, "empty_header", "header", "Import headers cannot be empty."));
        var duplicate = normalized.GroupBy(value => value, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicate != null)
            issues.Add(new ImportRowIssue(1, "duplicate_header", duplicate.Key,
                $"Header '{duplicate.Key}' appears more than once."));

        var supported = definition.Columns.Select(column => column.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var unknown in normalized.Where(header => !supported.Contains(header)).Distinct())
            issues.Add(new ImportRowIssue(1, "unknown_header", unknown,
                $"Header '{unknown}' is not supported by this import template."));
        foreach (var required in definition.Columns.Where(column => column.Required))
            if (!normalized.Contains(required.Name, StringComparer.OrdinalIgnoreCase))
                issues.Add(new ImportRowIssue(1, "missing_header", required.Name,
                    $"Required header '{required.Name}' is missing."));
        return issues;
    }

    public static string NormalizeHeader(string value) => value.Trim().TrimStart('\uFEFF').ToLowerInvariant();

    private static ImportRowParseResult ParseRole(ImportRawRow row)
    {
        var issues = new List<ImportRowIssue>();
        var active = OptionalBool(row, "is_active", issues);
        var code = Required(row, "code", issues);
        var name = Required(row, "name", issues);
        return Result(new RoleImportDataRow(row.RowNumber, code, name, Value(row, "description"), active), issues);
    }

    private static ImportRowParseResult ParseUser(ImportRawRow row)
    {
        var issues = new List<ImportRowIssue>();
        var active = OptionalBool(row, "is_active", issues);
        var email = Required(row, "email", issues);
        var username = Required(row, "username", issues);
        var displayName = Required(row, "display_name", issues);
        return Result(new UserImportDataRow(
            row.RowNumber,
            email,
            username,
            displayName,
            Value(row, "password"),
            Value(row, "bio"),
            active,
            List(row, "role_codes")), issues);
    }

    private static ImportRowParseResult ParseCategory(ImportRawRow row)
    {
        var issues = new List<ImportRowIssue>();
        return Result(new CategoryImportDataRow(
            row.RowNumber,
            Required(row, "name", issues),
            Required(row, "slug", issues),
            Value(row, "description"),
            Value(row, "parent_slug"),
            OptionalInt(row, "sort_order", issues),
            OptionalBool(row, "is_active", issues)), issues);
    }

    private static ImportRowParseResult ParseSeries(ImportRawRow row)
    {
        var issues = new List<ImportRowIssue>();
        return Result(new SeriesImportDataRow(
            row.RowNumber,
            Required(row, "title", issues),
            Required(row, "slug", issues),
            Value(row, "description"),
            OptionalLong(row, "cover_media_id", issues),
            OptionalBool(row, "is_active", issues)), issues);
    }

    private static ImportRowParseResult ParseTag(ImportRawRow row)
    {
        var issues = new List<ImportRowIssue>();
        return Result(new TagImportDataRow(
            row.RowNumber,
            Required(row, "name", issues),
            Required(row, "slug", issues),
            Value(row, "description"),
            OptionalBool(row, "is_active", issues)), issues);
    }

    private static ImportRowParseResult ParsePost(ImportRawRow row)
    {
        var issues = new List<ImportRowIssue>();
        return Result(new PostImportDataRow(
            row.RowNumber,
            Required(row, "author_username", issues),
            Value(row, "category_slug"),
            Required(row, "title", issues),
            Required(row, "slug", issues),
            Value(row, "summary"),
            Required(row, "content", issues),
            Value(row, "content_type"),
            Value(row, "status"),
            OptionalBool(row, "is_featured", issues),
            List(row, "tag_slugs"),
            List(row, "series_slugs")), issues);
    }

    private static ImportRowParseResult Result(ImportDataRow row, List<ImportRowIssue> issues) =>
        issues.Count == 0 ? new ImportRowParseResult(row, []) : new ImportRowParseResult(null, issues);

    private static ImportRowParseResult Invalid(
        ImportRawRow row,
        string code,
        string field,
        string message) => new(null, [new ImportRowIssue(row.RowNumber, code, field, message)]);

    private static string Required(ImportRawRow row, string field, List<ImportRowIssue> issues)
    {
        var value = Value(row, field);
        if (value.Length == 0)
            issues.Add(new ImportRowIssue(row.RowNumber, "required", field, $"{field} is required."));
        return value;
    }

    private static string Value(ImportRawRow row, string field) =>
        row.Values.TryGetValue(field, out var value) ? value.Trim() : string.Empty;

    private static IReadOnlyList<string> List(ImportRawRow row, string field) =>
        Value(row, field).Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    private static bool? OptionalBool(ImportRawRow row, string field, List<ImportRowIssue> issues)
    {
        var value = Value(row, field);
        if (value.Length == 0) return null;
        if (bool.TryParse(value, out var parsed)) return parsed;
        if (value == "1") return true;
        if (value == "0") return false;
        issues.Add(new ImportRowIssue(row.RowNumber, "invalid_boolean", field,
            $"{field} must be true, false, 1, or 0."));
        return null;
    }

    private static int? OptionalInt(ImportRawRow row, string field, List<ImportRowIssue> issues)
    {
        var value = Value(row, field);
        if (value.Length == 0) return null;
        if (int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed)) return parsed;
        issues.Add(new ImportRowIssue(row.RowNumber, "invalid_integer", field, $"{field} must be an integer."));
        return null;
    }

    private static long? OptionalLong(ImportRawRow row, string field, List<ImportRowIssue> issues)
    {
        var value = Value(row, field);
        if (value.Length == 0) return null;
        if (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) && parsed >= 0)
            return parsed;
        issues.Add(new ImportRowIssue(row.RowNumber, "invalid_integer", field,
            $"{field} must be a non-negative integer."));
        return null;
    }
}
