FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.targets ./

COPY ["src/Services/Post/Post.Grpc/Post.Grpc.csproj", "Services/Post/Post.Grpc/"]
COPY ["src/Services/Post/Post.Application/Post.Application.csproj", "Services/Post/Post.Application/"]
COPY ["src/Services/Post/Post.Domain/Post.Domain.csproj", "Services/Post/Post.Domain/"]
COPY ["src/Services/Post/Post.Infrastructure/Post.Infrastructure.csproj", "Services/Post/Post.Infrastructure/"]
COPY ["src/Contracts/Contracts.csproj", "Contracts/"]
COPY ["src/Shared/Observability/Observability.csproj", "Shared/Observability/"]

RUN dotnet restore "Services/Post/Post.Grpc/Post.Grpc.csproj"

COPY src/ .
RUN dotnet publish "Services/Post/Post.Grpc/Post.Grpc.csproj" -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
EXPOSE 5002
ENTRYPOINT ["dotnet", "Post.Grpc.dll"]
