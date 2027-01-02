using Post.Application.Interfaces;
using Post.Application.Services;
using Post.Application.ShortLinks;
using Microsoft.Extensions.DependencyInjection;

namespace Post.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<ICategoryService, CategoryService>();
        services.AddScoped<ISeriesService, SeriesService>();
        services.AddScoped<ITagService, TagService>();
        services.AddScoped<IPostService, PostService>();
        services.AddScoped<ICommentService, CommentService>();
        services.AddScoped<IPostEngagementService, PostEngagementService>();
        services.AddScoped<IPublicContentService, PublicContentService>();
        services.AddScoped<IShortLinkService, ShortLinkService>();
        services.AddScoped<IShortLinkVisitService, ShortLinkVisitService>();
        services.AddOptions<ShortLinkOptions>().BindConfiguration(ShortLinkOptions.SectionName);
        return services;
    }
}
