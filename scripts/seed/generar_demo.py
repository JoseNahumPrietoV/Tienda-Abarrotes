"""
Genera datos de DEMOSTRACIÓN para licoreria_db (todos ficticios) en el mismo formato
que produce la migración (un JSON por colección + _resumen.json), listo para mongoimport.

Uso:
    python -I scripts/seed/generar_demo.py <carpeta_salida>

- Al menos 30 documentos en cada colección.
- Las fechas son relativas al día en que se ejecuta (hay ventas "de hoy" para el dashboard,
  cuentas por vencer, lotes por caducar, etc.).
- Semilla fija: mismos datos cada vez (salvo las fechas, que se recorren con el día actual).
- Usuarios para iniciar sesión (ver README):
      admin / Admin123!          (Administrador)
      encargado / Encargado123!  (Encargado)
      cajero / Cajero123!        (Cajero)
      almacen / Almacen123!      (Almacenista)
Solo usa la biblioteca estándar.
"""
import json
import os
import random
import sys
from datetime import date, datetime, timedelta
from decimal import ROUND_HALF_UP, Decimal

random.seed(2026)
HOY = date.today()
AHORA = datetime.now().replace(microsecond=0)

# Hashes BCrypt (work factor 10) de las contraseñas de demostración
HASH = {
    "Administrador": "$2a$10$k0pLYj2eBqcnDIgzfBhEYuHPXrOI/LfgOEm.GtaLj4UAS7qaQPUcW",  # Admin123!
    "Encargado": "$2a$10$yOajDVJpQMXUaWkNQ723W.YnMDQT0g3fmsQPLNT.zRfA5ig/Hhatm",      # Encargado123!
    "Cajero": "$2a$10$2IJ622VuBhGXEOtfh67Kg.HDiHdMwBkW/23.2sBsQg61bHh7fBg4m",         # Cajero123!
    "Almacenista": "$2a$10$7pBJ12xx5FGmNX062VRtJuwEmJTGkCijSkRxFA2PZ7LmF6XJ28TIa",    # Almacen123!
}


# ------------------------------------------------------------------ helpers
def d2(x):
    return Decimal(str(x)).quantize(Decimal("0.01"), rounding=ROUND_HALF_UP)


def dec(x):
    return {"$numberDecimal": f"{d2(x):.2f}"}


def fecha(d):
    return {"$date": f"{d.isoformat()}T00:00:00Z"}


def fh(dt):
    return {"$date": dt.replace(microsecond=0).isoformat() + "Z"}


def hora_turno(d, turno):
    h = random.randint(9, 14) if turno == "Matutino" else random.randint(15, 21)
    dt = datetime(d.year, d.month, d.day, h, random.randint(0, 59), random.randint(0, 59))
    return min(dt, AHORA) if d == HOY else dt


def rfc(nombre, ap, am, nac):
    base = (ap[:2] + am[:1] + nombre[:1]).upper().replace("Ñ", "X")
    return f"{base}{nac:%y%m%d}{random.choice('ABCDEFGH')}{random.randint(1, 9)}{random.choice('ABC123')}"


NOMBRES = ["Ana", "Luis", "María", "Carlos", "Sofía", "Jorge", "Fernanda", "Miguel", "Valeria", "Diego",
           "Paola", "Ricardo", "Daniela", "Andrés", "Lucía", "Héctor", "Camila", "Raúl", "Mariana", "Iván",
           "Regina", "Emilio", "Ximena", "Óscar", "Renata", "Tomás", "Alejandra", "Pablo", "Natalia", "Joel"]
APELLIDOS = ["Hernández", "García", "Martínez", "López", "González", "Pérez", "Rodríguez", "Sánchez",
             "Ramírez", "Cruz", "Flores", "Gómez", "Morales", "Vázquez", "Reyes", "Jiménez", "Torres",
             "Díaz", "Gutiérrez", "Ruiz", "Mendoza", "Aguilar", "Ortiz", "Castillo", "Romero", "Herrera"]
