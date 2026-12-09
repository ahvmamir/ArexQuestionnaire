#!/usr/bin/env bash
set -euo pipefail

if [[ $# != 1 || ! -f $1 || $EUID != 0 ]]; then
    echo "Usage: sudo bash deploy.sh arex-linux.tar.gz" >&2
    exit 2
fi

dotnet --list-runtimes | grep -E '^Microsoft.AspNetCore.App 10\.' >/dev/null
test -s /etc/arex/arex.env
id arex >/dev/null
systemctl cat arex.service >/dev/null

exec 9>/run/lock/arex-deploy.lock
flock -n 9
install -d -m 0755 /opt/arex /opt/arex/releases
release=$(mktemp -d /opt/arex/releases/release-XXXXXXXX)
chmod 0755 "$release"
tar -xzf "$1" --no-same-owner --no-same-permissions -C "$release"
test -f "$release/ArexQuestionnaire.dll"

systemctl stop arex
if [[ -d /var/lib/arex ]]; then
    install -d -m 0700 /var/backups/arex
    backup=$(mktemp /var/backups/arex/predeploy-XXXXXXXX.tar.gz)
    if ! tar -czf "$backup" -C /var/lib arex; then
        systemctl start arex
        exit 1
    fi
    echo "Backup: $backup"
fi

ln -sfn "$release" /opt/arex/app.next
mv -Tf /opt/arex/app.next /opt/arex/app
systemctl start arex
for attempt in {1..20}; do
    if curl --fail --silent --max-time 2 http://127.0.0.1:5086/login >/dev/null; then
        echo "Arex is ready: $release"
        exit 0
    fi
    sleep 1
done
echo "Arex failed its login-page check. Inspect journalctl -u arex and the pre-deploy backup." >&2
exit 1
