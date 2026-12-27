FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.targets ./

COPY ["src/Services/Media/Media.Grpc/Media.Grpc.csproj", "Services/Media/Media.Grpc/"]
COPY ["src/Services/Media/Media.Application/Media.Application.csproj", "Services/Media/Media.Application/"]
COPY ["src/Services/Media/Media.Domain/Media.Domain.csproj", "Services/Media/Media.Domain/"]
COPY ["src/Services/Media/Media.Infrastructure/Media.Infrastructure.csproj", "Services/Media/Media.Infrastructure/"]
COPY ["src/Contracts/Contracts.csproj", "Contracts/"]
COPY ["src/Shared/Observability/Observability.csproj", "Shared/Observability/"]

RUN dotnet restore "Services/Media/Media.Grpc/Media.Grpc.csproj"

COPY src/ .
RUN dotnet publish "Services/Media/Media.Grpc/Media.Grpc.csproj" -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
EXPOSE 5003
ENTRYPOINT ["dotnet", "Media.Grpc.dll"]