COLONIAS = ["Centro", "Costa Verde", "Reforma", "Floresta", "Ignacio Zaragoza", "Virginia", "Las Américas",
            "Primero de Mayo", "Formando Hogar", "Playa Linda"]

# ------------------------------------------------------------------ categorías (30)
CATEGORIAS = [
    ("Cerveza Clara", 25), ("Cerveza Oscura", 25), ("Cerveza Artesanal", 30), ("Ron Blanco", 30),
    ("Ron Añejo", 32), ("Whisky Escocés", 35), ("Whisky Americano", 35), ("Whisky Irlandés", 35),
    ("Tequila Blanco", 30), ("Tequila Reposado", 33), ("Tequila Añejo", 35), ("Mezcal", 35),
    ("Vodka", 30), ("Ginebra", 30), ("Brandy", 30), ("Coñac", 40), ("Licor de Café", 32),
    ("Crema de Whisky", 32), ("Anís", 30), ("Vino Tinto", 35), ("Vino Blanco", 35), ("Vino Rosado", 35),
    ("Espumoso", 38), ("Sidra", 28), ("Sake", 35), ("Bebidas Preparadas", 25), ("Refrescos", 20),
    ("Aguas Minerales", 20), ("Hielo", 15), ("Botanas", 22),
]
categoria = []
for i, (nombre, margen) in enumerate(CATEGORIAS, 1):
    categoria.append({
        "_id": i, "id_categoria": i, "nombre": nombre, "descripcion": f"Productos de la categoría {nombre}",
        "margen_minimo": dec(margen), "estado": "Inactivo" if i == 25 else "Activo",
        "fecha_creacion": fh(datetime.combine(HOY - timedelta(days=200), datetime.min.time()) + timedelta(hours=9)),
    })

# ------------------------------------------------------------------ proveedores (30)
PROV = ["Distribuidora del Golfo", "Bebidas Selectas", "Vinos y Licores del Puerto", "Grupo Cervecero Veracruz",
        "Importadora Mediterránea", "Destilados de Jalisco", "Mezcales de Oaxaca", "Casa del Whisky",
        "Licores Finos del Centro", "Comercializadora Tropical", "Abarrotes Mayoristas", "Cervezas Artesanales MX",
        "Vinícola del Valle", "Distribuidora Boca", "Hielo Polar", "Botanas La Costeña Demo", "Refrescos del Sur",
        "Aguas Cristal Demo", "Importaciones Europa", "Rones del Caribe", "Destilería Norteña", "Grupo Licorero",
        "Comercial Jarocha", "Mayoreo Express", "Vinos Baja", "Sakes de Oriente", "Bebidas Premium",
        "Distribuidora Atlántico", "La Bodega Central", "Proveedora Universal"]
proveedor = []
for i, n in enumerate(PROV, 1):
    proveedor.append({
        "_id": i, "id_proveedor": i, "nombre_comercial": n, "razon_social": f"{n} S.A. de C.V.",
        "rfc": f"{''.join(w[0] for w in n.split()[:3]).upper():<3}"[:3] + f"{random.randint(100101, 251231)}DM{i % 10}",
        "contacto_principal": f"{random.choice(NOMBRES)} {random.choice(APELLIDOS)}",
        "telefono": f"229{random.randint(1000000, 9999999)}", "email": f"ventas{i}@proveedor-demo.mx",
        "calle": f"Av. {random.choice(APELLIDOS)}", "numero": str(random.randint(1, 999)),
        "colonia": random.choice(COLONIAS), "ciudad": "Veracruz", "estado_republica": "Veracruz",
        "codigo_postal": f"91{random.randint(700, 999)}", "categorias_surte": None,
        "acepta_efectivo": True, "acepta_credito": i % 3 != 0, "acepta_tarjeta": i % 2 == 0,
        "plazo_credito_habitual": random.choice([15, 30, 45]) if i % 3 != 0 else None,
        "estado_proveedor": "Inactivo" if i in (29, 30) else "Activo",
    })

