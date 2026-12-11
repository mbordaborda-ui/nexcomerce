FROM mcr.microsoft.com/dotnet/sdk:10.0.400 AS build
WORKDIR /src

COPY NexComerce.slnx ./
COPY src/NexComerce.Api/NexComerce.Api.csproj src/NexComerce.Api/
COPY src/NexComerce.Domain/NexComerce.Domain.csproj src/NexComerce.Domain/
COPY src/NexComerce.Infrastructure/NexComerce.Infrastructure.csproj src/NexComerce.Infrastructure/
RUN dotnet restore src/NexComerce.Api/NexComerce.Api.csproj

COPY . .
RUN dotnet publish src/NexComerce.Api/NexComerce.Api.csproj -c Release -o /app/publish \
    /p:UseAppHost=false /p:DebugType=None /p:DebugSymbols=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16 AS final
WORKDIR /app

RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/* \
    && adduser --disabled-password --gecos "" --uid 10001 --home /app appuser

COPY --from=build --chown=appuser:appuser /app/publish .

ENV ASPNETCORE_URLS=http://+:8080 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_RUNNING_IN_CONTAINER=true \
    DOTNET_NOLOGO=true

USER appuser
EXPOSE 8080

# Render inyecta PORT; fuera de Render usa 8080.
HEALTHCHECK --interval=30s --timeout=5s --start-period=20s --retries=3 \
    CMD curl --fail --silent --show-error "http://127.0.0.1:${PORT:-8080}/health/live" || exit 1

ENTRYPOINT ["sh", "-c", "ASPNETCORE_URLS=http://+:${PORT:-8080} exec dotnet NexComerceApp.dll"]
