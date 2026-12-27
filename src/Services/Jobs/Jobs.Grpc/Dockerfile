FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.targets ./
COPY src/Contracts/ src/Contracts/
COPY src/Services/Jobs/ src/Services/Jobs/
COPY src/Shared/CronJob/ src/Shared/CronJob/
COPY src/Shared/Elasticsearch/ src/Shared/Elasticsearch/
COPY src/Shared/Kafka.Sink/ src/Shared/Kafka.Sink/
COPY src/Shared/Observability/ src/Shared/Observability/
RUN dotnet publish src/Services/Jobs/Jobs.Grpc/Jobs.Grpc.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
RUN mkdir -p /app/App_Data/exports && chown -R $APP_UID /app/App_Data
USER $APP_UID
ENV Kestrel__Endpoints__Grpc__Url=http://0.0.0.0:5005
EXPOSE 5005 5006
ENTRYPOINT ["dotnet", "Jobs.Grpc.dll"]
