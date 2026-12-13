#!/usr/bin/env bash
# Runs the API against a throwaway LOCAL MySQL database (flatholmgulls_dev), never production.
#
#   backend/tools/run-local.sh
#
# It creates and migrates the database (DbUp), loads the demo data the first time, then starts
# the API on http://localhost:5297, which is where the iOS Debug build points.
# Needs a local MySQL 8 reachable as root without a password (brew install mysql), and .NET 10.
set -euo pipefail

backend="$(cd "$(dirname "$0")/.." && pwd)"
db="${LOCAL_DB_NAME:-flatholmgulls_dev}"
data="${LOCAL_DATA_DIR:-$HOME/.flatholmgulls-dev}"

export ConnectionStrings__FlatHolmGulls="Server=127.0.0.1;Port=3306;Database=$db;User Id=root;Password=;"
export PhotoStorage__RootPath="$data/photos"
export EmbedStorage__RootPath="$data/embeds"
export Jwt__SigningKey="${Jwt__SigningKey:-local-dev-only-signing-key-not-a-secret-0123456789}"
export ASPNETCORE_ENVIRONMENT=Development
mkdir -p "$PhotoStorage__RootPath" "$EmbedStorage__RootPath"

dotnet run --project "$backend/src/DbMigrator"

if [ "$(mysql -uroot -N -e "select count(*) from $db.birdbto")" = "0" ]; then
  mysql -uroot "$db" < "$backend/tools/SeedDemoData/seed.sql"
  echo "Demo data loaded into $db."
fi

exec dotnet run --project "$backend/src/Api" --launch-profile http
