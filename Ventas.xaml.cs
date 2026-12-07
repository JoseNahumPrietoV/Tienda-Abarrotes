using System.Data;
using MongoDB.Bson;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Threading;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;

namespace SistemaTienda
{
    public partial class VentasWindow : Window
    {
        public class ItemCarrito
        {
            public string CodigoBarras { get; set; }
            public string Nombre { get; set; }
            public decimal Precio { get; set; }
            public int Cantidad { get; set; }
            public decimal Subtotal => Precio * Cantidad;
        }

        private DatabaseManager db;
        private List<ItemCarrito> carrito = new List<ItemCarrito>();
        private DispatcherTimer timer;

        public VentasWindow()
        {
            InitializeComponent();

            // Inicializar timer para la hora
            timer = new DispatcherTimer();
            timer.Interval = TimeSpan.FromSeconds(1);
            timer.Tick += (s, e) => {
                if (txtFechaVenta != null)
                    txtFechaVenta.Text = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss");
            };
            timer.Start();

            db = new DatabaseManager();

            CargarProductos();
            ActualizarTotales();
            ActualizarEstadoVenta();

            cmbMetodoPago.SelectionChanged += CmbMetodoPago_SelectionChanged;

            if (txtCambio != null)
                txtCambio.Visibility = Visibility.Collapsed;
            txtEfectivoRecibido.KeyDown += TxtEfectivoRecibido_KeyDown;

            // ========================================
            // FOCO AUTOMÁTICO AL ABRIR LA VENTANA (Cambio 3)
            // ========================================
            this.Loaded += (s, e) =>
            {
                txtBuscarProducto.Focus();
                txtBuscarProducto.SelectAll();
            };
        }

        // ========================================
        // RECALCULAR CAMBIO - NUEVO MÉTODO
        // ========================================
        private void RecalcularCambio()
        {
            if (txtEfectivoRecibido != null && !string.IsNullOrEmpty(txtEfectivoRecibido.Text))
            {
                CalcularCambio();
            }
        }

        // ========================================
        // CÁLCULO DE CAMBIO MEJORADO
        // ========================================
        private void CalcularCambio()
        {
            if (txtCambio == null || txtEfectivoRecibido == null) return;

            if (string.IsNullOrEmpty(txtEfectivoRecibido.Text) ||
                txtEfectivoRecibido.Text == "0.00" ||
                txtEfectivoRecibido.Text == "0")
            {
                txtCambio.Visibility = Visibility.Collapsed;
                txtCambio.Text = "Cambio: $0.00";
                return;
            }

            if (decimal.TryParse(txtEfectivoRecibido.Text, out decimal efectivoRecibido) && efectivoRecibido > 0)
            {
                decimal subtotal = carrito.Sum(item => item.Subtotal);
                decimal iva = subtotal * 0.16m;
                decimal total = subtotal + iva;
                decimal cambio = efectivoRecibido - total;

                if (cambio >= 0)
                {
                    txtCambio.Text = $"Cambio: {cambio:C2}";
                    txtCambio.Foreground = new SolidColorBrush(Color.FromRgb(25, 118, 210));
                    txtCambio.Visibility = Visibility.Visible;
                }
                else
                {
                    txtCambio.Text = $"Faltan: {Math.Abs(cambio):C2}";
                    txtCambio.Foreground = new SolidColorBrush(Color.FromRgb(211, 47, 47));
                    txtCambio.Visibility = Visibility.Visible;
                }
            }
            else
            {
                txtCambio.Visibility = Visibility.Collapsed;
            }
        }

        // ========================================
        // ACTUALIZAR TOTALES (MODIFICADO)
        // ========================================
        private void ActualizarTotales()
        {
            decimal subtotal = carrito.Sum(item => item.Subtotal);
            decimal iva = subtotal * 0.16m;
            decimal total = subtotal + iva;

            if (txtSubtotal != null)
                txtSubtotal.Text = $"Subtotal: {subtotal:C2}";

            if (txtIVA != null)
                txtIVA.Text = $"IVA (16%): {iva:C2}";

            if (txtTotal != null)
                txtTotal.Text = $"TOTAL: {total:C2}";

            if (txtInfoVenta != null)
                txtInfoVenta.Text = $"🛒 {carrito.Count} productos - Total: {total:C2}";

            // Recalcular el cambio cuando cambia el total
            RecalcularCambio();
        }

