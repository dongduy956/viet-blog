using System.Text.RegularExpressions;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
using Gateway.Api.Configurations;
using Microsoft.Extensions.Options;

namespace Gateway.Api.Services;

public class DynamicRoutesDocumentFilter : IDocumentFilter
{
    private readonly List<GatewayRouteConfig> _routes;
    private readonly Dictionary<string, ProtoMethod> _protoMethods;
    private readonly Dictionary<string, ProtoMessage> _protoMessages;

    public DynamicRoutesDocumentFilter(IOptions<List<GatewayRouteConfig>> routesOptions)
    {
        _routes = routesOptions.Value;
        _protoMethods = [];
        _protoMessages = [];
        ParseProtos(ResolveProtosDirectory());
    }

    public void Apply(OpenApiDocument swaggerDoc, DocumentFilterContext context)
    {
        swaggerDoc.Paths ??= new OpenApiPaths();

        foreach (var route in _routes)
        {
            var path = NormalizePath(route.HttpPath);
            if (!swaggerDoc.Paths.ContainsKey(path))
                swaggerDoc.Paths[path] = new OpenApiPathItem();

            var operation = BuildOperation(route);
            swaggerDoc.Paths[path].Operations[GetOperationType(route.HttpMethod)] = operation;
        }
    }

    private OpenApiOperation BuildOperation(GatewayRouteConfig route)
    {
        _protoMethods.TryGetValue(route.GrpcMethod ?? "", out var method);

        var op = new OpenApiOperation
        {
            Tags = [new OpenApiTag { Name = route.ServiceName }],
            Summary = route.GrpcMethod ?? route.HttpPath,
            OperationId = $"{route.ServiceName}_{route.GrpcMethod ?? route.HttpMethod}"
        };

        // Path parameters
        var paramMatches = Regex.Matches(route.HttpPath, @"\{(\w+)\}");
        foreach (Match m in paramMatches)
        {
            op.Parameters.Add(new OpenApiParameter
            {
                Name = m.Groups[1].Value,
                In = ParameterLocation.Path,
                Required = true,
                Schema = new OpenApiSchema { Type = "integer", Format = "int64" }
            });
        }

        // Request body for POST/PUT/PATCH
        if (route.HttpMethod is "POST" or "PUT" or "PATCH")
        {
            if (method != null && _protoMessages.TryGetValue(method.RequestType, out var reqMsg))
            {
                op.RequestBody = new OpenApiRequestBody
                {
                    Required = true,
                    Content = new Dictionary<string, OpenApiMediaType>
                    {
                        ["application/json"] = new OpenApiMediaType
                        {
                            Schema = BuildSchema(method.RequestType, reqMsg)
                        }
                    }
                };
            }
            else
            {
                op.RequestBody = new OpenApiRequestBody
                {
                    Required = true,
                    Content = new Dictionary<string, OpenApiMediaType>
                    {
                        ["application/json"] = new OpenApiMediaType
                        {
                            Schema = new OpenApiSchema { Type = "object" }
                        }
                    }
                };
            }
        }

        // Response
        if (method != null && _protoMessages.TryGetValue(method.ResponseType, out var resMsg))
        {
            op.Responses["200"] = new OpenApiResponse
            {
                Description = "Success",
                Content = new Dictionary<string, OpenApiMediaType>
                {
                    ["application/json"] = new OpenApiMediaType
                    {
                        Schema = BuildSchema(method.ResponseType, resMsg)
                    }
                }
            };
        }
        else
        {
            op.Responses["200"] = new OpenApiResponse { Description = "Success" };
        }

        return op;
    }

    private OpenApiSchema BuildSchema(string name, ProtoMessage msg)
    {
        var schema = new OpenApiSchema
        {
            Type = "object",
            Title = name,
            Properties = new Dictionary<string, OpenApiSchema>()
        };

        foreach (var (fieldName, fieldType) in msg.Fields)
        {
            var jsonName = ToCamelCase(fieldName);
            var prop = fieldType switch
            {
                "string" => new OpenApiSchema { Type = "string" },
                "integer" => new OpenApiSchema { Type = "integer", Format = "int64" },
                "boolean" => new OpenApiSchema { Type = "boolean" },
                "number" => new OpenApiSchema { Type = "number" },
                "array" => new OpenApiSchema { Type = "array", Items = new OpenApiSchema { Type = "string" } },
                "object" => new OpenApiSchema { Type = "object", AdditionalPropertiesAllowed = true },
                _ => new OpenApiSchema { Type = "string" }
            };
            schema.Properties[jsonName] = prop;
        }

        return schema;
    }

