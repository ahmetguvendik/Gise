#!/bin/sh
# Tekrar çalıştırılabilir; parolalar ortam değişkeninden gelir ve yazdırılmaz.
set -eu

ES="http://elasticsearch:9200"
KIBANA="http://kibana:5601"
AUTH="elastic:${ELASTIC_PASSWORD}"

call() {
  # kbn-xsrf Kibana'nın yazma uçlarında zorunlu; Elasticsearch yok sayar.
  status=$(curl -s -o /tmp/response -w "%{http_code}" -u "$AUTH" -X "$1" "$2" \
    -H "Content-Type: application/json" -H "kbn-xsrf: true" ${3:+-d "$3"})
  case "$status" in
    2*) ;;
    *) echo "  $1 $2 başarısız (HTTP $status): $(cat /tmp/response)"; exit 1 ;;
  esac
}

wait_for() {
  tries=0
  until curl -s -u "$AUTH" "$1" | grep -q "$2"; do
    tries=$((tries + 1))
    if [ "$tries" -ge 90 ]; then
      echo "  $1 hazır olmadı."
      exit 1
    fi
    sleep 2
  done
}

echo "Elasticsearch bekleniyor..."
wait_for "$ES/_cluster/health" '"status"'

echo "kibana_system parolası"
call POST "$ES/_security/user/kibana_system/_password" "{\"password\":\"${KIBANA_PASSWORD}\"}"

echo "logstash_writer rolü ve kullanıcısı"
call PUT "$ES/_security/role/logstash_writer" '{
  "cluster": ["monitor"],
  "indices": [{
    "names": ["logs-gise.api-*", "logs-gise.workers-*", "logs-gise.audit-*"],
    "privileges": ["auto_configure", "create_doc", "view_index_metadata"]
  }]
}'
call PUT "$ES/_security/user/logstash_writer" "{\"password\":\"${LOGSTASH_PASSWORD}\",\"roles\":[\"logstash_writer\"]}"

echo "apm_writer rolü ve kullanıcısı"
# Ajanların merkezî ayarı sistem indeksinde: okumak için ayrıca izin gerekir.
call PUT "$ES/_security/role/apm_writer" '{
  "cluster": ["monitor"],
  "indices": [
    { "names": ["traces-apm*", "metrics-apm*", "logs-apm*"], "privileges": ["auto_configure", "create_doc"] },
    { "names": [".apm-agent-configuration"], "privileges": ["read"], "allow_restricted_indices": true }
  ]
}'
call PUT "$ES/_security/user/apm_writer" "{\"password\":\"${APM_PASSWORD}\",\"roles\":[\"apm_writer\"]}"

# Denetim akışına (kişisel veri) erişemez.
echo "health_reader rolü ve kullanıcısı"
call PUT "$ES/_security/role/health_reader" '{
  "cluster": ["monitor"],
  "indices": [{ "names": ["logs-gise.api-*", "logs-gise.workers-*"], "privileges": ["read", "view_index_metadata"] }]
}'
call PUT "$ES/_security/user/health_reader" "{\"password\":\"${HEALTH_PASSWORD}\",\"roles\":[\"health_reader\"]}"

# Yalnızca denetim akışını (kişisel veri) okur; health_reader'dan bilerek ayrı.
echo "audit_reader rolü ve kullanıcısı"
call PUT "$ES/_security/role/audit_reader" '{
  "indices": [{ "names": ["logs-gise.audit-*"], "privileges": ["read", "view_index_metadata"] }]
}'
call PUT "$ES/_security/user/audit_reader" "{\"password\":\"${AUDIT_PASSWORD}\",\"roles\":[\"audit_reader\"]}"

# cluster monitor: Grafana sürümü öğrenmek için GET / sorar. Denetim akışına erişemez.
if [ -n "${GRAFANA_PASSWORD:-}" ]; then
  echo "grafana_reader rolü ve kullanıcısı"
  call PUT "$ES/_security/role/grafana_reader" '{
    "cluster": ["monitor"],
    "indices": [{ "names": ["logs-gise.api-*", "logs-gise.workers-*"], "privileges": ["read", "view_index_metadata"] }]
  }'
  call PUT "$ES/_security/user/grafana_reader" "{\"password\":\"${GRAFANA_PASSWORD}\",\"roles\":[\"grafana_reader\"]}"
fi

# Var olan akış şablon değişikliğini görmez: saklama süresi akışa da yazılır.
log_stream() {
  echo "$1 şablonu ($2)"
  call PUT "$ES/_index_template/$1" "{
    \"index_patterns\": [\"$1-*\"],
    \"data_stream\": {},
    \"priority\": 200,
    \"composed_of\": [\"logs@mappings\", \"ecs@mappings\"],
    \"template\": {
      \"settings\": { \"number_of_replicas\": 0 },
      \"lifecycle\": { \"data_retention\": \"$2\" }
    },
    \"_meta\": { \"description\": \"$3\" }
  }"
  if curl -s -u "$AUTH" "$ES/_data_stream/$1-default" | grep -q '"name"'; then
    call PUT "$ES/_data_stream/$1-default/_lifecycle" "{ \"data_retention\": \"$2\" }"
  fi
}

log_stream logs-gise.api 7d "Gişe API logları: her istek için bir satır, uyarı ve hatalar; 7 gün sonra silinir."
log_stream logs-gise.workers 7d "Gişe worker logları ve sistem adımları; 7 gün sonra silinir."
log_stream logs-gise.audit 365d "Gişe denetim kayıtları: insanların yaptığı işlemler; 1 yıl sonra silinir."

echo "Kibana bekleniyor (ilk açılışta 1-2 dakika sürebilir)..."
wait_for "$KIBANA/api/status" '"level":"available"'
# Kibana "hazır" dese de yazma uçları bir süre 503 dönebilir: veri görünümü listesi beklenir.
wait_for "$KIBANA/api/data_views" '"data_view"'

data_view() {
  echo "Kibana görünümü: $2"
  call POST "$KIBANA/api/data_views/data_view" "{
    \"override\": true,
    \"data_view\": { \"id\": \"$1\", \"name\": \"$2\", \"title\": \"$3\", \"timeFieldName\": \"@timestamp\" }
  }"
}

data_view gise-api "Gişe API logları" "logs-gise.api-*"
data_view gise-workers "Gişe worker logları" "logs-gise.workers-*"
data_view gise-audit "Gişe denetim kayıtları" "logs-gise.audit-*"
call POST "$KIBANA/api/data_views/default" '{ "data_view_id": "gise-api", "force": true }'

# Eski tek akış görünümü silinir; yoksa 404 döner, sorun değil.
curl -s -o /dev/null -u "$AUTH" -X DELETE "$KIBANA/api/data_views/data_view/gise-logs" -H "kbn-xsrf: true"

# apm-data şablonları yoksa APM arayüzü servis listesini boş gösterir.
if curl -s -u "$AUTH" "$ES/_index_template/traces-apm@template" | grep -q '"name"'; then
  echo "APM şablonları var"
else
  echo "UYARI: traces-apm@template bulunamadı; APM arayüzü boş kalabilir."
fi

echo "Hazır. Kibana: http://127.0.0.1:5601 (kullanıcı elastic, parola deploy/.env'deki ELASTIC_PASSWORD)"
