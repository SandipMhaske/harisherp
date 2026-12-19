FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore "src/authserver/HarishERP.AuthServer.Api/HarishERP.AuthServer.Api.csproj"
RUN dotnet publish "src/authserver/HarishERP.AuthServer.Api/HarishERP.AuthServer.Api.csproj" -c Release -o /app/publish --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080
# Provide secrets at runtime via environment / orchestrator secrets (see deployment/authserver/.env.example).
ENTRYPOINT ["dotnet", "HarishERP.AuthServer.Api.dll"]
