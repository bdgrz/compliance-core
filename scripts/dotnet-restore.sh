#!/usr/bin/env bash
set -euo pipefail

repo_root="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)"
caller_actor="${GITHUB_ACTOR-}"
caller_token="${GITHUB_TOKEN-}"

cd "$repo_root"
set -a
for env_file in .env .env.secrets; do
    if [[ -f "$env_file" ]]; then
        # These files are shell-compatible and are maintained by the repository user.
        # shellcheck disable=SC1090
        source "$env_file"
    fi
done
set +a

if [[ -n "$caller_actor" ]]; then
    GITHUB_ACTOR="$caller_actor"
fi
if [[ -n "$caller_token" ]]; then
    GITHUB_TOKEN="$caller_token"
fi

if [[ -z "${GITHUB_ACTOR:-}" || -z "${GITHUB_TOKEN:-}" ]] && command -v gh >/dev/null 2>&1; then
    if gh auth status --hostname github.com >/dev/null 2>&1; then
        if [[ -z "${GITHUB_ACTOR:-}" ]]; then
            GITHUB_ACTOR="$(gh api user --jq .login)"
        fi
        if [[ -z "${GITHUB_TOKEN:-}" ]]; then
            GITHUB_TOKEN="$(gh auth token)"
        fi
    fi
fi

if [[ -z "${GITHUB_ACTOR:-}" || -z "${GITHUB_TOKEN:-}" ]]; then
    printf '%s\n' 'GitHub Packages credentials are missing.' >&2
    printf '%s\n' 'Set GITHUB_ACTOR and GITHUB_TOKEN in .env and .env.secrets, or authenticate gh with read:packages.' >&2
    exit 1
fi

export GITHUB_ACTOR GITHUB_TOKEN
exec dotnet restore "$@" "$repo_root/Badger.slnx"
