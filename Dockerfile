# Stage 1: Build Vue 3 Frontend
FROM node:22-alpine AS frontend-build
WORKDIR /app/frontend
COPY src/Frontend/package*.json ./
RUN npm ci
COPY src/Frontend/ ./
RUN npm run build

# Stage 2: Build .NET 10 Backend
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS backend-build
WORKDIR /app
COPY EnterpriseBase.sln ./
COPY src/Backend/EnterpriseBase.Domain/*.csproj src/Backend/EnterpriseBase.Domain/
COPY src/Backend/EnterpriseBase.Application/*.csproj src/Backend/EnterpriseBase.Application/
COPY src/Backend/EnterpriseBase.Infrastructure/*.csproj src/Backend/EnterpriseBase.Infrastructure/
COPY src/Backend/EnterpriseBase.WebAPI/*.csproj src/Backend/EnterpriseBase.WebAPI/
COPY tests/EnterpriseBase.UnitTests/*.csproj tests/EnterpriseBase.UnitTests/
RUN dotnet restore EnterpriseBase.sln

COPY src/Backend/ src/Backend/
RUN dotnet publish src/Backend/EnterpriseBase.WebAPI/EnterpriseBase.WebAPI.csproj -c Release -o /app/publish --no-restore

# Stage 3: Runtime (single container serving API + SPA)
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production

COPY --from=backend-build /app/publish ./
COPY --from=frontend-build /app/frontend/dist ./wwwroot
COPY clients/ ./clients/

RUN mkdir -p /app/data && chown -R app:app /app
USER app

EXPOSE 8080
HEALTHCHECK --interval=30s --timeout=5s --start-period=15s --retries=3 \
  CMD curl -fsS http://localhost:8080/health || exit 1

ENTRYPOINT ["dotnet", "EnterpriseBase.WebAPI.dll"]
