#!/usr/bin/env bash
# 将 SDK、缓存、首次运行状态限制在当前仓库，不更改系统 SDK。
set -euo pipefail
cd "$(dirname "$0")/../.."
cache="$(git rev-parse --absolute-git-dir)/phase0"
export DOTNET_ROOT="$cache/dotnet" DOTNET_CLI_HOME="$cache/home"
export NUGET_PACKAGES="$cache/packages" NUGET_HTTP_CACHE_PATH="$cache/http"
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
export PATH="$DOTNET_ROOT:$PATH"
exec "$DOTNET_ROOT/dotnet" "$@"
