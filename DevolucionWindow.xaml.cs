using MongoDB.Bson;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace SistemaTienda
{
    public partial class DevolucionWindow : Window
    {
        private DatabaseManager db;
        private DataTable dtVenta;
        private DataTable dtProductosVenta;
        private List<ProductoDevolucion> productosSeleccionados = new List<ProductoDevolucion>();
        private int empleadoAutorizaId = 0;

        public class ProductoDevolucion
        {
            public string ProductoId { get; set; }
            public string Nombre { get; set; }
            public int Cantidad { get; set; }
            public decimal PrecioUnitario { get; set; }
            public decimal Subtotal { get; set; }
        }

        public DevolucionWindow()
        {
            InitializeComponent();
            db = new DatabaseManager();

            cmbMotivo.SelectedIndex = 0;
            cmbMetodoDevolucion.SelectedIndex = 0;
            txtFolioVenta.Focus();
        }

        private void BtnBuscarVenta_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtFolioVenta.Text))
            {
                MessageBox.Show("Ingresa el folio de la venta", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!int.TryParse(txtFolioVenta.Text, out int folio))
            {
                MessageBox.Show("El folio debe ser un número", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            try
            {
                int folioNum = Convert.ToInt32(folio);
                dtVenta = db.Aggregate("venta", @"[
                    { $match: { _id: @0 } },
                    { $lookup: { from: 'empleado', localField: 'empleado_id', foreignField: '_id', as: 'e' } },
                    { $unwind: '$e' },
                    { $set: { nombre_cajero: '$e.nombre', apellido_paterno: '$e.apellido_paterno' } },
                    { $unset: 'e' } ]", folioNum);

                if (dtVenta.Rows.Count == 0)
                {
                    MessageBox.Show($"No se encontró la venta con folio #{folio}", "Venta no encontrada",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var venta = dtVenta.Rows[0];

                string estadoVenta = venta["estado"].ToString();
                if (estadoVenta == "Cancelada")
                {
                    MessageBox.Show("Esta venta ya fue cancelada anteriormente", "Venta Cancelada",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                dtProductosVenta = db.Aggregate("detalle_venta", @"[
                    { $match: { folio_venta: @0 } },
                    { $lookup: { from: 'producto', localField: 'producto_id', foreignField: '_id', as: 'p' } },
                    { $unwind: '$p' },
                    { $sort: { producto_id: 1 } },
                    { $project: { _id: 0, folio_venta: 1, producto_id: 1, cantidad: 1, precio_unitario: 1,
                                  subtotal: 1, total: 1, nombre: '$p.nombre' } } ]", folioNum);

                if (dtProductosVenta.Rows.Count == 0)
                {
                    MessageBox.Show("No se encontraron productos en esta venta", "Sin productos",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                txtDatosFolio.Text = $"Folio: #{venta["folio_venta"]}";
                txtDatosFecha.Text = $"Fecha: {Convert.ToDateTime(venta["fecha_hora"]):dd/MM/yyyy HH:mm}";
                txtDatosCajero.Text = $"Cajero: {venta["nombre_cajero"]} {venta["apellido_paterno"]}";
                txtDatosTotal.Text = $"Total: {Convert.ToDecimal(venta["total"]):C2}";
                txtDatosMetodo.Text = $"Método: {venta["metodo_pago"]}";

                pnlDatosVenta.Visibility = Visibility.Visible;
                dgProductosVenta.ItemsSource = dtProductosVenta.DefaultView;

                txtInfoDevolucion.Text = $"✅ Venta encontrada con {dtProductosVenta.Rows.Count} producto(s) - Selecciona los que deseas devolver";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al buscar la venta:\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ChkProducto_Changed(object sender, RoutedEventArgs e)
        {
            CalcularMontoDevolver();
        }

        private void RbTipoOperacion_Changed(object sender, RoutedEventArgs e)
        {
            if (rbReembolso == null || rbCambio == null || rbCancelacion == null) return;

            if (rbReembolso.IsChecked == true)
            {
                pnlMetodoDevolucion.Visibility = Visibility.Visible;
                CalcularMontoDevolver();
            }
            else if (rbCambio.IsChecked == true)
            {
                pnlMetodoDevolucion.Visibility = Visibility.Collapsed;
                txtMontoDevolver.Text = "Monto: $0.00 (CAMBIO)";
            }
            else if (rbCancelacion.IsChecked == true)
            {
                pnlMetodoDevolucion.Visibility = Visibility.Visible;
                if (dtVenta != null && dtVenta.Rows.Count > 0)
                {
                    decimal totalVenta = Convert.ToDecimal(dtVenta.Rows[0]["total"]);
                    txtMontoDevolver.Text = $"Monto: {totalVenta:C2} (TOTAL)";
                }
            }
        }

        private void CalcularMontoDevolver()
        {
            if (dgProductosVenta == null || dgProductosVenta.Items.Count == 0) return;

            decimal montoTotal = 0;
            productosSeleccionados.Clear();

            try
            {
                for (int i = 0; i < dgProductosVenta.Items.Count; i++)
                {
                    var item = dgProductosVenta.Items[i];
                    var row = item as DataRowView;
                    if (row == null) continue;

                    DataGridRow dataGridRow = dgProductosVenta.ItemContainerGenerator.ContainerFromIndex(i) as DataGridRow;
                    if (dataGridRow == null) continue;

                    DataGridCellsPresenter presenter = FindVisualChild<DataGridCellsPresenter>(dataGridRow);
                    if (presenter == null) continue;

                    DataGridCell cell = presenter.ItemContainerGenerator.ContainerFromIndex(0) as DataGridCell;
                    if (cell == null) continue;

                    CheckBox checkBox = FindVisualChild<CheckBox>(cell);

                    if (checkBox != null && checkBox.IsChecked == true)
                    {
                        decimal subtotal = Convert.ToDecimal(row["subtotal"]);
                        montoTotal += subtotal;

                        productosSeleccionados.Add(new ProductoDevolucion
                        {
                            ProductoId = row["producto_id"].ToString(),
                            Nombre = row["nombre"].ToString(),
                            Cantidad = Convert.ToInt32(row["cantidad"]),
                            PrecioUnitario = Convert.ToDecimal(row["precio_unitario"]),
                            Subtotal = subtotal
                        });
                    }
                }

                if (rbReembolso != null && rbReembolso.IsChecked == true)
                {
                    txtMontoDevolver.Text = $"Monto: {montoTotal:C2}";
                }

                if (productosSeleccionados.Count > 0)
                {
                    txtInfoDevolucion.Text = $"{productosSeleccionados.Count} producto(s) seleccionado(s) - Total: {montoTotal:C2}";
                }
                else
                {
                    txtInfoDevolucion.Text = "Selecciona los productos a devolver";
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error en CalcularMontoDevolver: {ex.Message}");
            }
        }

        private T FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            if (parent == null) return null;

            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T typedChild)
                    return typedChild;
                var childOfChild = FindVisualChild<T>(child);
                if (childOfChild != null)
                    return childOfChild;
            }
            return null;
        }

        private bool SolicitarAutorizacion()
        {
            if (SesionActual.Rol == "Encargado" || SesionActual.Rol == "Administrador")
            {
                empleadoAutorizaId = SesionActual.IdEmpleado;
                txtEstadoAutorizacion.Text = $"✅ Autorizado por {SesionActual.NombreCompleto}";
                return true;
            }

            var dialogAutorizacion = new Window
            {
                Title = "🔐 Autorización Requerida",
                Width = 500,
                Height = 400,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                ResizeMode = ResizeMode.NoResize,
                Background = new SolidColorBrush(Color.FromRgb(245, 246, 250))
            };

            var mainStack = new StackPanel { Margin = new Thickness(25) };

            mainStack.Children.Add(new TextBlock
            {
                Text = "🔐 AUTORIZACIÓN DEL ENCARGADO",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = Brushes.DarkBlue,
                Margin = new Thickness(0, 0, 0, 20),
                HorizontalAlignment = HorizontalAlignment.Center
            });

            mainStack.Children.Add(new TextBlock
            {
                Text = "Esta operación requiere autorización.\nIngrese las credenciales del encargado:",
                FontSize = 12,
                Foreground = Brushes.Gray,
                Margin = new Thickness(0, 0, 0, 15),
                TextWrapping = TextWrapping.Wrap
            });

            mainStack.Children.Add(new TextBlock
            {
                Text = "ID Empleado:",
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 5)
            });

            var txtIdEmpleado = new TextBox
            {
                Height = 38,
                FontSize = 13,
                Padding = new Thickness(10),
                Margin = new Thickness(0, 0, 0, 12)
            };
            mainStack.Children.Add(txtIdEmpleado);

            mainStack.Children.Add(new TextBlock
            {
                Text = "Contraseña:",
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 5)
            });

            var txtPassword = new PasswordBox
            {
                Height = 38,
                FontSize = 13,
                Padding = new Thickness(10),
                Margin = new Thickness(0, 0, 0, 20)
            };
            mainStack.Children.Add(txtPassword);

            bool autorizado = false;

            var btnAutorizar = new Button
            {
                Content = "✅ AUTORIZAR",
                Height = 42,
                FontSize = 13,
                FontWeight = FontWeights.Bold,
                Background = new SolidColorBrush(Color.FromRgb(46, 125, 50)),
                Foreground = Brushes.White,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };

            btnAutorizar.Click += (s, args) =>
            {
                if (string.IsNullOrWhiteSpace(txtIdEmpleado.Text) || string.IsNullOrWhiteSpace(txtPassword.Password))
                {
                    MessageBox.Show("Complete todos los campos", "❌ Error",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                try
                {
                    int.TryParse(txtIdEmpleado.Text.Trim(), out int idAutoriza);
                    var dt = db.Find("empleado", "{ _id: @0, estado_empleado: 'Activo' }", null, 0, idAutoriza);

                    // Las contraseñas están guardadas con BCrypt: se verifican en código,
                    // no comparando el texto plano contra el hash en la consulta.
                    if (dt.Rows.Count == 0 ||
                        !Seguridad.VerificarPassword(txtPassword.Password, dt.Rows[0]["contraseña"].ToString()))
                    {
                        MessageBox.Show("❌ Credenciales incorrectas", "Error de Autenticación",
                            MessageBoxButton.OK, MessageBoxImage.Error);
                        txtPassword.Clear();
                        txtIdEmpleado.Focus();
                        return;
                    }

                    string rol = dt.Rows[0]["rol"].ToString();

                    if (rol != "Encargado" && rol != "Administrador")
                    {
                        MessageBox.Show("⚠️ Solo el Encargado o Administrador puede autorizar esta operación",
                            "Acceso Denegado", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }

                    empleadoAutorizaId = Convert.ToInt32(dt.Rows[0]["id_empleado"]);
                    string nombreAutoriza = $"{dt.Rows[0]["nombre"]} {dt.Rows[0]["apellido_paterno"]}";

                    autorizado = true;

                    MessageBox.Show($"✅ Autorización exitosa\n\nAutorizado por: {nombreAutoriza}",
                        "Autorización Concedida", MessageBoxButton.OK, MessageBoxImage.Information);

                    dialogAutorizacion.Close();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error al validar autorización:\n{ex.Message}", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Error);
                }
            };

            mainStack.Children.Add(btnAutorizar);
            dialogAutorizacion.Content = mainStack;

            txtIdEmpleado.Focus();
            dialogAutorizacion.ShowDialog();

            return autorizado;
        }

        // ========================================
        // PROCESAR REEMBOLSO CON AUDITORÍA
        // ========================================
        private void ProcesarReembolso()
        {
            if (cmbMetodoDevolucion.SelectedItem == null)
            {
                MessageBox.Show("Selecciona el método de devolución", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            string metodoDevolucion = ((ComboBoxItem)cmbMetodoDevolucion.SelectedItem).Tag.ToString();
            string motivo = ((ComboBoxItem)cmbMotivo.SelectedItem).Tag.ToString();

            if (!string.IsNullOrWhiteSpace(txtObservaciones.Text))
            {
                motivo += $" - {txtObservaciones.Text}";
            }

            if (motivo.Length > 150)
            {
                motivo = motivo.Substring(0, 150);
            }

            decimal montoDevolver = productosSeleccionados.Sum(p => p.Subtotal);

            // Migrado a TransaccionScope - lee la conexión desde appsettings.json.
            // El stock lo restaura el trigger trg_restaurar_stock_devolucion automáticamente
            // al insertar en detalle_devolucion.
            using var scope = db.AbrirTransaccion();
            try
            {
                string folioDevolucion = $"DEV-{DateTime.Now:yyyyMMddHHmmss}";

                InsertarDevolucion(scope, folioDevolucion, Convert.ToInt32(txtFolioVenta.Text),
                    montoDevolver, metodoDevolucion, motivo, "Reembolso");

                foreach (var producto in productosSeleccionados)
                    InsertarDetalleDevolucion(scope, folioDevolucion, producto.ProductoId,
                        producto.Cantidad, producto.PrecioUnitario, producto.Subtotal);

                scope.Commit();


                MessageBox.Show($"✅ Reembolso procesado exitosamente\n\n" +
                               $"Folio: {folioDevolucion}\n" +
                               $"Productos devueltos: {productosSeleccionados.Count}\n" +
                               $"Monto devuelto: {montoDevolver:C2}\n" +
                               $"Método: {metodoDevolucion}\n" +
                               $"Stock actualizado correctamente",
                               "Reembolso Exitoso", MessageBoxButton.OK, MessageBoxImage.Information);

                LimpiarFormulario();
            }
            catch (Exception ex)
            {
                scope.Rollback();
                MessageBox.Show($"❌ Error al procesar reembolso:\n\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // Inserta la devolución y su auditoría (antes: trigger trg_devolucion_insert)
        private void InsertarDevolucion(TransaccionScope scope, string folioDevolucion, int folioVenta,
            decimal monto, string metodo, string motivo, string tipoOperacion)
        {
            scope.Insert("devolucion", new BsonDocument
            {
                { "_id", folioDevolucion },
                { "folio_devolucion", folioDevolucion },
                { "folio_venta_original", folioVenta },
                { "fecha_hora", Mql.Ahora },
                { "turno", SesionActual.Turno },
                { "empleado_proceso_id", SesionActual.IdEmpleado },
                { "empleado_autorizo_id", empleadoAutorizaId },
                { "monto_devuelto", monto },
                { "metodo_devolucion", metodo },
                { "motivo", motivo },
                { "estado", "Procesada" },
                { "tipo_operacion", tipoOperacion },
                { "producto_reemplazo_id", BsonNull.Value }
            });
            scope.Auditar("INSERT", "devolucion", folioDevolucion, null,
                $"Devolución procesada | Venta: {folioVenta} | Monto: ${monto:0.00} | Tipo: {tipoOperacion}",
                SesionActual.IdEmpleado);
        }

        // Inserta el detalle y regresa el stock (antes: trigger trg_restaurar_stock_devolucion)
        private static void InsertarDetalleDevolucion(TransaccionScope scope, string folioDevolucion,
            string productoId, int cantidad, decimal precio, decimal monto)
        {
            scope.Insert("detalle_devolucion", new BsonDocument
            {
                { "folio_devolucion", folioDevolucion },
                { "producto_id", productoId },
                { "cantidad", cantidad },
                { "precio_unitario", precio },
                { "monto", monto }
            });
            scope.Update("producto", "{ _id: @0 }", "{ $inc: { stock_actual: @1 } }", productoId, cantidad);
        }

        private void ProcesarCambio()
        {
            MessageBox.Show("Función de CAMBIO en desarrollo\n\n" +
                           "Próximos pasos:\n" +
                           "1. Registrar devolución (tipo: Cambio, monto: 0)\n" +
                           "2. Registrar MERMA del producto defectuoso\n" +
                           "3. Entregar producto de reemplazo\n" +
                           "4. Descontar stock del producto nuevo",
                           "Cambio", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        // ========================================
        // PROCESAR CANCELACIÓN CON AUDITORÍA
        // ========================================
        private void ProcesarCancelacion()
        {
            // Migrado a TransaccionScope - lee la conexión desde appsettings.json.
            using var scope = db.AbrirTransaccion();
            try
            {
                int folioVenta = Convert.ToInt32(txtFolioVenta.Text);
                string motivo = ((ComboBoxItem)cmbMotivo.SelectedItem).Tag.ToString();

                if (!string.IsNullOrWhiteSpace(txtObservaciones.Text))
                {
                    motivo += $" - {txtObservaciones.Text}";
                }

                if (motivo.Length > 150)
                {
                    motivo = motivo.Substring(0, 150);
                }

                decimal totalVenta = Convert.ToDecimal(dtVenta.Rows[0]["total"]);
                string metodoPagoOriginal = dtVenta.Rows[0]["metodo_pago"].ToString();

                string folioDevolucion = $"DEV-{DateTime.Now:yyyyMMddHHmmss}";

                InsertarDevolucion(scope, folioDevolucion, folioVenta,
                    totalVenta, metodoPagoOriginal, motivo, "Cancelación");

                if (dtProductosVenta != null && dtProductosVenta.Rows.Count > 0)
                {
                    foreach (DataRow row in dtProductosVenta.Rows)
                        InsertarDetalleDevolucion(scope, folioDevolucion, row["producto_id"].ToString(),
                            Convert.ToInt32(row["cantidad"]), Convert.ToDecimal(row["precio_unitario"]),
                            Convert.ToDecimal(row["subtotal"]));
                }

                scope.Update("venta", "{ _id: @0 }", "{ $set: { estado: 'Cancelada' } }", folioVenta);

                scope.Commit();


                MessageBox.Show($"✅ Venta cancelada exitosamente\n\n" +
                               $"Folio devolución: {folioDevolucion}\n" +
                               $"Folio venta: #{folioVenta}\n" +
                               $"Monto a devolver: {totalVenta:C2}\n" +
                               $"Productos: {dtProductosVenta.Rows.Count}\n" +
                               $"Stock restaurado correctamente",
                               "Cancelación Exitosa", MessageBoxButton.OK, MessageBoxImage.Information);

                LimpiarFormulario();
            }
            catch (Exception ex)
            {
                scope.Rollback();
                MessageBox.Show($"❌ Error al cancelar venta:\n\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnProcesar_Click(object sender, RoutedEventArgs e)
        {
            if (dtVenta == null || dtVenta.Rows.Count == 0)
            {
                MessageBox.Show("Primero debes buscar una venta", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (productosSeleccionados.Count == 0 && rbCancelacion.IsChecked == false)
            {
                MessageBox.Show("Selecciona al menos un producto para devolver", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (cmbMotivo.SelectedItem == null)
            {
                MessageBox.Show("Selecciona el motivo de la devolución", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!SolicitarAutorizacion())
            {
                return;
            }

            try
            {
                if (rbReembolso.IsChecked == true)
                {
                    ProcesarReembolso();
                }
                else if (rbCambio.IsChecked == true)
                {
                    ProcesarCambio();
                }
                else if (rbCancelacion.IsChecked == true)
                {
                    ProcesarCancelacion();
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al procesar la devolución:\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void LimpiarFormulario()
        {
            txtFolioVenta.Clear();
            txtObservaciones.Clear();
            pnlDatosVenta.Visibility = Visibility.Collapsed;
            dgProductosVenta.ItemsSource = null;
            productosSeleccionados.Clear();
            txtMontoDevolver.Text = "Monto: $0.00";
            cmbMotivo.SelectedIndex = 0;
            cmbMetodoDevolucion.SelectedIndex = 0;
            rbReembolso.IsChecked = true;
            txtInfoDevolucion.Text = "Busca la venta por folio para iniciar la devolución";
        }

        private void BtnCancelar_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}