# ------------------------------------------------------------------ productos (120 = 4 por categoría)
MARCAS = ["Demo Reserva", "Casa Azul", "El Faro", "Gran Puerto", "Hacienda Real", "Monte Alto", "Costa Brava",
          "San Mateo", "Don Lalo", "La Perla", "Viejo Roble", "Selección"]
PRES = [("Botella 750ml", "botella"), ("Botella 1L", "botella"), ("Lata 355ml", "lata"),
        ("Six-pack 355ml", "six-pack"), ("Botella 700ml", "botella"), ("Caja 12 pzas", "caja")]
producto = []
for c in categoria:
    for j in range(4):
        cid = c["_id"]
        codigo = f"750{cid:03d}{j:02d}{random.randint(10000, 99999)}"
        pres, unidad = random.choice(PRES)
        compra = d2(random.uniform(15, 60) if cid >= 26 else random.uniform(60, 900))
        margen = Decimal(c["margen_minimo"]["$numberDecimal"]) / 100
        venta = d2(compra * (1 + margen + Decimal(random.choice([0, 5, 10])) / 100))
        minimo = random.choice([5, 10, 12, 15, 20])
        # ~1 de cada 4 con stock bajo para que haya alertas y sugerencias de compra
        stock = random.randint(0, minimo) if random.random() < 0.25 else random.randint(minimo + 5, 90)
        producto.append({
            "_id": codigo, "codigo_barras": codigo, "nombre": f"{random.choice(MARCAS)} {c['nombre']} {j + 1}",
            "descripcion": f"{c['nombre']} de demostración", "marca": random.choice(MARCAS), "presentacion": pres,
            "categoria_id": cid, "unidad_medida": unidad, "precio_compra": dec(compra), "precio_venta": dec(venta),
            "stock_actual": stock, "stock_minimo": minimo, "stock_maximo": random.choice([60, 80, 100, 120]),
            "ubicacion_anaquel": f"A{random.randint(1, 12)}-{random.randint(1, 5)}",
            "estatus": "Inactivo" if (cid == 25 or random.random() < 0.04) else "Activo",
            "requiere_control_temperatura": cid in (1, 2, 3, 23),
            "temperatura_minima": dec(2) if cid in (1, 2, 3, 23) else None,
            "temperatura_maxima": dec(6) if cid in (1, 2, 3, 23) else None,
            "temperatura_optima": dec(4) if cid in (1, 2, 3, 23) else None,
        })
activos = [p for p in producto if p["estatus"] == "Activo"]
for p in producto:  # temperaturas a 1 decimal (DECIMAL(4,1))
    for k in ("temperatura_minima", "temperatura_maxima", "temperatura_optima"):
        if p[k]:
            p[k] = {"$numberDecimal": p[k]["$numberDecimal"][:-1]}

# ------------------------------------------------------------------ empleados (30)
empleado = []
DEMO = [("admin", "Administrador", "Matutino"), ("encargado", "Encargado", "Matutino"),
        ("cajero", "Cajero", "Matutino"), ("almacen", "Almacenista", "Matutino")]
