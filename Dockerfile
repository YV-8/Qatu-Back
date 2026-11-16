# Etapa base para restaurar dependencias
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS source
WORKDIR /src

COPY qatu_Backend/qatu_Backend.csproj qatu_Backend/
RUN dotnet restore qatu_Backend/qatu_Backend.csproj

COPY qatu_Backend/ qatu_Backend/

# Etapa de compilación
FROM source AS build
RUN dotnet build qatu_Backend/qatu_Backend.csproj \
    --configuration Release \
    --no-restore \
    --output /app/build

# Etapa independiente para aplicar migraciones de Entity Framework
FROM source AS migrations
RUN dotnet tool install --tool-path /tools dotnet-ef --version 10.0.13 \
    && dotnet build qatu_Backend/qatu_Backend.csproj \
        --configuration Release \
        --no-restore

WORKDIR /src/qatu_Backend
ENTRYPOINT ["/tools/dotnet-ef"]

# Etapa final de ejecución, sin SDK ni herramientas de compilación
FROM mcr.microsoft.com/dotnet/aspnet:10.0-noble-chiseled AS final
WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

COPY --from=build --chown=$APP_UID:$APP_UID /app/build .
USER $APP_UID

ENTRYPOINT ["dotnet", "qatu_Backend.dll"]
