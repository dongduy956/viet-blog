using System.Collections;
using System.Reflection;
using System.Text;
using System.Text.Json;
using Contracts.Protos.Auth;
using Gateway.Api;
using Gateway.Api.Configurations;
using Microsoft.AspNetCore.Http;

namespace Tests;

public class GatewayRouteTests
{
    private static readonly MethodInfo MatchRouteMethod = typeof(GrpcDispatcher).Assembly.GetType("Gateway.Api.GatewayHandler")!.GetMethod("MatchRoute", BindingFlags.NonPublic | BindingFlags.Static)!;
    private static readonly MethodInfo BuildArgsMethod = typeof(GrpcDispatcher).Assembly.GetType("Gateway.Api.GatewayHandler")!.GetMethod("BuildArgsAsync", BindingFlags.NonPublic | BindingFlags.Static)!;
    private static readonly MethodInfo ConvertValueMethod = typeof(GrpcDispatcher).GetMethod("ConvertValue", BindingFlags.NonPublic | BindingFlags.Static)!;
    private static readonly MethodInfo CreateRequestMethod = typeof(GrpcDispatcher).GetMethod("CreateRequest", BindingFlags.NonPublic | BindingFlags.Static)!;

    public static IEnumerable<object[]> Routes() => LoadRoutes().Select(route => new object[] { route });

    [Theory]
    [MemberData(nameof(Routes))]
    public async Task Curl_equivalent_request_matches_route_and_protobuf_contract(GatewayRouteConfig configuredRoute)
    {
        var expectedService = ExpectedService(configuredRoute);
        var requestType = GetRequestType(expectedService, configuredRoute.GrpcMethod!, configuredRoute.StreamFile || configuredRoute.StreamJson);
        var context = CreateHttpContext(configuredRoute, requestType);
        var matchedRoute = (GatewayRouteConfig?)MatchRouteMethod.Invoke(null, [LoadRoutes(), context.Request.Method, context.Request.Path.Value!]);

        Assert.NotNull(matchedRoute);
        Assert.Equal(configuredRoute.HttpPath, matchedRoute.HttpPath);
        Assert.Equal(expectedService, matchedRoute.ServiceName, ignoreCase: true);
        Assert.Equal(configuredRoute.GrpcMethod, matchedRoute.GrpcMethod, ignoreCase: true);

        var args = await (Task<Dictionary<string, object?>>)BuildArgsMethod.Invoke(null, [context, matchedRoute])!;
        foreach (var property in GetMappedProperties(configuredRoute, requestType))
        {
            var key = ToCamelCase(property.Name);
            Assert.True(args.ContainsKey(key), $"{configuredRoute.HttpMethod} {configuredRoute.HttpPath} did not map '{key}' to {requestType.Name}.");
            Assert.NotNull(ConvertValueMethod.Invoke(null, [args[key]!, property.PropertyType]));
        }
    }

    [Fact]
    public async Task Public_media_urls_bind_ids_and_return_only_urls()
    {
        var route = Assert.IsType<GatewayRouteConfig>(MatchRouteMethod.Invoke(null,
            [LoadRoutes(), "GET", "/api/media/urls"]));
        Assert.False(route.RequireAuth);
        Assert.Equal("getFileUrls", route.GrpcMethod);
        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.Request.Path = "/api/media/urls";
        context.Request.QueryString = new QueryString("?ids=7%2C23");
        var args = await (Task<Dictionary<string, object?>>)BuildArgsMethod.Invoke(null, [context, route])!;
        var batch = Assert.IsType<Contracts.Protos.Media.FileBatch>(CreateRequestMethod.Invoke(null,
            [typeof(Contracts.Protos.Media.FileBatch), args]));
        Assert.Equal([7L, 23L], batch.Ids.ToArray());

        var response = new Contracts.Protos.Media.FileUrls { Urls = { [7] = "/uploads/a.png" } };
        Assert.Equal("""{"urls":{"7":"/uploads/a.png"}}""", GrpcResponseJsonFormatter.Format(response));
    }

