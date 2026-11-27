FROM mcr.microsoft.com/dotnet/sdk:10.0.404 AS build
WORKDIR /source
COPY global.json Directory.Build.props Directory.Packages.props ./
COPY server/ server/
RUN dotnet restore server/FieldEventManagement.Agent/FieldEventManagement.Agent.csproj --locked-mode
COPY .editorconfig ./
RUN dotnet publish server/FieldEventManagement.Agent/FieldEventManagement.Agent.csproj -c Release --no-restore -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0.15
WORKDIR /app
COPY --from=build /app .
RUN mkdir -p /app/data && chown "$APP_UID:$APP_UID" /app/data
USER $APP_UID
EXPOSE 5002
ENTRYPOINT ["dotnet", "FieldEventManagement.Agent.dll"]
