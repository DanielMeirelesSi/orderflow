# .NET SDK 10.0.404, official Microsoft image.
FROM mcr.microsoft.com/dotnet/sdk:10.0.404@sha256:046c6df62a10abcd536338aeefa0aba0faa63d028f35250e50ef62feb2a034db AS build
WORKDIR /source
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
COPY global.json NuGet.Config Directory.Build.props Directory.Packages.props ./
COPY src/OrderFlow.Api/OrderFlow.Api.csproj src/OrderFlow.Api/packages.lock.json src/OrderFlow.Api/
COPY src/OrderFlow.Modules.Catalog/OrderFlow.Modules.Catalog.csproj src/OrderFlow.Modules.Catalog/packages.lock.json src/OrderFlow.Modules.Catalog/
COPY src/OrderFlow.Modules.Inventory/OrderFlow.Modules.Inventory.csproj src/OrderFlow.Modules.Inventory/packages.lock.json src/OrderFlow.Modules.Inventory/
RUN dotnet restore src/OrderFlow.Api/OrderFlow.Api.csproj --locked-mode --configfile NuGet.Config
COPY src/ src/
RUN dotnet publish src/OrderFlow.Api/OrderFlow.Api.csproj -c Release --no-restore -o /out -p:UseAppHost=false

# ASP.NET Core runtime 10.0.15, official Microsoft image.
FROM mcr.microsoft.com/dotnet/aspnet:10.0.15@sha256:8f53668f73aeeaa7a97b2306c11c982889bbb9e2f30f2054e791ebc42658aa1c
WORKDIR /app
COPY --from=build --chown=app:app /out/ ./
ENV ASPNETCORE_HTTP_PORTS=8080 ASPNETCORE_ENVIRONMENT=Development
USER app
EXPOSE 8080
HEALTHCHECK --interval=10s --timeout=5s --start-period=10s --retries=6 CMD ["dotnet", "OrderFlow.Api.dll", "--probe"]
ENTRYPOINT ["dotnet", "OrderFlow.Api.dll"]
