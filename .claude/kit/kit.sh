#!/usr/bin/env bash
# The commands the product team uses. Everything runs in Docker, so the host needs no SDK or browser.
set -euo pipefail
cd "$(dirname "${BASH_SOURCE[0]}")/../.."

DOCS=(scope reference-brief prd decisions user-stories api-contract)
APPROVED=specs/.approved
APP_URL=http://localhost:4200
MIN_CUTS=15

export KIT_USER="$(id -u):$(id -g)"
export KIT_CACHE="${XDG_CACHE_HOME:-$HOME/.cache}/app-kit"

usage() {
  cat <<'USAGE'
usage: .claude/kit/kit.sh <command>
  check          the six spec docs are complete and every scope cut is in decisions.md
  approve        record that the user has read the specs (the user's decision, never an agent's)
  ready          check, and the specs are unchanged since they were approved
  dotnet <args>  run the .NET SDK in backend/  ("dotnet test" also starts SQL Server)
  npm <args>     run npm in frontend/
  up             build and start the whole app, then wait until it is healthy
  logs [service] recent logs (api, web, sqlserver)
  qa [args]      run the browser tests against the running app (args go to Playwright)
  open           open the app in the browser
USAGE
}

compose() { docker compose -f docker-compose.yml -f .claude/kit/compose.yml "$@"; }
fail() { echo "FAIL: $*" >&2; exit 1; }

check() {
  local problems=0 doc file id ids count
  problem() { echo "FAIL: $*" >&2; problems=$((problems + 1)); }

  for doc in "${DOCS[@]}"; do
    file="specs/$doc.md"
    if [[ ! -s $file ]]; then
      problem "$file is missing or empty"
    elif grep -nE '\[OPEN\]|\bTBD\b|\bTODO\b' "$file" >&2; then
      problem "$file has unresolved items (listed above)"
    fi
  done

  if [[ -s specs/scope.md && -s specs/decisions.md ]]; then
    ids=$(grep -oE '\bX-[0-9]+\b' specs/scope.md | sort -u || true)
    count=$(grep -c . <<<"$ids" || true)
    (( count >= MIN_CUTS )) || problem "specs/scope.md excludes $count things; list at least $MIN_CUTS (X-01, X-02, ...)"
    for id in $ids; do
      grep -qw -- "$id" specs/decisions.md || problem "$id is cut in scope.md but not recorded in decisions.md"
    done
  fi

  (( problems == 0 )) || exit 1
  echo "OK: six specs complete, $count scope cuts recorded in decisions.md"
}

ready() {
  check
  [[ -f $APPROVED ]] || fail "the specs are not approved. Read all six, then run /kit-approve"
  sha256sum --check --quiet "$APPROVED" 2>/dev/null \
    || fail "the specs above changed after they were approved. Read the changes, then run /kit-approve"
  echo "OK: specs approved and unchanged"
}

require_env() { [[ -f .env ]] || fail "no .env file. Copy .env.example to .env and set MSSQL_SA_PASSWORD"; }

up() {
  require_env
  compose --profile app up -d --build
  echo "Waiting for $APP_URL/health/ready"
  for _ in $(seq 60); do
    if curl -fsS -m 5 "$APP_URL/health/ready" >/dev/null 2>&1; then
      echo "OK: app is running at $APP_URL"
      return
    fi
    sleep 2
  done
  compose --profile app ps -a >&2
  compose logs --tail 60 api >&2
  fail "the app did not become healthy in time"
}

qa() {
  require_env
  # Only the full run is a verdict, so only it insists on the core loop.
  [[ $# -gt 0 || -f qa/tests/core-loop.spec.ts ]] || fail "qa/tests/core-loop.spec.ts does not exist, so the core loop is untested"
  if grep -rnE '\.(skip|fixme|fail)\(' qa/tests >&2; then
    fail "tests are skipped or expected to fail (listed above)"
  fi
  curl -fsS -m 5 "$APP_URL/health/ready" >/dev/null 2>&1 || fail "the app is not running. Run: .claude/kit/kit.sh up"
  compose --profile app run --rm --no-deps -T e2e "$@"
}

open_app() {
  echo "$APP_URL"
  if command -v wslview >/dev/null; then wslview "$APP_URL"
  elif command -v explorer.exe >/dev/null; then explorer.exe "$APP_URL" || true # exits 1 even when it works
  elif command -v xdg-open >/dev/null; then xdg-open "$APP_URL"
  elif command -v open >/dev/null; then open "$APP_URL"
  else echo "No browser opener found. Open the address above."
  fi
}

mkdir -p "$KIT_CACHE"
command=${1:-}
shift || true
case $command in
  check) check ;;
  ready) ready ;;
  approve)
    check
    for doc in "${DOCS[@]}"; do sha256sum "specs/$doc.md"; done > "$APPROVED"
    echo "OK: specs approved"
    ;;
  dotnet)
    require_env
    if [[ ${1:-} == test ]]; then compose run --rm -T dotnet "$@"; else compose run --rm --no-deps -T dotnet "$@"; fi
    ;;
  npm) require_env; compose run --rm --no-deps -T npm "$@" ;;
  up) up ;;
  logs) compose --profile app logs --tail 200 "$@" ;;
  qa) qa "$@" ;;
  open) open_app ;;
  *) usage; exit 2 ;;
esac
