using System;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using MongoDB.Bson;

namespace SistemaTienda
{
    public partial class MermaWindow : Window
    {
        private DatabaseManager db;
        private string productoSeleccionadoId = "";
        private decimal precioProducto = 0;
        private int stockDisponible = 0;
        private int empleadoAutorizaId = 0;

        public MermaWindow()
        {
            InitializeComponent();
            db = new DatabaseManager();

            cmbTipoMerma.SelectedIndex = 0;
            CargarProductos();
            ActualizarValorPerdida();
        }

        private void CargarProductos()
        {
            try
            {
                var dt = db.Aggregate("producto", @"[
                    { $match: { estatus: 'Activo' } },
                    { $sort: { nombre: 1 } },
                    { $project: { codigo_barras: 1, nombre: 1, stock_actual: 1, precio_venta: 1 } } ]");
                dgProductos.ItemsSource = dt.DefaultView;

                txtInfoMerma.Text = $"{dt.Rows.Count} productos disponibles para registro de merma";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar productos:\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnBuscarProducto_Click(object sender, RoutedEventArgs e)
        {
            BuscarProductos();
        }

        private void TxtBuscarProducto_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (!string.IsNullOrWhiteSpace(txtBuscarProducto.Text))
            {
                BuscarProductos();
            }
        }

        private void BuscarProductos()
        {
            try
            {
                string textoBusqueda = txtBuscarProducto.Text.Trim();

                if (string.IsNullOrWhiteSpace(textoBusqueda))
                {
                    CargarProductos();
                    return;
                }

                var dt = db.Aggregate("producto", @"[
                    { $match: { $or: [ { nombre: { $regex: @0, $options: 'i' } }, { codigo_barras: { $regex: @0, $options: 'i' } } ],
                                estatus: 'Activo' } },
                    { $sort: { nombre: 1 } },
                    { $project: { codigo_barras: 1, nombre: 1, stock_actual: 1, precio_venta: 1 } } ]",
                    Mql.Like(textoBusqueda));
                dgProductos.ItemsSource = dt.DefaultView;

                txtInfoMerma.Text = dt.Rows.Count > 0
                    ? $"{dt.Rows.Count} productos encontrados"
                    : "No se encontraron productos con ese criterio";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al buscar productos:\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnSeleccionarProducto_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button?.DataContext == null) return;

            var row = button.DataContext as DataRowView;
            if (row == null) return;

            productoSeleccionadoId = row["codigo_barras"].ToString();
            string nombre = row["nombre"].ToString();
            precioProducto = Convert.ToDecimal(row["precio_venta"]);
            stockDisponible = Convert.ToInt32(row["stock_actual"]);

            txtProductoSeleccionado.Text = nombre;
            txtCodigoSeleccionado.Text = productoSeleccionadoId;
            txtStockDisponible.Text = $"Stock: {stockDisponible}";

            ActualizarValorPerdida();

            txtInfoMerma.Text = $"✅ Producto seleccionado: {nombre}";
        }

        private void DgProductos_SelectionChanged(object sender, SelectionChangedEventArgs e) { }

        private void ActualizarValorPerdida()
        {
            if (!int.TryParse(txtCantidad.Text, out int cantidad) || cantidad <= 0)
            {
                cantidad = 1;
            }

            decimal valorPerdida = precioProducto * cantidad;
            txtValorPerdida.Text = valorPerdida.ToString("C2");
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
                Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(245, 246, 250))
            };

            var mainStack = new StackPanel { Margin = new Thickness(25) };

            mainStack.Children.Add(new TextBlock
            {
                Text = "🔐 AUTORIZACIÓN DEL ENCARGADO",
                FontSize = 16,
                FontWeight = FontWeights.Bold,
                Foreground = System.Windows.Media.Brushes.DarkOrange,
                Margin = new Thickness(0, 0, 0, 20),
                HorizontalAlignment = HorizontalAlignment.Center
            });

