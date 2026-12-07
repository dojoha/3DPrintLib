# syntax=docker/dockerfile:1

FROM node:26-alpine AS web
WORKDIR /web
COPY web/package.json web/package-lock.json ./
RUN npm ci --no-fund --no-audit
COPY web/ ./
RUN npm run build

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY global.json Directory.Build.props Directory.Packages.props .editorconfig ./
COPY src/PrintLib.Domain/PrintLib.Domain.csproj src/PrintLib.Domain/
COPY src/PrintLib.Application/PrintLib.Application.csproj src/PrintLib.Application/
COPY src/PrintLib.Infrastructure/PrintLib.Infrastructure.csproj src/PrintLib.Infrastructure/
COPY src/PrintLib.Api/PrintLib.Api.csproj src/PrintLib.Api/
RUN dotnet restore src/PrintLib.Api/PrintLib.Api.csproj
COPY src/ src/
RUN dotnet publish src/PrintLib.Api/PrintLib.Api.csproj -c Release --no-restore -o /app /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
RUN apt-get update \
    && apt-get install -y --no-install-recommends curl \
    && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app ./
COPY --from=web /web/dist ./wwwroot
RUN mkdir -p /data/library /data/thumbnails /data/keys && chown -R $APP_UID /data
ENV LIBRARY_PATH=/data/library \
    THUMBNAIL_PATH=/data/thumbnails \
    KEYS_PATH=/data/keys
USER $APP_UID
EXPOSE 8080
HEALTHCHECK --interval=15s --timeout=10s --start-period=30s --retries=5 \
    CMD curl -fsS http://localhost:8080/health/ready || exit 1
ENTRYPOINT ["dotnet", "PrintLib.Api.dll"]
