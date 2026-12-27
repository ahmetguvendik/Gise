#!/usr/bin/env bash
# Yöneticilerde iki aşamalı doğrulamayı (2FA) açar. Compose karşılığı: ../scripts/keycloak-2fa.sh; yapılanlar aynı dosyada
# (../scripts/keycloak-2fa.kcadm.sh). Var olan kurulumda bir kez çalıştırılır; tekrar çalıştırılabilir.
#
# Kullanım (deploy/k8s'ten):  ./keycloak-2fa.sh
set -euo pipefail
cd "$(dirname "$0")"
kubectl -n gise exec -i keycloak-0 -c keycloak -- bash -s < ../scripts/keycloak-2fa.kcadm.sh
