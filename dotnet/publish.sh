#!/bin/bash

set -e

while [[ "$#" -gt 0 ]]
  do
    case $1 in
      -e|--environmentName) ENVIRONMENT_NAME="$2"; shift;;
      --only-agent) ONLY_AGENT=true;;
    esac
    shift
done

BASE_PATH=$(realpath "../")
SLN_PATH="${BASE_PATH}/OmniAgent.slnx"
NUGET_FILE="${BASE_PATH}/NuGet.Config"
PUBLISH_PATH="${BASE_PATH}/publish"
PROJECTS=(
    "src/OmniAgent.Blazor/OmniAgent.Blazor.csproj"
    "src/OmniAgent.HttpApi.Internal.Host/OmniAgent.HttpApi.Internal.Host.csproj"
    "src/OmniAgent.Agent/OmniAgent.Agent.csproj"
)

if [ -n "${ONLY_AGENT}" ]; then
  PROJECTS=(
    "src/OmniAgent.Agent/OmniAgent.Agent.csproj"
  )
fi

ENVIRONMENT_NAME="${ASPNETCORE_ENVIRONMENT}"

slnContent=$(cat "$SLN_PATH")

dotnet restore "${SLN_PATH}" --configfile "${NUGET_FILE}" -nowarn:msb3202,nu1503

for f in "${PROJECTS[@]}"; do
  PROJECT_PATH="${BASE_PATH}/${f}"
  IFS='/' read -r -a project_paths <<<"$PROJECT_PATH"

#  PROJECT_DIR=$(dirname "$PROJECT_PATH")
#  PACKAGE_JSON="${PROJECT_DIR}/package.json"

#  if [ -f "${PACKAGE_JSON}" ]; then
#    if grep -q "\"build\"" "${PACKAGE_JSON}"; then
#      yarn --cwd "${PROJECT_DIR}" run build
#    fi
#  fi

  PROJECT_FILENAME="${project_paths[-1]}"
  PROJECT_NAME="${PROJECT_FILENAME/.csproj/}"

  if [[ $slnContent == *"$PROJECT_FILENAME"* ]]; then
    dotnet publish "$PROJECT_PATH" --no-restore -nowarn:msb3202,nu1503 -c Release -o "${PUBLISH_PATH}/${PROJECT_NAME}" -p:DebugType=None -p:DebugSymbols=false -p:EnvironmentName="${ENVIRONMENT_NAME}"
  fi
done
