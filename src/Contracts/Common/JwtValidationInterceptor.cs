using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using Contracts.Configurations;
using Grpc.Core;
using Grpc.Core.Interceptors;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace Contracts.Common;

public sealed class JwtValidationInterceptor : Interceptor
{
    private readonly RSA _rsaPublicKey;
    private readonly TokenValidationParameters _validationParameters;
    private readonly JwtSecurityTokenHandler _handler = new();

    public JwtValidationInterceptor(RSA rsaPublicKey, IOptions<JwtOptions> jwtOptions)
    {
        _rsaPublicKey = rsaPublicKey;

        _validationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new RsaSecurityKey(_rsaPublicKey),

            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Value.Issuer,

            ValidateAudience = true,
            ValidAudience = jwtOptions.Value.Audience,

            ValidateLifetime = true,
            RequireExpirationTime = true,
            RequireSignedTokens = true,
            ValidAlgorithms = [SecurityAlgorithms.RsaSha256],
            ClockSkew = TimeSpan.Zero
        };
    }

    public override async Task<TResponse> UnaryServerHandler<TRequest, TResponse>(
        TRequest request,
        ServerCallContext context,
        UnaryServerMethod<TRequest, TResponse> continuation)
    {
        var httpContext = context.GetHttpContext();

        var authorization = httpContext.Request.Headers.Authorization.FirstOrDefault();

        if (!string.IsNullOrWhiteSpace(authorization) &&
            authorization.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            var token = authorization["Bearer ".Length..].Trim();

            try
            {
                var principal = _handler.ValidateToken(
                    token,
                    _validationParameters,
                    out var validatedToken);

                if (validatedToken is not JwtSecurityToken jwt ||
                    !string.Equals(jwt.Header.Alg, SecurityAlgorithms.RsaSha256, StringComparison.Ordinal))
                {
                    throw new SecurityTokenException("Unexpected signing algorithm.");
                }

                httpContext.User = principal;
            }
            catch (SecurityTokenExpiredException)
            {
                throw new RpcException(
                    new Status(StatusCode.Unauthenticated, "Token expired"));
            }
            catch (Exception exception) when (exception is SecurityTokenException or ArgumentException)
            {
                throw new RpcException(
                    new Status(StatusCode.Unauthenticated, "Invalid token"));
            }
            catch (Exception)
            {
                throw new RpcException(
                    new Status(StatusCode.Internal, "Internal server error"));
            }
        }

        GrpcAuthorizationPolicy.Enforce(context.Method, httpContext.User);
        return await continuation(request, context);
    }
}
