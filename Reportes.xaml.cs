using System;
using System.Data;
using MySqlConnector;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using System.IO;
using OfficeOpenXml;

namespace SistemaTienda
{
    public partial class ReportesWindow : Window
    {
        public ReportesWindow()
        {
            InitializeComponent();
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            ConfigurarPermisosPorRol();
            ConfigurarVisibilidadPestanas();
            CargarVentasHoy();
            CargarStockBajo();
            CargarTopProductos();
            CargarDevoluciones();
            CargarMermas();
            CargarCortesCaja();
            CargarProductosProximosCaducar();
            CargarComprasHoy();
        }

        private void ConfigurarVisibilidadPestanas()
        {
            string rol = SesionActual.Rol;

            tabVentas.Visibility = Visibility.Collapsed;
            tabInventario.Visibility = Visibility.Collapsed;
            tabDevoluciones.Visibility = Visibility.Collapsed;
            tabMermas.Visibility = Visibility.Collapsed;
            tabCortes.Visibility = Visibility.Collapsed;
            tabComprasPagadas.Visibility = Visibility.Collapsed;

            switch (rol)
            {
                case "Almacenista":
                    tabInventario.Visibility = Visibility.Visible;
                    tabMermas.Visibility = Visibility.Visible;
                    tabComprasPagadas.Visibility = Visibility.Visible;
                    tabInventario.IsSelected = true;
                    break;

                case "Encargado":
                    tabVentas.Visibility = Visibility.Visible;
                    tabDevoluciones.Visibility = Visibility.Visible;
                    tabMermas.Visibility = Visibility.Visible;
                    tabCortes.Visibility = Visibility.Visible;
                    tabVentas.IsSelected = true;
                    break;

                case "Administrador":
                    tabVentas.Visibility = Visibility.Visible;
                    tabInventario.Visibility = Visibility.Visible;
                    tabDevoluciones.Visibility = Visibility.Visible;
                    tabMermas.Visibility = Visibility.Visible;
                    tabCortes.Visibility = Visibility.Visible;
                    tabComprasPagadas.Visibility = Visibility.Visible;
                    tabVentas.IsSelected = true;
                    break;

                default:
                    tabVentas.Visibility = Visibility.Visible;
                    tabCortes.Visibility = Visibility.Visible;
                    tabVentas.IsSelected = true;
                    break;
            }
        }

        private void ConfigurarPermisosPorRol()
        {
            string rol = SesionActual.Rol;
            if (rol != "Administrador")
            {
                panelCaducar.Visibility = Visibility.Collapsed;
            }
        }

        // ========================================
        // COMPRAS PAGADAS
        // ========================================

        private void CargarComprasHoy()
        {
            DateTime hoy = DateTime.Today;
            dpCompraFechaInicio.SelectedDate = hoy;
            dpCompraFechaFin.SelectedDate = hoy;
            BuscarComprasPorFecha(hoy, hoy);
        }

        private void BuscarComprasPorFecha(DateTime fechaInicio, DateTime fechaFin)
        {
            try
            {
                var db = new DatabaseManager();

                string sql = @"
                    SELECT 
                        cp.orden_compra_id AS folio_orden,
                        p.nombre_comercial AS proveedor,
                        cp.fecha_compra,
                        cp.fecha_pago,
                        cp.monto,
                        cp.metodo_pago,
                        cp.referencia_pago
                    FROM cuenta_por_pagar cp
                    INNER JOIN proveedor p ON cp.proveedor_id = p.id_proveedor
                    WHERE cp.estado = 'Pagada'
                    AND DATE(cp.fecha_pago) BETWEEN @fecha_inicio AND @fecha_fin
                    ORDER BY cp.fecha_pago DESC";

                MySqlParameter[] parameters = {
                    new MySqlParameter("@fecha_inicio", fechaInicio.ToString("yyyy-MM-dd")),
                    new MySqlParameter("@fecha_fin", fechaFin.ToString("yyyy-MM-dd"))
                };

                var dataTable = db.ExecuteQuery(sql, parameters);
                dgComprasPagadas.ItemsSource = dataTable.DefaultView;
                CalcularEstadisticasCompras(dataTable);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar compras pagadas: {ex.Message}", "Error");
            }
        }