        // ========================================
        // ACTUALIZAR ESTADO DEL CARRITO
        // ========================================
        private void ActualizarEstadoVenta()
        {
            if (txtCantidadItems != null)
                txtCantidadItems.Text = $"({carrito.Count} items)";
        }

        // ========================================
        // ACTUALIZAR CARRITO EN UI
        // ========================================
        private void ActualizarCarrito()
        {
            if (dgCarrito != null)
            {
                dgCarrito.ItemsSource = null;
                dgCarrito.ItemsSource = carrito;
            }
        }

        // ========================================
        // VALIDAR STOCK CON REGLA: NO VENDER SI stock_actual < stock_minimo
        // ========================================
        private bool ValidarStockParaVenta(string codigoBarras, int cantidadSolicitada, out string mensajeError, out bool requiereAlerta)
        {
            mensajeError = "";
            requiereAlerta = false;

            try
            {
                var dt = new DatabaseManager().Find("producto", "{ _id: @0 }", null, 0, codigoBarras);

                if (dt.Rows.Count == 0)
                {
                    mensajeError = "Producto no encontrado";
                    return false;
                }

                int stockActual = Convert.ToInt32(dt.Rows[0]["stock_actual"]);
                int stockMinimo = Convert.ToInt32(dt.Rows[0]["stock_minimo"]);
                string nombre = dt.Rows[0]["nombre"].ToString();

                // CASO 1: stock_actual < stock_minimo → NO PERMITIR
                if (stockActual < stockMinimo)
                {
                    mensajeError = $"❌ No se puede vender '{nombre}'. Stock actual ({stockActual}) es menor al mínimo ({stockMinimo}).\n\n" +
                                  $"Contacte al almacenista para reabastecimiento urgente.";
                    return false;
                }

                // CASO 2: stock_actual == stock_minimo → PERMITIR CON ALERTA
                if (stockActual == stockMinimo)
                {
                    requiereAlerta = true;
                    mensajeError = $"⚠️ ALERTA: '{nombre}' está en su stock mínimo ({stockMinimo} unidades).\n" +
                                  $"Si vendes {cantidadSolicitada} unidades, el stock quedará en {stockActual - cantidadSolicitada} (por debajo del mínimo).\n\n" +
                                  $"¿Deseas continuar con la venta?";
                    return true;
                }

                // CASO 3: stock_actual > stock_minimo → PERMITIR NORMAL
                if (cantidadSolicitada > stockActual)
                {
                    mensajeError = $"Stock insuficiente para '{nombre}'. Disponible: {stockActual}, Solicitado: {cantidadSolicitada}";
                    return false;
                }

                return true;
            }
            catch (Exception ex)
            {
                mensajeError = $"Error al validar stock: {ex.Message}";
                return false;
            }
        }

        // ========================================
        // CARGAR PRODUCTOS DESDE BD
        // ========================================
        /// <summary>
        /// Productos con el nombre de su categoría (antes: LEFT JOIN categoria).
        /// filtroProducto se aplica antes del $lookup; filtroFinal después (puede usar "categoria").
        /// </summary>
        private static string ProductosVentaPipeline(string filtroProducto, string filtroFinal = "{}") => $@"[
            {{ $match: {filtroProducto} }},
            {{ $lookup: {{ from: 'categoria', localField: 'categoria_id', foreignField: '_id', as: 'c' }} }},
            {{ $set: {{ categoria: {{ $ifNull: [ {{ $first: '$c.nombre' }}, 'Sin categoría' ] }} }} }},
            {{ $match: {filtroFinal} }},
            {{ $sort: {{ nombre: 1 }} }},
            {{ $project: {{ codigo_barras: 1, nombre: 1, precio_venta: 1, stock_actual: 1, categoria: 1 }} }} ]";

