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

# Required by the post-restart health check below. Checked up front, before anything is
# touched, rather than letting a missing curl surface 30 failed poll attempts later and read
# exactly like a genuinely unhealthy API — which would roll back a perfectly good build.
if ! command -v curl >/dev/null 2>&1; then
  echo "ERROR: curl is required (used to poll /health after restart) but is not installed." >&2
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

# Must match ASPNETCORE_URLS in flatholmgulls-api.service (the systemd unit template this
# script installs above) — nothing enforces the two stay in sync.
HEALTH_URL="http://127.0.0.1:5090/health"
# 30 x 1s comfortably clears a cold start and sits within Health's own default rate limit
# (30 requests/60s per IP, see RateLimiting.cs) — raising this needs raising that too, or the
# tail of the polling loop starts getting 429s indistinguishable from "still unhealthy".
DEPLOY_HEALTHY=0
for _ in $(seq 1 30); do
  # No -f: a 503 (HealthEndpoints.cs reports this when the database is down, deliberately
  # still binding and answering — see Program.cs) means the *process* came up fine, which is
  # everything this gate is checking for. Only "no HTTP response at all" (curl itself fails,
  # $code comes back "000") counts as not-yet-healthy. No -S either: a normal few-second cold
  # start would otherwise print several spurious "curl: (7) Failed to connect" lines on the way
  # up. --connect-timeout/--max-time bound each individual poll — GET /health hits the database
  # with EnableRetryOnFailure, so during a real outage a single unbounded poll could otherwise
  # block for minutes, defeating the whole point of a 30s-bounded loop.
  code="$(curl -s -o /dev/null -w '%{http_code}' --connect-timeout 2 --max-time 5 "$HEALTH_URL" 2>/dev/null || true)"
  case "$code" in
    # 429 (Health's own rate limit — 30 requests/60s per IP, exactly what a full 30-attempt
    # loop can hit) still proves the process is up and serving, same as 200/503.
    200|429|503)
      DEPLOY_HEALTHY=1
      break
      ;;
  esac
  sleep 1
done

if [ "$DEPLOY_HEALTHY" -ne 1 ]; then
  echo "ERROR: flatholmgulls-api did not respond on $HEALTH_URL within 30s of restart." >&2
  # No sudo: the deploy user isn't granted these in the sudoers rule (see deploy/README.md),
  # so over the non-interactive SSH session GitHub Actions uses, a sudo'd call here would just
  # hang for a tty and fail silently — right when the diagnostics matter most. Both work
  # unprivileged for a user in the adm/systemd-journal groups, which the setup steps require.
  systemctl status flatholmgulls-api --no-pager >&2 || true
  journalctl -u flatholmgulls-api -n 50 --no-pager >&2 || true

  if [ "$HAD_PREVIOUS_BUILD" -eq 1 ]; then
    echo "Rolling back to the previous build." >&2
    sudo systemctl stop flatholmgulls-api
    # Kept (not deleted) as api.failed for a post-mortem, rather than rm -rf'd — this is the
    # one build that's actually known to be broken, so it's the one worth being able to look at.
    rm -rf "$APP_DIR/api.failed"
    mv "$APP_DIR/api" "$APP_DIR/api.failed"
    mv "$APP_DIR/api.old" "$APP_DIR/api"
    sudo systemctl start flatholmgulls-api
    # The rolled-back binary now runs against whatever schema flatholmgulls-migrate already
    # applied above, while the old API was still serving — fine for additive migrations, not
    # for anything else. A rollback here undoes the binary, never the migration.
    echo "Rolled back. Note: any DB migration from this deploy was NOT reverted." >&2
  else
    echo "No previous build to roll back to (this was the first deploy)." >&2
  fi

  rm -f "$TARBALL"
  exit 1
fi

rm -rf "$APP_DIR/api.old"
rm -f "$TARBALL"
echo "Deploy complete: $(date -u)"