    [Fact]
    public void Every_configured_route_has_a_registered_client_and_grpc_method()
    {
        var dispatcher = new GrpcDispatcher();
        var serviceMap = (IDictionary)typeof(GrpcDispatcher).GetField("_serviceMap", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(dispatcher)!;
        var routes = LoadRoutes();

        foreach (var route in routes)
        {
            var expectedService = ExpectedService(route);
            Assert.Equal(expectedService, route.ServiceName, ignoreCase: true);
            Assert.True(serviceMap.Contains(expectedService), $"No gRPC client is registered for '{expectedService}'.");
            var serviceInfo = serviceMap[expectedService]!;
            var clientType = (Type)serviceInfo.GetType().GetProperty("ClientType")!.GetValue(serviceInfo)!;
            var requestType = GetRequestType(expectedService, route.GrpcMethod!, route.StreamFile || route.StreamJson);
            var methodName = route.StreamFile || route.StreamJson ? Normalize(route.GrpcMethod!) : $"{Normalize(route.GrpcMethod!)}Async";
            Assert.NotNull(clientType.GetMethod(methodName, [requestType, typeof(Grpc.Core.CallOptions)]));
        }
    }

    [Fact]
    public void Permissions_page_routes_are_configured()
    {
        var routes = LoadRoutes();

        var userPermissionsRoute = Assert.Single(routes, route =>
            route.HttpMethod == "GET"
            && route.HttpPath == "/api/auth/permissions/users/{userId}");
        Assert.Equal("permission", userPermissionsRoute.ServiceName);
        Assert.Equal("getUserPermissions", userPermissionsRoute.GrpcMethod);
        Assert.True(userPermissionsRoute.RequireAuth);

        var userRolesRoute = Assert.Single(routes, route =>
            route.HttpMethod == "PUT"
            && route.HttpPath == "/api/auth/users/{userId}/roles");
        Assert.Equal("user", userRolesRoute.ServiceName);
        Assert.Equal("upsertRoles", userRolesRoute.GrpcMethod);
        Assert.True(userRolesRoute.RequireAuth);
    }

    [Theory]
    [InlineData("GET", "/api/auth/users", "users", 1L)]
    [InlineData("POST", "/api/auth/users", "users", 2L)]
    [InlineData("PUT", "/api/auth/users/{id}", "users", 4L)]
    [InlineData("DELETE", "/api/auth/users/{id}", "users", 8L)]
    [InlineData("GET", "/api/roles", "roles", 1L)]
    [InlineData("PUT", "/api/auth/permissions/roles", "roles", 4L)]
    [InlineData("GET", "/api/admin/posts", "posts", 1L)]
    [InlineData("GET", "/api/admin/posts/{id}", "posts", 1L)]
    [InlineData("POST", "/api/admin/posts", "posts", 2L)]
    [InlineData("GET", "/api/admin/comments", "comments", 1L)]
    [InlineData("PATCH", "/api/admin/comments/batch/status", "comments", 4L)]
    [InlineData("PATCH", "/api/admin/comments/{id}/status", "comments", 4L)]
    [InlineData("DELETE", "/api/admin/comments/batch", "comments", 8L)]
    [InlineData("DELETE", "/api/admin/comments/{id}", "comments", 8L)]
    [InlineData("PUT", "/api/posts/categories/{id}", "categories", 4L)]
    [InlineData("DELETE", "/api/posts/tags/{id}", "tags", 8L)]
    [InlineData("GET", "/api/notifications/newsletter/subscriptions", "notifications", 1L)]
    [InlineData("GET", "/api/notifications/broadcasts/{id}/tracking", "notifications", 1L)]
    [InlineData("PATCH", "/api/notifications/newsletter/subscriptions/{id}/deactivate", "notifications", 4L)]
    [InlineData("DELETE", "/api/notifications/newsletter/subscriptions/batch", "notifications", 8L)]
    [InlineData("DELETE", "/api/notifications/newsletter/subscriptions/{id}", "notifications", 8L)]
    [InlineData("GET", "/api/notifications/telegram/subscriptions", "notifications", 1L)]
    [InlineData("PATCH", "/api/notifications/telegram/subscriptions/{id}/deactivate", "notifications", 4L)]
    [InlineData("DELETE", "/api/notifications/telegram/subscriptions/batch", "notifications", 8L)]
    [InlineData("DELETE", "/api/notifications/telegram/subscriptions/{id}", "notifications", 8L)]
    [InlineData("POST", "/api/jobs/broadcasts", "notifications", 4L)]
    [InlineData("POST", "/api/jobs/broadcasts/preview", "notifications", 4L)]
    [InlineData("GET", "/api/jobs/broadcasts", "notifications", 1L)]
    [InlineData("GET", "/api/jobs/broadcasts/{id}", "notifications", 1L)]
    [InlineData("DELETE", "/api/jobs/broadcasts/batch", "notifications", 8L)]
    [InlineData("DELETE", "/api/jobs/broadcasts/{id}", "notifications", 8L)]
    [InlineData("GET", "/api/admin/dashboard/short-links", "short_links", 1L)]
    [InlineData("GET", "/api/admin/short-links", "short_links", 1L)]
    [InlineData("GET", "/api/admin/short-links/{id}", "short_links", 1L)]
    [InlineData("GET", "/api/admin/short-links/{id}/stats", "short_links", 1L)]
    [InlineData("POST", "/api/admin/short-links", "short_links", 2L)]
    [InlineData("PUT", "/api/admin/short-links/{id}", "short_links", 4L)]
    [InlineData("DELETE", "/api/admin/short-links/{id}", "short_links", 8L)]
    [InlineData("DELETE", "/api/admin/short-links/batch", "short_links", 8L)]
    public void Admin_routes_require_the_expected_permission(
        string httpMethod,
        string httpPath,
        string requiredModule,
        long requiredActionBit)
    {
        var route = Assert.Single(LoadRoutes(), route =>
            route.HttpMethod == httpMethod && route.HttpPath == httpPath);

        Assert.True(route.RequireAuth);
        Assert.Equal(requiredModule, route.RequiredModule);
        Assert.Equal(requiredActionBit, route.RequiredActionBit);
    }

    [Theory]
    [InlineData("/api/roles/export", "exportRoles", "roles", true)]
    [InlineData("/api/roles/export/jobs", "createRoleExport", "roles", false)]
    [InlineData("/api/users/export", "exportUsers", "users", true)]
    [InlineData("/api/users/export/jobs", "createUserExport", "users", false)]
    [InlineData("/api/posts/export", "exportPosts", "posts", true)]
    [InlineData("/api/posts/export/jobs", "createPostExport", "posts", false)]
    [InlineData("/api/admin/comments/export", "exportComments", "comments", true)]
    [InlineData("/api/admin/comments/export/jobs", "createCommentExport", "comments", false)]
    [InlineData("/api/posts/categories/export", "exportCategories", "categories", true)]
    [InlineData("/api/posts/categories/export/jobs", "createCategoryExport", "categories", false)]
    [InlineData("/api/posts/series/export", "exportSeries", "series", true)]
    [InlineData("/api/posts/series/export/jobs", "createSeriesExport", "series", false)]
    [InlineData("/api/posts/tags/export", "exportTags", "tags", true)]
    [InlineData("/api/posts/tags/export/jobs", "createTagExport", "tags", false)]
    [InlineData("/api/admin/short-links/export", "exportShortLinks", "short_links", true)]
    [InlineData("/api/admin/short-links/export/jobs", "createShortLinkExport", "short_links", false)]
    public void Export_routes_use_jobs_and_require_resource_read_permission(
        string httpPath, string grpcMethod, string requiredModule, bool streamFile)
    {
        var route = Assert.Single(LoadRoutes(), route =>
            route.HttpMethod == "POST" && route.HttpPath == httpPath);

        Assert.Equal("job", route.ServiceName);
        Assert.Equal(grpcMethod, route.GrpcMethod);
        Assert.True(route.RequireAuth);
        Assert.Equal(requiredModule, route.RequiredModule);
        Assert.Equal(1L, route.RequiredActionBit);
        Assert.Equal(streamFile, route.StreamFile);
    }

    [Theory]
    [InlineData("/api/jobs/{id}", false)]
    [InlineData("/api/jobs/{id}/download", true)]
    public void Shared_job_routes_require_auth_and_defer_resource_permission_to_jobs(
        string httpPath, bool streamFile)
    {
        var route = Assert.Single(LoadRoutes(), route =>
            route.HttpMethod == "GET" && route.HttpPath == httpPath);

        Assert.Equal("job", route.ServiceName);
        Assert.True(route.RequireAuth);
        Assert.Null(route.RequiredModule);
        Assert.Null(route.RequiredActionBit);
        Assert.Equal(streamFile, route.StreamFile);
    }

    [Fact]
    public void Tags_list_route_is_public()
    {
        var route = Assert.Single(LoadRoutes(), route =>
            route.HttpMethod == "GET" && route.HttpPath == "/api/posts/tags");

        Assert.Equal("tag", route.ServiceName);
        Assert.Equal("getTagsCatalog", route.GrpcMethod);
        Assert.False(route.RequireAuth);
        Assert.Null(route.RequiredModule);
        Assert.Null(route.RequiredActionBit);
    }

    [Theory]
    [InlineData("/api/posts/categories", "category", "getCategoriesCatalog")]
    [InlineData("/api/posts/series", "series", "getSeriesCatalog")]
    public void Taxonomy_list_routes_are_public_and_use_the_expected_service(
        string httpPath,
        string serviceName,
        string grpcMethod)
    {
        var route = Assert.Single(LoadRoutes(), route =>
            route.HttpMethod == "GET" && route.HttpPath == httpPath);

        Assert.Equal(serviceName, route.ServiceName);
        Assert.Equal(grpcMethod, route.GrpcMethod);
        Assert.False(route.RequireAuth);
        Assert.Null(route.RequiredModule);
        Assert.Null(route.RequiredActionBit);
    }

    // The website opens links on behalf of every visitor, so they all share one address and one allowance.
    [Theory]
    [InlineData("/api/short-links/{code}/open", "openShortLink", 6000)]
    [InlineData("/api/short-links/{code}/unlock", "unlockShortLink", 600)]
    [InlineData("/api/short-links/share", "shareContent", 600)]
    public void Visitors_use_short_links_without_signing_in(string httpPath, string grpcMethod, int permits)
    {
        var route = Assert.Single(LoadRoutes(), route => route.HttpPath == httpPath);

        Assert.Equal(("POST", "shortlink", grpcMethod), (route.HttpMethod, route.ServiceName, route.GrpcMethod));
        Assert.False(route.RequireAuth);
        Assert.Equal(permits, route.RateLimitPermits);
    }

    [Fact]
    public async Task Short_link_update_tells_an_empty_value_from_a_missing_one()
    {
        var route = LoadRoutes().Single(route => route.HttpMethod == "PUT" && route.HttpPath == "/api/admin/short-links/{id}");
        var context = new DefaultHttpContext();
        context.Request.Method = "PUT";
        context.Request.Path = "/api/admin/short-links/101";
        context.Request.ContentType = "application/json";
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("""{"password":"","isActive":false}"""));

        var args = await (Task<Dictionary<string, object?>>)BuildArgsMethod.Invoke(null, [context, route])!;
        var request = Assert.IsType<Contracts.Protos.Post.ShortLinkUpdate>(
            CreateRequestMethod.Invoke(null, [typeof(Contracts.Protos.Post.ShortLinkUpdate), args]));

        Assert.Equal((101L, true, "", true, false), (request.Id, request.HasPassword, request.Password, request.HasIsActive, request.IsActive));
        Assert.Equal((false, false, false), (request.HasNote, request.HasExpiresAt, request.HasTargetType));
    }