ROLES = ["Cajero"] * 12 + ["Encargado"] * 4 + ["Almacenista"] * 5 + ["Surtidor"] * 3 + ["Administrador"] * 2
for i in range(1, 31):
    nombre, ap, am = NOMBRES[i - 1], APELLIDOS[i % len(APELLIDOS)], APELLIDOS[(i * 7) % len(APELLIDOS)]
    if i <= 4:
        usuario, rol, turno = DEMO[i - 1]
    else:
        rol = ROLES[i - 5]
        turno = "Matutino" if i % 2 else "Vespertino"
        usuario = f"{nombre.lower()[:4]}.{ap.lower()[:5]}{i}".translate(str.maketrans("áéíóúñ", "aeioun"))
    nac = date(random.randint(1975, 2003), random.randint(1, 12), random.randint(1, 28))
    empleado.append({
        "_id": i, "id_empleado": i, "nombre": nombre, "apellido_paterno": ap, "apellido_materno": am,
        "rfc": rfc(nombre, ap, am, nac), "fecha_nacimiento": fecha(nac),
        "telefono": f"229{random.randint(1000000, 9999999)}", "email": f"{usuario}@tienda-demo.mx",
        "calle": f"Calle {random.choice(APELLIDOS)}", "numero": str(random.randint(1, 500)),
        "colonia": random.choice(COLONIAS), "ciudad": "Veracruz", "estado_republica": "Veracruz",
        "codigo_postal": f"91{random.randint(700, 999)}",
        "fecha_contratacion": fecha(HOY - timedelta(days=random.randint(60, 1500))),
        "rol": rol, "turno": turno, "usuario": usuario,
        "contraseña": HASH.get(rol, HASH["Cajero"]),
        "estado_empleado": "Inactivo" if i in (29, 30) else "Activo",
    })
cajeros = [e for e in empleado if e["rol"] == "Cajero" and e["estado_empleado"] == "Activo"]
encargados = [e for e in empleado if e["rol"] in ("Encargado", "Administrador") and e["estado_empleado"] == "Activo"]
almacen = [e for e in empleado if e["rol"] == "Almacenista" and e["estado_empleado"] == "Activo"]

# ------------------------------------------------------------------ ventas (120) + detalle
venta, detalle_venta = [], []
METODOS = ["Efectivo"] * 5 + ["Tarjeta Débito"] * 2 + ["Tarjeta Crédito", "Transferencia"]
for folio in range(1, 121):
    dias = 0 if folio > 105 else random.randint(1, 30)          # las últimas 15 son de hoy
    d = HOY - timedelta(days=dias)
    turno = random.choice(["Matutino", "Vespertino"]) if dias else ("Matutino" if folio % 2 else "Vespertino")
    caj = cajeros[0] if (dias == 0 and folio % 3 == 0) else random.choice(cajeros)  # "cajero" tiene ventas hoy
    items = random.sample(activos, random.randint(1, 4))
    subtotal = Decimal(0)
    for p in items:
        cant = random.randint(1, 4)
        pu = Decimal(p["precio_venta"]["$numberDecimal"])
        st = d2(pu * cant)
        subtotal += st
        detalle_venta.append({"folio_venta": folio, "producto_id": p["_id"], "cantidad": cant,
                              "precio_unitario": dec(pu), "descuento_aplicado": dec(0),
                              "subtotal": dec(st), "total": dec(st)})
    total = d2(subtotal * Decimal("1.16"))
    metodo = random.choice(METODOS)
    pago = d2((total / 50).to_integral_value(rounding="ROUND_CEILING") * 50) if metodo == "Efectivo" else total
    cancelada = folio % 17 == 0
    fhv = hora_turno(d, turno)
    venta.append({
        "_id": folio, "folio_venta": folio, "fecha_hora": fh(fhv), "empleado_id": caj["_id"], "turno": turno,
        "subtotal": dec(subtotal), "descuento": dec(0), "total": dec(total), "metodo_pago": metodo,
        "pago_con": dec(pago), "cambio": dec(pago - total),
        "tipo_id_verificada": random.choice(["INE", "INE", "Licencia", "Pasaporte", "Cédula"]),
        "estado": "Cancelada" if cancelada else "Completada",
        "motivo_cancelacion": "Error en cobro" if cancelada else None,
        "empleado_autorizo_cancelacion_id": encargados[0]["_id"] if cancelada else None,
        "fecha_hora_cancelacion": fh(fhv + timedelta(minutes=20)) if cancelada else None,
    })

