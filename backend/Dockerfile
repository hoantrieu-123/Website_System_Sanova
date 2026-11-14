# SANOVA API — image build đa tầng, tag .NET được pin chính xác.
FROM mcr.microsoft.com/dotnet/sdk:10.0.404 AS build
WORKDIR /src
COPY nuget.config global.json Directory.Build.props ./
COPY src/Sanova.Core/Sanova.Core.csproj src/Sanova.Core/
COPY src/Sanova.Api/Sanova.Api.csproj src/Sanova.Api/
RUN dotnet restore src/Sanova.Api/Sanova.Api.csproj
COPY src/ src/
RUN dotnet publish src/Sanova.Api/Sanova.Api.csproj -c Release -o /app --no-restore

FROM mcr.microsoft.com/dotnet/aspnet:10.0.15 AS runtime
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_URLS=http://+:8080 \
    DOTNET_CLI_TELEMETRY_OPTOUT=1
USER $APP_UID
EXPOSE 8080
# Không truyền tham số = chạy API. Tham số = lệnh quản trị (migrate, seed-demo, import-excel, ...).
ENTRYPOINT ["dotnet", "Sanova.Api.dll"]
