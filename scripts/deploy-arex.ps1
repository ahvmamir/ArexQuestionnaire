$ErrorActionPreference = 'Stop'
$repository = 'ahvmamir/ArexQuestionnaire'
$repoPath = Split-Path -Parent $PSScriptRoot
$sshKey = Join-Path $env:USERPROFILE '.ssh\id_ed25519'

function Invoke-Gh {
    & gh @args
    if ($LASTEXITCODE -ne 0) { throw "GitHub CLI failed (exit $LASTEXITCODE)." }
}

try {
    if (!(Test-Path -LiteralPath $sshKey -PathType Leaf)) { throw "SSH key not found: $sshKey" }
    $commit = Invoke-Gh api "repos/$repository/commits/main" --jq .sha
    if ($commit -cnotmatch '^[a-f0-9]{40}$') { throw 'Could not resolve GitHub main.' }

    $localChanges = git -C $repoPath status --porcelain
    if ($LASTEXITCODE -ne 0) { throw 'Could not inspect the local Arex repository.' }
    $localCommit = git -C $repoPath rev-parse HEAD
    if ($LASTEXITCODE -ne 0) { throw 'Could not read the local commit.' }
    if ($localChanges -or $localCommit -ne $commit) {
        throw 'Local checkout differs from GitHub main. Commit and push intended changes, or update your checkout, then try again.'
    }

    $run = Invoke-Gh run list --repo $repository --workflow package-linux.yml --branch main --event workflow_dispatch --commit $commit --status success --limit 1 --json databaseId --jq '.[0].databaseId // empty'
    $artifact = $null
    if ($run -match '^\d+$') {
        $artifact = Invoke-Gh api "repos/$repository/actions/runs/$run/artifacts" --jq '.artifacts[] | select(.name == "arex-linux" and (.expired | not)) | .id'
    }
    if (!$artifact) {
        Write-Host "Building $commit on GitHub..."
        $dispatch = Invoke-Gh workflow run package-linux.yml --repo $repository --ref main
        $dispatchText = $dispatch -join "`n"
        if ($dispatchText -notmatch '/actions/runs/(\d+)') {
            throw 'GitHub did not return the new run URL. Check Actions and retry after the build completes.'
        }
        $run = $Matches[1]
        Invoke-Gh run watch $run --repo $repository --exit-status
    }

    Write-Host "Deploying GitHub commit $commit from run $run..."
    $remote = ('set -e; repo="$HOME/ArexQuestionnaire"; if [ ! -d "$repo/.git" ]; then git clone https://github.com/{0}.git "$repo"; fi; cd "$repo"; git pull --ff-only origin main; test "$(git rev-parse HEAD)" = {1} || {{ echo "GitHub main changed or the host checkout differs. Retry with the updated checkout." >&2; exit 1; }}; bash ./scripts/deploy-from-github.sh {0} {2}; printf "\nActive version: "; cat /opt/arex/app/.git-commit; printf "Service: "; systemctl is-active arex.service' -f $repository, $commit, $run)
    # Send the command as one argument so Windows PowerShell preserves the remote shell quoting.
    $ssh = Get-Command ssh -CommandType Application
    $encoded = [Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($remote))
    $remoteEntry = 'bash -c "$(printf %s ' + $encoded + ' | base64 -d)"'
    & $ssh.Source -tt -i $sshKey -o IdentitiesOnly=yes 'ops@185.26.32.240' ($remoteEntry.Replace('"', '\"'))
    if ($LASTEXITCODE -ne 0) { throw "Deployment failed (SSH exit $LASTEXITCODE)." }
    exit 0
} catch {
    Write-Host $_.Exception.Message -ForegroundColor Red
    exit 1
}
