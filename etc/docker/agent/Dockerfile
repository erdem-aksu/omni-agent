FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build

WORKDIR /src

COPY . .
RUN dotnet publish src/OmniAgent.Agent/OmniAgent.Agent.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:11.0

WORKDIR /app
COPY --from=build /app/publish .

RUN mkdir -p Logs && chown $APP_UID Logs
USER $APP_UID

ENTRYPOINT ["dotnet", "OmniAgent.Agent.dll"]
