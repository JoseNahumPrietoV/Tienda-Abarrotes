using MySqlConnector;
using System;
using System.Data;
using System.Windows;
using System.Windows.Controls;

namespace SistemaTienda
{
    public partial class CuentasWindow : Window
    {
        private DatabaseManager db;

        public CuentasWindow()
        {
            InitializeComponent();
            db = new DatabaseManager();
            CargarTodasLasCuentas();
        }

        private void CargarTodasLasCuentas()
        {
            CargarCuentasPendientes();
            CargarCuentasPorVencer();
            CargarCuentasVencidas();
            CargarCuentasPagadas();
            CargarEstadisticas();
        }

        // ========================================
        // CARGAR CUENTAS PENDIENTES (v_cuentas_pendientes)
        // ========================================
        private void CargarCuentasPendientes()
        {
            try
            {
                string sql = "SELECT * FROM v_cuentas_pendientes ORDER BY fecha_vencimiento";
                var dataTable = db.ExecuteQuery(sql);
                dgCuentasPendientes.ItemsSource = dataTable.DefaultView;
                txtTotalPendientesRegistros.Text = $"{dataTable.Rows.Count} registros";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar cuentas pendientes: {ex.Message}", "Error");
            }
        }

        // ========================================
        // CARGAR CUENTAS POR VENCER (v_cuentas_por_vencer)
        // ========================================
        private void CargarCuentasPorVencer()
        {
            try
            {
                string sql = "SELECT * FROM v_cuentas_por_vencer ORDER BY fecha_vencimiento";
                var dataTable = db.ExecuteQuery(sql);
                dgCuentasPorVencer.ItemsSource = dataTable.DefaultView;
                txtTotalPorVencerRegistros.Text = $"{dataTable.Rows.Count} registros";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar cuentas por vencer: {ex.Message}", "Error");
            }
        }

        // ========================================
        // CARGAR CUENTAS VENCIDAS (v_cuentas_vencidas)
        // ========================================
        private void CargarCuentasVencidas()
        {
            try
            {
                string sql = "SELECT * FROM v_cuentas_vencidas ORDER BY fecha_vencimiento";
                var dataTable = db.ExecuteQuery(sql);
                dgCuentasVencidas.ItemsSource = dataTable.DefaultView;
                txtTotalVencidasRegistros.Text = $"{dataTable.Rows.Count} registros";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar cuentas vencidas: {ex.Message}", "Error");
            }
        }

        // ========================================
        // CARGAR CUENTAS PAGADAS (v_cuentas_pagadas)
        // ========================================
        private void CargarCuentasPagadas()
        {
            try
            {
                string sql = "SELECT * FROM v_cuentas_pagadas ORDER BY fecha_pago DESC";
                var dataTable = db.ExecuteQuery(sql);
                dgCuentasPagadas.ItemsSource = dataTable.DefaultView;
                txtTotalPagadasRegistros.Text = $"{dataTable.Rows.Count} registros";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar cuentas pagadas: {ex.Message}", "Error");
            }
        }

