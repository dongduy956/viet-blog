FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY Directory.Build.targets ./

COPY ["src/Gateway/Gateway.Api/Gateway.Api.csproj", "Gateway/Gateway.Api/"]
COPY ["src/Contracts/Contracts.csproj", "Contracts/"]
COPY ["src/Shared/Observability/Observability.csproj", "Shared/Observability/"]

RUN dotnet restore "Gateway/Gateway.Api/Gateway.Api.csproj"

COPY src/ .
RUN dotnet publish "Gateway/Gateway.Api/Gateway.Api.csproj" -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
EXPOSE 5000
ENTRYPOINT ["dotnet", "Gateway.Api.dll"]
