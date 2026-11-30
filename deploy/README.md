# Deploying the backend to a Linux server

The GitHub Actions workflow (`.github/workflows/deploy-backend.yml`) builds the API and the
DbUp migrator, ships them to the server over SSH, runs the database migrations, and restarts
the API — all on every push to `main` that touches `backend/**`.

The **frontend is deployed separately to Vercel** (see the last section).

## Architecture on the server

```
/opt/flatholmgulls/
├── api/          # published .NET API (self-contained, runs under systemd)
├── migrator/     # published DbMigrator (DbUp) — run as a one-shot before each start
├── photos/       # uploaded photos (PhotoStorage:RootPath)
└── api.env       # secrets, read by both the API and the migrator (NOT in git)
```

- `flatholmgulls-api.service` — long-running Kestrel API bound to `127.0.0.1:5090`.
- `flatholmgulls-migrate.service` — one-shot unit that runs DbUp using the same `api.env`.
- Caddy terminates TLS and forwards to `127.0.0.1:5090`.

The same Linux user is used for everything: the SSH deploy login, the owner of
`/opt/flatholmgulls`, and the `User=` the systemd services run as. You do **not** hardcode it —
the `.service` files use a `${DEPLOY_USER}` placeholder that the deploy fills in from the
`SSH_USER` GitHub secret, so the service always runs as whoever you deploy as.

## One-time server setup

Run these once on the server (as root / with sudo).

1. **Create the app directory** (owned by the deploy/service user `eneko`)

   ```bash
   sudo mkdir -p /opt/flatholmgulls/photos /opt/flatholmgulls/embeds
   sudo chown -R "$SSH_USER":"$SSH_USER" /opt/flatholmgulls   # your deploy user
   ```

2. **MySQL** — create the database and a user (localhost only)

   ```sql
   CREATE DATABASE flatholmgulls CHARACTER SET utf8mb4 COLLATE utf8mb4_general_ci;
   CREATE USER 'flatholm'@'localhost' IDENTIFIED BY 'a-strong-password';
   GRANT ALL PRIVILEGES ON flatholmgulls.* TO 'flatholm'@'localhost';
   FLUSH PRIVILEGES;
   ```

