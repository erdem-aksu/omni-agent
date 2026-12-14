#!/bin/bash

CURRENT_PATH=$(realpath "../")
BUILD_IMAGE_NAME="${DOCKER_IMAGE_PREFIX}/build-dotnet:latest"
NUGET_CACHE_DIR="${HOME}/.nuget-cache"

mkdir -p "${NUGET_CACHE_DIR}"

docker build \
  -t "${BUILD_IMAGE_NAME}" \
  -f "${CURRENT_PATH}/etc/docker/aspnet-build/Dockerfile" .

if [ -n "${DOCKER_IMAGE_TAG}" ]; then
  docker run -i --rm \
    -v "${CURRENT_PATH}":/src \
    -v "${NUGET_CACHE_DIR}":/root/.nuget/packages \
    "${BUILD_IMAGE_NAME}" bash -c "source \$HOME/.nvm/nvm.sh && cd /src/dotnet && bash publish.sh --only-agent && chown -R $(id -u):$(id -g) /src"
else
  docker run -i --rm \
    -v "${CURRENT_PATH}":/src \
    -v "${NUGET_CACHE_DIR}":/root/.nuget/packages \
    "${BUILD_IMAGE_NAME}" bash -c "source \$HOME/.nvm/nvm.sh && cd /src/dotnet && bash publish.sh && chown -R $(id -u):$(id -g) /src"
fi
