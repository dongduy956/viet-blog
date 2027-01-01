using Contracts.Protos.Post;

namespace Assistant.Application.Tools.Admin;

public sealed record TaxonomyEntry(
    long Id, string Name, string Slug, bool Active, string Description, long ParentId = 0, string ParentName = "", long SortOrder = 0);

/// <summary>Finds categories, tags and series, switched-off ones included when the person may see those.</summary>
public sealed class TaxonomyLookup(
    CategoryGrpcService.CategoryGrpcServiceClient categories,
    TagGrpcService.TagGrpcServiceClient tags,
    SeriesGrpcService.SeriesGrpcServiceClient series)
{
    private const int MaxResults = 100;

    /// <param name="kind">categories, tags or series.</param>
    public async Task<TaxonomyEntry> FindAsync(string kind, string name, CancellationToken cancellationToken)
    {
        var text = name.Trim().TrimStart('#');
        var label = kind switch { "categories" => "category", "tags" => "tag", _ => "series" };
        var found = await ListAsync(kind, text, cancellationToken);
        return NameMatch.Certain(found, text, label, item => item.Name, item => item.Slug)
            ?? throw NameMatch.NotFound(label, text,
                (found.Count > 0 ? found : await ListAsync(kind, string.Empty, cancellationToken)).Select(item => item.Name), certain: true);
    }

    public async Task<IReadOnlyList<TaxonomyEntry>> FindAllAsync(string kind, string[]? names, CancellationToken cancellationToken)
    {
        var found = new List<TaxonomyEntry>();
        foreach (var name in names ?? []) found.Add(await FindAsync(kind, name, cancellationToken));
        return found.DistinctBy(item => item.Id).ToList();
    }

    public async Task<TaxonomyEntry> GetAsync(string kind, long id, CancellationToken cancellationToken) => kind switch
    {
        "categories" => ToEntry((await ToolCall.RunAsync(categories.GetCategoryAsync(
            new CategoryLookup { Id = id }, cancellationToken: cancellationToken))).Category),
        "tags" => ToEntry((await ToolCall.RunAsync(tags.GetTagAsync(new TagLookup { Id = id }, cancellationToken: cancellationToken))).Tag),
        _ => ToEntry((await ToolCall.RunAsync(series.GetSeriesAsync(
            new SeriesLookup { Id = id }, cancellationToken: cancellationToken))).Series)
    };

    private async Task<List<TaxonomyEntry>> ListAsync(string kind, string search, CancellationToken cancellationToken) => kind switch
    {
        "categories" => (await ToolCall.RunAsync(categories.GetCategoriesCatalogAsync(
            new CategoryParams { Search = search, Limit = MaxResults }, cancellationToken: cancellationToken))).Categories.Select(ToEntry).ToList(),
        "tags" => (await ToolCall.RunAsync(tags.GetTagsCatalogAsync(
            new TagParams { Search = search, Limit = MaxResults }, cancellationToken: cancellationToken))).Tags.Select(ToEntry).ToList(),
        _ => (await ToolCall.RunAsync(series.GetSeriesCatalogAsync(
            new SeriesParams { Search = search, Limit = MaxResults }, cancellationToken: cancellationToken))).Series.Select(ToEntry).ToList()
    };

    private static TaxonomyEntry ToEntry(CategoryProfileMessage item) => new(
        item.Id, item.Name, item.Slug, item.IsActive, item.Description, item.ParentId, item.ParentName, item.SortOrder);

    private static TaxonomyEntry ToEntry(TagProfileMessage item) => new(item.Id, item.Name, item.Slug, item.IsActive, item.Description);

    private static TaxonomyEntry ToEntry(SeriesProfileMessage item) => new(item.Id, item.Title, item.Slug, item.IsActive, item.Description);
}
