FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.targets ./

COPY ["src/Services/Auth/Auth.Grpc/Auth.Grpc.csproj", "Services/Auth/Auth.Grpc/"]
COPY ["src/Services/Auth/Auth.Application/Auth.Application.csproj", "Services/Auth/Auth.Application/"]
COPY ["src/Services/Auth/Auth.Domain/Auth.Domain.csproj", "Services/Auth/Auth.Domain/"]
COPY ["src/Services/Auth/Auth.Infrastructure/Auth.Infrastructure.csproj", "Services/Auth/Auth.Infrastructure/"]
COPY ["src/Shared/Elasticsearch/Elasticsearch.csproj", "Shared/Elasticsearch/"]
COPY ["src/Shared/Kafka.Sink/Kafka.Sink.csproj", "Shared/Kafka.Sink/"]
COPY ["src/Shared/Observability/Observability.csproj", "Shared/Observability/"]
COPY ["src/Contracts/Contracts.csproj", "Contracts/"]

RUN dotnet restore "Services/Auth/Auth.Grpc/Auth.Grpc.csproj"

COPY src/ .
RUN dotnet publish "Services/Auth/Auth.Grpc/Auth.Grpc.csproj" -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
EXPOSE 5001
ENTRYPOINT ["dotnet", "Auth.Grpc.dll"]
