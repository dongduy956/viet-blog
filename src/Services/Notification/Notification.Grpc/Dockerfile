FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.targets ./

COPY ["src/Services/Notification/Notification.Grpc/Notification.Grpc.csproj", "Services/Notification/Notification.Grpc/"]
COPY ["src/Services/Notification/Notification.Application/Notification.Application.csproj", "Services/Notification/Notification.Application/"]
COPY ["src/Services/Notification/Notification.Domain/Notification.Domain.csproj", "Services/Notification/Notification.Domain/"]
COPY ["src/Services/Notification/Notification.Infrastructure/Notification.Infrastructure.csproj", "Services/Notification/Notification.Infrastructure/"]
COPY ["src/Contracts/Contracts.csproj", "Contracts/"]
COPY ["src/Shared/Elasticsearch/Elasticsearch.csproj", "Shared/Elasticsearch/"]
COPY ["src/Shared/Kafka.Sink/Kafka.Sink.csproj", "Shared/Kafka.Sink/"]
COPY ["src/Shared/Observability/Observability.csproj", "Shared/Observability/"]

RUN dotnet restore "Services/Notification/Notification.Grpc/Notification.Grpc.csproj"

COPY src/ .
RUN dotnet publish "Services/Notification/Notification.Grpc/Notification.Grpc.csproj" -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
EXPOSE 5004 5104
ENTRYPOINT ["dotnet", "Notification.Grpc.dll"]
