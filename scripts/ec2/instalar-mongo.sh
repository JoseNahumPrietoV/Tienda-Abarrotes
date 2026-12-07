#!/usr/bin/env bash
# Instala MongoDB 8 para la tienda en un servidor Linux con Podman (rootless).
#
#   bash instalar-mongo.sh <ip-publica-del-servidor>
#
# - Contenedor "tienda-mongo" (Podman sin root del usuario actual), volumen "tienda_mongo_data".
# - Replica set rs0 de un nodo (necesario para transacciones).
# - Autenticación (keyFile + usuarios) y TLS obligatorio (CA propia + certificado del servidor).
# - Límite de 1 GB de RAM y caché de 0.5 GB para no competir con otros servicios.
# - Usuarios: tienda_admin (root) y tienda_app (readWrite solo en licoreria_db).
#   Las contraseñas se generan aquí y quedan en ~/tienda-mongo/credenciales.env (permisos 600).
# - Idempotente: si ya existe, solo verifica y muestra el estado.
# - No toca otros contenedores, usuarios ni servicios.
set -euo pipefail

IP_PUBLICA="${1:?Uso: bash instalar-mongo.sh <ip-publica>}"
DIR="$HOME/tienda-mongo"
NOMBRE="tienda-mongo"
VOLUMEN="tienda_mongo_data"
IMAGEN="docker.io/library/mongo:8.0"
PUERTO=27017

mkdir -p "$DIR"
chmod 700 "$DIR"
cd "$DIR"

# ---------------------------------------------------------------- secretos
if [ ! -f credenciales.env ]; then
  ( umask 077
    cat > credenciales.env <<EOV
MONGO_ADMIN_USER=tienda_admin
MONGO_ADMIN_PASS=$(openssl rand -hex 24)
MONGO_APP_USER=tienda_app
MONGO_APP_PASS=$(openssl rand -hex 24)
EOV
  )
  echo "Credenciales generadas en $DIR/credenciales.env"
fi
# shellcheck disable=SC1091
. ./credenciales.env

if [ ! -f keyfile ]; then
  openssl rand -base64 756 > keyfile
  chmod 400 keyfile
fi

if [ ! -f mongo.pem ] || [ ! -f ca.crt ]; then
  # CA propia (MongoDB 8 exige una cadena de confianza) y certificado del servidor firmado por ella
  rm -f ca.key ca.crt mongo.key mongo.crt mongo.pem
  openssl req -x509 -newkey rsa:2048 -nodes -days 3650 -subj "/CN=tienda-mongo-ca" \
    -keyout ca.key -out ca.crt 2>/dev/null
  openssl req -newkey rsa:2048 -nodes -subj "/CN=$IP_PUBLICA" -keyout mongo.key -out mongo.csr 2>/dev/null
  printf "subjectAltName=IP:%s,IP:127.0.0.1,DNS:localhost\n" "$IP_PUBLICA" > san.ext
  openssl x509 -req -in mongo.csr -CA ca.crt -CAkey ca.key -CAcreateserial -days 825 \
    -extfile san.ext -out mongo.crt 2>/dev/null
  cat mongo.key mongo.crt > mongo.pem
  rm -f mongo.csr san.ext ca.srl
  chmod 400 ca.key mongo.key mongo.pem
fi
# mongod corre como uid 999 dentro del contenedor
podman unshare chown 999:999 keyfile mongo.pem ca.crt

# ---------------------------------------------------------------- contenedor
if ! podman container exists "$NOMBRE"; then
  podman run -d --name "$NOMBRE" --restart=always --memory=1g \
    -p "$PUERTO:27017" \
    -v "$VOLUMEN:/data/db" \
    -v "$DIR/keyfile:/etc/mongo/keyfile:ro" \
    -v "$DIR/mongo.pem:/etc/mongo/mongo.pem:ro" \
    -v "$DIR/ca.crt:/etc/mongo/ca.crt:ro" \
    "$IMAGEN" \
    --replSet rs0 --bind_ip_all \
    --keyFile /etc/mongo/keyfile \
    --tlsMode requireTLS --tlsCertificateKeyFile /etc/mongo/mongo.pem \
    --tlsCAFile /etc/mongo/ca.crt --tlsAllowConnectionsWithoutCertificates \
    --wiredTigerCacheSizeGB 0.5 >/dev/null
  echo "Contenedor $NOMBRE creado"
else
  podman start "$NOMBRE" >/dev/null
fi

MSH=(podman exec -e AU="$MONGO_ADMIN_USER" -e AP="$MONGO_ADMIN_PASS" -e XU="$MONGO_APP_USER" -e XP="$MONGO_APP_PASS"
     "$NOMBRE" mongosh --quiet --tls --tlsAllowInvalidCertificates --host 127.0.0.1)

echo -n "Esperando a MongoDB"
for _ in $(seq 1 60); do
  if "${MSH[@]}" --eval "db.adminCommand('ping').ok" >/dev/null 2>&1; then break; fi
  echo -n "."; sleep 1
done
echo

# ---------------------------------------------------------------- replica set y usuarios
if "${MSH[@]}" -u "$MONGO_ADMIN_USER" -p "$MONGO_ADMIN_PASS" --authenticationDatabase admin \
     --eval "db.adminCommand('ping').ok" >/dev/null 2>&1; then
  echo "Replica set y usuarios ya configurados"
else
  # Excepción de localhost: antes de crear el primer usuario se puede iniciar el replica set
  "${MSH[@]}" --eval "rs.initiate({_id:'rs0', members:[{_id:0, host:'localhost:27017'}]})" >/dev/null
  for _ in $(seq 1 30); do
    [ "$("${MSH[@]}" --eval 'db.hello().isWritablePrimary' 2>/dev/null)" = "true" ] && break
    sleep 1
  done
  "${MSH[@]}" --eval "db.getSiblingDB('admin').createUser({user: process.env.AU, pwd: process.env.AP, roles: ['root']})" >/dev/null
  echo "Usuario administrador creado"
fi

"${MSH[@]}" -u "$MONGO_ADMIN_USER" -p "$MONGO_ADMIN_PASS" --authenticationDatabase admin --eval "
  const d = db.getSiblingDB('licoreria_db');
  if (!d.getUser(process.env.XU)) {
    d.createUser({user: process.env.XU, pwd: process.env.XP, roles: [{role: 'readWrite', db: 'licoreria_db'}]});
    print('Usuario de la aplicación creado');
  }
  const s = rs.status();
  print('replica set: ' + s.set + ' | estado: ' + s.members[0].stateStr + ' | versión: ' + db.version());"

# ---------------------------------------------------------------- arranque automático
# Sin "linger", los contenedores rootless se detienen al cerrar la sesión y no arrancan al reiniciar.
if [ "$(loginctl show-user "$USER" -p Linger --value 2>/dev/null)" != "yes" ]; then
  sudo loginctl enable-linger "$USER"
  echo "Linger activado para $USER"
fi
systemctl --user enable podman-restart.service >/dev/null 2>&1 || true

echo
echo "Cadena de conexión de la aplicación:"
echo "  mongodb://$MONGO_APP_USER:<contraseña>@$IP_PUBLICA:$PUERTO/licoreria_db?authSource=licoreria_db&directConnection=true&tls=true&tlsInsecure=true"
echo "La contraseña está en $DIR/credenciales.env (MONGO_APP_PASS)."