# ------------------------------------------------------------------ devoluciones (30) + detalle
devolucion, detalle_devolucion = [], []
canceladas = [v for v in venta if v["estado"] == "Cancelada"]
completadas = [v for v in venta if v["estado"] == "Completada" and v["fecha_hora"]["$date"][:10] < HOY.isoformat()]
origenes = [(v, "Cancelación") for v in canceladas] + \
           [(v, "Reembolso") for v in random.sample(completadas, 30 - len(canceladas))]
for n, (v, tipo) in enumerate(origenes, 1):
    fv = datetime.fromisoformat(v["fecha_hora"]["$date"][:-1]) + timedelta(hours=random.randint(1, 30))
    fv = min(fv, AHORA)
    folio_dev = f"DEV-{fv:%Y%m%d%H%M%S}{n:02d}"
    dets = [d for d in detalle_venta if d["folio_venta"] == v["_id"]]
    if tipo == "Reembolso":
        dets = dets[:1]
    monto = Decimal(0)
    for d in dets:
        cant = d["cantidad"] if tipo == "Cancelación" else 1
        pu = Decimal(d["precio_unitario"]["$numberDecimal"])
        monto += d2(pu * cant)
        detalle_devolucion.append({"folio_devolucion": folio_dev, "producto_id": d["producto_id"], "cantidad": cant,
                                   "precio_unitario": dec(pu), "monto": dec(pu * cant)})
    if tipo == "Cancelación":
        monto = Decimal(v["total"]["$numberDecimal"])
    devolucion.append({
        "_id": folio_dev, "folio_devolucion": folio_dev, "folio_venta_original": v["_id"], "fecha_hora": fh(fv),
        "turno": v["turno"], "empleado_proceso_id": v["empleado_id"],
        "empleado_autorizo_id": random.choice(encargados)["_id"], "monto_devuelto": dec(monto),
        "metodo_devolucion": v["metodo_pago"] if tipo == "Cancelación" else "Efectivo",
        "motivo": random.choice(["Defectuoso", "Incorrecto", "Insatisfecho", "Error cobro"]),
        "estado": "Procesada", "tipo_operacion": tipo, "producto_reemplazo_id": None,
    })

