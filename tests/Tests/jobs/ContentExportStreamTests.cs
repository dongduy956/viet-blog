using Contracts.Protos.Post;
using Jobs.Application.Exports;

namespace Tests;

public sealed class ContentExportStreamTests
{
    [Theory]
    [InlineData("posts", typeof(PostParams), "PostExportGrpcService", "StreamPosts")]
    [InlineData("comments", typeof(AdminCommentParams), "CommentExportGrpcService", "StreamComments")]
    [InlineData("categories", typeof(CategoryParams), "CategoryExportGrpcService", "StreamCategories")]
    [InlineData("series", typeof(SeriesParams), "SeriesExportGrpcService", "StreamSeries")]
    [InlineData("tags", typeof(TagParams), "TagExportGrpcService", "StreamTags")]
    [InlineData("short_links", typeof(ShortLinkParams), "ShortLinkExportGrpcService", "StreamShortLinks")]
    public void Content_definitions_are_registered(
        string key, Type requestType, string serviceName, string methodName)
    {
        var definition = new ExportDefinitionRegistry().Get(key);

        Assert.Equal(requestType, definition.RequestType);
        Assert.Equal(serviceName, definition.ServiceName.Split('.').Last());
        Assert.Equal(methodName, definition.MethodName);
        Assert.NotEmpty(definition.Columns);
    }

    [Theory]
    [InlineData("posts", "ID|Tác giả|Danh mục|Tiêu đề|Đường dẫn|Tóm tắt|Loại nội dung|Nội dung|Trạng thái|Thời gian đọc (phút)|Lượt xem|Nổi bật|Thẻ|Loạt bài|Ngày xuất bản|Ngày tạo|Ngày cập nhật")]
    [InlineData("comments", "ID|Bài viết|Đường dẫn bài viết|Tên tác giả|Email tác giả|Bình luận cha|Nội dung|Trạng thái|Ngày tạo|Ngày cập nhật")]
    [InlineData("categories", "ID|Tên danh mục|Đường dẫn|Mô tả|Danh mục cha|Thứ tự|Đang hoạt động|Ngày tạo")]
    [InlineData("series", "ID|Tiêu đề|Đường dẫn|Mô tả|Ảnh bìa|Đang hoạt động|Ngày tạo")]
    [InlineData("tags", "ID|Tên thẻ|Đường dẫn|Mô tả|Đang hoạt động|Ngày tạo")]
    [InlineData("short_links", "ID|Link rút gọn|Loại đích|Tên đích|Địa chỉ đích|Ghi chú|Nguồn|Kênh|Chiến dịch|Có mật khẩu|Từ nút chia sẻ|Trạng thái|Hết hạn|Lượt mở|Mở gần nhất|Người tạo|Ngày tạo")]
    public void Content_definitions_use_vietnamese_headers(string key, string headers)
    {
        var definition = new ExportDefinitionRegistry().Get(key);

        Assert.Equal(headers.Split('|'), definition.Columns.Select(column => column.Header));
    }

    [Theory]
    [InlineData("posts", "Tác giả", "AuthorName")]
    [InlineData("posts", "Danh mục", "Category.Name")]
    [InlineData("posts", "Thẻ", "Tags.Name")]
    [InlineData("posts", "Loạt bài", "Series.Title")]
    [InlineData("comments", "Bài viết", "PostTitle")]
    [InlineData("comments", "Tên tác giả", "AuthorName")]
    [InlineData("comments", "Bình luận cha", "ParentContent")]
    [InlineData("categories", "Danh mục cha", "ParentName")]
    [InlineData("series", "Ảnh bìa", "CoverMediaName")]
    public void Related_columns_map_human_readable_fields(
        string key,
        string header,
        string path)
    {
        var definition = new ExportDefinitionRegistry().Get(key);

        Assert.Equal(path, Assert.Single(
            definition.Columns,
            column => column.Header == header).Path);
    }
}
