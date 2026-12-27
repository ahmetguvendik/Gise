#!/usr/bin/env bash
# Var olan kurulumda bir kez çalıştırılır; yapılanlar ../scripts/keycloak-2fa.kcadm.sh'da.
set -euo pipefail
cd "$(dirname "$0")"
kubectl -n gise exec -i keycloak-0 -c keycloak -- bash -s < ../scripts/keycloak-2fa.kcadm.sh
