#!/usr/bin/env bash
# Run the load test (M11) against the real API, in-process, with a
# file-based SQLite database. Run from the repo root:
#   ./load-test/run.sh [--workers 10] [--enrolments 50] [--payments 20] [--reads 200]
# Or against an already-running API (real stack: PostgreSQL + Redis),
# e.g. the docker-compose stack or a locally started API on :8080:
#   ./load-test/run.sh --base-url http://localhost:8080 --results load-test/results-real-stack.json
set -euo pipefail
cd "$(dirname "$0")/.."
export PATH="$HOME/.dotnet:$PATH"
export DOTNET_CLI_TELEMETRY_OPTOUT=1
# Keep the report readable: the API logs every SQL statement at
# Information level, which would drown the load-test numbers.
# (env, not export: bash identifiers cannot contain dots.)
env Logging__LogLevel__Default=Warning \
    Logging__LogLevel__Microsoft=Warning \
    "Logging__LogLevel__Microsoft.EntityFrameworkCore=Warning" \
    dotnet run --project load-test/StudentFeeLedger.LoadTest/StudentFeeLedger.LoadTest.csproj -c Release -- --results load-test/results.json "$@"
