# Backup and restore

A self-hosted OmniAgent installation keeps its state in several places, so a database dump alone is not a complete backup. This page lists what to back up, gives the exact commands for the Docker Compose setup, explains how to restore and verify a restore, and ends with the mistakes that actually lose data.

## What to back up

| State | Where it lives | What happens if it is lost |
| --- | --- | --- |
| PostgreSQL database `OmniAgent` | `dbdata` volume of the `postgresql` service (or your own PostgreSQL server) | Users, agents, automations, runs, audit and application logs and the encrypted credentials are gone. This is the only copy of most of the data. |
| Blob storage | FileSystem: `blobdata` volume, mounted at `/app/blob-storage`. MinIO: the bucket on `miniodata` | Uploaded files, knowledge-base documents, skill files and attachments disappear. The database keeps their names and URLs, so the app then shows broken files. |
| Data protection keys | Redis key `OmniAgent-Protection-Keys` (in the `redisdata` volume), protected with `certificates/encryption-certificate.pfx` | Sign-in cookies, antiforgery tokens and pending 2FA or password-reset flows stop working. The app creates new keys on start and everyone signs in again. |
| Certificates and configuration | `certificates/encryption-certificate.pfx`, `certificates/signing-certificate.pfx`, `etc/docker/.env` (or the `appsettings.secrets.json` files of a source install) | OpenIddict tokens become invalid, the protection keys cannot be decrypted, and `StringEncryption:DefaultPassPhrase` is gone. Encrypted values in a database dump are then unreadable. |
| Qdrant (optional) | `qdrantdata` volume, only in the full profile | Knowledge-base vectors are gone. They can be rebuilt by indexing the documents again, but that costs embedding calls. |
| Optional | Traefik `acme.json`, Elasticsearch logs, the workers' `appsettings.secrets.json` and node token files | TLS certificates are re-issued, logs are lost, workers need new tokens. |

Redis also holds cache entries, distributed locks and SignalR state; losing those is harmless. Only the data protection keys matter.

Take backups in a short maintenance window when you can: `pg_dump` is consistent on its own, but blob files are not part of its snapshot, so a dump and a blob copy taken minutes apart can disagree.

## Backing up the Docker deployment

Run this from the repository root and adjust the compose arguments to the deployment you run. The database service is called `postgresql` in every compose file, so only the `-f` arguments change (the full setup uses `etc/docker/docker-compose.infrastructure.yml` with its override and the app files).

```bash
COMPOSE="docker compose --env-file etc/docker/.env -f etc/docker/docker-compose.single-server.yml"
BACKUP_DIR=/srv/backups/omniagent
mkdir -p "$BACKUP_DIR"
STAMP=$(date +%Y%m%d-%H%M%S)
```

### PostgreSQL

```bash
$COMPOSE exec -T postgresql \
  pg_dump -U postgres -d OmniAgent --format=custom --no-owner \
  > "$BACKUP_DIR/OmniAgent-$STAMP.dump"
```

The dump runs inside the postgres container, so `pg_dump` matches the server version and no password appears on the command line. On Windows, PowerShell's `>` redirect can corrupt binary output; use `scripts/backup.ps1` there (see below).

A source install with a PostgreSQL client on the same machine:

```bash
PGPASSWORD='<password>' pg_dump -h localhost -p 5432 -U <user> -d OmniAgent \
  --format=custom --no-owner -f "backups/OmniAgent-$(date +%Y%m%d-%H%M%S).dump"
```

### Blob storage

Stop the app containers first so files and database belong together:

```bash
$COMPOSE stop web internal-api
docker run --rm \
  -v omniagent_blobdata:/data:ro \
  -v "$BACKUP_DIR":/backup \
  alpine tar czf /backup/blobdata-$STAMP.tgz -C /data .
$COMPOSE start web internal-api
```

Volume names are `<COMPOSE_PROJECT_NAME>_<volume>`; the project is `omniagent` in the examples, so check `docker volume ls` if you changed it. The full deployment stores blobs in MinIO instead: stop `minio` and repeat with `omniagent_miniodata`, or use `mc mirror` for a live copy to another S3 target.

Qdrant (full profile only):

```bash
docker run --rm -v omniagent_qdrantdata:/data:ro -v "$BACKUP_DIR":/backup \
  alpine tar czf /backup/qdrantdata-$STAMP.tgz -C /data .
```

