#!/usr/bin/env bash
# Runs ON the server (piped in over SSH by the GitHub Actions workflow).
# Installs/updates the systemd units (User taken from the SSH_USER passed in),
# runs DbUp migrations, then swaps in the new API and restarts it.
set -euo pipefail

DEPLOY_USER="${1:-$(id -un)}"
APP_DIR=/opt/flatholmgulls
TARBALL=/tmp/flatholmgulls-release.tar.gz
STAGING="$(mktemp -d)"
trap 'rm -rf "$STAGING"' EXIT

if [ ! -f "$APP_DIR/api.env" ]; then
  echo "ERROR: $APP_DIR/api.env not found. Create it with the app secrets before deploying." >&2
  exit 1
fi

tar -xzf "$TARBALL" -C "$STAGING"

# Stage the new binaries (the systemd units point at these fixed paths).
rm -rf "$APP_DIR/migrator" "$APP_DIR/api.new"
mv "$STAGING/migrator" "$APP_DIR/migrator"
mv "$STAGING/api" "$APP_DIR/api.new"
chmod +x "$APP_DIR/migrator/DbMigrator" "$APP_DIR/api.new/Api"

# Install/refresh the systemd units, substituting the service user from SSH_USER.
install_unit() {
  sed "s|\${DEPLOY_USER}|$DEPLOY_USER|g" "$STAGING/systemd/$1" \
    | sudo tee "/etc/systemd/system/$1" >/dev/null
}
install_unit flatholmgulls-api.service
install_unit flatholmgulls-migrate.service
sudo systemctl daemon-reload
sudo systemctl enable flatholmgulls-api

# 1) Migrate first, while the old API is still serving. A failure aborts the
#    deploy here (set -e) without taking the running API down.
sudo systemctl start flatholmgulls-migrate

# 2) Swap in the new API and restart it.
sudo systemctl stop flatholmgulls-api
rm -rf "$APP_DIR/api"
mv "$APP_DIR/api.new" "$APP_DIR/api"
sudo systemctl start flatholmgulls-api

rm -f "$TARBALL"
echo "Deploy complete: $(date -u)"
