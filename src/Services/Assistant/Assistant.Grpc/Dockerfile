FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.targets ./
COPY src/Contracts/ src/Contracts/
COPY src/Services/Assistant/ src/Services/Assistant/
COPY src/Shared/Observability/ src/Shared/Observability/
RUN dotnet publish src/Services/Assistant/Assistant.Grpc/Assistant.Grpc.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
USER $APP_UID
ENV Kestrel__Endpoints__Grpc__Url=http://0.0.0.0:5008
ENV Kestrel__Endpoints__Http__Url=http://0.0.0.0:5009
EXPOSE 5008 5009
ENTRYPOINT ["dotnet", "Assistant.Grpc.dll"]
