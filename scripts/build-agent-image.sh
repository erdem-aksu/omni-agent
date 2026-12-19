#!/usr/bin/env bash
set -euo pipefail

VERSION="${1:-1.0.0}"
IMAGE="${2:-omni-agent}"

command -v dotnet >/dev/null 2>&1 || { echo "dotnet SDK not found in PATH. Install it from https://dotnet.microsoft.com/download" >&2; exit 1; }
command -v docker >/dev/null 2>&1 || { echo "docker CLI not found in PATH. Install Docker Engine/Desktop." >&2; exit 1; }

REPO_ROOT="$(cd "$(dirname "$0")/.." && pwd)"
PUBLISH_DIR="$(mktemp -d)"
trap 'rm -rf "$PUBLISH_DIR"' EXIT

cd "$REPO_ROOT"
dotnet publish "src/OmniAgent.Agent/OmniAgent.Agent.csproj" -c Release -o "$PUBLISH_DIR"
docker build -f "etc/docker/agent/Dockerfile.runtime" -t "${IMAGE}:${VERSION}" "$PUBLISH_DIR"

echo ""
echo "Built agent image: ${IMAGE}:${VERSION}"
echo "Next: make sure the Docker node's Container image is '${IMAGE}' (or empty) and Settings -> Agent Latest version is '${VERSION}'."
