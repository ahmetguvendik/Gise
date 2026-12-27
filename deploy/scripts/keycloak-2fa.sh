#!/usr/bin/env bash
# Var olan kurulumda çalıştırılır (realm JSON yalnızca ilk kurulumda okunur); tekrarlanabilir.
set -euo pipefail
cd "$(dirname "$0")/.."
docker compose exec -T keycloak bash -s < scripts/keycloak-2fa.kcadm.sh
