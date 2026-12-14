FROM mcr.microsoft.com/dotnet/aspnet:11.0-resolute AS runtime

ARG project

ENV DEBIAN_FRONTEND=noninteractive \
    TERM=xterm \
    ASPNETCORE_ENVIRONMENT=Production \
    DOTNET_ENVIRONMENT=Production \
    DOTNET_RUNNING_IN_CONTAINER=true \
    LANG=en_US.UTF-8 \
    LANGUAGE=en_US:en \
    LC_ALL=en_US.UTF-8

# Single RUN command to minimize layers and leverage cache
RUN apt-get update \
    && apt-get install -y --no-install-recommends \
        libc6-dev \
        libgdiplus \
        locales \
    && echo "en_US.UTF-8 UTF-8" > /etc/locale.gen \
    && echo 'LANG="en_US.UTF-8"' > /etc/default/locale \
    && locale-gen \
    && update-locale LANG=en_US.UTF-8 \
    && rm -rf /var/lib/apt/lists/* /tmp/* /var/tmp/*

COPY etc/docker/console/entrypoint.sh/ /opt/docker/
RUN chmod +x /opt/docker/entrypoint.sh

WORKDIR /app

ARG CACHEBUST=1
COPY "publish/$project/" .

RUN mkdir -p Logs && chown $APP_UID Logs
USER $APP_UID

ENTRYPOINT ["bash", "/opt/docker/entrypoint.sh"]

