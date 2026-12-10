#!/usr/bin/env bash
set -euo pipefail

if [[ $# -lt 1 || $# -gt 2 || ! $1 =~ ^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$ ]] ||
    [[ $# == 2 && ! $2 =~ ^[0-9]+$ ]]; then
    echo "Usage: bash deploy-from-github.sh OWNER/REPO [RUN_ID]" >&2
    exit 2
fi

repo=$1
run_id=${2:-}
latest_sha=
if [[ -z $run_id ]]; then
    latest_sha=$(gh api "repos/$repo/commits/main" --jq .sha)
    if [[ ! $latest_sha =~ ^[a-f0-9]{40}$ ]]; then
        echo "Could not resolve the current main commit." >&2
        exit 1
    fi
    run_id=$(gh run list --repo "$repo" --workflow package-linux.yml --branch main \
        --event workflow_dispatch --commit "$latest_sha" --status success --limit 1 \
        --json databaseId --jq '.[0].databaseId // empty')
    if [[ ! $run_id =~ ^[0-9]+$ ]]; then
        echo "No successful package build for main commit $latest_sha." >&2
        exit 1
    fi
fi
state=$(gh run view "$run_id" --repo "$repo" \
    --json workflowName,event,headBranch,conclusion,headSha \
    --jq '[.workflowName, .event, .headBranch, .conclusion, .headSha] | join("|")')
if [[ ! $state =~ ^Build\ Arex\ Linux\ package\|workflow_dispatch\|main\|success\|([a-f0-9]{40})$ ]]; then
    echo "Select a successful manual Arex package build from main." >&2
    exit 1
fi
commit_sha=${BASH_REMATCH[1]}
if [[ -n $latest_sha && $commit_sha != "$latest_sha" ]]; then
    echo "The selected package does not match main commit $latest_sha." >&2
    exit 1
fi
echo "Selected $repo commit $commit_sha (run $run_id)"

download=$(mktemp -d)
trap 'rm -rf -- "$download"' EXIT
gh run download "$run_id" --repo "$repo" --name arex-linux --dir "$download"
(
    cd "$download"
    checksum=$(grep -Ex '[0-9a-f]{64}  arex-linux\.tar\.gz' SHA256SUMS)
    printf '%s\n' "$checksum" | sha256sum --check --strict
)

if [[ -n $latest_sha && $(gh api "repos/$repo/commits/main" --jq .sha) != "$latest_sha" ]]; then
    echo "Main changed during download. Run the deployment again." >&2
    exit 1
fi

sudo bash "$(dirname -- "$0")/deploy.sh" "$download/arex-linux.tar.gz" "$commit_sha"