    [Fact]
    public async Task Delete_roles_batch_converts_ids_json_array_to_repeated_int64()
    {
        var route = LoadRoutes().Single(route => route.HttpMethod == "DELETE" && route.HttpPath == "/api/roles/batch");
        var context = new DefaultHttpContext();
        context.Request.Method = "DELETE";
        context.Request.Path = "/api/roles/batch";
        context.Request.ContentType = "application/json";
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("{\"ids\":[4]}"));

        var args = await (Task<Dictionary<string, object?>>)BuildArgsMethod.Invoke(null, [context, route])!;
        var requestType = GetRequestType("role", "deleteRoles");
        var idsProperty = requestType.GetProperty("Ids")!;
        var ids = (IEnumerable)ConvertValueMethod.Invoke(null, [args["ids"]!, idsProperty.PropertyType])!;

        Assert.Equal([4L], ids.Cast<long>());

        var request = new BatchDeletion();
        var copyMethod = typeof(GrpcDispatcher).GetMethod("CopyToReadOnlyRepeatedField", BindingFlags.NonPublic | BindingFlags.Static)!;
        copyMethod.Invoke(null, [request, idsProperty, ids]);

        Assert.Equal([4L], request.Ids);
    }

    [Fact]
    public async Task Delete_users_batch_converts_string_ids_json_array_to_repeated_int64()
    {
        var route = LoadRoutes().Single(route => route.HttpMethod == "DELETE" && route.HttpPath == "/api/auth/users/batch");
        var context = new DefaultHttpContext();
        context.Request.Method = "DELETE";
        context.Request.Path = "/api/auth/users/batch";
        context.Request.ContentType = "application/json";
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("{\"ids\":[\"6\",\"5\"]}"));

        var args = await (Task<Dictionary<string, object?>>)BuildArgsMethod.Invoke(null, [context, route])!;
        var requestType = GetRequestType("user", "deleteUsers");
        var idsProperty = requestType.GetProperty("Ids")!;
        var ids = (IEnumerable)ConvertValueMethod.Invoke(null, [args["ids"]!, idsProperty.PropertyType])!;

        Assert.Equal([6L, 5L], ids.Cast<long>());
    }

    [Fact]
    public async Task Role_permission_request_converts_nested_actions_and_preserves_revoked_false_value()
    {
        var route = LoadRoutes().Single(route =>
            route.HttpMethod == "PUT" && route.HttpPath == "/api/auth/permissions/roles");
        var context = new DefaultHttpContext();
        context.Request.Method = "PUT";
        context.Request.Path = "/api/auth/permissions/roles";
        context.Request.ContentType = "application/json";
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(
            "{\"roleId\":7,\"modules\":[{\"moduleId\":11,\"actions\":[{\"actionCode\":\"read\",\"isGranted\":true},{\"actionCode\":\"delete\",\"isGranted\":false}]}]}"));

        var args = await (Task<Dictionary<string, object?>>)BuildArgsMethod.Invoke(null, [context, route])!;
        var requestType = GetRequestType("permission", "upsertRolePermissions");
        var request = (RolePermissionUpsert)CreateRequestMethod.Invoke(null, [requestType, args])!;

        Assert.Equal(7, request.RoleId);
        var module = Assert.Single(request.Modules);
        Assert.Equal(11, module.ModuleId);
        Assert.Collection(
            module.Actions,
            action =>
            {
                Assert.Equal("read", action.ActionCode);
                Assert.True(action.IsGranted);
            },
            action =>
            {
                Assert.Equal("delete", action.ActionCode);
                Assert.False(action.IsGranted);
            });
    }

    [Fact]
    public void Json_base64_string_converts_to_protobuf_bytes()
    {
        var expected = Encoding.UTF8.GetBytes("avatar-image-content");
        var base64 = Convert.ToBase64String(expected);
        using var document = JsonDocument.Parse($"{{\"value\":\"{base64}\"}}");

        var converted = (Google.Protobuf.ByteString)ConvertValueMethod.Invoke(
            null,
            [document.RootElement.GetProperty("value"), typeof(Google.Protobuf.ByteString)])!;

        Assert.Equal(expected, converted.ToByteArray());
    }

    [Fact]
    public void Resource_update_routes_use_an_id_path_parameter()
    {
        var updateRoutes = LoadRoutes().Where(route => route.GrpcMethod?.StartsWith("update", StringComparison.OrdinalIgnoreCase) == true).ToList();
        var aggregateRoutes = updateRoutes
            .Where(route => route.GrpcMethod is
                "updateSettings" or "updateCurrentUser" or "updateCommentStatuses")
            .ToList();
        var resourceRoutes = updateRoutes.Except(aggregateRoutes).ToList();

        Assert.Equal(3, aggregateRoutes.Count);
        Assert.Equal(10, resourceRoutes.Count);
        Assert.Contains(resourceRoutes, route => route.GrpcMethod == "updateShortLink");
        Assert.Contains(resourceRoutes, route => route.GrpcMethod == "updateMyComment");
        Assert.All(resourceRoutes, route => Assert.Contains("/{id}", route.HttpPath, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("/api/auth/forgot-password", "forgotPassword")]
    [InlineData("/api/auth/reset-password", "resetPassword")]
    public void Password_reset_routes_are_public_post_routes(string path, string grpcMethod)
    {
        var route = Assert.Single(LoadRoutes(), route => route.HttpPath == path);

        Assert.Equal("POST", route.HttpMethod);
        Assert.Equal("auth", route.ServiceName);
        Assert.Equal(grpcMethod, route.GrpcMethod);
        Assert.False(route.RequireAuth);
    }

    [Fact]
    public void Public_settings_route_is_anonymous_and_uses_the_filtered_rpc()
    {
        var route = Assert.Single(LoadRoutes(), route =>
            route.HttpMethod == "GET" && route.HttpPath == "/api/settings/public");

        Assert.Equal("auth", route.ServiceName);
        Assert.Equal("listPublicSettings", route.GrpcMethod);
        Assert.False(route.RequireAuth);
        Assert.Null(route.RequiredModule);
        Assert.Null(route.RequiredActionBit);
    }

    [Fact]
    public async Task Path_id_overrides_an_id_in_the_json_body()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = "PUT";
        context.Request.Path = "/api/roles/101";
        context.Request.ContentType = "application/json";
        context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes("{\"id\":999,\"name\":\"editor\"}"));
        var route = new GatewayRouteConfig { HttpMethod = "PUT", HttpPath = "/api/roles/{id}", ServiceName = "role", GrpcMethod = "updateRole" };

        var args = await (Task<Dictionary<string, object?>>)BuildArgsMethod.Invoke(null, [context, route])!;

        Assert.Equal("101", args["id"]);
    }

    [Fact]
    public async Task Media_upload_preserves_exact_twenty_mebibyte_multipart_file()
    {
        const int fileSize = 20 * 1024 * 1024;
        var content = new byte[fileSize];
        content[0] = 17;
        content[^1] = 23;
        var context = new DefaultHttpContext();
        context.Request.Method = "POST";
        context.Request.Path = "/api/media/upload";
        context.Request.ContentType = "multipart/form-data; boundary=gateway-test";
        context.Request.Form = new FormCollection(
            new Dictionary<string, Microsoft.Extensions.Primitives.StringValues>
            {
                ["fileName"] = "boundary.pdf",
                ["mimeType"] = "application/pdf"
            },
            new FormFileCollection
            {
                new FormFile(new MemoryStream(content), 0, content.Length, "fileContent", "boundary.pdf")
                {
                    Headers = new HeaderDictionary(),
                    ContentType = "application/pdf"
                }
            });
        var route = LoadRoutes().Single(route =>
            route.HttpMethod == "POST" && route.HttpPath == "/api/media/upload");

        var args = await (Task<Dictionary<string, object?>>)BuildArgsMethod.Invoke(null, [context, route])!;

        var uploaded = Assert.IsType<byte[]>(args["fileContent"]);
        Assert.Equal(fileSize, uploaded.Length);
        Assert.Equal(17, uploaded[0]);
        Assert.Equal(23, uploaded[^1]);
    }

    private static DefaultHttpContext CreateHttpContext(GatewayRouteConfig route, Type requestType)
    {
        var context = new DefaultHttpContext();
        context.Request.Method = route.HttpMethod;
        context.Request.Path = ConcretePath(route.HttpPath);
        var values = GetMappedProperties(route, requestType)
            .ToDictionary(property => ToCamelCase(property.Name), CreateSampleValue);

        if (route.HttpMethod.Equals("GET", StringComparison.OrdinalIgnoreCase))
        {
            context.Request.QueryString = new QueryString("?" + string.Join("&", values
                .Where(pair => !route.HttpPath.Contains("{" + ToSnakeCase(pair.Key) + "}", StringComparison.OrdinalIgnoreCase) && pair.Value is not Array)
                .Select(pair => $"{pair.Key}={Uri.EscapeDataString(Convert.ToString(pair.Value)!)}")));
        }
        else if (route.HttpPath.Equals("/api/media/upload", StringComparison.OrdinalIgnoreCase))
        {
            var fields = values.Where(pair => pair.Key != "fileContent")
                .ToDictionary(pair => pair.Key, pair => new Microsoft.Extensions.Primitives.StringValues(Convert.ToString(pair.Value)));
            var files = new FormFileCollection
            {
                new FormFile(new MemoryStream(Encoding.UTF8.GetBytes("gateway test file")), 0, 17, "fileContent", "gateway-test.txt")
                {
                    Headers = new HeaderDictionary(),
                    ContentType = "text/plain"
                }
            };
            context.Request.ContentType = "multipart/form-data; boundary=gateway-test";
            context.Request.Form = new FormCollection(fields, files);
        }
        else
        {
            context.Request.ContentType = "application/json";
            context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(values)));
        }

        return context;
    }

    private static object? CreateSampleValue(PropertyInfo property) =>
        property.PropertyType == typeof(string) ? $"{ToCamelCase(property.Name)}-value" :
        property.PropertyType == typeof(bool) ? true :
        property.PropertyType == typeof(int) || property.PropertyType == typeof(long) ? 101 :
        property.PropertyType == typeof(double) ? 10.5 :
        property.PropertyType.FullName?.StartsWith("Google.Protobuf.Collections.RepeatedField") == true ? new[] { 101L, 102L } :
        property.PropertyType.FullName == "Google.Protobuf.ByteString" ? "gateway-test-file" :
        property.PropertyType == typeof(Google.Protobuf.WellKnownTypes.Timestamp) ? "2026-01-01T00:00:00Z" : null;

    private static IEnumerable<PropertyInfo> GetMappedProperties(GatewayRouteConfig route, Type requestType) =>
        requestType.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(IsRequestField)
            .Where(property => route.HttpPath.Equals("/api/media/upload", StringComparison.OrdinalIgnoreCase) || property.PropertyType.FullName != "Google.Protobuf.ByteString");

    private static bool IsRequestField(PropertyInfo property)
    {
        if (!property.CanWrite || property.Name is "Parser" or "Descriptor" or "UnknownFields") return false;
        if (property.PropertyType == typeof(string) || property.PropertyType == typeof(bool) || property.PropertyType == typeof(int) || property.PropertyType == typeof(long) || property.PropertyType == typeof(double) || property.PropertyType.FullName == "Google.Protobuf.ByteString" || property.PropertyType == typeof(Google.Protobuf.WellKnownTypes.Timestamp)) return true;
        return property.PropertyType.IsGenericType && property.PropertyType.GetGenericTypeDefinition().Name == "RepeatedField`1" && property.PropertyType.GetGenericArguments()[0].IsPrimitive;
    }

    private static Type GetRequestType(string serviceName, string grpcMethod, bool serverStreaming = false)
    {
        var namespaceName = serviceName switch
        {
            "auth" or "user" or "permission" or "role" => "Contracts.Protos.Auth",
            "post" or "category" or "series" or "tag" or "shortlink" => "Contracts.Protos.Post",
            "media" => "Contracts.Protos.Media",
            "notification" => "Contracts.Protos.Notification",
            "job" => "Contracts.Protos.Jobs",
            "reporting" => "Contracts.Protos.Reporting",
            "assistant" => "Contracts.Protos.Assistant",
            _ => throw new InvalidOperationException($"Unexpected service {serviceName}")
        };
        var clientName = serviceName == "shortlink" ? "ShortLink" : char.ToUpperInvariant(serviceName[0]) + serviceName[1..];
        var clientType = typeof(LoginCredential).Assembly.GetType(
            $"{namespaceName}.{clientName}GrpcService+{clientName}GrpcServiceClient")
            ?? throw new InvalidOperationException($"Client type not found for {serviceName}");
        var methodName = serverStreaming ? Normalize(grpcMethod) : $"{Normalize(grpcMethod)}Async";
        var method = clientType
            .GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .FirstOrDefault(candidate =>
            {
                if (candidate.Name != methodName) return false;
                var parameters = candidate.GetParameters();
                return parameters.Length == 2 && parameters[1].ParameterType == typeof(Grpc.Core.CallOptions);
            });

        return method?.GetParameters()[0].ParameterType
            ?? throw new InvalidOperationException($"Request type not found for {serviceName}/{grpcMethod}");
    }

    private static string ExpectedService(GatewayRouteConfig route)
    {
        if (route.ServiceName.Equals("job", StringComparison.OrdinalIgnoreCase)) return "job";
        if (route.HttpPath.StartsWith("/api/posts/categories", StringComparison.OrdinalIgnoreCase)) return "category";
        if (route.HttpPath.StartsWith("/api/posts/series", StringComparison.OrdinalIgnoreCase)) return "series";
        if (route.HttpPath.StartsWith("/api/posts/tags/", StringComparison.OrdinalIgnoreCase)) return "tag";
        return route.ServiceName;
    }

    private static List<GatewayRouteConfig> LoadRoutes()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "App.slnx"))) directory = directory.Parent;
        Assert.NotNull(directory);
        var json = File.ReadAllText(Path.Combine(directory!.FullName, "src", "Gateway", "Gateway.Api", "appsettings.json"));
        return JsonSerializer.Deserialize<GatewaySettings>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!.Routes;
    }

    private static string ConcretePath(string pattern) => pattern
        .Replace("{id}", "101")
        .Replace("{roleId}", "202")
        .Replace("{userId}", "303")
        .Replace("{postId}", "404")
        .Replace("{code}", "abc2345");
    private static string Normalize(string method) => char.ToUpperInvariant(method[0]) + method[1..];
    private static string ToCamelCase(string name) => char.ToLowerInvariant(name[0]) + name[1..];
    private static string ToSnakeCase(string name) => string.Concat(name.Select((character, index) => index > 0 && char.IsUpper(character) ? "_" + char.ToLowerInvariant(character) : char.ToLowerInvariant(character).ToString()));

    private sealed class GatewaySettings
    {
        public List<GatewayRouteConfig> Routes { get; init; } = [];
    }
}