    private static string ResolveProtosDirectory()
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..", "..", "src", "Contracts", "Protos");
        dir = Path.GetFullPath(dir);
        if (Directory.Exists(dir)) return dir;

        dir = Path.Combine(Directory.GetCurrentDirectory(), "..", "..", "..", "src", "Contracts", "Protos");
        dir = Path.GetFullPath(dir);
        if (Directory.Exists(dir)) return dir;

        return Path.Combine(AppDomain.CurrentDomain.BaseDirectory);
    }

    private void ParseProtos(string directory)
    {
        if (!Directory.Exists(directory)) return;

        foreach (var file in Directory.GetFiles(directory, "*.proto"))
        {
            var text = File.ReadAllText(file);
            text = Regex.Replace(text, @"//.*", "");
            text = Regex.Replace(text, @"/\*.*?\*/", "", RegexOptions.Singleline);

            // Parse messages
            var msgMatches = Regex.Matches(text, @"message\s+(\w+)\s*\{([^}]*)\}", RegexOptions.Singleline);
            foreach (Match mm in msgMatches)
            {
                var msgName = mm.Groups[1].Value;
                var msgBody = mm.Groups[2].Value;
                var fields = new Dictionary<string, string>();

                var fieldMatches = Regex.Matches(msgBody, @"\b(\w+)\s+(\w+)\s*=\s*\d+");
                foreach (Match fm in fieldMatches)
                {
                    fields[fm.Groups[2].Value] = MapProtoType(fm.Groups[1].Value);
                }

                _protoMessages[msgName] = new ProtoMessage(fields);
            }

            // Parse RPC methods
            var svcMatches = Regex.Matches(text, @"service\s+(\w+)\s*\{([^}]*)\}", RegexOptions.Singleline);
            foreach (Match sm in svcMatches)
            {
                var body = sm.Groups[2].Value;
                var rpcMatches = Regex.Matches(body, @"rpc\s+(\w+)\s*\(([^)]+)\)\s*returns\s*\(([^)]+)\)");
                foreach (Match rm in rpcMatches)
                {
                    var methodName = rm.Groups[1].Value;
                    _protoMethods[methodName] = new ProtoMethod(
                        rm.Groups[2].Value.Trim(),
                        rm.Groups[3].Value.Trim()
                    );
                }
            }
        }
    }

    private static string MapProtoType(string protoType)
    {
        return protoType.ToLower() switch
        {
            "string" => "string",
            "int32" or "int64" or "uint32" or "uint64" or "sint32" or "sint64" or "fixed32" or "fixed64" or "sfixed32" or "sfixed64" => "integer",
            "bool" => "boolean",
            "double" or "float" => "number",
            "bytes" => "string",
            _ when protoType.StartsWith("repeated ") => "array",
            _ when char.IsUpper(protoType[0]) => "object",
            _ => "string"
        };
    }

    private static string NormalizePath(string path) =>
        path.StartsWith("/") ? path : "/" + path;

    private static OperationType GetOperationType(string method) => method.ToLower() switch
    {
        "get" => OperationType.Get,
        "post" => OperationType.Post,
        "put" => OperationType.Put,
        "delete" => OperationType.Delete,
        "patch" => OperationType.Patch,
        "options" => OperationType.Options,
        "head" => OperationType.Head,
        _ => OperationType.Get
    };

    private static string ToCamelCase(string name)
    {
        if (string.IsNullOrEmpty(name)) return name;
        var parts = name.Split('_');
        return parts[0] + string.Join("", parts.Skip(1).Select(p =>
            char.ToUpper(p[0]) + p[1..]));
    }
}

public record ProtoMethod(string RequestType, string ResponseType);
public record ProtoMessage(Dictionary<string, string> Fields);
