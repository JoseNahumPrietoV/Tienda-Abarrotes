"""
Convierte un dump de MySQL (mysqldump) a archivos JSON (MongoDB Extended JSON),
uno por tabla, listos para `mongoimport`.

Uso:
    python -I scripts/migracion/sql_a_json.py <dump.sql> <carpeta_salida>

Reglas de conversión:
    - Cada tabla -> una colección con el mismo nombre.
    - Llave primaria simple   -> _id = valor de la llave (se conserva también la columna original).
    - Llave primaria compuesta -> _id automático (ObjectId); las columnas se conservan.
    - int / smallint / tinyint -> entero        tinyint(1) -> booleano
    - decimal                  -> Decimal128     ({"$numberDecimal": "..."})
    - datetime / date          -> Date           (la hora local se guarda tal cual, marcada como UTC)
    - varchar / char / text / enum -> string     NULL -> null
Solo usa la biblioteca estándar.
"""
import json
import os
import re
import sys

RE_CREATE = re.compile(r"^CREATE TABLE `(\w+)` \(")
RE_COLUMNA = re.compile(r"^\s+`(\w+)` (\w+)(\([^)]*\))?")
RE_PK = re.compile(r"^\s+PRIMARY KEY \(([^)]*)\)")
RE_INSERT = re.compile(r"^INSERT INTO `(\w+)` VALUES (.*);\s*$", re.S)

ESCAPES = {"0": "\0", "n": "\n", "r": "\r", "t": "\t", "Z": "\x1a", "b": "\b"}


def leer_esquema(lineas):
    """Devuelve {tabla: {"columnas": [(nombre, tipo, args)], "pk": [cols]}}."""
    esquema, actual = {}, None
    for linea in lineas:
        m = RE_CREATE.match(linea)
        if m:
            actual = esquema.setdefault(m.group(1), {"columnas": [], "pk": []})
            continue
        if actual is None:
            continue
        if linea.startswith(")"):
            actual = None
            continue
        m = RE_PK.match(linea)
        if m:
            actual["pk"] = re.findall(r"`(\w+)`", m.group(1))
            continue
        m = RE_COLUMNA.match(linea)
        if m:
            actual["columnas"].append((m.group(1), m.group(2).lower(), m.group(3) or ""))
    return esquema


def parsear_valores(texto):
    """Parsea '(1,'a',NULL),(2,...)' en una lista de tuplas de valores crudos."""
    filas, fila, i, n = [], None, 0, len(texto)
    while i < n:
        c = texto[i]
        if c == "(":
            fila = []
            i += 1
        elif c == ")":
            filas.append(fila)
            fila = None
            i += 1
        elif c == ",":
            i += 1
        elif c == "'":
            i += 1
            partes = []
            while True:
                c = texto[i]
                if c == "\\":
                    sig = texto[i + 1]
                    partes.append(ESCAPES.get(sig, sig))
                    i += 2
                elif c == "'":
                    if i + 1 < n and texto[i + 1] == "'":
                        partes.append("'")
                        i += 2
                    else:
                        i += 1
                        break
                else:
                    partes.append(c)
                    i += 1
            fila.append(("str", "".join(partes)))
        else:
            j = i
            while texto[j] not in ",)":
                j += 1
            crudo = texto[i:j].strip()
            fila.append(("null", None) if crudo == "NULL" else ("num", crudo))
            i = j
    return filas


def convertir(valor, tipo, args):
    clase, crudo = valor
    if clase == "null":
        return None
    if tipo in ("int", "smallint", "tinyint", "mediumint", "bigint"):
        if tipo == "tinyint" and args == "(1)":
            return int(crudo) != 0
        return int(crudo)
    if tipo == "decimal":
        return {"$numberDecimal": crudo}
    if tipo in ("float", "double"):
        return float(crudo)
    if tipo == "datetime" or tipo == "timestamp":
        if crudo.startswith("0000"):
            return None
        return {"$date": crudo.replace(" ", "T") + "Z"}
    if tipo == "date":
        if crudo.startswith("0000"):
            return None
        return {"$date": crudo + "T00:00:00Z"}
    return crudo


def main():
    if len(sys.argv) != 3:
        print(__doc__)
        sys.exit(1)
    dump, salida = sys.argv[1], sys.argv[2]
    with open(dump, encoding="utf-8") as f:
        contenido = f.read()
    lineas = contenido.splitlines()
    esquema = leer_esquema(lineas)
    os.makedirs(salida, exist_ok=True)

    documentos = {tabla: [] for tabla in esquema}
    for linea in lineas:
        m = RE_INSERT.match(linea)
        if not m:
            continue
        tabla = m.group(1)
        cols = esquema[tabla]["columnas"]
        pk = esquema[tabla]["pk"]
        for fila in parsear_valores(m.group(2)):
            if len(fila) != len(cols):
                raise ValueError(f"{tabla}: se esperaban {len(cols)} columnas y llegaron {len(fila)}")
            doc = {}
            for (nombre, tipo, args), valor in zip(cols, fila):
                doc[nombre] = convertir(valor, tipo, args)
            if len(pk) == 1:
                doc = {"_id": doc[pk[0]], **doc}
            documentos[tabla].append(doc)

    resumen = {}
    for tabla, docs in documentos.items():
        ruta = os.path.join(salida, f"{tabla}.json")
        with open(ruta, "w", encoding="utf-8", newline="\n") as f:
            for d in docs:
                f.write(json.dumps(d, ensure_ascii=False) + "\n")
        resumen[tabla] = len(docs)

    with open(os.path.join(salida, "_resumen.json"), "w", encoding="utf-8") as f:
        json.dump(resumen, f, indent=2, ensure_ascii=False)
    for tabla, total in sorted(resumen.items()):
        print(f"{tabla:28s} {total:6d}")


if __name__ == "__main__":
    main()
