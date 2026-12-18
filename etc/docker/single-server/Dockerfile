# Multi-stage build for the single-server compose setup
# (etc/docker/docker-compose.single-server.yml). Unlike etc/docker/aspnet/Dockerfile,
# which copies a pre-built publish/ folder from the host, this image builds
# everything itself, so a fresh clone on a NAS or server only needs Docker.
# Build context is the repository root; pass the project to publish with
# --build-arg project=OmniAgent.Blazor (or OmniAgent.HttpApi.Internal.Host).

FROM node:24-bookworm AS ui

ARG project

WORKDIR /src/src/OmniAgent.Blazor
COPY src/OmniAgent.Blazor/ ./
RUN if [ "$project" = "OmniAgent.Blazor" ]; then yarn build; else mkdir -p wwwroot/libs; fi

FROM mcr.microsoft.com/dotnet/sdk:11.0-resolute AS build

ARG project

WORKDIR /src
COPY global.json NuGet.Config Directory.Build.props Directory.Packages.props common.props ./
COPY src/ ./src/
COPY --from=ui /src/src/OmniAgent.Blazor/wwwroot/ ./src/OmniAgent.Blazor/wwwroot/
# Local secrets must never be baked into the image; they are supplied at
# runtime through environment variables (see the compose file).
RUN find src -name "appsettings.secrets.json" -delete \
    && dotnet publish "src/$project/$project.csproj" -c Release -o /app/publish -p:DebugType=None -p:DebugSymbols=false --nologo -v q

FROM mcr.microsoft.com/dotnet/aspnet:11.0-resolute AS runtime

ARG project

ENV DEBIAN_FRONTEND=noninteractive \
    TERM=xterm \
    ASPNETCORE_URLS=http://*:80 \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_ENVIRONMENT=Production \
    DOTNET_RUNNING_IN_CONTAINER=true \
    DOTNET_APP=$project \
    LANG=en_US.UTF-8 \
    LANGUAGE=en_US:en \
    LC_ALL=en_US.UTF-8

RUN apt-get update \
    && apt-get install -y --no-install-recommends \
        curl \
        libc6-dev \
        libgdiplus \
        locales \
    && echo "en_US.UTF-8 UTF-8" > /etc/locale.gen \
    && echo 'LANG="en_US.UTF-8"' > /etc/default/locale \
    && locale-gen \
    && update-locale LANG=en_US.UTF-8 \
    && rm -rf /var/lib/apt/lists/* /tmp/* /var/tmp/*

COPY etc/docker/aspnet/entrypoint.sh/ /opt/docker/
RUN chmod +x /opt/docker/entrypoint.sh

WORKDIR /app

COPY --from=build /app/publish .
RUN mkdir -p Logs blob-storage certificates && chown $APP_UID Logs blob-storage certificates
USER $APP_UID

EXPOSE 80

ENTRYPOINT ["bash", "/opt/docker/entrypoint.sh"]