        // ========================================
        // CARGAR ESTADÍSTICAS (resumen en tarjetas)
        // ========================================
        private void CargarEstadisticas()
        {
            try
            {
                // Total pendiente
                string sqlPendiente = "SELECT COALESCE(SUM(monto), 0) as total, COUNT(*) as cantidad FROM v_cuentas_pendientes";
                var dtPendiente = db.ExecuteQuery(sqlPendiente);
                if (dtPendiente.Rows.Count > 0)
                {
                    txtTotalPendiente.Text = Convert.ToDecimal(dtPendiente.Rows[0]["total"]).ToString("C2");
                    txtCantidadPendiente.Text = $"{Convert.ToInt32(dtPendiente.Rows[0]["cantidad"])} cuentas";
                }

                // Total vencidas
                string sqlVencidas = "SELECT COALESCE(SUM(monto), 0) as total, COUNT(*) as cantidad FROM v_cuentas_vencidas";
                var dtVencidas = db.ExecuteQuery(sqlVencidas);
                if (dtVencidas.Rows.Count > 0)
                {
                    txtTotalVencidas.Text = Convert.ToDecimal(dtVencidas.Rows[0]["total"]).ToString("C2");
                    txtCantidadVencidas.Text = $"{Convert.ToInt32(dtVencidas.Rows[0]["cantidad"])} cuentas";
                }

                // Total por vencer
                string sqlPorVencer = "SELECT COALESCE(SUM(monto), 0) as total, COUNT(*) as cantidad FROM v_cuentas_por_vencer";
                var dtPorVencer = db.ExecuteQuery(sqlPorVencer);
                if (dtPorVencer.Rows.Count > 0)
                {
                    txtTotalPorVencer.Text = Convert.ToDecimal(dtPorVencer.Rows[0]["total"]).ToString("C2");
                    txtCantidadPorVencer.Text = $"{Convert.ToInt32(dtPorVencer.Rows[0]["cantidad"])} cuentas";
                }

                // Total pagadas
                string sqlPagadas = "SELECT COALESCE(SUM(monto), 0) as total, COUNT(*) as cantidad FROM v_cuentas_pagadas";
                var dtPagadas = db.ExecuteQuery(sqlPagadas);
                if (dtPagadas.Rows.Count > 0)
                {
                    txtTotalPagadas.Text = Convert.ToDecimal(dtPagadas.Rows[0]["total"]).ToString("C2");
                    txtCantidadPagadas.Text = $"{Convert.ToInt32(dtPagadas.Rows[0]["cantidad"])} cuentas";
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error en estadísticas: {ex.Message}");
            }
        }

        // ========================================
        // PAGAR CUENTA
        // ========================================
        private void BtnPagarCuenta_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button?.Tag == null) return;

            int idCuenta = Convert.ToInt32(button.Tag);

            var dialog = new Window
            {
                Title = "💰 Registrar Pago",
                Width = 450,
                Height = 380,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                ResizeMode = ResizeMode.NoResize,
                Background = System.Windows.Media.Brushes.White
            };

            var panel = new StackPanel { Margin = new Thickness(20) };

            panel.Children.Add(new TextBlock
            {
                Text = "REGISTRAR PAGO",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = System.Windows.Media.Brushes.DarkGreen,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 20)
            });

