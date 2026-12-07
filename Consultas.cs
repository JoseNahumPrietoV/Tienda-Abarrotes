namespace SistemaTienda
{
    /// <summary>
    /// Fragmentos de consultas MongoDB que se repiten en varias ventanas.
    /// </summary>
    public static class Consultas
    {
        /// <summary>Productos activos con stock_actual &lt;= stock_minimo.</summary>
        public const string FiltroStockBajo =
            "{ estatus: 'Activo', $expr: { $lte: ['$stock_actual', '$stock_minimo'] } }";

        /// <summary>Lotes que caducan entre @0 y @1 (fechas inclusivas).</summary>
        public const string FiltroLotesPorCaducar15 =
            "{ fecha_caducidad: { $gte: @0, $lte: @1 } }";

        /// <summary>
        /// $group sobre ventas: número de ventas, total y desglose por método de pago
        /// (equivale a COUNT/SUM con CASE WHEN de la versión SQL).
        /// </summary>
        public const string ResumenVentasGroup = @"{ $group: {
            _id: null,
            total_ventas: { $sum: 1 },
            total_monto: { $sum: '$total' },
            efectivo: { $sum: { $cond: [ { $eq: ['$metodo_pago', 'Efectivo'] }, '$total', 0 ] } },
            tarjetas: { $sum: { $cond: [ { $regexMatch: { input: '$metodo_pago', regex: '^Tarjeta' } }, '$total', 0 ] } },
            transferencia: { $sum: { $cond: [ { $eq: ['$metodo_pago', 'Transferencia'] }, '$total', 0 ] } } } }";

        /// <summary>A partir de ventas: suma de unidades vendidas en sus detalles.</summary>
        public const string UnidadesVendidasPipeline = @"
            { $lookup: { from: 'detalle_venta', localField: 'folio_venta', foreignField: 'folio_venta', as: 'd' } },
            { $unwind: '$d' },
            { $group: { _id: null, total_productos: { $sum: '$d.cantidad' } } }";
    }
}
