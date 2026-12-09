#!/usr/bin/env bash
set -euo pipefail

if [[ $# != 2 || ! $1 =~ ^[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+$ || ! $2 =~ ^[0-9]+$ ]]; then
    echo "Usage: bash deploy-from-github.sh OWNER/REPO RUN_ID" >&2
    exit 2
fi

repo=$1
run_id=$2
state=$(gh run view "$run_id" --repo "$repo" \
    --json workflowName,event,headBranch,conclusion,headSha \
    --jq '[.workflowName, .event, .headBranch, .conclusion, .headSha] | join("|")')
if [[ ! $state =~ ^Build\ Arex\ Linux\ package\|workflow_dispatch\|main\|success\|([a-f0-9]{40})$ ]]; then
    echo "Select a successful manual Arex package build from main." >&2
    exit 1
fi
echo "Deploying $repo commit ${BASH_REMATCH[1]} (run $run_id)"

download=$(mktemp -d)
trap 'rm -rf -- "$download"' EXIT
gh run download "$run_id" --repo "$repo" --name arex-linux --dir "$download"
(
    cd "$download"
    checksum=$(grep -Ex '[0-9a-f]{64}  arex-linux\.tar\.gz' SHA256SUMS)
    printf '%s\n' "$checksum" | sha256sum --check --strict
)

sudo bash "$(dirname -- "$0")/deploy.sh" "$download/arex-linux.tar.gz"
