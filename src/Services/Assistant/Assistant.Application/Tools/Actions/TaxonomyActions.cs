using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using Assistant.Application.Tools.Admin;
using Contracts.Protos.Post;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace Assistant.Application.Tools.Actions;

public sealed record CreateTopic(string Kind, string Name, string Slug, string Description, long ParentId);

/// <summary>Null keeps what the topic has at the moment of confirming.</summary>
public sealed record UpdateTopic(string Kind, long Id, string? Name, string? Slug, string? Description, bool? Active, long? ParentId);

public sealed record DeleteTopics(string Kind, long[] Ids);

/// <summary>Categories, tags and series work the same way for the person asking, so they share one tool per kind of change.</summary>
[McpServerToolType]
public sealed class TaxonomyActions(
    CategoryGrpcService.CategoryGrpcServiceClient categories,
    TagGrpcService.TagGrpcServiceClient tags,
    SeriesGrpcService.SeriesGrpcServiceClient series,
    TaxonomyLookup taxonomy,
    ToolContext context) : IActionHandler<CreateTopic>, IActionHandler<UpdateTopic>, IActionHandler<DeleteTopics>
{
    private const string Modules = "categories|tags|series";
    private const string KindDescription = "categories (\"chuyên mục\"), tags (\"thẻ\") or series";

    [McpServerTool(Name = "admin_taxonomy_create", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission(Modules, 2)]
    [Description("Creates a category, tag or series. Use when staff ask for it: \"tạo chuyên mục\", \"thêm thẻ\", \"tạo series\".")]
    public async Task<ToolResult<string>> CreateAsync(
        [Description(KindDescription)]
        [AllowedValues("categories", "tags", "series")]
        string kind,
        [Description("Name")] string name,
        [Description("Short description")] string? description = null,
        [Description("Slug. Made from the name when left out.")] string? slug = null,
        [Description("Name of the parent category, for categories only")] string? parent = null,
        CancellationToken cancellationToken = default)
    {
        Check(kind, 2);
        var title = ToolInput.Required(name, "name", MaxName(kind)).TrimStart('#');
        var path = Slug.From(string.IsNullOrWhiteSpace(slug) ? title : slug);
        if (path.Length == 0) throw new McpException("slug must contain letters or digits.");
        var above = kind == "categories" && !string.IsNullOrWhiteSpace(parent)
            ? await taxonomy.FindAsync(kind, parent, cancellationToken) : null;
        return Proposal.Of(
            context.Pick($"Tạo {KindName(kind)}: {title}", $"Create {KindName(kind)}: {title}"),
            [
                Proposal.Line(context.Pick("Đường dẫn", "Slug"), path),
                Proposal.Line(context.Pick("Mô tả", "Description"), description?.Trim()),
                Proposal.Line(context.Pick("Chuyên mục cha", "Parent category"), above?.Name)
            ],
            new CreateTopic(kind, title, path, description?.Trim() ?? string.Empty, above?.Id ?? 0));
    }

    [McpServerTool(Name = "admin_taxonomy_update", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission(Modules, 4)]
    [Description("Renames a category, tag or series, changes its description, slug or parent, or switches it off and on (\"ẩn chuyên mục\", " +
        "\"tắt\", \"bật lại\", \"đổi tên thẻ\"). Anything left out stays as it is.")]
    public async Task<ToolResult<string>> UpdateAsync(
        [Description(KindDescription)]
        [AllowedValues("categories", "tags", "series")]
        string kind,
        [Description("Its current name")] string name,
        [Description("New name")] string? newName = null,
        [Description("New description")] string? description = null,
        [Description("New slug. Old links stop working.")] string? slug = null,
        [Description("false = switch off and hide, true = switch on")] bool? active = null,
        [Description("Name of the new parent category, or none to move it to the top. For categories only.")] string? parent = null,
        CancellationToken cancellationToken = default)
    {
        Check(kind, 4);
        var found = await taxonomy.FindAsync(kind, name, cancellationToken);
        var title = ToolInput.Optional(newName, "newName", MaxName(kind))?.TrimStart('#');
        var path = string.IsNullOrWhiteSpace(slug) ? null : Slug.From(slug);
        var text = ToolInput.Optional(description, "description", 2000);
        var toTop = kind == "categories" && string.Equals(parent?.Trim(), "none", StringComparison.OrdinalIgnoreCase);
        var above = kind != "categories" || toTop || string.IsNullOrWhiteSpace(parent)
            ? null : await taxonomy.FindAsync(kind, parent, cancellationToken);
        var changes = new[]
        {
            Proposal.Change(context.Pick("Tên", "Name"), found.Name, title),
            Proposal.Change(context.Pick("Đường dẫn", "Slug"), found.Slug, path),
            Proposal.Line(context.Pick("Mô tả mới", "New description"), text),
            active switch
            {
                true => context.Pick("Bật lại", "Switch on"),
                false => context.Pick("Tắt, người đọc sẽ không thấy nữa", "Switch off and hide from readers"),
                _ => null
            },
            toTop ? context.Pick("Đưa ra ngoài chuyên mục cha", "Move to the top level")
                : Proposal.Change(context.Pick("Chuyên mục cha", "Parent category"), found.ParentName, above?.Name)
        };
        if (changes.All(change => change == null)) throw new McpException("Say what to change, for example newName or active.");
        return Proposal.Of(
            context.Pick($"Sửa {KindName(kind)}: {found.Name}", $"Update {KindName(kind)}: {found.Name}"), changes,
            new UpdateTopic(kind, found.Id, title, path, text, active, toTop ? 0 : above?.Id));
    }

    [McpServerTool(Name = "admin_taxonomy_delete", ReadOnly = true, UseStructuredContent = true)]
    [RequirePermission(Modules, 8)]
    [Description("Deletes categories, tags or series. Use when staff ask for it: \"xóa thẻ\", \"xóa chuyên mục\". The posts stay. To only hide one " +
        "use admin_taxonomy_update with active false.")]
    public async Task<ToolResult<string>> DeleteAsync(
        [Description(KindDescription)]
        [AllowedValues("categories", "tags", "series")]
        string kind,
        [Description("Names")] string[] names,
        CancellationToken cancellationToken = default)
    {
        Check(kind, 8);
        if (names.Length is 0 or > 50) throw new McpException("names must hold 1 to 50 names.");
        var found = await taxonomy.FindAllAsync(kind, names, cancellationToken);
        return Proposal.Of(
            found.Count == 1 ? context.Pick($"Xóa {KindName(kind)}: {found[0].Name}", $"Delete {KindName(kind)}: {found[0].Name}")
                : context.Pick($"Xóa {found.Count} {KindName(kind)}", $"Delete {found.Count} {KindName(kind, many: true)}"),
            [
                .. found.Count == 1 ? [] : found.Select(item => item.Name),
                context.Pick("Các bài viết vẫn còn. Không khôi phục được trong trang quản trị.", "The posts stay. This cannot be undone in the admin area.")
            ],
            new DeleteTopics(kind, found.Select(item => item.Id).ToArray()), dangerous: true);
    }

    public async Task<ActionOutcome> RunAsync(CreateTopic command, CancellationToken cancellationToken)
    {
        switch (command.Kind)
        {
            case "categories":
                await ToolCall.RunAsync(categories.CreateCategoryAsync(new CategoryCreation
                {
                    Name = command.Name, Slug = command.Slug, Description = command.Description, ParentId = command.ParentId
                }, cancellationToken: cancellationToken));
                break;
            case "tags":
                await ToolCall.RunAsync(tags.CreateTagAsync(new TagCreation
                {
                    Name = command.Name, Slug = command.Slug, Description = command.Description
                }, cancellationToken: cancellationToken));
                break;
            default:
                await ToolCall.RunAsync(series.CreateSeriesAsync(new SeriesCreation
                {
                    Title = command.Name, Slug = command.Slug, Description = command.Description
                }, cancellationToken: cancellationToken));
                break;
        }
        return new(context.Pick($"Đã tạo {KindName(command.Kind)} {command.Name}.", $"Created {KindName(command.Kind)} {command.Name}."),
            Page(command.Kind));
    }

    // The services replace the parent, order, cover and on/off state, so they are sent back as they are now.
    public async Task<ActionOutcome> RunAsync(UpdateTopic command, CancellationToken cancellationToken)
    {
        var (name, slug, description) = (command.Name ?? string.Empty, command.Slug ?? string.Empty, command.Description ?? string.Empty);
        string saved;
        if (command.Kind == "series")
        {
            var current = (await ToolCall.RunAsync(series.GetSeriesAsync(
                new SeriesLookup { Id = command.Id }, cancellationToken: cancellationToken))).Series;
            saved = (await ToolCall.RunAsync(series.UpdateSeriesAsync(new SeriesUpdate
            {
                Id = command.Id, Title = name, Slug = slug, Description = description, CoverMediaId = current.CoverMediaId,
                IsActive = command.Active ?? current.IsActive
            }, cancellationToken: cancellationToken))).Series.Title;
        }
        else
        {
            var current = await taxonomy.GetAsync(command.Kind, command.Id, cancellationToken);
            saved = command.Kind == "categories"
                ? (await ToolCall.RunAsync(categories.UpdateCategoryAsync(new CategoryUpdate
                {
                    Id = command.Id, Name = name, Slug = slug, Description = description, ParentId = command.ParentId ?? current.ParentId,
                    SortOrder = current.SortOrder, IsActive = command.Active ?? current.Active
                }, cancellationToken: cancellationToken))).Category.Name
                : (await ToolCall.RunAsync(tags.UpdateTagAsync(new TagUpdate
                {
                    Id = command.Id, Name = name, Slug = slug, Description = description, IsActive = command.Active ?? current.Active
                }, cancellationToken: cancellationToken))).Tag.Name;
        }
        return new(context.Pick($"Đã sửa {KindName(command.Kind)} {saved}.", $"Updated {KindName(command.Kind)} {saved}."), Page(command.Kind));
    }

    public async Task<ActionOutcome> RunAsync(DeleteTopics command, CancellationToken cancellationToken)
    {
        var request = new BatchDeletion { Ids = { command.Ids } };
        var result = await ToolCall.RunAsync(command.Kind switch
        {
            "categories" => categories.DeleteCategoriesAsync(request, cancellationToken: cancellationToken),
            "tags" => tags.DeleteTagsAsync(request, cancellationToken: cancellationToken),
            _ => series.DeleteSeriesBatchAsync(request, cancellationToken: cancellationToken)
        });
        var many = result.DeletedCount != 1;
        return new(context.Pick(
            $"Đã xóa {result.DeletedCount} {KindName(command.Kind)}.", $"Deleted {result.DeletedCount} {KindName(command.Kind, many)}."), Page(command.Kind));
    }

    private void Check(string kind, long actionBit)
    {
        ToolInput.OneOf(kind, "kind", "categories", "tags", "series");
        context.Require(kind, actionBit);
    }

    private static int MaxName(string kind) => kind switch { "categories" => 150, "tags" => 100, _ => 255 };

    private string KindName(string kind, bool many = false) => kind switch
    {
        "categories" => context.Pick("chuyên mục", many ? "categories" : "category"),
        "tags" => context.Pick("thẻ", many ? "tags" : "tag"),
        _ => "series"
    };

    private ToolReference Page(string kind) => new(kind switch
    {
        "categories" => context.Pick("Chuyên mục", "Categories"),
        "tags" => context.Pick("Thẻ", "Tags"),
        _ => "Series"
    }, $"/admin/{kind}", string.Empty);
}
