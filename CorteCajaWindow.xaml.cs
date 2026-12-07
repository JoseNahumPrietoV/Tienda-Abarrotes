using MySqlConnector;
using OfficeOpenXml;
using System;
using System.Data;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace SistemaTienda
{
    public partial class CorteCajaWindow : Window
    {
        private DatabaseManager db;
        private decimal fondoInicial = 500.00m;

        // Ventas
        private decimal ventasEfectivo = 0;
        private decimal ventasTarjetaDebito = 0;
        private decimal ventasTarjetaCredito = 0;
        private decimal ventasTransferencia = 0;
        private int cantVentasEfectivo = 0;
        private int cantVentasTarjeta = 0;
        private int cantVentasTransferencia = 0;

        // Devoluciones
        private decimal devEfectivo = 0;
        private decimal devTarjetaDebito = 0;
        private decimal devTarjetaCredito = 0;
        private decimal devTransferencia = 0;
        private decimal totalDevoluciones = 0;

        public CorteCajaWindow()
        {
            InitializeComponent();
            db = new DatabaseManager();
            CargarDatosCorte();
        }

        private void CargarDatosCorte()
        {
            try
            {
                // Información del cajero
                txtInfoCajero.Text = $"Cajero: {SesionActual.NombreCompleto} | " +
                                    $"Turno: {SesionActual.Turno} | " +
                                    $"Fecha: {DateTime.Now:dd/MM/yyyy}";

                CargarVentas();
                CargarDevoluciones();
                CalcularTotales();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"❌ Error al cargar datos del corte:\n\n{ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ========================================
        // CARGAR VENTAS
        // ========================================
        private void CargarVentas()
        {
            try
            {
                string sqlVentas = @"
                    SELECT 
                        folio_venta,
                        DATE_FORMAT(fecha_hora, '%H:%i') as hora,
                        metodo_pago,
                        total
                    FROM venta
                    WHERE empleado_id = @empleado_id
                    AND turno = @turno
                    AND DATE(fecha_hora) = CURDATE()
                    AND estado = 'Completada'
                    ORDER BY folio_venta";

                MySqlParameter[] parametros = {
                    new MySqlParameter("@empleado_id", SesionActual.IdEmpleado),
                    new MySqlParameter("@turno", SesionActual.Turno)
                };

                DataTable dtVentas = db.ExecuteQuery(sqlVentas, parametros);
                dgVentas.ItemsSource = dtVentas.DefaultView;

                if (dtVentas.Rows.Count == 0)
                {
                    MessageBox.Show("⚠️ No se encontraron ventas para este turno\n\n" +
                                   $"Cajero: {SesionActual.NombreCompleto}\n" +
                                   $"Turno: {SesionActual.Turno}\n" +
                                   $"Fecha: {DateTime.Now:dd/MM/yyyy}",
                                   "Sin Ventas", MessageBoxButton.OK, MessageBoxImage.Information);
                }

                // Calcular totales por método de pago
                foreach (DataRow row in dtVentas.Rows)
                {
                    string metodo = row["metodo_pago"].ToString().Trim();
                    decimal total = Convert.ToDecimal(row["total"]);

                    switch (metodo)
                    {
                        case "Efectivo":
                            ventasEfectivo += total;
                            cantVentasEfectivo++;
                            break;
                        case "Tarjeta Débito":
                            ventasTarjetaDebito += total;
                            cantVentasTarjeta++;
                            break;
                        case "Tarjeta Crédito":
                            ventasTarjetaCredito += total;
                            cantVentasTarjeta++;
                            break;
                        case "Transferencia":
                            ventasTransferencia += total;
                            cantVentasTransferencia++;
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar ventas:\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ========================================
        // CARGAR DEVOLUCIONES
        // ========================================
        private void CargarDevoluciones()
        {
            try
            {
                string sql = @"
                    SELECT 
                        d.folio_devolucion,
                        d.folio_venta_original,
                        d.fecha_hora,
                        d.tipo_operacion,
                        d.metodo_devolucion,
                        d.monto_devuelto,
                        d.motivo
                    FROM devolucion d
                    WHERE d.empleado_proceso_id = @empleado_id
                    AND d.turno = @turno
                    AND DATE(d.fecha_hora) = CURDATE()
                    ORDER BY d.fecha_hora DESC";

                MySqlParameter[] parametros = {
                    new MySqlParameter("@empleado_id", SesionActual.IdEmpleado),
                    new MySqlParameter("@turno", SesionActual.Turno)
                };

                DataTable dtDevoluciones = db.ExecuteQuery(sql, parametros);
                dgDevoluciones.ItemsSource = dtDevoluciones.DefaultView;

                // Calcular totales de devoluciones por método
                foreach (DataRow row in dtDevoluciones.Rows)
                {
                    string metodo = row["metodo_devolucion"].ToString().Trim();
                    decimal monto = Convert.ToDecimal(row["monto_devuelto"]);

                    switch (metodo)
                    {
                        case "Efectivo":
                            devEfectivo += monto;
                            break;
                        case "Tarjeta Débito":
                            devTarjetaDebito += monto;
                            break;
                        case "Tarjeta Crédito":
                            devTarjetaCredito += monto;
                            break;
                        case "Transferencia":
                            devTransferencia += monto;
                            break;
                    }
                }

                totalDevoluciones = devEfectivo + devTarjetaDebito + devTarjetaCredito + devTransferencia;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar devoluciones:\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ========================================
        // CALCULAR TOTALES
        // ========================================
        private void CalcularTotales()
        {
            // Fondo inicial
            txtFondoInicial.Text = fondoInicial.ToString("C2");

            // VENTAS
            txtVentasEfectivoCant.Text = cantVentasEfectivo.ToString();
            txtVentasEfectivo.Text = ventasEfectivo.ToString("C2");

            txtVentasTarjetaCant.Text = cantVentasTarjeta.ToString();
            decimal ventasTarjetaTotal = ventasTarjetaDebito + ventasTarjetaCredito;
            txtVentasTarjeta.Text = ventasTarjetaTotal.ToString("C2");

            txtVentasTransferenciaCant.Text = cantVentasTransferencia.ToString();
            txtVentasTransferencia.Text = ventasTransferencia.ToString("C2");

            // DEVOLUCIONES
            txtDevolucionesEfectivo.Text = devEfectivo.ToString("C2");
            decimal devTarjetaTotal = devTarjetaDebito + devTarjetaCredito;
            txtDevolucionesTarjeta.Text = devTarjetaTotal.ToString("C2");
            txtDevolucionesTransferencia.Text = devTransferencia.ToString("C2");
            txtDevoluciones.Text = totalDevoluciones.ToString("C2");

            // TOTALES GENERALES
            int totalVentasCant = cantVentasEfectivo + cantVentasTarjeta + cantVentasTransferencia;
            decimal totalVentas = ventasEfectivo + ventasTarjetaTotal + ventasTransferencia;
            decimal totalGeneral = totalVentas - totalDevoluciones;

            txtVentasTotalesCant.Text = totalVentasCant.ToString();
            txtTotalGeneral.Text = totalGeneral.ToString("C2");

            // MONTO ESPERADO EN EFECTIVO
            decimal montoEsperado = fondoInicial + ventasEfectivo - devEfectivo;
            txtMontoEsperado.Text = montoEsperado.ToString("C2");
        }

        // ========================================
        // CALCULAR DIFERENCIA
        // ========================================
        private void TxtEfectivoReal_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        {
            if (txtDiferencia == null) return;
            if (decimal.TryParse(txtEfectivoReal.Text, out decimal efectivoReal))
            {
                // Calcular monto esperado: Fondo inicial + Ventas Efectivo - Devoluciones Efectivo
                decimal montoEsperado = fondoInicial + ventasEfectivo - devEfectivo;
                decimal diferencia = efectivoReal - montoEsperado;

                txtDiferencia.Text = diferencia.ToString("C2");

                // Cambiar color según diferencia
                if (diferencia == 0)
                {
                    borderDiferencia.Background = new SolidColorBrush(Color.FromRgb(232, 248, 245));
                    txtDiferencia.Foreground = new SolidColorBrush(Color.FromRgb(39, 174, 96));
                    pnlJustificacion.Visibility = Visibility.Collapsed;
                }
                else if (diferencia > 0)
                {
                    borderDiferencia.Background = new SolidColorBrush(Color.FromRgb(254, 245, 231));
                    txtDiferencia.Foreground = new SolidColorBrush(Color.FromRgb(243, 156, 18));
                    pnlJustificacion.Visibility = Visibility.Visible;
                }
                else
                {
                    borderDiferencia.Background = new SolidColorBrush(Color.FromRgb(250, 219, 216));
                    txtDiferencia.Foreground = new SolidColorBrush(Color.FromRgb(231, 76, 60));
                    pnlJustificacion.Visibility = Visibility.Visible;
                }
            }
        }

        // ========================================
        // EXPORTAR A EXCEL
        // ========================================
        private void BtnExportarExcel_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(txtEfectivoReal.Text))
                {
                    MessageBox.Show("Debes ingresar el efectivo físico contado",
                        "Falta Información", MessageBoxButton.OK, MessageBoxImage.Warning);
                    txtEfectivoReal.Focus();
                    return;
                }

                ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

                using (var package = new ExcelPackage())
                {
                    // HOJA 1: RESUMEN
                    var wsResumen = package.Workbook.Worksheets.Add("Resumen");

                    wsResumen.Cells["A1"].Value = "CORTE DE CAJA";
                    wsResumen.Cells["A1:D1"].Merge = true;
                    wsResumen.Cells["A1"].Style.Font.Size = 16;
                    wsResumen.Cells["A1"].Style.Font.Bold = true;

                    wsResumen.Cells["A3"].Value = "Cajero:";
                    wsResumen.Cells["B3"].Value = SesionActual.NombreCompleto;
                    wsResumen.Cells["A4"].Value = "Turno:";
                    wsResumen.Cells["B4"].Value = SesionActual.Turno;
                    wsResumen.Cells["A5"].Value = "Fecha:";
                    wsResumen.Cells["B5"].Value = DateTime.Now.ToString("dd/MM/yyyy HH:mm");

                    wsResumen.Cells["A7"].Value = "RESUMEN POR MÉTODO DE PAGO";
                    wsResumen.Cells["A7"].Style.Font.Bold = true;

                    wsResumen.Cells["A9"].Value = "Fondo Inicial:";
                    wsResumen.Cells["B9"].Value = fondoInicial;
                    wsResumen.Cells["B9"].Style.Numberformat.Format = "$#,##0.00";

                    wsResumen.Cells["A11"].Value = "VENTAS";
                    wsResumen.Cells["A11"].Style.Font.Bold = true;
                    wsResumen.Cells["A12"].Value = "Efectivo:";
                    wsResumen.Cells["B12"].Value = ventasEfectivo;
                    wsResumen.Cells["B12"].Style.Numberformat.Format = "$#,##0.00";
                    wsResumen.Cells["C12"].Value = $"({cantVentasEfectivo} ventas)";

                    wsResumen.Cells["A13"].Value = "Tarjeta Débito:";
                    wsResumen.Cells["B13"].Value = ventasTarjetaDebito;
                    wsResumen.Cells["B13"].Style.Numberformat.Format = "$#,##0.00";

                    wsResumen.Cells["A14"].Value = "Tarjeta Crédito:";
                    wsResumen.Cells["B14"].Value = ventasTarjetaCredito;
                    wsResumen.Cells["B14"].Style.Numberformat.Format = "$#,##0.00";

                    wsResumen.Cells["A15"].Value = "Transferencia:";
                    wsResumen.Cells["B15"].Value = ventasTransferencia;
                    wsResumen.Cells["B15"].Style.Numberformat.Format = "$#,##0.00";

                    wsResumen.Cells["A17"].Value = "DEVOLUCIONES";
                    wsResumen.Cells["A17"].Style.Font.Bold = true;
                    wsResumen.Cells["A18"].Value = "Efectivo:";
                    wsResumen.Cells["B18"].Value = devEfectivo;
                    wsResumen.Cells["B18"].Style.Numberformat.Format = "$#,##0.00";

                    wsResumen.Cells["A19"].Value = "Tarjeta:";
                    wsResumen.Cells["B19"].Value = devTarjetaDebito + devTarjetaCredito;
                    wsResumen.Cells["B19"].Style.Numberformat.Format = "$#,##0.00";

                    wsResumen.Cells["A20"].Value = "Transferencia:";
                    wsResumen.Cells["B20"].Value = devTransferencia;
                    wsResumen.Cells["B20"].Style.Numberformat.Format = "$#,##0.00";

                    decimal totalVentas = ventasEfectivo + ventasTarjetaDebito + ventasTarjetaCredito + ventasTransferencia;
                    decimal totalGeneral = totalVentas - totalDevoluciones;

                    wsResumen.Cells["A22"].Value = "TOTAL GENERAL:";
                    wsResumen.Cells["A22"].Style.Font.Bold = true;
                    wsResumen.Cells["B22"].Value = totalGeneral;
                    wsResumen.Cells["B22"].Style.Numberformat.Format = "$#,##0.00";
                    wsResumen.Cells["B22"].Style.Font.Bold = true;

                    // CUADRE DE EFECTIVO
                    wsResumen.Cells["A24"].Value = "CUADRE DE EFECTIVO";
                    wsResumen.Cells["A24"].Style.Font.Bold = true;

                    decimal montoEsperado = fondoInicial + ventasEfectivo - devEfectivo;
                    decimal efectivoReal = decimal.Parse(txtEfectivoReal.Text);
                    decimal diferencia = efectivoReal - montoEsperado;

                    wsResumen.Cells["A25"].Value = "Esperado:";
                    wsResumen.Cells["B25"].Value = montoEsperado;
                    wsResumen.Cells["B25"].Style.Numberformat.Format = "$#,##0.00";

                    wsResumen.Cells["A26"].Value = "Real:";
                    wsResumen.Cells["B26"].Value = efectivoReal;
                    wsResumen.Cells["B26"].Style.Numberformat.Format = "$#,##0.00";

                    wsResumen.Cells["A27"].Value = "Diferencia:";
                    wsResumen.Cells["B27"].Value = diferencia;
                    wsResumen.Cells["B27"].Style.Numberformat.Format = "$#,##0.00";

                    if (!string.IsNullOrWhiteSpace(txtJustificacion.Text))
                    {
                        wsResumen.Cells["A29"].Value = "Justificación:";
                        wsResumen.Cells["A30"].Value = txtJustificacion.Text;
                        wsResumen.Cells["A30:D30"].Merge = true;
                    }

                    wsResumen.Columns[1].Width = 20;
                    wsResumen.Columns[2].Width = 15;
                    wsResumen.Columns[3].Width = 20;

                    // HOJA 2: DETALLE DE VENTAS
                    var wsDetalle = package.Workbook.Worksheets.Add("Detalle Ventas");
                    wsDetalle.Cells["A1"].Value = "DETALLE DE VENTAS";
                    wsDetalle.Cells["A1:D1"].Merge = true;
                    wsDetalle.Cells["A1"].Style.Font.Bold = true;

                    wsDetalle.Cells["A3"].Value = "Folio";
                    wsDetalle.Cells["B3"].Value = "Hora";
                    wsDetalle.Cells["C3"].Value = "Método de Pago";
                    wsDetalle.Cells["D3"].Value = "Total";
                    wsDetalle.Cells["A3:D3"].Style.Font.Bold = true;

                    var ventas = dgVentas.ItemsSource as DataView;
                    if (ventas != null)
                    {
                        int row = 4;
                        foreach (DataRowView item in ventas)
                        {
                            wsDetalle.Cells[$"A{row}"].Value = item["folio_venta"];
                            wsDetalle.Cells[$"B{row}"].Value = item["hora"];
                            wsDetalle.Cells[$"C{row}"].Value = item["metodo_pago"];
                            wsDetalle.Cells[$"D{row}"].Value = Convert.ToDecimal(item["total"]);
                            wsDetalle.Cells[$"D{row}"].Style.Numberformat.Format = "$#,##0.00";
                            row++;
                        }
                    }

                    // HOJA 3: DEVOLUCIONES
                    var wsDevoluciones = package.Workbook.Worksheets.Add("Devoluciones");
                    wsDevoluciones.Cells["A1"].Value = "DETALLE DE DEVOLUCIONES";
                    wsDevoluciones.Cells["A1:G1"].Merge = true;
                    wsDevoluciones.Cells["A1"].Style.Font.Bold = true;

                    wsDevoluciones.Cells["A3"].Value = "Folio Dev";
                    wsDevoluciones.Cells["B3"].Value = "Folio Venta";
                    wsDevoluciones.Cells["C3"].Value = "Hora";
                    wsDevoluciones.Cells["D3"].Value = "Tipo";
                    wsDevoluciones.Cells["E3"].Value = "Método";
                    wsDevoluciones.Cells["F3"].Value = "Monto";
                    wsDevoluciones.Cells["G3"].Value = "Motivo";
                    wsDevoluciones.Cells["A3:G3"].Style.Font.Bold = true;

                    var devoluciones = dgDevoluciones.ItemsSource as DataView;
                    if (devoluciones != null)
                    {
                        int row = 4;
                        foreach (DataRowView item in devoluciones)
                        {
                            wsDevoluciones.Cells[$"A{row}"].Value = item["folio_devolucion"];
                            wsDevoluciones.Cells[$"B{row}"].Value = item["folio_venta_original"];
                            wsDevoluciones.Cells[$"C{row}"].Value = Convert.ToDateTime(item["fecha_hora"]).ToString("HH:mm");
                            wsDevoluciones.Cells[$"D{row}"].Value = item["tipo_operacion"];
                            wsDevoluciones.Cells[$"E{row}"].Value = item["metodo_devolucion"];
                            wsDevoluciones.Cells[$"F{row}"].Value = Convert.ToDecimal(item["monto_devuelto"]);
                            wsDevoluciones.Cells[$"F{row}"].Style.Numberformat.Format = "$#,##0.00";
                            wsDevoluciones.Cells[$"G{row}"].Value = item["motivo"];
                            row++;
                        }
                    }

                    // Guardar archivo
                    string fileName = $"CorteCaja_{SesionActual.NombreCompleto.Replace(" ", "")}_{DateTime.Now:yyyyMMdd_HHmm}.xlsx";
                    string desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
                    string filePath = Path.Combine(desktopPath, fileName);

                    // ✅ APLICAR CONTRASEÑA AL ARCHIVO
                    package.Encryption.Password = "21021161";

                    File.WriteAllBytes(filePath, package.GetAsByteArray());

                    // ✅ MOSTRAR MENSAJE SIN CONTRASEÑA
                    MessageBox.Show($"✅ Archivo exportado exitosamente:\n\n{filePath}\n\n🔒 El archivo está protegido con contraseña.\n\n📌 La contraseña es la misma que se usa en el sistema (consultar con el administrador).",
                        "Exportación Exitosa", MessageBoxButton.OK, MessageBoxImage.Information);

                    System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
                    {
                        FileName = filePath,
                        UseShellExecute = true
                    });
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"❌ Error al exportar a Excel:\n\n{ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ========================================
        // GUARDAR CORTE CON AUDITORÍA
        // ========================================
        private void BtnGuardarCorte_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(txtEfectivoReal.Text))
                {
                    MessageBox.Show("Debes ingresar el efectivo físico contado",
                        "Falta Información", MessageBoxButton.OK, MessageBoxImage.Warning);
                    txtEfectivoReal.Focus();
                    return;
                }

                decimal efectivoReal = decimal.Parse(txtEfectivoReal.Text);
                decimal montoEsperado = fondoInicial + ventasEfectivo - devEfectivo;
                decimal diferencia = efectivoReal - montoEsperado;

                if (diferencia != 0 && string.IsNullOrWhiteSpace(txtJustificacion.Text))
                {
                    MessageBox.Show("Debes justificar la diferencia encontrada",
                        "Falta Justificación", MessageBoxButton.OK, MessageBoxImage.Warning);
                    txtJustificacion.Focus();
                    return;
                }

                decimal totalVentas = ventasEfectivo + ventasTarjetaDebito + ventasTarjetaCredito + ventasTransferencia;

                // Migrado a DatabaseManager - lee la conexión desde appsettings.json.
                string sql = @"INSERT INTO corte_caja (
                    fecha, turno, empleado_cajero_id, empleado_encargado_id,
                    monto_inicial, ventas_efectivo, ventas_tarjeta_debito, 
                    ventas_tarjeta_credito, ventas_transferencia,
                    total_ventas, gastos_devoluciones, monto_esperado, monto_fisico_real,
                    diferencia, justificacion_diferencia, estado
                ) VALUES (
                    CURDATE(), @turno, @empleado_id, @empleado_id,
                    @monto_inicial, @ventas_efectivo, @ventas_tarjeta_debito,
                    @ventas_tarjeta_credito, @ventas_transferencia,
                    @total_ventas, @devoluciones, @monto_esperado, @monto_real,
                    @diferencia, @justificacion, 'Pendiente Revisión'
                );
                SELECT LAST_INSERT_ID();";

                long idCorte = Convert.ToInt64(db.ExecuteScalar(sql,
                    new MySqlParameter("@turno", SesionActual.Turno),
                    new MySqlParameter("@empleado_id", SesionActual.IdEmpleado),
                    new MySqlParameter("@monto_inicial", fondoInicial),
                    new MySqlParameter("@ventas_efectivo", ventasEfectivo),
                    new MySqlParameter("@ventas_tarjeta_debito", ventasTarjetaDebito),
                    new MySqlParameter("@ventas_tarjeta_credito", ventasTarjetaCredito),
                    new MySqlParameter("@ventas_transferencia", ventasTransferencia),
                    new MySqlParameter("@total_ventas", totalVentas),
                    new MySqlParameter("@devoluciones", totalDevoluciones),
                    new MySqlParameter("@monto_esperado", montoEsperado),
                    new MySqlParameter("@monto_real", efectivoReal),
                    new MySqlParameter("@diferencia", diferencia),
                    new MySqlParameter("@justificacion", txtJustificacion.Text ?? "")
                ));

                MessageBox.Show("✅ Corte de caja guardado exitosamente\n\n" +
                               $"Total Ventas: {totalVentas:C2}\n" +
                               $"Efectivo: {ventasEfectivo:C2}\n" +
                               $"Tarjeta: {(ventasTarjetaDebito + ventasTarjetaCredito):C2}\n" +
                               $"Transferencia: {ventasTransferencia:C2}\n" +
                               $"Devoluciones: {totalDevoluciones:C2}\n\n" +
                               $"Diferencia: {diferencia:C2}\n\n" +
                               "Estado: Pendiente de aprobación",
                    "Corte Guardado", MessageBoxButton.OK, MessageBoxImage.Information);

                this.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"❌ Error al guardar el corte:\n\n{ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }

        }

        private void BtnImprimirCorte_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show("Función de impresión en desarrollo", "Info",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnCerrar_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}