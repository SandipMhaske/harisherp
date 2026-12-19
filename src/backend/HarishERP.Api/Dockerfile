# Build stage (repo-root context; see docker-compose.yml)
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Source + embedded data (chart-of-accounts, HSN, print presets). `bin/obj` are ignored at packaging; see .gitignore.
COPY src/backend src/backend

RUN dotnet restore src/backend/HarishERP.Api/HarishERP.Api.csproj
RUN dotnet publish src/backend/HarishERP.Api/HarishERP.Api.csproj -c Release -o /app/publish --no-restore

# Runtime
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
EXPOSE 8080
EXPOSE 8081
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
ENTRYPOINT ["dotnet", "HarishERP.Api.dll"]