        private void CargarProductos()
        {
            try
            {
                var db = new DatabaseManager();

                var dataTable = db.Aggregate("producto", ProductosVentaPipeline("{ estatus: 'Activo' }"));
                dgProductosVenta.ItemsSource = dataTable.DefaultView;

                if (txtInfoVenta != null)
                    txtInfoVenta.Text = $"📦 {dataTable.Rows.Count} productos disponibles";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar productos: {ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ========================================
        // OBTENER STOCK ACTUAL
        // ========================================
        private int ObtenerStockProducto(string codigoBarras)
        {
            try
            {
                var db = new DatabaseManager();
                var producto = db.FindOne("producto", "{ _id: @0 }", codigoBarras);
                return producto != null ? producto["stock_actual"].ToInt32() : 0;
            }
            catch
            {
                return 0;
            }
        }

        // ========================================
        // AGREGAR PRODUCTO AL CARRITO
        // ========================================
        private void BtnAgregarProducto_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var button = sender as Button;
                if (button?.DataContext == null) return;

                var row = button.DataContext as System.Data.DataRowView;
                if (row == null) return;

                string codigoBarras = row["codigo_barras"].ToString();
                string nombre = row["nombre"].ToString();
                decimal precio = Convert.ToDecimal(row["precio_venta"]);

                // Validar stock con la nueva regla
                if (!ValidarStockParaVenta(codigoBarras, 1, out string mensaje, out bool requiereAlerta))
                {
                    MessageBox.Show(mensaje, "Stock Insuficiente", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (requiereAlerta)
                {
                    var result = MessageBox.Show(mensaje, "Alerta de Stock Mínimo",
                        MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (result == MessageBoxResult.No) return;
                }

                var itemExistente = carrito.Find(i => i.CodigoBarras == codigoBarras);

                if (itemExistente != null)
                {
                    itemExistente.Cantidad++;
                }
                else
                {
                    carrito.Add(new ItemCarrito
                    {
                        CodigoBarras = codigoBarras,
                        Nombre = nombre,
                        Precio = precio,
                        Cantidad = 1
                    });
                }

                ActualizarCarrito();
                ActualizarTotales();
                ActualizarEstadoVenta();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error: {ex.Message}", "Error");
            }
        }

        // ========================================
        // AUMENTAR CANTIDAD EN CARRITO
        // ========================================
        private void BtnAumentarCantidad_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button?.DataContext is ItemCarrito item)
            {
                int stockDisponible = ObtenerStockProducto(item.CodigoBarras);
                if (item.Cantidad + 1 > stockDisponible)
                {
                    MessageBox.Show($"No hay suficiente stock para '{item.Nombre}'\nStock disponible: {stockDisponible}",
                        "Stock Insuficiente", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                item.Cantidad++;
                ActualizarCarrito();
                ActualizarTotales();
                ActualizarEstadoVenta();
            }
        }

        // ========================================
        // DISMINUIR CANTIDAD EN CARRITO
        // ========================================
        private void BtnDisminuirCantidad_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button?.DataContext is ItemCarrito item)
            {
                if (item.Cantidad > 1)
                {
                    item.Cantidad--;
                    ActualizarCarrito();
                    ActualizarTotales();
                }
                else
                {
                    carrito.Remove(item);
                    ActualizarCarrito();
                    ActualizarTotales();
                }
                ActualizarEstadoVenta();
            }
        }

        // ========================================
        // ELIMINAR ITEM DEL CARRITO
        // ========================================
        private void BtnEliminarItem_Click(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button?.DataContext is ItemCarrito item)
            {
                carrito.Remove(item);
                ActualizarCarrito();
                ActualizarTotales();
                ActualizarEstadoVenta();

                if (txtInfoVenta != null)
                    txtInfoVenta.Text = "🗑️ Producto eliminado del carrito";
            }
        }

        // ========================================
        // LIMPIAR CARRITO COMPLETO
        // ========================================
        private void BtnLimpiarCarrito_Click(object sender, RoutedEventArgs e)
        {
            if (carrito.Count > 0)
            {
                if (MessageBox.Show("¿Estás seguro de limpiar todo el carrito?", "Confirmar",
                    MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                {
                    carrito.Clear();
                    ActualizarCarrito();
                    ActualizarTotales();
                    CalcularCambio();
                    ActualizarEstadoVenta();

                    if (txtCambio != null)
                        txtCambio.Visibility = Visibility.Collapsed;

                    if (txtInfoVenta != null)
                        txtInfoVenta.Text = "🔄 Carrito limpiado - Listo para nueva venta";
                }
            }
        }

        // ========================================
        // BÚSQUEDA DE PRODUCTOS CON SCANNER AUTOMÁTICO (Cambio 1)
        // ========================================
        private void TxtBuscarProducto_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (txtBuscarProducto == null) return;
            string texto = txtBuscarProducto.Text.Trim();

            if (string.IsNullOrWhiteSpace(texto) ||
                texto == "Buscar por código o nombre...") return;

            // Si parece código de barras (solo números, 8+ dígitos)
            // el escáner manda Enter al final — lo detectamos por longitud
            if (texto.All(char.IsDigit) && texto.Length >= 8)
            {
                AgregarProductoPorCodigo(texto);
                txtBuscarProducto.Clear();
                return;
            }

            // Si es texto (nombre), mostrar resultados normales
            BtnBuscarProducto_Click(sender, e);
        }

        // ========================================
        // AGREGAR PRODUCTO POR CÓDIGO DE BARRAS (SCANNER) (Cambio 1)
        // ========================================
        private void AgregarProductoPorCodigo(string codigo)
        {
            try
            {
                var db = new DatabaseManager();
                var dt = db.Find("producto", "{ _id: @0, estatus: 'Activo' }", null, 0, codigo);

                if (dt.Rows.Count == 0)
                {
                    txtInfoVenta.Text = $"⚠ Código no encontrado: {codigo}";
                    return;
                }

                var row = dt.Rows[0];
                string codigoBarras = row["codigo_barras"].ToString();
                string nombre = row["nombre"].ToString();
                decimal precio = Convert.ToDecimal(row["precio_venta"]);
                int stock = Convert.ToInt32(row["stock_actual"]);

                // Validar stock
                if (!ValidarStockParaVenta(codigoBarras, 1, out string mensajeError, out bool requiereAlerta))
                {
                    MessageBox.Show(mensajeError, "Sin stock");
                    return;
                }
                if (requiereAlerta)
                {
                    if (MessageBox.Show(mensajeError, "Alerta de stock",
                        MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                        return;
                }

                // Ya está en el carrito → sumar cantidad
                var existente = carrito.FirstOrDefault(i => i.CodigoBarras == codigoBarras);
                if (existente != null)
                {
                    existente.Cantidad++;
                }
                else
                {
                    carrito.Add(new ItemCarrito
                    {
                        CodigoBarras = codigoBarras,
                        Nombre = nombre,
                        Precio = precio,
                        Cantidad = 1
                    });
                }

                ActualizarCarrito();
                ActualizarTotales();
                ActualizarEstadoVenta();
                txtInfoVenta.Text = $"✅ {nombre} agregado";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al agregar producto:\n{ex.Message}", "Error");
            }
        }

        private void BtnBuscarProducto_Click(object sender, RoutedEventArgs e)
        {
            if (txtBuscarProducto == null) return;

            string textoBusqueda = txtBuscarProducto.Text.Trim();

            if (textoBusqueda == "Buscar por código o nombre..." || string.IsNullOrWhiteSpace(textoBusqueda))
            {
                CargarProductos();
                return;
            }

            try
            {
                var db = new DatabaseManager();
                var dataTable = db.Aggregate("producto",
                    ProductosVentaPipeline("{ estatus: 'Activo' }",
                        "{ $or: [ { nombre: { $regex: @0, $options: 'i' } }, { codigo_barras: { $regex: @0, $options: 'i' } }, { categoria: { $regex: @0, $options: 'i' } } ] }"),
                    Mql.Like(textoBusqueda));
                dgProductosVenta.ItemsSource = dataTable.DefaultView;

                if (dataTable.Rows.Count == 0 && txtInfoVenta != null)
                {
                    txtInfoVenta.Text = "🔍 No se encontraron productos con ese criterio";
                }
                else if (txtInfoVenta != null)
                {
                    txtInfoVenta.Text = $"🔍 {dataTable.Rows.Count} productos encontrados";
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al buscar productos: {ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnLimpiarBusqueda_Click(object sender, RoutedEventArgs e)
        {
            if (txtBuscarProducto != null)
            {
                txtBuscarProducto.Text = "Buscar por código o nombre...";
                txtBuscarProducto.Foreground = Brushes.Gray;
            }

            CargarProductos();

            if (txtInfoVenta != null)
                txtInfoVenta.Text = "Búsqueda limpiada - Mostrando todos los productos";
        }

        // ========================================
        // EVENTOS DE TEXTO PARA BÚSQUEDA
        // ========================================
        private void TxtBuscarProducto_GotFocus(object sender, RoutedEventArgs e)
        {
            if (txtBuscarProducto != null && txtBuscarProducto.Text == "Buscar por código o nombre...")
            {
                txtBuscarProducto.Text = "";
                txtBuscarProducto.Foreground = Brushes.Black;
            }
        }

        private void TxtBuscarProducto_LostFocus(object sender, RoutedEventArgs e)
        {
            if (txtBuscarProducto != null && string.IsNullOrWhiteSpace(txtBuscarProducto.Text))
            {
                txtBuscarProducto.Text = "Buscar por código o nombre...";
                txtBuscarProducto.Foreground = Brushes.Gray;
            }
        }

        // ========================================
        // EVENTOS DE EFECTIVO Y CAMBIO
        // ========================================
        private void TxtEfectivoRecibido_GotFocus(object sender, RoutedEventArgs e)
        {
            if (txtEfectivoRecibido.Text == "0.00" || txtEfectivoRecibido.Text == "0,00")
            {
                txtEfectivoRecibido.Text = "";
                txtEfectivoRecibido.Foreground = System.Windows.Media.Brushes.Black;
            }

            txtEfectivoRecibido.SelectAll();
        }

        private void TxtEfectivoRecibido_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtEfectivoRecibido.Text))
            {
                txtEfectivoRecibido.Text = "0.00";
                txtEfectivoRecibido.Foreground = System.Windows.Media.Brushes.Gray;
            }
            else
            {
                if (decimal.TryParse(txtEfectivoRecibido.Text, out decimal valor))
                {
                    txtEfectivoRecibido.Text = valor.ToString("F2");
                    txtEfectivoRecibido.Foreground = System.Windows.Media.Brushes.Black;
                }
                else
                {
                    txtEfectivoRecibido.Text = "0.00";
                    txtEfectivoRecibido.Foreground = System.Windows.Media.Brushes.Gray;
                }
            }
        }

        private void TxtEfectivoRecibido_TextChanged(object sender, TextChangedEventArgs e)
        {
            string texto = txtEfectivoRecibido.Text;
            if (!string.IsNullOrEmpty(texto))
            {
                string limpio = System.Text.RegularExpressions.Regex.Replace(texto, @"[^0-9.,]", "");
                if (limpio != texto)
                {
                    txtEfectivoRecibido.Text = limpio;
                    txtEfectivoRecibido.CaretIndex = limpio.Length;
                }
            }
            CalcularCambio();
        }

        private void TxtEfectivoRecibido_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                if (decimal.TryParse(txtEfectivoRecibido.Text, out decimal valor))
                {
                    txtEfectivoRecibido.Text = valor.ToString("F2");
                }
                CalcularCambio();
                btnFinalizarVenta.Focus();
            }
        }

        // ========================================
        // MÉTODO DE PAGO
        // ========================================
        private void CmbMetodoPago_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cmbMetodoPago.SelectedItem is ComboBoxItem selectedItem)
            {
                string metodoPago = selectedItem.Tag.ToString();

                if (metodoPago == "Efectivo")
                {
                    if (txtEfectivoRecibido != null)
                    {
                        txtEfectivoRecibido.IsEnabled = true;
                        txtEfectivoRecibido.Text = "0.00";
                    }
                    if (txtCambio != null)
                        txtCambio.Visibility = Visibility.Collapsed;
                }
                else
                {
                    if (txtEfectivoRecibido != null)
                    {
                        txtEfectivoRecibido.IsEnabled = false;
                        txtEfectivoRecibido.Text = "0.00";
                    }
                    if (txtCambio != null)
                        txtCambio.Visibility = Visibility.Collapsed;
                }
            }
        }

        // ========================================
        // BOTÓN DEVOLUCIÓN
        // ========================================
        private void BtnDevolucion_Click(object sender, RoutedEventArgs e)
        {
            var devolucionWindow = new DevolucionWindow();
            devolucionWindow.Owner = this;
            devolucionWindow.ShowDialog();
            CargarProductos();
        }

        // ========================================
        // BOTÓN MERMA
        // ========================================
        private void BtnMerma_Click(object sender, RoutedEventArgs e)
        {
            var mermaWindow = new MermaWindow();
            mermaWindow.Owner = this;
            mermaWindow.ShowDialog();
            CargarProductos();
        }

        // ========================================
        // FINALIZAR VENTA
        // ========================================
        private void BtnFinalizarVenta_Click(object sender, RoutedEventArgs e)
        {
            // ========================================
            // 1. VALIDAR QUE EL CARRITO NO ESTÉ VACÍO
            // ========================================
            if (carrito.Count == 0)
            {
                MessageBox.Show("El carrito está vacío", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            // ========================================
            // 2. VALIDAR STOCK DE TODOS LOS PRODUCTOS
            // ========================================
            foreach (var item in carrito)
            {
                if (!ValidarStockParaVenta(item.CodigoBarras, item.Cantidad, out string mensaje, out bool requiereAlerta))
                {
                    MessageBox.Show(mensaje, "Stock Insuficiente", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                if (requiereAlerta)
                {
                    var result = MessageBox.Show(mensaje, "Alerta de Stock Mínimo",
                        MessageBoxButton.YesNo, MessageBoxImage.Warning);
                    if (result == MessageBoxResult.No) return;
                }
            }

            // ========================================
            // 3. CALCULAR TOTALES
            // ========================================
            decimal subtotal = carrito.Sum(item => item.Subtotal);
            decimal iva = subtotal * 0.16m;
            decimal total = subtotal + iva;

            // ========================================
            // 4. VALIDAR MÉTODO DE PAGO
            // ========================================
            if (cmbMetodoPago.SelectedItem == null)
            {
                MessageBox.Show("Selecciona un método de pago", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                cmbMetodoPago.Focus();
                return;
            }

            string metodoPago = ((ComboBoxItem)cmbMetodoPago.SelectedItem).Tag.ToString();

            if (cmbTipoID.SelectedItem == null)
            {
                MessageBox.Show("Selecciona el tipo de identificación verificada", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                cmbTipoID.Focus();
                return;
            }

            string tipoId = ((ComboBoxItem)cmbTipoID.SelectedItem).Tag.ToString();

            decimal pagoConDecimal = 0;
            decimal cambioDecimal = 0;

            if (metodoPago == "Efectivo")
            {
                if (string.IsNullOrWhiteSpace(txtEfectivoRecibido.Text))
                {
                    MessageBox.Show("Ingresa el efectivo recibido", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    txtEfectivoRecibido.Focus();
                    return;
                }

                if (!decimal.TryParse(txtEfectivoRecibido.Text, out pagoConDecimal))
                {
                    MessageBox.Show("El monto ingresado no es válido", "Error",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    txtEfectivoRecibido.Focus();
                    return;
                }

                if (pagoConDecimal < total)
                {
                    MessageBox.Show($"El efectivo recibido ({pagoConDecimal:C2}) es menor al total ({total:C2})",
                        "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                    txtEfectivoRecibido.Focus();
                    return;
                }

                cambioDecimal = pagoConDecimal - total;
            }
            else
            {
                pagoConDecimal = total;
                cambioDecimal = 0;
            }

            // ========================================
            // 5. CONFIRMAR VENTA
            // ========================================
            string mensajeConfirmacion = $"RESUMEN DE LA VENTA:\n\n";
            mensajeConfirmacion += $"Subtotal: {subtotal:C2}\n";
            mensajeConfirmacion += $"IVA (16%): {iva:C2}\n";
            mensajeConfirmacion += $"TOTAL: {total:C2}\n\n";
            mensajeConfirmacion += $"Método de pago: {metodoPago}\n";
            mensajeConfirmacion += $"Pago con: {pagoConDecimal:C2}\n";
            mensajeConfirmacion += $"Cambio: {cambioDecimal:C2}\n";
            mensajeConfirmacion += $"ID verificada: {tipoId}\n\n";
            mensajeConfirmacion += $"¿Deseas finalizar la venta?";

            if (MessageBox.Show(mensajeConfirmacion, "Confirmar Venta",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            // ========================================
            // 6. REGISTRAR VENTA EN BD
            // Migrado a TransaccionScope - lee la conexión desde appsettings.json.5
            // El descuento de stock (antes trigger trg_actualizar_stock_venta) y la auditoría
            // (antes trg_venta_insert) se hacen dentro de la misma transacción.
            // ========================================
            long folioVenta = 0;

            using var scope = db.AbrirTransaccion();
            try
            {
                int folio = scope.SiguienteId("venta");
                folioVenta = folio;

                scope.Insert("venta", new BsonDocument
                {
                    { "_id", folio },
                    { "folio_venta", folio },
                    { "fecha_hora", Mql.Ahora },
                    { "empleado_id", SesionActual.IdEmpleado },
                    { "turno", SesionActual.Turno },
                    { "subtotal", subtotal },
                    { "descuento", 0m },
                    { "total", total },
                    { "metodo_pago", metodoPago },
                    { "pago_con", pagoConDecimal },
                    { "cambio", cambioDecimal },
                    { "tipo_id_verificada", tipoId },
                    { "estado", "Completada" },
                    { "motivo_cancelacion", BsonNull.Value },
                    { "empleado_autorizo_cancelacion_id", BsonNull.Value },
                    { "fecha_hora_cancelacion", BsonNull.Value }
                });

                foreach (var item in carrito)
                {
                    scope.Insert("detalle_venta", new BsonDocument
                    {
                        { "folio_venta", folio },
                        { "producto_id", item.CodigoBarras },
                        { "cantidad", item.Cantidad },
                        { "precio_unitario", item.Precio },
                        { "descuento_aplicado", 0m },
                        { "subtotal", item.Subtotal },
                        { "total", item.Subtotal }
                    });
                    scope.Update("producto", "{ _id: @0 }", "{ $inc: { stock_actual: @1 } }",
                        item.CodigoBarras, -item.Cantidad);
                }

                scope.Auditar("INSERT", "venta", folio, null,
                    $"Venta registrada | Total: ${total:0.00} | Método: {metodoPago}");

                scope.Commit();

                var productosTicket = new List<TicketWindow.ProductoTicket>();
                foreach (var item in carrito)
                {
                    productosTicket.Add(new TicketWindow.ProductoTicket
                    {
                        Cantidad = item.Cantidad,
                        Nombre = item.Nombre,
                        Precio = item.Precio,
                        Subtotal = item.Subtotal
                    });
                }

                var ticketWindow = new TicketWindow(
                    folio: folioVenta,
                    fecha: DateTime.Now,
                    cajero: SesionActual.NombreCompleto,
                    turno: SesionActual.Turno,
                    productos: productosTicket,
                    subtotal: subtotal,
                    iva: iva,
                    total: total,
                    metodoPago: metodoPago,
                    pagoCon: pagoConDecimal,
                    cambio: cambioDecimal,
                    tipoID: tipoId
                );

                ticketWindow.Owner = this;
                ticketWindow.ShowDialog();

                carrito.Clear();
                ActualizarCarrito();
                ActualizarTotales();

                if (txtEfectivoRecibido != null)
                    txtEfectivoRecibido.Text = "0.00";

                if (txtInfoVenta != null)
                    txtInfoVenta.Text = $"✅ Venta #{folioVenta} registrada - Total: {total:C2}";

                CargarProductos();
            }
            catch (Exception ex)
            {
                scope.Rollback();
                MessageBox.Show($"❌ Error al registrar la venta:\n\n{ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ========================================
        // VOLVER AL MENÚ PRINCIPAL
        // ========================================
        private void BtnVolverMenu_Click(object sender, RoutedEventArgs e)
        {
            if (this.Owner is MainWindow mainWindow)
            {
                mainWindow.Show();
            }
            this.Close();
        }

        private void DgProductosVenta_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // Puede dejarse vacío
        }

        protected override void OnClosed(EventArgs e)
        {
            timer?.Stop();
            base.OnClosed(e);
        }
    }
}