3. **Secrets** — create `/opt/flatholmgulls/api.env`

   Copy `deploy/api.env.example`, fill in the real values (including
   `Admin__UserName` / `Admin__Password` — the admin account is seeded on the
   first start if it doesn't exist yet; log in with that username). Both
   `PhotoStorage__RootPath` and `EmbedStorage__RootPath` must be absolute
   paths outside `/opt/flatholmgulls/api` (e.g. `/opt/flatholmgulls/photos`,
   `/opt/flatholmgulls/embeds`) — release.sh replaces that directory wholesale
   on every deploy, and the API now refuses to start if either path is
   missing or relative, rather than silently storing uploads somewhere that
   gets deleted on the next release. Then:

   ```bash
   sudo cp api.env.example /opt/flatholmgulls/api.env
   sudo chown "$SSH_USER":"$SSH_USER" /opt/flatholmgulls/api.env
   sudo chmod 600 /opt/flatholmgulls/api.env
   ```

4. **The deploy SSH user + sudoers**

   The workflow logs in as `SSH_USER` and **installs the systemd units itself** on every
   deploy (rendering `${DEPLOY_USER}` from `SSH_USER`), so you don't copy them by hand.
   That user must own `/opt/flatholmgulls` and have passwordless sudo for the specific
   commands the deploy runs.

   Make it own the app dir (replace `SSH_USER` with your actual user):

   ```bash
   sudo chown -R "$SSH_USER":"$SSH_USER" /opt/flatholmgulls
   ```

   Add a sudoers rule (`sudo visudo -f /etc/sudoers.d/flatholmgulls`):

   ```
   <SSH_USER> ALL=(root) NOPASSWD: \
     /usr/bin/tee /etc/systemd/system/flatholmgulls-api.service, \
     /usr/bin/tee /etc/systemd/system/flatholmgulls-migrate.service, \
     /usr/bin/systemctl daemon-reload, \
     /usr/bin/systemctl enable flatholmgulls-api, \
     /usr/bin/systemctl start flatholmgulls-api, \
     /usr/bin/systemctl stop flatholmgulls-api, \
     /usr/bin/systemctl start flatholmgulls-migrate
   ```

   The very first deploy installs the units, runs the migrations and starts the API — no
   manual `systemctl` needed.

   If the API fails to become healthy after a restart, `release.sh` also runs
   `systemctl status flatholmgulls-api` and `journalctl -u flatholmgulls-api` — deliberately
   *without* `sudo`, since a `sudo` call over the workflow's non-interactive SSH session has no
   tty to prompt on and would just hang. Both work for an unprivileged user as long as
   `SSH_USER` is in the `adm` and `systemd-journal` groups (already the case on most
   distributions' default user setup; if not: `sudo usermod -aG adm,systemd-journal
   "$SSH_USER"`).

5. **Reverse proxy (Caddy)**

   This server uses Caddy. Add a site to the `Caddyfile` (`/etc/caddy/Caddyfile`)
   pointing the API subdomain at the app:

   ```
   api.flatholmgulls.com {
       reverse_proxy 127.0.0.1:5090
   }
   ```

   Then `sudo systemctl reload caddy`. Caddy forwards `X-Forwarded-For`, which is what
   makes visitor IP tracking work.

   > `api.flatholmgulls.com` resolves straight to the server, and Caddy obtains and renews its
   > certificate itself — no certbot needed.
   >
   > A batch of sightings (`POST /sightings/batch`) can be a little over 100 MB. Caddy does not
   > limit request bodies by default, so do not add a `request_body max_size` below 105 MB. If a
   > proxy with its own limit is ever put in front (Cloudflare caps requests at 100 MB on its
   > Free and Pro plans), lower `Upload__MaxBatchSizeBytes` to fit under it, along with
   > `MAX_BATCH_BYTES` in the frontend.

## GitHub repository secrets

Add these under **Settings → Secrets and variables → Actions**:

| Secret     | Value                                             |
|------------|---------------------------------------------------|
| `SSH_HOST` | server hostname or IP                             |
| `SSH_USER` | the deploy user                                   |
| `SSH_KEY`  | private SSH key (the matching public key is in the server's `~/.ssh/authorized_keys`) |
| `SSH_PORT` | SSH port (optional; defaults to 22)               |

No app secrets (DB password, JWT key, API keys) live in GitHub — they stay in
`/opt/flatholmgulls/api.env` on the server.

## What each deploy does

1. Build & publish the API and DbMigrator (self-contained `linux-x64`), plus the unit templates.
2. `scp` the tarball to the server.
3. `release.sh` on the server:
   - installs/refreshes the systemd units, filling `${DEPLOY_USER}` from `SSH_USER`;
   - runs `flatholmgulls-migrate` (DbUp) **while the old API is still up** — a failed
     migration aborts the deploy without downtime;
   - stops the API, swaps in the new binaries, starts the API;
   - polls `GET /health` for up to 30s (accepting both a healthy 200 and a database-down 503 —
     either means the *process* started; only no response at all counts as failed). If it
     never responds, the previous build is restored from `api.old` and restarted, the failed
     one is kept as `api.failed` for inspection, and the deploy exits non-zero instead of
     reporting success. **A rollback restores the binary only** — a migration that already ran
     against the new schema is not undone.

## Frontend (Vercel)

Deploy the `frontend/` folder to Vercel:

- **Root directory:** `frontend`
- **Build command:** `pnpm build` · **Output:** `dist`
- **Environment variable:** `VITE_API_URL=https://api.flatholmgulls.com`
- **Domains:** `flatholmgulls.com` + `www.flatholmgulls.com`

The API subdomain `api.flatholmgulls.com` points (A record) at the server's public IP;
the apex + `www` point at Vercel. Keep the frontend origins in `Cors__AllowedOrigins__*`
(in `api.env`) in sync and restart the API after changing them.

### Health checks

- **Backend:** `GET https://api.flatholmgulls.com/health` (reports database status).
- **Frontend:** `GET https://flatholmgulls.com/health.json` returns `{"status":"healthy"}`.
  It is a static file (`frontend/public/health.json`) served with `Cache-Control: no-store`,
  so it only proves the Vercel deployment is live, not that the frontend can reach the API.
  Do not probe `/health` on the frontend: the SPA rewrite answers every unknown path with `200`.
