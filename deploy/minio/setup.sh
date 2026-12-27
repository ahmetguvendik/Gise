#!/bin/sh
set -e

mc alias set local http://minio:9000 "$MINIO_ROOT_USER" "$MINIO_ROOT_PASSWORD"

mc mb --ignore-existing "local/$MINIO_BUCKET"

# Yalnızca afişler açık (imzalı adres tarayıcı önbelleğini bozardı); staging/ ve tickets/ kapalı.
mc anonymous set download "local/$MINIO_BUCKET/posters"

# Yarım kalan yüklemeler birikmesin.
cat > /tmp/lifecycle.json <<JSON
{
  "Rules": [
    {
      "ID": "expire-staging",
      "Status": "Enabled",
      "Filter": { "Prefix": "staging/" },
      "Expiration": { "Days": 1 }
    }
  ]
}
JSON
mc ilm import "local/$MINIO_BUCKET" < /tmp/lifecycle.json

echo "MinIO hazır: bucket=$MINIO_BUCKET (posters/ herkese açık okunur, staging/ 1 gün sonra silinir)"
mc anonymous list "local/$MINIO_BUCKET" || true
mc ilm rule ls "local/$MINIO_BUCKET" || true
