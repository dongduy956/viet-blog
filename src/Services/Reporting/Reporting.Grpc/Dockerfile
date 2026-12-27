FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.targets ./
COPY src/Contracts/ src/Contracts/
COPY src/Services/Reporting/ src/Services/Reporting/
COPY src/Shared/Kafka.Sink/ src/Shared/Kafka.Sink/
COPY src/Shared/Observability/ src/Shared/Observability/
RUN dotnet publish src/Services/Reporting/Reporting.Grpc/Reporting.Grpc.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
ENV Kestrel__Endpoints__Grpc__Url=http://0.0.0.0:5007
EXPOSE 5007
ENTRYPOINT ["dotnet", "Reporting.Grpc.dll"]
