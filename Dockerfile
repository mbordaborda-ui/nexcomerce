# Build the React SPA first so the API can serve it from wwwroot (single origin).
FROM node:22-alpine AS web
WORKDIR /web
COPY frontend/package.json frontend/package-lock.json ./
RUN npm ci
COPY frontend/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0.400 AS build
WORKDIR /src

COPY NexComerce.slnx ./
COPY src/NexComerce.Api/NexComerce.Api.csproj src/NexComerce.Api/
COPY src/NexComerce.Domain/NexComerce.Domain.csproj src/NexComerce.Domain/
COPY src/NexComerce.Infrastructure/NexComerce.Infrastructure.csproj src/NexComerce.Infrastructure/
RUN dotnet restore src/NexComerce.Api/NexComerce.Api.csproj

COPY . .
RUN dotnet publish src/NexComerce.Api/NexComerce.Api.csproj -c Release -o /app/publish --no-restore \
    /p:UseAppHost=false /p:DebugType=None /p:DebugSymbols=false /p:UseSharedCompilation=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16 AS final
WORKDIR /app

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl ca-certificates adduser \
    && rm -rf /var/lib/apt/lists/* \
    && adduser --disabled-password --gecos "" --uid 10001 --home /app appuser

COPY --from=build --chown=appuser:appuser /app/publish .
COPY --from=web --chown=appuser:appuser /web/dist ./wwwroot

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_RUNNING_IN_CONTAINER=true \
    DOTNET_NOLOGO=true \
    DOTNET_CLI_TELEMETRY_OPTOUT=1

USER appuser
EXPOSE 8080

# Railway/Render inyectan PORT; fuera de ellos usa 8080.
HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
    CMD curl --fail --silent --show-error "http://127.0.0.1:${PORT:-8080}/health/live" || exit 1

ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=http://+:${PORT:-8080} exec dotnet NexComerceApp.dll"]
