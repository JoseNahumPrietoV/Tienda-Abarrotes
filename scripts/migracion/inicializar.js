// Inicializa la base licoreria_db en MongoDB después de importar los datos:
//   1. Índices (equivalentes a las llaves primarias compuestas y KEY de MySQL)
//   2. Contadores para reemplazar AUTO_INCREMENT
//   3. Vistas (equivalentes a las vistas v_* de MySQL)
//
// Uso: mongosh licoreria_db inicializar.js
//
// Convención de fechas: las fechas/horas se guardan con la hora local de la tienda
// marcada como UTC (igual que DATETIME de MySQL, que no tiene zona horaria).
// Por eso "hoy" se calcula con la fecha local de America/Mexico_City.

const TZ = "America/Mexico_City";

// ---------------------------------------------------------------- 1. Índices
db.producto.createIndex({ nombre: 1 });
db.producto.createIndex({ categoria_id: 1 });
db.producto.createIndex({ estatus: 1 });
db.empleado.createIndex({ usuario: 1 }, { unique: true });
db.venta.createIndex({ fecha_hora: -1 });
db.venta.createIndex({ empleado_id: 1 });
db.detalle_venta.createIndex({ folio_venta: 1, producto_id: 1 }, { unique: true });
db.detalle_venta.createIndex({ producto_id: 1 });
db.orden_compra.createIndex({ proveedor_id: 1 });
db.orden_compra.createIndex({ estado: 1 });
db.detalle_orden_compra.createIndex({ folio_orden: 1, producto_id: 1 }, { unique: true });
db.devolucion.createIndex({ folio_venta_original: 1 });
db.detalle_devolucion.createIndex({ folio_devolucion: 1, producto_id: 1 }, { unique: true });
db.detalle_inventario_fisico.createIndex({ id_inventario_fisico: 1, producto_id: 1 }, { unique: true });
db.cuenta_por_pagar.createIndex({ estado: 1, fecha_vencimiento: 1 });
db.corte_caja.createIndex({ fecha: -1 });
db.corte_caja.createIndex({ empleado_cajero_id: 1 });
db.merma.createIndex({ fecha_hora: -1 });
db.lote.createIndex({ producto_id: 1 });
db.auditoria.createIndex({ fecha_hora: -1 });
db.auditoria.createIndex({ tabla_afectada: 1 });

// ---------------------------------------------------------------- 2. Contadores
const autoIncrement = {
  auditoria: "id_auditoria",
  categoria: "id_categoria",
  corte_caja: "id_corte",
  cuenta_por_pagar: "id_cuenta",
  empleado: "id_empleado",
  inventario_fisico: "id_inventario_fisico",
  lote: "id_lote",
  merma: "id_merma",
  proveedor: "id_proveedor",
  venta: "folio_venta",
};
for (const [coleccion, campo] of Object.entries(autoIncrement)) {
  const max = db[coleccion].find({}, { [campo]: 1 }).sort({ [campo]: -1 }).limit(1).toArray();
  const seq = max.length ? max[0][campo] : 0;
  // $set (no $max): las colecciones se acaban de reimportar desde el dump, así que el
  // máximo id de los datos es el valor correcto aunque el contador tuviera un número
  // mayor de una ejecución anterior.
  db.contadores.updateOne({ _id: coleccion }, { $set: { seq: seq } }, { upsert: true });
}

// ---------------------------------------------------------------- 3. Vistas
const hoy = {
  $dateFromParts: {
    year: { $year: { date: "$$NOW", timezone: TZ } },
    month: { $month: { date: "$$NOW", timezone: TZ } },
    day: { $dayOfMonth: { date: "$$NOW", timezone: TZ } },
  },
};
const dias = (desde, hasta) => ({ $dateDiff: { startDate: desde, endDate: hasta, unit: "day" } });
const lookupProveedor = [
  { $lookup: { from: "proveedor", localField: "proveedor_id", foreignField: "_id", as: "p" } },
  { $set: { proveedor: { $first: "$p.nombre_comercial" } } },
];

function vista(nombre, coleccion, pipeline) {
  db.getCollection(nombre).drop();
  db.createView(nombre, coleccion, pipeline);
}

vista("v_cuentas_pagadas", "cuenta_por_pagar", [
  { $match: { estado: "Pagada" } },
  ...lookupProveedor,
  { $project: {
      _id: 0, id_cuenta: 1, proveedor: 1, monto: 1, fecha_compra: 1, fecha_vencimiento: 1, fecha_pago: 1,
      dias_diferencia: dias("$fecha_vencimiento", "$fecha_pago"),
      estado_pago: { $cond: [{ $lte: ["$fecha_pago", "$fecha_vencimiento"] }, "A tiempo", "Retrasado"] },
      metodo_pago: 1, referencia_pago: 1 } },
  { $sort: { fecha_pago: -1 } },
]);

