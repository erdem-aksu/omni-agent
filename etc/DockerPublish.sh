#!/bin/bash

cd docker || exit

if [ -z "${DOCKER_IMAGE_TAG}" ]; then
  docker compose --profile app -f docker-compose.yml push
fi

docker compose --profile agent -f docker-compose.yml push