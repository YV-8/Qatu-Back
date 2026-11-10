# Etapa 1: compilación
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine AS build
WORKDIR /src

COPY qatu_Backend/qatu_Backend.csproj qatu_Backend/
RUN dotnet restore qatu_Backend/qatu_Backend.csproj

COPY qatu_Backend/ qatu_Backend/

RUN dotnet build qatu_Backend/qatu_Backend.csproj \
    --configuration Release \
    --no-restore \
    --output /app/build

# Etapa 2: ejecución
FROM mcr.microsoft.com/dotnet/aspnet:10.0-alpine AS final
WORKDIR /app

ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080

COPY --from=build --chown=$APP_UID:$APP_UID /app/build .
USER $APP_UID

ENTRYPOINT ["dotnet", "qatu_Backend.dll"]