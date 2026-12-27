using Contracts.Protos.Auth;
using Jobs.Application.Exports;

namespace Tests;

public sealed class RoleExportStreamTests
{
    [Fact]
    public void Role_definition_declares_request_and_headers()
    {
        var definition = new ExportDefinitionRegistry().Get("roles");

        Assert.Equal(typeof(RoleParams), definition.RequestType);
        Assert.Equal("auth.RoleExportGrpcService", definition.ServiceName);
        Assert.Equal("StreamRoles", definition.MethodName);
        Assert.Equal(
            new[] { "ID", "Mã vai trò", "Tên vai trò", "Mô tả", "Vai trò hệ thống", "Đang hoạt động", "Ngày tạo" },
            definition.Columns.Select(column => column.Header));
        Assert.Equal(
            new[] { "Id", "Code", "Name", "Description", "IsSystem", "IsActive", "CreatedAt" },
            definition.Columns.Select(column => column.Path));
    }
}
