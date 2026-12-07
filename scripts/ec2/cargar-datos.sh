#!/usr/bin/env bash
# Carga en el MongoDB del servidor los JSON generados por la migración o por la demo.
#
#   bash cargar-datos.sh <carpeta-con-json> <inicializar.js>
#
# Usa las credenciales de ~/tienda-mongo/credenciales.env y TLS. Importa cada colección
# con mongoimport --drop, ejecuta inicializar.js (índices, contadores, vistas) y verifica conteos.
set -euo pipefail

ORIGEN="${1:?Uso: bash cargar-datos.sh <carpeta-json> <inicializar.js>}"
INIT="${2:?Falta la ruta de inicializar.js}"
NOMBRE="tienda-mongo"
BD="licoreria_db"
# shellcheck disable=SC1091
. "$HOME/tienda-mongo/credenciales.env"

AUTH=(-u "$MONGO_ADMIN_USER" -p "$MONGO_ADMIN_PASS" --authenticationDatabase admin)
podman exec "$NOMBRE" rm -rf /tmp/migracion /tmp/inicializar.js
podman cp "$ORIGEN" "$NOMBRE:/tmp/migracion"
podman cp "$INIT" "$NOMBRE:/tmp/inicializar.js"

for f in "$ORIGEN"/*.json; do
  col="$(basename "$f" .json)"
  [ "$col" = "_resumen" ] && continue
  podman exec "$NOMBRE" mongoimport --quiet --host 127.0.0.1 --ssl --tlsInsecure "${AUTH[@]}" \
    --db "$BD" --collection "$col" --drop --file "/tmp/migracion/$col.json"
done

podman exec "$NOMBRE" mongosh --quiet --tls --tlsAllowInvalidCertificates --host 127.0.0.1 "${AUTH[@]}" "$BD" /tmp/inicializar.js

errores=0
while IFS='=' read -r col esperado; do
  real=$(podman exec "$NOMBRE" mongosh --quiet --tls --tlsAllowInvalidCertificates --host 127.0.0.1 "${AUTH[@]}" "$BD" \
         --eval "db.getCollection('$col').countDocuments()")
  estado=OK; [ "$real" = "$esperado" ] || { estado=DIFERENTE; errores=$((errores+1)); }
  printf "   %-28s origen=%6s  mongo=%6s  %s\n" "$col" "$esperado" "$real" "$estado"
done < <(python3 -c "import json,sys; [print(f'{k}={v}') for k,v in json.load(open(sys.argv[1])).items()]" "$ORIGEN/_resumen.json")

podman exec "$NOMBRE" rm -rf /tmp/migracion /tmp/inicializar.js
[ "$errores" -eq 0 ] && echo "Carga completada sin diferencias." || { echo "$errores colecciones no coinciden"; exit 1; }
