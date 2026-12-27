#!/usr/bin/env bash
# Yöneticilerde iki aşamalı doğrulamayı (2FA) açar: girişte zorunlu, kritik işlemlerde yeniden sorulur, parola sıfırlamayla
# atlatılamaz. Ayrıntı: keycloak-2fa.kcadm.sh. Realm JSON'u yalnızca ilk kurulumda içe aktarıldığı için var olan kurulumda bu
# betik çalıştırılır. Tekrar çalıştırılabilir.
#
# Kullanım (repo kökünden):  ./deploy/scripts/keycloak-2fa.sh
set -euo pipefail
cd "$(dirname "$0")/.."
docker compose exec -T keycloak bash -s < scripts/keycloak-2fa.kcadm.sh
