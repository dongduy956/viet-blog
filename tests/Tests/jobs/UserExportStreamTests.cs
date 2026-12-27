using Contracts.Protos.Auth;
using Jobs.Application.Exports;

namespace Tests;

public sealed class UserExportStreamTests
{
    [Fact]
    public void User_definition_maps_nested_roles_to_a_single_column()
    {
        var definition = new ExportDefinitionRegistry().Get("users");

        Assert.Equal(typeof(UserParams), definition.RequestType);
        var roles = Assert.Single(definition.Columns, column => column.Header == "Vai trò");
        Assert.Equal("Roles.Name", roles.Path);
        Assert.Equal(", ", roles.Separator);
    }
}