            panel.Children.Add(new TextBlock
            {
                Text = "Método de pago:",
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 5)
            });

            var cmbMetodo = new ComboBox
            {
                Height = 35,
                Margin = new Thickness(0, 0, 0, 15)
            };
            cmbMetodo.Items.Add(new ComboBoxItem { Content = "💵 Efectivo", Tag = "Efectivo" });
            cmbMetodo.Items.Add(new ComboBoxItem { Content = "🏦 Transferencia", Tag = "Transferencia" });
            cmbMetodo.Items.Add(new ComboBoxItem { Content = "📄 Cheque", Tag = "Cheque" });
            cmbMetodo.SelectedIndex = 0;
            panel.Children.Add(cmbMetodo);

            panel.Children.Add(new TextBlock
            {
                Text = "Referencia / Número:",
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 5)
            });

            var txtReferencia = new TextBox
            {
                Height = 35,
                Margin = new Thickness(0, 0, 0, 15),
                ToolTip = "Número de transferencia, folio de cheque, etc."
            };
            panel.Children.Add(txtReferencia);

            panel.Children.Add(new TextBlock
            {
                Text = "Fecha de pago:",
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 5)
            });

            var dpFecha = new DatePicker
            {
                Height = 35,
                SelectedDate = DateTime.Today,
                Margin = new Thickness(0, 0, 0, 20)
            };
            panel.Children.Add(dpFecha);

            var btnPagar = new Button
            {
                Content = "✅ CONFIRMAR PAGO",
                Background = System.Windows.Media.Brushes.Green,
                Foreground = System.Windows.Media.Brushes.White,
                Height = 40,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Margin = new Thickness(0, 0, 0, 10)
            };

            var btnCancelar = new Button
            {
                Content = "❌ CANCELAR",
                Background = System.Windows.Media.Brushes.Gray,
                Foreground = System.Windows.Media.Brushes.White,
                Height = 35,
                FontSize = 12
            };

            panel.Children.Add(btnPagar);
            panel.Children.Add(btnCancelar);

            dialog.Content = panel;

            btnPagar.Click += (s, args) =>
            {
                if (string.IsNullOrWhiteSpace(txtReferencia.Text) && ((ComboBoxItem)cmbMetodo.SelectedItem).Tag.ToString() != "Efectivo")
                {
                    MessageBox.Show("Ingresa una referencia o número de operación", "Validación",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    txtReferencia.Focus();
                    return;
                }

                try
                {
                    string metodo = ((ComboBoxItem)cmbMetodo.SelectedItem).Tag.ToString();
                    string referencia = txtReferencia.Text.Trim();
                    string fechaPago = dpFecha.SelectedDate?.ToString("yyyy-MM-dd") ?? DateTime.Today.ToString("yyyy-MM-dd");

                    // Obtener información de la cuenta antes de pagar
                    string sqlSelect = "SELECT monto, orden_compra_id FROM cuenta_por_pagar WHERE id_cuenta = @id_cuenta";
                    var dtCuenta = db.ExecuteQuery(sqlSelect, new MySqlParameter("@id_cuenta", idCuenta));
                    decimal monto = 0;
                    string ordenCompraId = "";
                    if (dtCuenta.Rows.Count > 0)
                    {
                        monto = Convert.ToDecimal(dtCuenta.Rows[0]["monto"]);
                        ordenCompraId = dtCuenta.Rows[0]["orden_compra_id"].ToString();
                    }

                    string sql = @"UPDATE cuenta_por_pagar 
                      SET estado = 'Pagada', 
                          fecha_pago = @fecha_pago, 
                          metodo_pago = @metodo, 
                          referencia_pago = @referencia
                      WHERE id_cuenta = @id_cuenta";

                    MySqlParameter[] parameters = {
            new MySqlParameter("@fecha_pago", fechaPago),
            new MySqlParameter("@metodo", metodo),
            new MySqlParameter("@referencia", referencia),
            new MySqlParameter("@id_cuenta", idCuenta)
        };

                    int result = db.ExecuteNonQuery(sql, parameters);

                    if (result > 0)
                    {
                        // ✅ REGISTRAR AUDITORÍA
                        db.RegistrarAuditoria(
                            SesionActual.IdEmpleado,
                            "PAGAR_CUENTA",
                            "cuenta_por_pagar",
                            idCuenta.ToString(),
                            $"Orden: {ordenCompraId}, Monto pendiente: {monto:C2}",
                            $"Pagada con: {metodo}, Referencia: {referencia}, Fecha: {fechaPago}"
                        );

                        MessageBox.Show("✅ Pago registrado correctamente", "Éxito",
                            MessageBoxButton.OK, MessageBoxImage.Information);

                        dialog.Close();
                        CargarTodasLasCuentas();
                        TxtMensaje.Text = "✅ Pago registrado exitosamente";
                        TxtMensaje.Foreground = System.Windows.Media.Brushes.Green;
                    }
                    else
                    {
                        MessageBox.Show("❌ No se pudo registrar el pago", "Error",
                            MessageBoxButton.OK, MessageBoxImage.Error);
                    }
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"❌ Error: {ex.Message}", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            };

            btnCancelar.Click += (s, args) => dialog.Close();

            dialog.ShowDialog();
        }

        private void BtnVolverMenu_Click(object sender, RoutedEventArgs e)
        {
            if (Owner is MainWindow mainWindow)
                mainWindow.Show();
            this.Close();
        }
    }
}