Stop the `qdrant` container first (or use its snapshot API) so the files are consistent.

### Redis (data protection keys)

```bash
$COMPOSE stop redis
docker run --rm -v omniagent_redisdata:/data:ro -v "$BACKUP_DIR":/backup \
  alpine tar czf /backup/redisdata-$STAMP.tgz -C /data .
$COMPOSE start redis
```

The infrastructure compose file gives Redis no volume, so in the full deployment these keys disappear whenever the container is recreated. Add a `redisdata` volume if you want sessions to survive that.

### Certificates and secrets

```bash
tar czf "$BACKUP_DIR/config-$STAMP.tgz" etc/docker/.env certificates
# The archive contains every secret; encrypt it before it leaves the host:
age -p -o "$BACKUP_DIR/config-$STAMP.tgz.age" "$BACKUP_DIR/config-$STAMP.tgz"
rm "$BACKUP_DIR/config-$STAMP.tgz"
```

Use whatever encryption you trust (age, gpg, the NAS's own encrypted folder). For a source install, add the three `appsettings.secrets.json` files (Blazor, internal API, agent) instead of `etc/docker/.env`.

### The included script

[`scripts/backup.ps1`](../scripts/backup.ps1) automates the database part with custom format, timestamped names, retention and exit codes:

```powershell
$env:OMNIAGENT_BACKUP_CONNECTION = "Host=localhost;Port=5432;Database=OmniAgent;User ID=postgres;Password=<password>"
./scripts/backup.ps1 -BackupDirectory D:\backups\omniagent -RetentionCount 14
```

When no PostgreSQL client is installed on the host (a NAS that only runs Docker), let the script run `pg_dump` in the container. The connection string then only supplies the database and user, and defaults to `Database=OmniAgent;User ID=postgres`, which matches the compose setup:

```powershell
./scripts/backup.ps1 -DockerContainer <postgres-container> -RetentionCount 14
```

Find the container with `docker ps --filter name=postgresql`. The script does not copy blobs, Redis or certificates; use the commands above or your volume backup tool for those.

## Restoring

Restore with the app stopped. First keep the current (broken) state as a dump: it is cheap and often the only way back.

### 1. Stop the app

```bash
$COMPOSE stop web internal-api
# In the full deployment the web service is called cms.
# Also stop agent workers: they write runs, logs and approvals while you restore.
```

### 2. Restore the database

```bash
# Safety copy of the current database before dropping it
$COMPOSE exec -T postgresql \
  pg_dump -U postgres -d OmniAgent --format=custom --no-owner \
  > "$BACKUP_DIR/before-restore-$STAMP.dump"

$COMPOSE exec -T postgresql psql -U postgres -d postgres -c 'DROP DATABASE IF EXISTS "OmniAgent" WITH (FORCE);'
$COMPOSE exec -T postgresql psql -U postgres -d postgres -c 'CREATE DATABASE "OmniAgent" OWNER postgres;'
$COMPOSE exec -T postgresql pg_restore -U postgres -d OmniAgent --no-owner --exit-on-error \
  < "$BACKUP_DIR/OmniAgent-$STAMP.dump"
```

The app applies missing migrations on start, so a dump from an older version is upgraded when the current version starts. The reverse (a dump from a newer version) does not work.

### 3. Restore blob storage

```bash
docker run --rm -v omniagent_blobdata:/data -v "$BACKUP_DIR":/backup \
  alpine sh -c 'rm -rf /data/* && tar xzf /backup/blobdata-<stamp>.tgz -C /data'
```

For MinIO, stop `minio`, do the same with `miniodata`, then start it again. Afterwards check ownership, because the app containers run as non-root:

```bash
docker run --rm -v omniagent_blobdata:/data alpine ls -ln /data | head
```

If everything belongs to root, the app can read but not overwrite the files; fix the owner to the user the containers run as.

### 4. Restore Redis (optional)

Only needed to bring the old protection keys back:

```bash
$COMPOSE stop redis
docker run --rm -v omniagent_redisdata:/data -v "$BACKUP_DIR":/backup \
  alpine sh -c 'rm -rf /data/* && tar xzf /backup/redisdata-<stamp>.tgz -C /data'
$COMPOSE start redis
```

If in doubt, skip this: the app regenerates keys and users sign in again.

### 5. Restore certificates and configuration

```bash
age -d -o config.tgz "$BACKUP_DIR/config-<stamp>.tgz.age"
tar xzf config.tgz
rm config.tgz
```

Use the `.env` and certificates from around the time of the dump. If the encryption passphrase changed after it was taken, the encrypted values in the dump cannot be read; keep the old passphrase.

### 6. Start and check

```bash
$COMPOSE up -d
$COMPOSE logs -f web
curl -fsS http://localhost:8080/health
```

Then sign in, open an agent, download an attachment and look at a run history page.

## Verifying a restore

Never verify on the production database. Restore the dump into a scratch database:

```bash
$COMPOSE exec -T postgresql psql -U postgres -d postgres -c 'CREATE DATABASE "OmniAgent_verify";'
$COMPOSE exec -T postgresql pg_restore -U postgres -d OmniAgent_verify --no-owner --exit-on-error \
  < "$BACKUP_DIR/OmniAgent-$STAMP.dump"
```

Compare a few numbers with production and check the schema version:

```bash
$COMPOSE exec -T postgresql psql -U postgres -d OmniAgent_verify -c 'SELECT COUNT(*) AS users FROM "AbpUsers";'
$COMPOSE exec -T postgresql psql -U postgres -d OmniAgent_verify -c 'SELECT COUNT(*) AS agents FROM "Agents";'
$COMPOSE exec -T postgresql psql -U postgres -d OmniAgent_verify -c 'SELECT COUNT(*) AS runs FROM "AutomationRuns";'
$COMPOSE exec -T postgresql psql -U postgres -d OmniAgent_verify -c 'SELECT "MigrationId" FROM "__EFMigrationsHistory" ORDER BY "MigrationId" DESC LIMIT 1;'
```

The last migration should be the newest one in `src/OmniAgent.EntityFrameworkCore/Migrations` of the release that wrote the dump (older is fine if you plan to upgrade on start).

Finally, run the app against the copy: start a throwaway web container with `ConnectionStrings__Default` pointing at `OmniAgent_verify`, a different host port and the restored blob folder, then open `/health` and sign in with a known account. Do not connect workers to it; they would execute the restored automations against real systems.

A quick integrity check without a database:

```bash
$COMPOSE exec -T postgresql pg_restore --list < "$BACKUP_DIR/OmniAgent-$STAMP.dump" | head
```

## Retention

- Keep at least 14 daily, 8 weekly and 12 monthly dumps, plus one before every upgrade. Application logs and run history live in the same database, so dumps grow; prune with `-RetentionCount` and your volume tool.
- Keep the `.env`, certificates and passphrase for as long as the oldest dump you might restore from.
- Store one copy off the machine (3-2-1) and encrypt it: the dump contains every user, chat message and encrypted credential.
- Test a restore monthly, and monitor the job's exit code and the age of the newest file, not just the job's existence.
- Blobs change more often than the schema; back them up at least as often as the database, or the restore will end up with dangling files.
- `docker compose down -v` deletes the volumes. Never run it on a host whose backups you have not verified.

## What can go wrong

- **A database without its blobs.** The restore succeeds, but uploads and knowledge-base documents are missing. Back both up at the same time.
- **A dump without the passphrase or certificates.** The database restores, but API keys, plugin tokens and MCP headers stay encrypted garbage, and clients cannot sign in.
- **Redis from another point in time.** Old protection keys with a new database (or the reverse) log everyone out or fail to decrypt. Skipping Redis is usually safer than mixing.
- **pg_dump / pg_restore version mismatch.** A dump from a newer PostgreSQL cannot be restored into an older server, and a newer `pg_dump` may emit options an older `pg_restore` does not understand. Run both inside the postgres container, or install the matching client.
- **Restoring while the app runs.** Open connections, locks and workers write into the database while it is being replaced. Stop the web app, the internal API and the workers.
- **Wrong volume name.** `<project>_blobdata` differs when `COMPOSE_PROJECT_NAME` changed; check `docker volume ls`.
- **Restored files owned by root.** The non-root app can read them but not overwrite them.
- **Copying `dbdata` while PostgreSQL runs.** The files are inconsistent. Use `pg_dump`, or stop the container for a raw copy.
- **Special characters in `.env` passwords.** `;`, `$` and quotes break connection strings; the setup docs already say to use letters and digits.
- **Silent backup failures.** A cron job that never ran, a full disk or a zero-byte dump looks like a backup until the day it is needed.