            mainStack.Children.Add(new TextBlock
            {
                Text = "El registro de mermas requiere autorización.\nIngrese las credenciales del encargado:",
                FontSize = 12,
                Foreground = System.Windows.Media.Brushes.Gray,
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
                Background = new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(230, 81, 0)),
                Foreground = System.Windows.Media.Brushes.White,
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
                        MessageBox.Show("⚠️ Solo el Encargado o Administrador puede autorizar mermas",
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
        // PROCESAR MERMA CON AUDITORÍA
        // ========================================
        private void ProcesarMerma(int cantidad)
        {
            string tipoMerma = ((ComboBoxItem)cmbTipoMerma.SelectedItem).Tag.ToString();
            string descripcion = txtDescripcion.Text.Trim();
            string lote = txtLote.Text.Trim();
            decimal valorPerdida = precioProducto * cantidad;

            // Migrado a TransaccionScope - lee la conexión desde appsettings.json.
            // El descuento de stock (antes trigger trg_descontar_stock_merma) y la auditoría
            // (antes trg_merma_insert) se hacen dentro de la misma transacción.
            long idMerma = 0;

            using var scope = db.AbrirTransaccion();
            try
            {
                idMerma = scope.SiguienteId("merma");
                int? loteId = int.TryParse(lote, out int l) ? l : (int?)null;

                scope.Insert("merma", new BsonDocument
                {
                    { "_id", (int)idMerma },
                    { "id_merma", (int)idMerma },
                    { "producto_id", productoSeleccionadoId },
                    { "lote_id", Mql.Valor(loteId) },
                    { "empleado_registro_id", empleadoAutorizaId },
                    { "inventario_fisico_id", BsonNull.Value },
                    { "cantidad", cantidad },
                    { "tipo_merma", tipoMerma },
                    { "motivo_descripcion", descripcion },
                    { "fecha_hora", Mql.Ahora },
                    { "valor_merma", valorPerdida }
                });

                scope.Update("producto", "{ _id: @0 }", "{ $inc: { stock_actual: @1 } }",
                    productoSeleccionadoId, -cantidad);
                if (loteId.HasValue)
                    scope.Update("lote", "{ _id: @0 }", "{ $inc: { cantidad_actual: @1 } }",
                        loteId.Value, -cantidad);

                scope.Auditar("INSERT", "merma", idMerma, null,
                    $"Merma registrada | Producto: {productoSeleccionadoId} | Cantidad: {cantidad} | Valor: ${valorPerdida:0.00} | Tipo: {tipoMerma}",
                    empleadoAutorizaId);

                scope.Commit();

                MessageBox.Show($"✅ Merma registrada exitosamente\n\n" +
                               $"Producto: {txtProductoSeleccionado.Text}\n" +
                               $"Cantidad: {cantidad}\n" +
                               $"Tipo: {tipoMerma}\n" +
                               $"Valor pérdida: {valorPerdida:C2}\n" +
                               $"Stock actualizado automáticamente\n" +
                               $"Responsable: {(empleadoAutorizaId == SesionActual.IdEmpleado ? SesionActual.NombreCompleto : "Autorizado por encargado")}",
                               "Merma Registrada", MessageBoxButton.OK, MessageBoxImage.Information);

                LimpiarFormulario();
                CargarProductos();
            }
            catch (Exception ex)
            {
                scope.Rollback();
                MessageBox.Show($"❌ Error al procesar merma:\n\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnRegistrarMerma_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(productoSeleccionadoId))
            {
                MessageBox.Show("Selecciona un producto", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (!int.TryParse(txtCantidad.Text, out int cantidad) || cantidad <= 0)
            {
                MessageBox.Show("Ingresa una cantidad válida", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                txtCantidad.Focus();
                return;
            }

            if (cantidad > stockDisponible)
            {
                MessageBox.Show($"La cantidad ({cantidad}) no puede ser mayor al stock disponible ({stockDisponible})",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                txtCantidad.Focus();
                return;
            }

            if (cmbTipoMerma.SelectedItem == null)
            {
                MessageBox.Show("Selecciona el tipo de merma", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(txtDescripcion.Text))
            {
                MessageBox.Show("Describe la razón de la merma", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                txtDescripcion.Focus();
                return;
            }

            if (!SolicitarAutorizacion())
            {
                return;
            }

            ProcesarMerma(cantidad);
        }

        private void LimpiarFormulario()
        {
            productoSeleccionadoId = "";
            precioProducto = 0;
            stockDisponible = 0;

            txtProductoSeleccionado.Text = "Ninguno";
            txtCodigoSeleccionado.Text = "-";
            txtCantidad.Text = "1";
            txtStockDisponible.Text = "Stock: 0";
            txtDescripcion.Clear();
            txtLote.Clear();
            txtBuscarProducto.Clear();
            cmbTipoMerma.SelectedIndex = 0;
            txtValorPerdida.Text = "$0.00";
            txtInfoMerma.Text = "Registra productos dañados, caducados o faltantes del inventario";
        }

        private void BtnCancelar_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}