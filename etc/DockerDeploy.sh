#!/bin/bash

if [ -n "${DOCKER_IMAGE_TAG}" ]; then
  echo "DOCKER_IMAGE_TAG is set. Exiting..."
  exit 0
fi

mkdir ~/"${COMPOSE_PROJECT_NAME}"
cp -fr elk ~/"${COMPOSE_PROJECT_NAME}" \
  && cp -fr traefik ~/"${COMPOSE_PROJECT_NAME}"

touch ~/"${COMPOSE_PROJECT_NAME}"/traefik/acme.json \
  && chmod -R 600 ~/"${COMPOSE_PROJECT_NAME}"/traefik/acme.json

cd docker \
  && docker compose --profile app -f docker-compose.infrastructure.yml -f docker-compose.infrastructure.override.yml -f docker-compose.yml -f docker-compose.override.yml up -d

docker rmi $(docker images -f "dangling=true" -q) || true
