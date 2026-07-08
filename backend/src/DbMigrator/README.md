# DbMigrator

A small [DbUp](https://dbup.readthedocs.io/) console app that rebuilds the Flat Holm Gulls
MySQL schema to its current state.

## What it does

- Runs the SQL scripts in `Scripts/` (embedded in the assembly) in file-name order.
- Every script uses `CREATE TABLE IF NOT EXISTS`, so **if a table already exists it does nothing** —
  running it against the existing database is safe and idempotent.
- DbUp also records applied scripts in a `schemaversions` table, so each script only runs once.
- `EnsureDatabase` creates the target database if it does not exist yet.

## Tables created

Domain: `birdbto`, `spotlog`, `photo`, `auditlogs`.
ASP.NET Core Identity: `aspnetroles`, `aspnetusers`, `aspnetuserroles`, `aspnetuserclaims`,
`aspnetuserlogins`, `aspnetusertokens`, `aspnetroleclaims`.

## Usage

The connection string is read from the `ConnectionStrings__FlatHolmGulls` environment variable
(the same one the API uses), or passed as the first argument:

```bash
# from backend/
dotnet run --project src/DbMigrator
# or
dotnet run --project src/DbMigrator -- "Server=localhost;Port=3306;Database=flatholmgulls;User Id=root;Password=...;"
```

Exit code is `0` on success, `-1` on failure.

## Adding a new change

Add a new `NNNN_description.sql` file to `Scripts/` (keep the zero-padded numeric prefix so the
order is deterministic). Prefer idempotent statements (`CREATE TABLE IF NOT EXISTS`,
`ALTER TABLE ... ADD COLUMN IF NOT EXISTS`, etc.).