# ------------------------------------------------------------------ órdenes de compra (36) + detalle + cuentas
orden_compra, detalle_orden_compra, cuenta_por_pagar = [], [], []
prov_activos = [p for p in proveedor if p["estado_proveedor"] == "Activo"]
id_cuenta = 0
for n in range(1, 37):
    creada = HOY - timedelta(days=random.randint(0, 60))
    estado = "Creado" if n > 30 else ("Procesado" if n > 26 else "Recibido")
    prov = random.choice(prov_activos)
    forma = "Crédito" if prov["acepta_credito"] and n % 2 == 0 else random.choice(["Efectivo", "Tarjeta"])
    if forma == "Tarjeta" and not prov["acepta_tarjeta"]:
        forma = "Efectivo"
    plazo = prov["plazo_credito_habitual"] or 30 if forma == "Crédito" else None
    folio = f"OCT-{creada.year}-{n:09d}"
    total_sol, total_rec = Decimal(0), Decimal(0)
    for p in random.sample(activos, random.randint(2, 5)):
        cant = random.randint(6, 36)
        pu = Decimal(p["precio_compra"]["$numberDecimal"])
        rec = cant if estado == "Recibido" else 0
        total_sol += d2(pu * cant)
        total_rec += d2(pu * rec)
        detalle_orden_compra.append({"folio_orden": folio, "producto_id": p["_id"], "cantidad_solicitada": cant,
                                     "cantidad_recibida": rec, "precio_unitario": dec(pu),
                                     "subtotal_solicitado": dec(pu * cant),
                                     "subtotal_recibido": dec(pu * rec) if estado == "Recibido" else None})
    recepcion = creada + timedelta(days=random.randint(1, 4))
    recepcion = min(recepcion, HOY)
    orden_compra.append({
        "_id": folio, "folio_orden": folio,
        "fecha_creacion": fh(datetime.combine(creada, datetime.min.time()) + timedelta(hours=10)),
        "fecha_recepcion": fh(datetime.combine(recepcion, datetime.min.time()) + timedelta(hours=12)) if estado == "Recibido" else None,
        "proveedor_id": prov["_id"], "empleado_creo_id": random.choice(almacen + encargados)["_id"],
        "empleado_recibio_id": random.choice(almacen)["_id"] if estado == "Recibido" else None,
        "forma_pago": forma, "plazo_dias": plazo,
        "fecha_vencimiento": fecha(creada + timedelta(days=plazo)) if plazo else None,
        "monto_solicitado": dec(total_sol), "monto_recibido": dec(total_rec) if estado == "Recibido" else None,
        "estado": estado, "observaciones": None,
    })
    if estado == "Recibido":
        # Toda orden recibida genera una cuenta: a crédito queda Pendiente (si no se ha pagado),
        # de contado queda Pagada el mismo día.
        id_cuenta += 1
        venc = recepcion + timedelta(days=plazo or 0)
        pagada = forma != "Crédito" or (venc < HOY and random.random() < 0.6)
        fpago = (recepcion if forma != "Crédito" else min(venc + timedelta(days=random.randint(-5, 3)), HOY)) if pagada else None
        cuenta_por_pagar.append({
            "_id": id_cuenta, "id_cuenta": id_cuenta, "orden_compra_id": folio, "proveedor_id": prov["_id"],
            "monto": dec(total_rec), "fecha_compra": fecha(recepcion), "fecha_vencimiento": fecha(venc),
            "estado": "Pagada" if pagada else "Pendiente", "fecha_pago": fecha(fpago) if pagada else None,
            "metodo_pago": ("Transferencia" if forma == "Crédito" else ("Efectivo" if forma == "Efectivo" else "Transferencia")) if pagada else None,
            "referencia_pago": f"REF{random.randint(100000, 999999)}" if pagada else None,
        })
# Cuentas pendientes adicionales (por vencer y vencidas) para llegar a 30+ y poblar todas las pestañas
while len(cuenta_por_pagar) < 34:
    id_cuenta += 1
    compra = HOY - timedelta(days=random.randint(5, 40))
    venc = HOY + timedelta(days=random.choice([-10, -3, 0, 2, 5, 7, 12, 20]))
    cuenta_por_pagar.append({
        "_id": id_cuenta, "id_cuenta": id_cuenta, "orden_compra_id": f"OCT-{compra.year}-H{id_cuenta:08d}",
        "proveedor_id": random.choice(prov_activos)["_id"], "monto": dec(random.uniform(800, 15000)),
        "fecha_compra": fecha(compra), "fecha_vencimiento": fecha(venc), "estado": "Pendiente",
        "fecha_pago": None, "metodo_pago": None, "referencia_pago": None,
    })

# ------------------------------------------------------------------ lotes (36)
lote = []
recibidas = [o for o in orden_compra if o["estado"] == "Recibido"]
for i in range(1, 37):
    o = random.choice(recibidas)
    d = random.choice([x for x in detalle_orden_compra if x["folio_orden"] == o["_id"]])
    entrada = datetime.fromisoformat(o["fecha_recepcion"]["$date"][:-1]).date()
    cad = HOY + timedelta(days=random.choice([3, 8, 12, 15, 20, 25, 45, 90, 180, 365]))
    lote.append({"_id": i, "id_lote": i, "producto_id": d["producto_id"], "orden_compra_id": o["_id"],
                 "numero_lote": f"L{entrada:%y%m}-{i:03d}", "cantidad_inicial": d["cantidad_recibida"],
                 "cantidad_actual": random.randint(1, d["cantidad_recibida"]), "fecha_entrada": fecha(entrada),
                 "fecha_caducidad": fecha(cad)})

