using System.Net;
using Contracts.Common;
using Notification.Application.Services;
using Notification.Infrastructure.Messaging;

namespace Notification.Grpc.Services;

public static class BroadcastTrackingEndpoints
{
    private static readonly byte[] Pixel = Convert.FromBase64String(
        "R0lGODlhAQABAIAAAAAAAP///yH5BAEAAAAALAAAAAABAAEAAAIBRAA7");

    public static void MapBroadcastTracking(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/b/{token}");
        group.AddEndpointFilter(async (context, next) =>
        {
            var headers = context.HttpContext.Response.Headers;
            headers.CacheControl = "no-store, private";
            headers["Referrer-Policy"] = "no-referrer";
            headers.ContentSecurityPolicy = "default-src 'none'; style-src 'unsafe-inline'; form-action 'self'; frame-ancestors 'none'";
            return await next(context);
        });

        group.MapGet("/open.gif", async (string token, BroadcastLinkCodec codec, BroadcastTrackingService service, CancellationToken ct) =>
        {
            if (!codec.TryDecode(token, out var deliveryId)) return Results.NotFound();
            await service.OpenAsync(deliveryId, ct);
            return Results.Bytes(Pixel, "image/gif");
        });
        group.MapGet("/c/{index:int}", async (string token, BroadcastLinkCodec codec, int index, BroadcastTrackingService service, CancellationToken ct) =>
        {
            if (!codec.TryDecode(token, out var deliveryId)) return Results.NotFound();
            var url = await service.ClickAsync(deliveryId, index, ct);
            return url == null ? Results.NotFound() : Results.Redirect(url);
        });
        group.MapGet("/feedback", async (string token, BroadcastLinkCodec codec, BroadcastTrackingService service,
            ISiteSettingsReader siteSettings, CancellationToken ct) =>
            codec.TryDecode(token, out var deliveryId) && await service.CanRateAsync(deliveryId, ct)
                ? Page(Form, await siteSettings.GetAsync(ct)) : Results.NotFound());
        group.MapPost("/feedback", SubmitAsync)
            .WithMetadata(new Microsoft.AspNetCore.Mvc.RequestSizeLimitAttribute(16384));
    }

    private static async Task<IResult> SubmitAsync(string token, BroadcastLinkCodec codec, HttpRequest request,
        BroadcastTrackingService service, ISiteSettingsReader siteSettings, CancellationToken ct)
    {
        if (!codec.TryDecode(token, out var deliveryId)) return Results.NotFound();
        if (!request.HasFormContentType || request.ContentLength > 16384) return Results.BadRequest();
        var form = await request.ReadFormAsync(ct);
        var comment = form["comment"].ToString();
        if (!int.TryParse(form["rating"], out var rating) || rating is < 1 or > 5 || comment.Length > 1000)
            return Results.BadRequest();
        return await service.RateAsync(deliveryId, rating, comment, ct)
            ? Page("<h1>Cảm ơn bạn!</h1><p>Phản hồi của bạn đã được ghi nhận.</p>", await siteSettings.GetAsync(ct))
            : Results.NotFound();
    }

    private const string Form = """
        <h1>Bản tin này có hữu ích không?</h1>
        <form method="post">
          <fieldset><legend>Đánh giá từ 1 đến 5</legend>
            <label><input type="radio" name="rating" value="1" required>1</label>
            <label><input type="radio" name="rating" value="2">2</label>
            <label><input type="radio" name="rating" value="3">3</label>
            <label><input type="radio" name="rating" value="4">4</label>
            <label><input type="radio" name="rating" value="5">5</label>
          </fieldset>
          <label>Góp ý thêm (không bắt buộc)<textarea name="comment" rows="5" maxlength="1000"></textarea></label>
          <p>Mỗi thư chỉ ghi nhận một đánh giá. Người gửi có thể xem phản hồi kèm địa chỉ nhận thư.</p>
          <button>Gửi phản hồi</button>
        </form>
        """;

    private static IResult Page(string body, SiteSettings site) => Results.Content($$"""
        <!doctype html><html lang="vi"><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1">
        <title>Phản hồi bản tin · {{WebUtility.HtmlEncode(site.Name)}}</title>
        <style>
          body{background:#f3f7f5;color:#163b31;font:16px/1.5 system-ui;margin:0;padding:20px}
          main{max-width:440px;margin:8vh auto;background:white;padding:28px;border-radius:18px}
          h1{font-size:24px}fieldset{display:flex;justify-content:space-between;border:0;padding:0;margin:18px 0}
          fieldset label{padding:12px 0}textarea{width:100%;display:block;box-sizing:border-box;margin:8px 0}
          p{color:#50675e;font-size:14px}button{background:#206449;color:white;border:0;padding:12px 20px;border-radius:8px;font:inherit}
        </style><main><strong>{{WebUtility.HtmlEncode(site.Name)}}</strong>{{body}}</main></html>
        """, "text/html; charset=utf-8");
}