        private void CalcularEstadisticasCompras(DataTable compras)
        {
            if (compras.Rows.Count == 0)
            {
                txtTotalCompras.Text = "$0.00";
                txtNumeroCompras.Text = "0";
                txtProductosComprados.Text = "0";
                txtComprasCredito.Text = "$0.00";
                return;
            }

            try
            {
                var db = new DatabaseManager();
                DateTime fechaInicio = dpCompraFechaInicio.SelectedDate ?? DateTime.Today;
                DateTime fechaFin = dpCompraFechaFin.SelectedDate ?? DateTime.Today;

                decimal totalCompras = compras.AsEnumerable().Sum(row => Convert.ToDecimal(row["monto"]));
                int numeroCompras = compras.Rows.Count;

                decimal comprasCredito = compras.AsEnumerable()
                    .Where(row => row["metodo_pago"].ToString() == "Transferencia" || row["metodo_pago"].ToString() == "Cheque")
                    .Sum(row => Convert.ToDecimal(row["monto"]));

                string sqlProductos = @"
                    SELECT COALESCE(SUM(doc.cantidad_solicitada), 0) as total_productos
                    FROM detalle_orden_compra doc
                    INNER JOIN cuenta_por_pagar cp ON doc.folio_orden = cp.orden_compra_id
                    WHERE cp.estado = 'Pagada'
                    AND DATE(cp.fecha_pago) BETWEEN @fecha_inicio AND @fecha_fin";

                MySqlParameter[] parameters = {
                    new MySqlParameter("@fecha_inicio", fechaInicio.ToString("yyyy-MM-dd")),
                    new MySqlParameter("@fecha_fin", fechaFin.ToString("yyyy-MM-dd"))
                };

                object resultado = db.ExecuteScalar(sqlProductos, parameters);
                int productosComprados = resultado != null && resultado != DBNull.Value ? Convert.ToInt32(resultado) : 0;

                txtTotalCompras.Text = totalCompras.ToString("C2");
                txtNumeroCompras.Text = numeroCompras.ToString();
                txtProductosComprados.Text = productosComprados.ToString();
                txtComprasCredito.Text = comprasCredito.ToString("C2");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al calcular estadísticas de compras: {ex.Message}", "Error");
            }
        }

