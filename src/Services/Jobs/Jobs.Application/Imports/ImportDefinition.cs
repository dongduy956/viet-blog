namespace Jobs.Application.Imports;

public sealed record ImportColumnDefinition(string Name, bool Required = false);

public sealed record ImportDefinition(
    string ResourceType,
    int Version,
    IReadOnlyList<ImportColumnDefinition> Columns,
    IReadOnlyList<IReadOnlyList<string?>> TemplateRows)
{
    public IReadOnlyList<string> Headers => Columns.Select(column => column.Name).ToArray();
}

public interface IImportDefinitionRegistry
{
    ImportDefinition Get(string resourceType, int version = 1);
    bool TryGet(string resourceType, int version, out ImportDefinition definition);
}

public sealed class ImportDefinitionRegistry : IImportDefinitionRegistry
{
    private static readonly IReadOnlyDictionary<(string ResourceType, int Version), ImportDefinition> Definitions =
        new Dictionary<(string, int), ImportDefinition>
        {
            [("roles", 1)] = Define(
                "roles",
                ["code*", "name*", "description", "is_active"],
                [
                    ["sample_editor", "Sample Editor", "Sample role for editing content", "false"],
                    ["sample_author", "Sample Author", "Sample role for creating content", "false"],
                    ["sample_reviewer", "Sample Reviewer", "Sample role for reviewing content", "false"]
                ]),
            [("users", 1)] = Define(
                "users",
                ["email*", "username*", "display_name*", "password", "bio", "is_active", "role_codes"],
                [
                    ["sample.author1@example.com", "sample_author_1", "Sample Author 1", "ChangeMe!123",
                        "Disabled sample account for import testing", "false", null],
                    ["sample.author2@example.com", "sample_author_2", "Sample Author 2", "ChangeMe!123",
                        "Disabled sample account for import testing", "false", null],
                    ["sample.author3@example.com", "sample_author_3", "Sample Author 3", "ChangeMe!123",
                        "Disabled sample account for import testing", "false", null]
                ]),
            [("categories", 1)] = Define(
                "categories",
                ["name*", "slug*", "description", "parent_slug", "sort_order", "is_active"],
                [
                    ["Sample Technology", "sample-technology", "Root category for import testing", null, "10", "false"],
                    ["Sample Backend", "sample-backend", "Backend category for import testing",
                        "sample-technology", "20", "false"],
                    ["Sample Frontend", "sample-frontend", "Frontend category for import testing",
                        "sample-technology", "30", "false"]
                ]),
            [("series", 1)] = Define(
                "series",
                ["title*", "slug*", "description", "cover_media_id", "is_active"],
                [
                    ["Sample Getting Started", "sample-getting-started", "Sample introductory series", null, "false"],
                    ["Sample Architecture", "sample-architecture", "Sample architecture series", null, "false"],
                    ["Sample Guides", "sample-guides", "Sample guide series", null, "false"]
                ]),
            [("tags", 1)] = Define(
                "tags",
                ["name*", "slug*", "description", "is_active"],
                [
                    ["Sample .NET", "sample-dotnet", "Sample .NET tag", "false"],
                    ["Sample Web", "sample-web", "Sample web tag", "false"],
                    ["Sample Testing", "sample-testing", "Sample testing tag", "false"]
                ]),
            [("posts", 1)] = Define(
                "posts",
                ["author_username*", "category_slug", "title*", "slug*", "summary", "content*",
                    "content_type", "status", "is_featured", "tag_slugs", "series_slugs"],
                [
                    ["sample_author_1", null, "Sample Post 1", "sample-post-1", "First sample post",
                        "Sample markdown content for post 1.", "markdown", "draft", "false", null, null],
                    ["sample_author_2", null, "Sample Post 2", "sample-post-2", "Second sample post",
                        "Sample markdown content for post 2.", "markdown", "draft", "false", null, null],
                    ["sample_author_3", null, "Sample Post 3", "sample-post-3", "Third sample post",
                        "Sample markdown content for post 3.", "markdown", "draft", "false", null, null]
                ])
        };

    public ImportDefinition Get(string resourceType, int version = 1) =>
        TryGet(resourceType, version, out var definition)
            ? definition
            : throw new InvalidOperationException(
                $"Import definition '{resourceType}' version {version} is not registered.");

    public bool TryGet(string resourceType, int version, out ImportDefinition definition) =>
        Definitions.TryGetValue((resourceType.Trim().ToLowerInvariant(), version), out definition!);

    private static ImportDefinition Define(
        string resourceType,
        IReadOnlyList<string> columns,
        IReadOnlyList<IReadOnlyList<string?>> templateRows)
    {
        if (templateRows.Count != 3 || templateRows.Any(row => row.Count != columns.Count))
            throw new InvalidOperationException($"Import template '{resourceType}' must contain three complete rows.");
        return new ImportDefinition(
            resourceType,
            1,
            columns.Select(column => column.EndsWith('*')
                ? new ImportColumnDefinition(column[..^1], true)
                : new ImportColumnDefinition(column)).ToArray(),
            templateRows);
    }
}
