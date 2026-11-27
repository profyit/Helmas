FROM mcr.microsoft.com/dotnet/sdk:10.0.404 AS build
WORKDIR /source
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY server/ server/
RUN dotnet restore server/FieldEventManagement.Backend/FieldEventManagement.Backend.csproj --locked-mode
COPY .editorconfig ./
RUN dotnet publish server/FieldEventManagement.Backend/FieldEventManagement.Backend.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0.15
WORKDIR /app
COPY --from=build /app .
RUN mkdir -p /home/app/.aspnet/DataProtection-Keys /home/app/.dotnet/corefx/cryptography/x509stores/my && chown "$APP_UID:$APP_UID" /home/app/.aspnet/DataProtection-Keys /home/app/.dotnet/corefx/cryptography/x509stores/my
USER $APP_UID
EXPOSE 5001
ENTRYPOINT ["dotnet", "FieldEventManagement.Backend.dll"]