        private void MostrarDetallesCompra(string folioOrden)
        {
            try
            {
                var db = new DatabaseManager();

                string detallesSql = @"
                    SELECT 
                        p.nombre as producto,
                        doc.cantidad_solicitada,
                        doc.precio_unitario,
                        doc.subtotal_solicitado
                    FROM detalle_orden_compra doc
                    INNER JOIN producto p ON doc.producto_id = p.codigo_barras
                    WHERE doc.folio_orden = @folio
                    ORDER BY p.nombre";

                MySqlParameter[] detallesParams = { new MySqlParameter("@folio", folioOrden) };
                var dataTable = db.ExecuteQuery(detallesSql, detallesParams);

                if (dataTable.Rows.Count == 0)
                {
                    MessageBox.Show("No hay detalles para esta compra", "Sin Detalles");
                    return;
                }

                string mensaje = $"📋 DETALLE DE COMPRA #{folioOrden}\n";
                mensaje += "══════════════════════════════════════\n\n";
                decimal total = 0;
                int totalProductos = 0;

                foreach (DataRow row in dataTable.Rows)
                {
                    string producto = row["producto"].ToString();
                    int cantidad = Convert.ToInt32(row["cantidad_solicitada"]);
                    decimal precio = Convert.ToDecimal(row["precio_unitario"]);
                    decimal subtotal = Convert.ToDecimal(row["subtotal_solicitado"]);

                    mensaje += $"📦 {producto}\n";
                    mensaje += $"   Cantidad: {cantidad} unidades\n";
                    mensaje += $"   Precio: {precio:C2}\n";
                    mensaje += $"   Subtotal: {subtotal:C2}\n\n";
                    total += subtotal;
                    totalProductos += cantidad;
                }

                mensaje += "══════════════════════════════════════\n";
                mensaje += $"📊 Total productos: {totalProductos} unidades\n";
                mensaje += $"💰 TOTAL COMPRA: {total:C2}";

                MessageBox.Show(mensaje, $"Detalle Compra #{folioOrden}", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar detalles: {ex.Message}", "Error");
            }
        }

        private void BtnBuscarCompras_Click(object sender, RoutedEventArgs e)
        {
            if (dpCompraFechaInicio.SelectedDate == null || dpCompraFechaFin.SelectedDate == null)
            {
                MessageBox.Show("Seleccione ambas fechas", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            DateTime fechaInicio = dpCompraFechaInicio.SelectedDate.Value;
            DateTime fechaFin = dpCompraFechaFin.SelectedDate.Value;

            if (fechaInicio > fechaFin)
            {
                MessageBox.Show("La fecha de inicio no puede ser mayor a la fecha fin", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            BuscarComprasPorFecha(fechaInicio, fechaFin);
        }

        private void BtnComprasHoy_Click(object sender, RoutedEventArgs e)
        {
            CargarComprasHoy();
        }

        private void BtnExportarComprasExcel_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var saveFileDialog = new SaveFileDialog
                {
                    Filter = "Archivo Excel (*.xlsx)|*.xlsx",
                    FileName = $"Reporte_Compras_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx"
                };

                if (saveFileDialog.ShowDialog() == true)
                {
                    using (var package = new ExcelPackage())
                    {
                        var worksheet = package.Workbook.Worksheets.Add("Compras Pagadas");

                        worksheet.Cells[1, 1].Value = "REPORTE DE COMPRAS PAGADAS";
                        worksheet.Cells[1, 1, 1, 6].Merge = true;
                        worksheet.Cells[1, 1].Style.Font.Bold = true;
                        worksheet.Cells[1, 1].Style.Font.Size = 14;

                        worksheet.Cells[2, 1].Value = $"Período: {dpCompraFechaInicio.SelectedDate:dd/MM/yyyy} - {dpCompraFechaFin.SelectedDate:dd/MM/yyyy}";
                        worksheet.Cells[2, 1, 2, 6].Merge = true;

                        string[] headers = { "FOLIO", "PROVEEDOR", "FECHA COMPRA", "FECHA PAGO", "MONTO", "MÉTODO PAGO", "REFERENCIA" };
                        for (int i = 0; i < headers.Length; i++)
                        {
                            worksheet.Cells[4, i + 1].Value = headers[i];
                            worksheet.Cells[4, i + 1].Style.Font.Bold = true;
                        }

                        if (dgComprasPagadas.ItemsSource is DataView dataView)
                        {
                            int row = 5;
                            foreach (DataRowView item in dataView)
                            {
                                worksheet.Cells[row, 1].Value = item["folio_orden"];
                                worksheet.Cells[row, 2].Value = item["proveedor"];
                                worksheet.Cells[row, 3].Value = Convert.ToDateTime(item["fecha_compra"]).ToString("dd/MM/yyyy");
                                worksheet.Cells[row, 4].Value = Convert.ToDateTime(item["fecha_pago"]).ToString("dd/MM/yyyy");
                                worksheet.Cells[row, 5].Value = Convert.ToDecimal(item["monto"]);
                                worksheet.Cells[row, 5].Style.Numberformat.Format = "$#,##0.00";
                                worksheet.Cells[row, 6].Value = item["metodo_pago"];
                                worksheet.Cells[row, 7].Value = item["referencia_pago"];
                                row++;
                            }
                        }

                        worksheet.Cells[worksheet.Dimension.Address].AutoFitColumns();
                        package.SaveAs(new FileInfo(saveFileDialog.FileName));
                    }

                    MessageBox.Show($"✅ Reporte exportado exitosamente", "Éxito", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al exportar: {ex.Message}", "Error");
            }
        }

        private void BtnVerDetalleCompra_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button?.Tag != null)
            {
                MostrarDetallesCompra(button.Tag.ToString());
            }
        }

        // ========================================
        // VENTAS
        // ========================================
        private void CargarVentasHoy()
        {
            DateTime hoy = DateTime.Today;
            dpFechaInicio.SelectedDate = hoy;
            dpFechaFin.SelectedDate = hoy;
            BuscarVentasPorFecha(hoy, hoy);
        }

        private void BuscarVentasPorFecha(DateTime fechaInicio, DateTime fechaFin)
        {
            try
            {
                var db = new DatabaseManager();

                string sql = @"
                    SELECT 
                        v.folio_venta,
                        v.fecha_hora,
                        CONCAT(e.nombre, ' ', e.apellido_paterno) as empleado_nombre,
                        v.turno,
                        v.metodo_pago,
                        v.total,
                        v.pago_con,
                        v.cambio,
                        v.estado
                    FROM venta v
                    INNER JOIN empleado e ON v.empleado_id = e.id_empleado
                    WHERE DATE(v.fecha_hora) BETWEEN @fecha_inicio AND @fecha_fin
                    AND v.estado = 'Completada'
                    ORDER BY v.fecha_hora DESC";

                MySqlParameter[] parameters = {
                    new MySqlParameter("@fecha_inicio", fechaInicio.ToString("yyyy-MM-dd")),
                    new MySqlParameter("@fecha_fin", fechaFin.ToString("yyyy-MM-dd"))
                };

                var dataTable = db.ExecuteQuery(sql, parameters);

                dgVentas.ItemsSource = dataTable.DefaultView;
                CalcularEstadisticasVentas(dataTable, fechaInicio, fechaFin);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar ventas: {ex.Message}", "Error");
            }
        }

        private void CalcularEstadisticasVentas(DataTable ventas, DateTime fechaInicio, DateTime fechaFin)
        {
            if (ventas.Rows.Count == 0)
            {
                txtTotalVentas.Text = "$0.00";
                txtNumeroVentas.Text = "0";
                txtProductosVendidos.Text = "0";
                txtVentaPromedio.Text = "$0.00";
                txtEfectivo.Text = "$0.00";
                txtTarjetas.Text = "$0.00";
                return;
            }

            try
            {
                var db = new DatabaseManager();
                decimal totalVentas = ventas.AsEnumerable().Sum(row => Convert.ToDecimal(row["total"]));
                int numeroVentas = ventas.Rows.Count;

                decimal efectivo = ventas.AsEnumerable()
                    .Where(row => row["metodo_pago"].ToString() == "Efectivo")
                    .Sum(row => Convert.ToDecimal(row["total"]));

                decimal tarjetas = ventas.AsEnumerable()
                    .Where(row => row["metodo_pago"].ToString().Contains("Tarjeta"))
                    .Sum(row => Convert.ToDecimal(row["total"]));

                string sqlProductos = @"
                    SELECT COALESCE(SUM(dv.cantidad), 0) as total_productos
                    FROM detalle_venta dv
                    INNER JOIN venta v ON dv.folio_venta = v.folio_venta
                    WHERE DATE(v.fecha_hora) BETWEEN @fecha_inicio AND @fecha_fin
                    AND v.estado = 'Completada'";

                MySqlParameter[] parameters = {
                    new MySqlParameter("@fecha_inicio", fechaInicio.ToString("yyyy-MM-dd")),
                    new MySqlParameter("@fecha_fin", fechaFin.ToString("yyyy-MM-dd"))
                };

                object resultado = db.ExecuteScalar(sqlProductos, parameters);
                int productosVendidos = resultado != null && resultado != DBNull.Value ? Convert.ToInt32(resultado) : 0;
                decimal ventaPromedio = numeroVentas > 0 ? totalVentas / numeroVentas : 0;

                txtTotalVentas.Text = totalVentas.ToString("C2");
                txtNumeroVentas.Text = numeroVentas.ToString();
                txtProductosVendidos.Text = productosVendidos.ToString();
                txtVentaPromedio.Text = ventaPromedio.ToString("C2");
                txtEfectivo.Text = efectivo.ToString("C2");
                txtTarjetas.Text = tarjetas.ToString("C2");
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al calcular estadísticas: {ex.Message}", "Error");
            }
        }

        private void MostrarDetallesVenta(int folioVenta)
        {
            try
            {
                var db = new DatabaseManager();

                string detallesSql = @"
                    SELECT 
                        p.nombre as producto,
                        dv.cantidad,
                        dv.precio_unitario,
                        dv.subtotal
                    FROM detalle_venta dv
                    INNER JOIN producto p ON dv.producto_id = p.codigo_barras
                    WHERE dv.folio_venta = @folio
                    ORDER BY p.nombre";

                MySqlParameter[] detallesParams = { new MySqlParameter("@folio", folioVenta) };
                var dataTable = db.ExecuteQuery(detallesSql, detallesParams);

                if (dataTable.Rows.Count == 0)
                {
                    MessageBox.Show("No hay detalles para esta venta", "Sin Detalles");
                    return;
                }

                string mensaje = $"📋 DETALLE DE VENTA #{folioVenta}\n";
                mensaje += "══════════════════════════════════════\n\n";
                decimal total = 0;
                int totalProductos = 0;

                foreach (DataRow row in dataTable.Rows)
                {
                    string producto = row["producto"].ToString();
                    int cantidad = Convert.ToInt32(row["cantidad"]);
                    decimal precio = Convert.ToDecimal(row["precio_unitario"]);
                    decimal subtotal = Convert.ToDecimal(row["subtotal"]);

                    mensaje += $"📦 {producto}\n";
                    mensaje += $"   Cantidad: {cantidad} unidades\n";
                    mensaje += $"   Precio: {precio:C2}\n";
                    mensaje += $"   Subtotal: {subtotal:C2}\n\n";
                    total += subtotal;
                    totalProductos += cantidad;
                }

                mensaje += "══════════════════════════════════════\n";
                mensaje += $"📊 Total productos: {totalProductos} unidades\n";
                mensaje += $"💰 TOTAL VENTA: {total:C2}";

                MessageBox.Show(mensaje, $"Detalle Venta #{folioVenta}", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar detalles: {ex.Message}", "Error");
            }
        }

        // ========================================
        // INVENTARIO
        // ========================================
        private void CargarStockBajo()
        {
            try
            {
                var db = new DatabaseManager();
                string sql = @"
                    SELECT 
                        codigo_barras,
                        nombre,
                        stock_actual,
                        stock_minimo,
                        (stock_minimo - stock_actual) as cantidad_faltante
                    FROM producto
                    WHERE stock_actual <= stock_minimo
                    AND estatus = 'Activo'
                    ORDER BY cantidad_faltante DESC";

                var dt = db.ExecuteQuery(sql);
                dgStockBajo.ItemsSource = dt.DefaultView;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar stock bajo: {ex.Message}", "Error");
            }
        }

        private void CargarProductosProximosCaducar()
        {
            try
            {
                var db = new DatabaseManager();
                string sql = @"
                    SELECT 
                        p.nombre as producto,
                        l.numero_lote,
                        l.cantidad_actual,
                        l.fecha_caducidad,
                        DATEDIFF(l.fecha_caducidad, CURDATE()) as dias_restantes
                    FROM lote l
                    INNER JOIN producto p ON l.producto_id = p.codigo_barras
                    WHERE l.fecha_caducidad BETWEEN CURDATE() AND DATE_ADD(CURDATE(), INTERVAL 30 DAY)
                    AND l.cantidad_actual > 0
                    ORDER BY l.fecha_caducidad";

                var dt = db.ExecuteQuery(sql);
                dgProximosCaducar.ItemsSource = dt.DefaultView;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error cargando productos por caducar: {ex.Message}");
            }
        }

        private void CargarTopProductos()
        {
            try
            {
                var db = new DatabaseManager();
                string sql = @"
                    SELECT 
                        p.nombre,
                        SUM(dv.cantidad) as total_vendido,
                        SUM(dv.total) as ingresos_generados
                    FROM detalle_venta dv
                    INNER JOIN producto p ON dv.producto_id = p.codigo_barras
                    INNER JOIN venta v ON dv.folio_venta = v.folio_venta
                    WHERE v.estado = 'Completada'
                    AND DATE(v.fecha_hora) >= DATE_SUB(CURDATE(), INTERVAL 30 DAY)
                    GROUP BY p.nombre
                    ORDER BY total_vendido DESC
                    LIMIT 15";

                var dt = db.ExecuteQuery(sql);
                dgTopProductos.ItemsSource = dt.DefaultView;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar top productos: {ex.Message}", "Error");
            }
        }

        // ========================================
        // DEVOLUCIONES
        // ========================================
        private void CargarDevoluciones()
        {
            try
            {
                var db = new DatabaseManager();
                string sql = @"
                    SELECT 
                        d.folio_devolucion,
                        d.folio_venta_original,
                        d.fecha_hora,
                        CONCAT(e.nombre, ' ', e.apellido_paterno) as empleado_proceso,
                        d.metodo_devolucion,
                        d.monto_devuelto,
                        d.motivo,
                        d.tipo_operacion
                    FROM devolucion d
                    INNER JOIN empleado e ON d.empleado_proceso_id = e.id_empleado
                    ORDER BY d.fecha_hora DESC
                    LIMIT 100";

                var dt = db.ExecuteQuery(sql);
                dgDevoluciones.ItemsSource = dt.DefaultView;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar devoluciones: {ex.Message}", "Error");
            }
        }

        // ========================================
        // MERMAS
        // ========================================
        private void CargarMermas()
        {
            try
            {
                var db = new DatabaseManager();
                string sql = @"
                    SELECT 
                        m.id_merma,
                        m.fecha_hora,
                        p.nombre as producto_nombre,
                        m.cantidad,
                        m.tipo_merma,
                        m.valor_merma,
                        m.motivo_descripcion
                    FROM merma m
                    INNER JOIN producto p ON m.producto_id = p.codigo_barras
                    ORDER BY m.fecha_hora DESC
                    LIMIT 100";

                var dt = db.ExecuteQuery(sql);
                dgMermas.ItemsSource = dt.DefaultView;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar mermas: {ex.Message}", "Error");
            }
        }

        // ========================================
        // CORTES DE CAJA
        // ========================================
        private void CargarCortesCaja()
        {
            try
            {
                var db = new DatabaseManager();
                string sql = @"
                    SELECT 
                        c.id_corte,
                        c.fecha,
                        c.turno,
                        CONCAT(e.nombre, ' ', e.apellido_paterno) as cajero,
                        c.monto_inicial,
                        c.total_ventas,
                        c.monto_esperado,
                        c.monto_fisico_real,
                        c.diferencia,
                        c.estado
                    FROM corte_caja c
                    INNER JOIN empleado e ON c.empleado_cajero_id = e.id_empleado
                    ORDER BY c.fecha DESC, c.turno DESC
                    LIMIT 50";

                var dt = db.ExecuteQuery(sql);
                dgCortes.ItemsSource = dt.DefaultView;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar cortes: {ex.Message}", "Error");
            }
        }

        // ========================================
        // EVENTOS
        // ========================================
        private void BtnBuscarVentas_Click(object sender, RoutedEventArgs e)
        {
            if (dpFechaInicio.SelectedDate == null || dpFechaFin.SelectedDate == null)
            {
                MessageBox.Show("Seleccione ambas fechas", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            DateTime fechaInicio = dpFechaInicio.SelectedDate.Value;
            DateTime fechaFin = dpFechaFin.SelectedDate.Value;

            if (fechaInicio > fechaFin)
            {
                MessageBox.Show("La fecha de inicio no puede ser mayor a la fecha fin", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            BuscarVentasPorFecha(fechaInicio, fechaFin);
        }

        private void BtnVentasHoy_Click(object sender, RoutedEventArgs e)
        {
            CargarVentasHoy();
        }

        private void BtnLimpiarFiltros_Click(object sender, RoutedEventArgs e)
        {
            dpFechaInicio.SelectedDate = DateTime.Today;
            dpFechaFin.SelectedDate = DateTime.Today;
            CargarVentasHoy();
        }

        private void BtnVerDetalles_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button?.Tag != null && int.TryParse(button.Tag.ToString(), out int folio))
            {
                MostrarDetallesVenta(folio);
            }
        }

        // ========================================
        // NUEVO: Exportación multi-tab con fechas corregidas
        // ========================================
        private void BtnExportarExcel_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string tabActiva = "Ventas";
                DataView dataActiva = null;
                string[] headers = null;
                string[] columnas = null;
                string nombreArchivo = "Reporte";

                if (tabVentas.IsSelected && dgVentas.ItemsSource is DataView dvV)
                {
                    tabActiva = "Ventas";
                    dataActiva = dvV;
                    headers = new[] { "FOLIO", "FECHA/HORA", "EMPLEADO", "TURNO", "MÉTODO", "TOTAL" };
                    columnas = new[] { "folio_venta", "fecha_hora", "empleado_nombre", "turno", "metodo_pago", "total" };
                    nombreArchivo = "Reporte_Ventas";
                }
                else if (tabDevoluciones.IsSelected && dgDevoluciones.ItemsSource is DataView dvD)
                {
                    tabActiva = "Devoluciones";
                    dataActiva = dvD;
                    headers = new[] { "FOLIO", "VENTA ORIGINAL", "FECHA/HORA", "EMPLEADO", "MÉTODO", "MOTIVO", "MONTO" };
                    columnas = new[] { "folio_devolucion", "folio_venta_original", "fecha_hora", "empleado_proceso", "metodo_devolucion", "motivo", "monto_devuelto" };
                    nombreArchivo = "Reporte_Devoluciones";
                }
                else if (tabMermas.IsSelected && dgMermas.ItemsSource is DataView dvM)
                {
                    tabActiva = "Mermas";
                    dataActiva = dvM;
                    headers = new[] { "FECHA/HORA", "PRODUCTO", "CANTIDAD", "TIPO", "MOTIVO", "VALOR" };
                    columnas = new[] { "fecha_hora", "producto_nombre", "cantidad", "tipo_merma", "motivo_descripcion", "valor_merma" };
                    nombreArchivo = "Reporte_Mermas";
                }
                else if (tabCortes.IsSelected && dgCortes.ItemsSource is DataView dvC)
                {
                    tabActiva = "Cortes";
                    dataActiva = dvC;
                    headers = new[] { "FECHA", "CAJERO", "TURNO", "INICIAL", "VENTAS", "ESPERADO", "FÍSICO", "DIFERENCIA", "ESTADO" };
                    columnas = new[] { "fecha", "cajero", "turno", "monto_inicial", "total_ventas", "monto_esperado", "monto_fisico_real", "diferencia", "estado" };
                    nombreArchivo = "Reporte_Cortes";
                }
                else if (tabComprasPagadas.IsSelected && dgComprasPagadas.ItemsSource is DataView dvCP)
                {
                    tabActiva = "ComprasPagadas";
                    dataActiva = dvCP;
                    headers = new[] { "FOLIO", "PROVEEDOR", "FECHA COMPRA", "FECHA PAGO", "MÉTODO", "REFERENCIA", "MONTO" };
                    columnas = new[] { "folio_orden", "proveedor", "fecha_compra", "fecha_pago", "metodo_pago", "referencia_pago", "monto" };
                    nombreArchivo = "Reporte_Compras";
                }

                if (dataActiva == null || dataActiva.Count == 0)
                {
                    MessageBox.Show("No hay datos para exportar en esta pestaña.", "Sin datos",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var saveFileDialog = new SaveFileDialog
                {
                    Filter = "Archivo Excel (*.xlsx)|*.xlsx",
                    FileName = $"{nombreArchivo}_{DateTime.Now:yyyyMMdd_HHmmss}.xlsx"
                };

                if (saveFileDialog.ShowDialog() == true)
                {
                    using (var package = new ExcelPackage())
                    {
                        var ws = package.Workbook.Worksheets.Add(tabActiva);

                        ws.Cells[1, 1].Value = $"REPORTE DE {tabActiva.ToUpper()}";
                        ws.Cells[1, 1, 1, headers.Length].Merge = true;
                        ws.Cells[1, 1].Style.Font.Bold = true;
                        ws.Cells[1, 1].Style.Font.Size = 14;

                        string periodo = "Todos los registros";
                        if (dpFechaInicio?.SelectedDate != null && dpFechaFin?.SelectedDate != null)
                            periodo = $"Período: {dpFechaInicio.SelectedDate:dd/MM/yyyy} - {dpFechaFin.SelectedDate:dd/MM/yyyy}";
                        ws.Cells[2, 1].Value = periodo;
                        ws.Cells[2, 1, 2, headers.Length].Merge = true;

                        for (int i = 0; i < headers.Length; i++)
                        {
                            ws.Cells[4, i + 1].Value = headers[i];
                            ws.Cells[4, i + 1].Style.Font.Bold = true;
                        }

                        int row = 5;
                        foreach (DataRowView item in dataActiva)
                        {
                            for (int c = 0; c < columnas.Length; c++)
                            {
                                var val = item[columnas[c]];
                                if (val == DBNull.Value || val == null)
                                {
                                    ws.Cells[row, c + 1].Value = "";
                                }
                                else if (val is DateTime dt)
                                {
                                    ws.Cells[row, c + 1].Value = dt;
                                    string col = columnas[c].ToLower();
                                    if (col == "fecha" || col == "fecha_compra" || col == "fecha_pago")
                                        ws.Cells[row, c + 1].Style.Numberformat.Format = "dd/mm/yyyy";
                                    else
                                        ws.Cells[row, c + 1].Style.Numberformat.Format = "dd/mm/yyyy hh:mm:ss";
                                }
                                else if (val is decimal || val is double || val is float)
                                {
                                    ws.Cells[row, c + 1].Value = Convert.ToDecimal(val);
                                    string col = columnas[c].ToLower();
                                    if (col.Contains("total") || col.Contains("monto") || col.Contains("valor") ||
                                        col.Contains("inicial") || col.Contains("esperado") || col.Contains("fisico") ||
                                        col.Contains("diferencia"))
                                        ws.Cells[row, c + 1].Style.Numberformat.Format = "$#,##0.00";
                                }
                                else
                                {
                                    ws.Cells[row, c + 1].Value = val.ToString();
                                }
                            }
                            row++;
                        }

                        ws.Cells[ws.Dimension.Address].AutoFitColumns();
                        package.SaveAs(new FileInfo(saveFileDialog.FileName));
                    }

                    try
                    {
                        new DatabaseManager().RegistrarAuditoria(
                            SesionActual.IdEmpleado,
                            "EXPORT_EXCEL",
                            "reporte_" + tabActiva.ToLower(),
                            DateTime.Now.ToString("yyyyMMddHHmmss"),
                            null,
                            $"Exportó reporte de {tabActiva} con {dataActiva.Count} registros");
                    }
                    catch { }

                    MessageBox.Show($"✅ Reporte de {tabActiva} exportado exitosamente con {dataActiva.Count} registros",
                        "Éxito", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al exportar: {ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnVolverMenu_Click(object sender, RoutedEventArgs e)
        {
            if (this.Owner is MainWindow mainWindow)
                mainWindow.Show();
            this.Close();
        }

        // ========================================
        // NUEVO: Doble-clic en Devoluciones, Mermas y Cortes
        // ========================================
        private void DgDevoluciones_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (dgDevoluciones.SelectedItem is DataRowView drv)
                VerDetalleDevolucion(drv["folio_devolucion"]?.ToString());
        }

        private void DgMermas_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (dgMermas.SelectedItem is DataRowView drv)
                VerDetalleMerma(drv["fecha_hora"]?.ToString(), drv["producto_nombre"]?.ToString());
        }

        private void DgCortes_MouseDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (dgCortes.SelectedItem is DataRowView drv)
            {
                string estado = drv["estado"]?.ToString() ?? "";
                if (estado != "Pendiente Revisión")
                {
                    MessageBox.Show("Este corte ya está aprobado.", "Información",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var resp = MessageBox.Show(
                    $"¿Aprobar el corte del {Convert.ToDateTime(drv["fecha"]):dd/MM/yyyy} de {drv["cajero"]}?\n" +
                    $"Diferencia: {Convert.ToDecimal(drv["diferencia"]):C2}",
                    "Aprobar corte", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (resp != MessageBoxResult.Yes) return;

                try
                {
                    var db = new DatabaseManager();
                    int filas = db.ExecuteNonQuery(
                        @"UPDATE corte_caja SET estado = 'Aprobado'
                          WHERE fecha = @fecha AND empleado_cajero_id =
                            (SELECT id_empleado FROM empleado WHERE CONCAT(nombre, ' ', apellido_paterno) = @cajero LIMIT 1)
                            AND turno = @turno",
                        new MySqlParameter("@fecha", drv["fecha"]),
                        new MySqlParameter("@cajero", drv["cajero"]),
                        new MySqlParameter("@turno", drv["turno"]));

                    if (filas > 0)
                    {
                        db.RegistrarAuditoria(
                            SesionActual.IdEmpleado, "UPDATE", "corte_caja",
                            drv["fecha"]?.ToString(),
                            "Pendiente Revisión", "Aprobado");
                        MessageBox.Show("✅ Corte aprobado correctamente.", "Éxito",
                            MessageBoxButton.OK, MessageBoxImage.Information);
                        CargarCortesCaja();
                    }
                    else
                    {
                        MessageBox.Show("No se pudo aprobar el corte.", "Error");
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error: {ex.Message}", "Error");
                }
            }
        }

        private void VerDetalleDevolucion(string folio)
        {
            if (string.IsNullOrEmpty(folio)) return;
            try
            {
                var db = new DatabaseManager();
                var dt = db.ExecuteQuery(
                    @"SELECT p.nombre AS producto, dd.cantidad, dd.precio_unitario,
                             (dd.cantidad * dd.precio_unitario) AS subtotal,
                             '' as motivo_producto
                      FROM detalle_devolucion dd
                      INNER JOIN producto p ON dd.producto_id = p.codigo_barras
                      WHERE dd.folio_devolucion = @folio",
                    new MySqlParameter("@folio", folio));

                if (dt.Rows.Count == 0)
                {
                    MessageBox.Show("Sin productos asociados a esta devolución.", "Detalle vacío");
                    return;
                }

                var sb = new System.Text.StringBuilder();
                sb.AppendLine($"Folio: {folio}\n");
                sb.AppendLine($"{"Producto",-30} {"Cant.",-8} {"Precio",-12} {"Subtotal",-12}");
                sb.AppendLine(new string('-', 65));
                foreach (DataRow r in dt.Rows)
                {
                    sb.AppendLine($"{r["producto"]?.ToString()?.PadRight(30)} " +
                                  $"{r["cantidad"]?.ToString()?.PadRight(8)} " +
                                  $"{Convert.ToDecimal(r["precio_unitario"]):C2,-12} " +
                                  $"{Convert.ToDecimal(r["subtotal"]):C2}");
                }

                MessageBox.Show(sb.ToString(), $"Detalle de devolución {folio}",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al ver detalle: {ex.Message}", "Error");
            }
        }

        private void VerDetalleMerma(string fechaHora, string producto)
        {
            if (string.IsNullOrEmpty(producto)) return;
            try
            {
                var db = new DatabaseManager();
                var dt = db.ExecuteQuery(
                    @"SELECT m.fecha_hora, m.cantidad, m.tipo_merma, m.motivo_descripcion,
                             m.valor_merma, p.nombre AS producto,
                             e.nombre AS empleado_nombre, e.apellido_paterno, e.apellido_materno
                      FROM merma m
                      INNER JOIN producto p ON m.producto_id = p.codigo_barras
                      INNER JOIN empleado e ON m.empleado_registro_id = e.id_empleado
                      WHERE m.fecha_hora = @fh AND p.nombre = @prod
                      LIMIT 1",
                    new MySqlParameter("@fh", fechaHora),
                    new MySqlParameter("@prod", producto));

                if (dt.Rows.Count == 0)
                {
                    MessageBox.Show("No se pudo cargar el detalle.", "Sin datos");
                    return;
                }

                var r = dt.Rows[0];
                string detalle =
                    $"Producto: {r["producto"]}\n" +
                    $"Fecha: {Convert.ToDateTime(r["fecha_hora"]):dd/MM/yyyy HH:mm:ss}\n" +
                    $"Tipo: {r["tipo_merma"]}\n" +
                    $"Cantidad: {r["cantidad"]}\n" +
                    $"Valor de pérdida: {Convert.ToDecimal(r["valor_merma"]):C2}\n" +
                    $"Reportado por: {r["empleado_nombre"]} {r["apellido_paterno"]}\n\n" +
                    $"Motivo:\n{r["motivo_descripcion"]}";

                MessageBox.Show(detalle, "Detalle de merma",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al ver detalle: {ex.Message}", "Error");
            }
        }
    }
}