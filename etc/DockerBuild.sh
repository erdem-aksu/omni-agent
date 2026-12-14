#!/bin/bash

cd docker || exit

if [ -z "${DOCKER_IMAGE_TAG}" ]; then
  docker compose --profile app -f docker-compose.yml -f docker-compose.infrastructure.yml build --build-arg CACHEBUST="$(date +%s)"
fi

docker compose --profile agent -f docker-compose.yml build --build-arg CACHEBUST="$(date +%s)"