# ------------------------------------------------------------------ mermas (30)
merma = []
TIPOS = ["Botella rota", "Caducado", "Mal estado", "Robo", "Daño en almacén", "Otro"]
for i in range(1, 31):
    p = random.choice(activos)
    cant = random.randint(1, 3)
    momento = datetime.combine(HOY - timedelta(days=random.randint(0, 45)), datetime.min.time()) + timedelta(hours=random.randint(9, 20))
    merma.append({"_id": i, "id_merma": i, "producto_id": p["_id"], "lote_id": None,
                  "empleado_registro_id": random.choice(encargados + almacen)["_id"], "inventario_fisico_id": None,
                  "cantidad": cant, "tipo_merma": random.choice(TIPOS),
                  "motivo_descripcion": "Registro de demostración", "fecha_hora": fh(min(momento, AHORA)),
                  "valor_merma": dec(Decimal(p["precio_venta"]["$numberDecimal"]) * cant)})

# ------------------------------------------------------------------ cortes de caja (30, días anteriores)
corte_caja = []
for i in range(1, 31):
    d = HOY - timedelta(days=(i + 1) // 2)
    turno = "Matutino" if i % 2 else "Vespertino"
    vs = [v for v in venta if v["estado"] == "Completada" and v["turno"] == turno and v["fecha_hora"]["$date"][:10] == d.isoformat()]
    por = {m: sum(Decimal(v["total"]["$numberDecimal"]) for v in vs if v["metodo_pago"] == m) for m in set(METODOS)}
    total = sum(por.values(), Decimal(0))
    devs = sum(Decimal(x["monto_devuelto"]["$numberDecimal"]) for x in devolucion
               if x["turno"] == turno and x["fecha_hora"]["$date"][:10] == d.isoformat() and x["metodo_devolucion"] == "Efectivo")
    esperado = Decimal(500) + por["Efectivo"] - devs
    diferencia = Decimal(random.choice([0, 0, 0, 0, -20, 10, -50]))
    caj = random.choice(cajeros)
    corte_caja.append({
        "_id": i, "id_corte": i, "fecha": fecha(d), "turno": turno, "empleado_cajero_id": caj["_id"],
        "empleado_encargado_id": random.choice(encargados)["_id"], "monto_inicial": dec(500),
        "ventas_efectivo": dec(por["Efectivo"]), "ventas_tarjeta_debito": dec(por["Tarjeta Débito"]),
        "ventas_tarjeta_credito": dec(por["Tarjeta Crédito"]), "ventas_transferencia": dec(por["Transferencia"]),
        "total_ventas": dec(total), "gastos_devoluciones": dec(devs), "monto_esperado": dec(esperado),
        "monto_fisico_real": dec(esperado + diferencia), "diferencia": dec(diferencia),
        "justificacion_diferencia": None if diferencia == 0 else "Diferencia de demostración",
        "estado": "Aprobado" if (diferencia == 0 or i > 4) else "Pendiente Revisión",
    })

# ------------------------------------------------------------------ inventario físico (30 semanas) + detalle
inventario_fisico, detalle_inventario_fisico = [], []
for i in range(1, 31):
    d = HOY - timedelta(weeks=31 - i)
    inventario_fisico.append({"_id": i, "id_inventario_fisico": i, "fecha": fecha(d), "semana": int(d.strftime("%V")),
                              "empleado_realizo_id": random.choice(almacen)["_id"],
                              "empleado_superviso_id": random.choice(encargados)["_id"],
                              "estado": "Pendiente Aprobación" if i == 30 else "Aprobado"})
    for p in random.sample(activos, 3):
        teorico = random.randint(10, 80)
        mermas = random.choice([0, 0, 1, 2])
        fisico = teorico - mermas + random.choice([0, 0, 0, -1, 1])
        dif = fisico - (teorico - mermas)
        detalle_inventario_fisico.append({
            "id_inventario_fisico": i, "producto_id": p["_id"], "stock_teorico": teorico, "mermas_semana": mermas,
            "stock_esperado": teorico - mermas, "stock_fisico": fisico, "diferencia": dif,
            "justificacion": None if dif == 0 else "Conteo de demostración",
            "estado": "Cuadrado" if dif == 0 else ("Faltante" if dif < 0 else "Sobrante")})

# ------------------------------------------------------------------ auditoría (derivada de los datos)
auditoria = []


def auditar(momento, emp_id, accion, tabla, reg, nuevo):
    usuario = next((e["usuario"] for e in empleado if e["_id"] == emp_id), "SYSTEM")
    auditoria.append({"fecha_hora": momento, "usuario_id": emp_id, "usuario": usuario, "accion": accion,
                      "tabla_afectada": tabla, "registro_afectado_id": str(reg), "valor_anterior": None,
                      "valor_nuevo": nuevo, "ip_address": "127.0.0.1"})


for v in venta:
    auditar(v["fecha_hora"], v["empleado_id"], "INSERT", "venta", v["_id"],
            f"Venta registrada | Total: ${v['total']['$numberDecimal']} | Método: {v['metodo_pago']}")
for x in devolucion:
    auditar(x["fecha_hora"], x["empleado_proceso_id"], "INSERT", "devolucion", x["_id"],
            f"Devolución procesada | Venta: {x['folio_venta_original']} | Monto: ${x['monto_devuelto']['$numberDecimal']} | Tipo: {x['tipo_operacion']}")
for m in merma:
    auditar(m["fecha_hora"], m["empleado_registro_id"], "INSERT", "merma", m["_id"],
            f"Merma registrada | Producto: {m['producto_id']} | Cantidad: {m['cantidad']} | Tipo: {m['tipo_merma']}")
for d in range(30, -1, -1):
    for e in random.sample(empleado[:28], 3):
        momento = datetime.combine(HOY - timedelta(days=d), datetime.min.time()) + timedelta(hours=random.randint(8, 20))
        auditar(fh(min(momento, AHORA)), e["_id"], "LOGIN", "empleado", e["_id"], f"Inicio de sesión exitoso - Rol: {e['rol']}")
auditoria.sort(key=lambda a: a["fecha_hora"]["$date"])
for i, a in enumerate(auditoria, 1):
    a["_id"] = i
    a["id_auditoria"] = i
    auditoria[i - 1] = {"_id": i, "id_auditoria": i, **{k: v for k, v in a.items() if k not in ("_id", "id_auditoria")}}

# ------------------------------------------------------------------ salida
COLECCIONES = {
    "categoria": categoria, "proveedor": proveedor, "producto": producto, "empleado": empleado,
    "venta": venta, "detalle_venta": detalle_venta, "devolucion": devolucion,
    "detalle_devolucion": detalle_devolucion, "orden_compra": orden_compra,
    "detalle_orden_compra": detalle_orden_compra, "cuenta_por_pagar": cuenta_por_pagar, "lote": lote,
    "merma": merma, "corte_caja": corte_caja, "inventario_fisico": inventario_fisico,
    "detalle_inventario_fisico": detalle_inventario_fisico, "auditoria": auditoria,
}


def main():
    if len(sys.argv) != 2:
        print(__doc__)
        sys.exit(1)
    salida = sys.argv[1]
    os.makedirs(salida, exist_ok=True)
    resumen = {}
    for nombre, docs in COLECCIONES.items():
        assert len(docs) >= 30, f"{nombre} tiene menos de 30 documentos"
        with open(os.path.join(salida, f"{nombre}.json"), "w", encoding="utf-8", newline="\n") as f:
            for d in docs:
                f.write(json.dumps(d, ensure_ascii=False) + "\n")
        resumen[nombre] = len(docs)
    with open(os.path.join(salida, "_resumen.json"), "w", encoding="utf-8") as f:
        json.dump(resumen, f, indent=2, ensure_ascii=False)
    for nombre, total in sorted(resumen.items()):
        print(f"{nombre:28s} {total:6d}")


if __name__ == "__main__":
    main()
