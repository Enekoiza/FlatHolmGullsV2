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

# 2) Swap in the new API and restart it. Move the old build aside instead of deleting it
#    first, so a failed `mv` (e.g. disk full) leaves the previous binary in place rather than
#    the service directory empty with nothing to start.
sudo systemctl stop flatholmgulls-api
HAD_PREVIOUS_BUILD=0
if [ -d "$APP_DIR/api" ]; then
  HAD_PREVIOUS_BUILD=1
  rm -rf "$APP_DIR/api.old"
  mv "$APP_DIR/api" "$APP_DIR/api.old"
fi
mv "$APP_DIR/api.new" "$APP_DIR/api"
# Type=simple in flatholmgulls-api.service means `systemctl start` only confirms the process
# forked, not that it stayed up — a startup-time failure (e.g. a missing/invalid config value
# the app now validates eagerly, such as *Storage:RootPath) would otherwise report success here,
# then get compounded below by deleting the one build known to actually work.
sudo systemctl start flatholmgulls-api

HEALTH_URL="http://127.0.0.1:5090/health"
DEPLOY_HEALTHY=0
for _ in $(seq 1 30); do
  if curl -fsS -o /dev/null "$HEALTH_URL"; then
    DEPLOY_HEALTHY=1
    break
  fi
  sleep 1
done

if [ "$DEPLOY_HEALTHY" -ne 1 ]; then
  echo "ERROR: flatholmgulls-api did not become healthy within 30s of restart." >&2
  sudo systemctl status flatholmgulls-api --no-pager >&2 || true
  sudo journalctl -u flatholmgulls-api -n 50 --no-pager >&2 || true

  if [ "$HAD_PREVIOUS_BUILD" -eq 1 ]; then
    echo "Rolling back to the previous build." >&2
    sudo systemctl stop flatholmgulls-api
    rm -rf "$APP_DIR/api"
    mv "$APP_DIR/api.old" "$APP_DIR/api"
    sudo systemctl start flatholmgulls-api
  else
    echo "No previous build to roll back to (this was the first deploy)." >&2
  fi

  rm -f "$TARBALL"
  exit 1
fi

rm -rf "$APP_DIR/api.old"
rm -f "$TARBALL"
echo "Deploy complete: $(date -u)"