vista("v_cuentas_pendientes", "cuenta_por_pagar", [
  { $match: { estado: "Pendiente" } },
  ...lookupProveedor,
  { $set: { dias_para_vencer: dias(hoy, "$fecha_vencimiento") } },
  { $project: {
      _id: 0, id_cuenta: 1, orden_compra_id: 1, proveedor: 1, monto: 1, fecha_vencimiento: 1, dias_para_vencer: 1,
      prioridad: { $switch: { branches: [
        { case: { $lt: ["$dias_para_vencer", 0] }, then: "VENCIDA" },
        { case: { $eq: ["$dias_para_vencer", 0] }, then: "VENCE HOY" },
        { case: { $lte: ["$dias_para_vencer", 3] }, then: "URGENTE" },
        { case: { $lte: ["$dias_para_vencer", 7] }, then: "PRÓXIMA" },
      ], default: "VIGENTE" } } } },
  { $sort: { fecha_vencimiento: 1 } },
]);

vista("v_cuentas_por_vencer", "cuenta_por_pagar", [
  { $match: { estado: "Pendiente" } },
  { $set: { dias_restantes: dias(hoy, "$fecha_vencimiento") } },
  { $match: { dias_restantes: { $gte: 0, $lte: 7 } } },
  ...lookupProveedor,
  { $project: { _id: 0, id_cuenta: 1, proveedor: 1, monto: 1, fecha_vencimiento: 1, dias_restantes: 1, estado: 1 } },
  { $sort: { fecha_vencimiento: 1 } },
]);

vista("v_cuentas_vencidas", "cuenta_por_pagar", [
  { $match: { estado: "Pendiente" } },
  { $set: { dias_vencidos: dias("$fecha_vencimiento", hoy) } },
  { $match: { dias_vencidos: { $gt: 0 } } },
  ...lookupProveedor,
  { $project: { _id: 0, id_cuenta: 1, proveedor: 1, monto: 1, fecha_vencimiento: 1, dias_vencidos: 1, estado: 1 } },
  { $sort: { fecha_vencimiento: 1 } },
]);

vista("v_productos_proximos_caducar", "lote", [
  { $match: { fecha_caducidad: { $ne: null }, cantidad_actual: { $gt: 0 } } },
  { $set: { dias_restantes: dias(hoy, "$fecha_caducidad") } },
  { $match: { dias_restantes: { $gte: 0, $lte: 30 } } },
  { $lookup: { from: "producto", localField: "producto_id", foreignField: "_id", as: "p" } },
  { $project: { _id: 0, id_lote: 1, codigo_barras: { $first: "$p.codigo_barras" }, producto: { $first: "$p.nombre" },
      numero_lote: 1, cantidad_actual: 1, fecha_caducidad: 1, dias_restantes: 1 } },
  { $sort: { fecha_caducidad: 1 } },
]);

vista("v_productos_stock_bajo", "producto", [
  { $match: { estatus: "Activo", $expr: { $lte: ["$stock_actual", "$stock_minimo"] } } },
  { $lookup: { from: "categoria", localField: "categoria_id", foreignField: "_id", as: "c" } },
  { $unwind: "$c" },
  { $set: { cantidad_sugerida: { $max: [{ $subtract: ["$stock_maximo", "$stock_actual"] }, "$stock_minimo"] } } },
  { $project: {
      _id: 0, codigo_barras: 1, nombre_producto: "$nombre", categoria_id: 1, categoria: "$c.nombre",
      precio_compra: 1, stock_actual: 1, stock_minimo: 1, stock_maximo: 1,
      cantidad_faltante: { $subtract: ["$stock_minimo", "$stock_actual"] },
      cantidad_sugerida: 1,
      subtotal_estimado: { $multiply: ["$cantidad_sugerida", "$precio_compra"] },
      estado_stock: { $switch: { branches: [
        { case: { $eq: ["$stock_actual", 0] }, then: "AGOTADO" },
        { case: { $lt: ["$stock_actual", { $multiply: ["$stock_minimo", 0.5] }] }, then: "CRÍTICO" },
        { case: { $lte: ["$stock_actual", "$stock_minimo"] }, then: "BAJO" },
      ], default: "OK" } },
      orden: { $switch: { branches: [
        { case: { $eq: ["$stock_actual", 0] }, then: 1 },
        { case: { $lt: ["$stock_actual", { $multiply: ["$stock_minimo", 0.5] }] }, then: 2 },
      ], default: 3 } } } },
  { $sort: { orden: 1, cantidad_faltante: -1 } },
  { $unset: "orden" },
]);

vista("v_ventas_hoy", "venta", [
  { $match: { $expr: { $eq: [{ $dateTrunc: { date: "$fecha_hora", unit: "day" } }, hoy] } } },
  { $lookup: { from: "empleado", localField: "empleado_id", foreignField: "_id", as: "e" } },
  { $unwind: "$e" },
  { $project: { _id: 0, folio_venta: 1, fecha_hora: 1, cajero: { $concat: ["$e.nombre", " ", "$e.apellido_paterno"] },
      turno: 1, total: 1, metodo_pago: 1, estado: 1 } },
]);

print("Índices, contadores y vistas listos.");
