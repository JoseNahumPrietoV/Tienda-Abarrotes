using MySqlConnector;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace SistemaTienda
{
    public partial class ComprasWindow : Window
    {
        // ========================================
        // MODELOS
        // ========================================

        public class OrdenCompra
        {
            public string FolioOrden { get; set; }
            public int IdProveedor { get; set; }
            public string NombreProveedor { get; set; }
            public decimal Total { get; set; }
            public string Estado { get; set; }
            public string FechaCreacion { get; set; }
            public string FechaProcesado { get; set; }
            public string FechaRecibido { get; set; }
        }

        public class CarritoTemporalItem : INotifyPropertyChanged
        {
            public string CodigoBarras { get; set; }
            public string NombreProducto { get; set; }
            public decimal PrecioCompra { get; set; }
            public int CategoriaId { get; set; }
            public string Categoria { get; set; }
            public int StockActual { get; set; }
            public int StockMinimo { get; set; }
            public int CantidadFaltante { get; set; }
            public string EstadoStock { get; set; }
            public decimal Subtotal { get; set; }

            private int _cantidadSugerida;
            public int CantidadSugerida
            {
                get => _cantidadSugerida;
                set { _cantidadSugerida = value; Subtotal = value * PrecioCompra; OnPropertyChanged(nameof(CantidadSugerida)); OnPropertyChanged(nameof(Subtotal)); }
            }

            public event PropertyChangedEventHandler PropertyChanged;
            protected virtual void OnPropertyChanged(string p) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));
        }

        public class DetalleOrdenCompra
        {
            public string FolioOrden { get; set; }
            public string ProductoId { get; set; }
            public string NombreProducto { get; set; }
            public string CodigoBarras { get; set; }
            public int CantidadSolicitada { get; set; }
            public int CantidadRecibida { get; set; }
            public decimal PrecioUnitario { get; set; }
            public decimal SubtotalSolicitado { get; set; }
            public decimal SubtotalRecibido { get; set; }
        }

        public class ProductoDisponible
        {
            public string CodigoBarras { get; set; }
            public string Nombre { get; set; }
            public string Categoria { get; set; }
            public decimal PrecioCompra { get; set; }
            public decimal PrecioVenta { get; set; }
            public int StockActual { get; set; }
            public int StockMinimo { get; set; }
        }

        public class ProductoEnCompra : INotifyPropertyChanged
        {
            public string CodigoBarras { get; set; }
            public string NombreProducto { get; set; }
            public decimal SubtotalSolicitado { get; set; }

            private int _cantidadSolicitada;
            public int CantidadSolicitada
            {
                get => _cantidadSolicitada;
                set { _cantidadSolicitada = value; CalcularSubtotal(); OnPropertyChanged(nameof(CantidadSolicitada)); OnPropertyChanged(nameof(SubtotalSolicitado)); }
            }

            private decimal _precioUnitario;
            public decimal PrecioUnitario
            {
                get => _precioUnitario;
                set { _precioUnitario = value; CalcularSubtotal(); OnPropertyChanged(nameof(PrecioUnitario)); OnPropertyChanged(nameof(SubtotalSolicitado)); }
            }

            private void CalcularSubtotal() => SubtotalSolicitado = CantidadSolicitada * PrecioUnitario;

            public event PropertyChangedEventHandler PropertyChanged;
            protected virtual void OnPropertyChanged(string p) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(p));
        }

        public class Proveedor
        {
            public int IdProveedor { get; set; }
            public string NombreComercial { get; set; }
            public string Telefono { get; set; }
            public string Email { get; set; }
        }

        // ========================================
        // MÉTODOS AUXILIARES UI
        // ========================================

        private void AddHeaderCell(Grid grid, int col, string text)
        {
            var tb = new TextBlock
            {
                Text = text,
                FontWeight = FontWeights.Bold,
                FontSize = 11,
                Background = new SolidColorBrush(Color.FromRgb(52, 73, 94)),
                Foreground = Brushes.White,
                Padding = new Thickness(8, 5, 8, 5),
                TextAlignment = col == 0 ? TextAlignment.Left : TextAlignment.Center
            };
            Grid.SetColumn(tb, col);
            grid.Children.Add(tb);
        }

        private void AddDataCell(Grid grid, int col, string text, TextAlignment align)
        {
            var tb = new TextBlock
            {
                Text = text,
                FontSize = 11,
                Padding = new Thickness(5, 5, 5, 5),
                TextAlignment = align,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(tb, col);
            grid.Children.Add(tb);
        }

        private void AddInfoRow(StackPanel s, string label, string value)
        {
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            var l = new TextBlock { Text = label, FontWeight = FontWeights.SemiBold, FontSize = 12 };
            var v = new TextBlock { Text = value, FontSize = 12 };
            Grid.SetColumn(l, 0); Grid.SetColumn(v, 1);
            g.Children.Add(l); g.Children.Add(v);
            s.Children.Add(g);
        }

        // ========================================
        // ESTADO
        // ========================================

        private OrdenCompra ordenSeleccionada;
        private List<ProductoEnCompra> productosEnOrden;
        private string ordenActualFolio = "";
        private bool modoEdicion = false;
        private DispatcherTimer timer;
        private HashSet<string> productosPendientesSeleccionados = new HashSet<string>();

        // ========================================
        // CONSTRUCTOR
        // ========================================

        public ComprasWindow()
        {
            try
            {
                InitializeComponent();
                productosEnOrden = new List<ProductoEnCompra>();

                timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                timer.Tick += (s, e) => { if (txtFechaActual != null) txtFechaActual.Text = DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss"); };
                timer.Start();

                this.Closing += (s, e) =>
                {
                    timer?.Stop();
                    if (this.Owner != null && !this.Owner.IsVisible) this.Owner.Show();
                };

                this.Loaded += ComprasWindow_Loaded;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error crítico al inicializar ComprasWindow: {ex.Message}",
                    "Error de Inicialización", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ComprasWindow_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                if (dgProductosDisponibles == null)
                {
                    System.Diagnostics.Debug.WriteLine("Error: dgProductosDisponibles no está inicializado");
                    return;
                }

                if (pnlPlazoCredito != null)
                    pnlPlazoCredito.Visibility = Visibility.Collapsed;

                CargarOrdenesCompra();
                CargarProveedores();
                CargarCategoriasProductos();
                CargarProductosDisponibles();
                CargarProductosPendientes();
                VerificarProductosPendientes();
                ActualizarResumen();
                LimpiarOrdenActual();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar datos: {ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ========================================
        // FORMA DE PAGO / PLAZO CRÉDITO
        // ========================================
        private void CmbFormaPago_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cmbFormaPago?.SelectedItem is ComboBoxItem selected && pnlPlazoCredito != null)
            {
                bool esCredito = selected.Tag?.ToString() == "Crédito";
                pnlPlazoCredito.Visibility = esCredito ? Visibility.Visible : Visibility.Collapsed;

                if (esCredito && string.IsNullOrWhiteSpace(txtPlazoCredito?.Text))
                    if (txtPlazoCredito != null) txtPlazoCredito.Text = "30";
            }
        }

        // ========================================
        // VERIFICAR / CARGAR CARRITO TEMPORAL
        // ========================================

        private void VerificarProductosPendientes()
        {
            try
            {
                var db = new DatabaseManager();
                int count = Convert.ToInt32(db.ExecuteScalar(
                    "SELECT COUNT(*) FROM v_productos_stock_bajo"));

                if (pnlAlertaCarrito != null)
                    pnlAlertaCarrito.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
                if (count > 0 && txtAlertaCarrito != null)
                    txtAlertaCarrito.Text = $"⚠️ Hay {count} producto(s) con stock bajo que necesitan reabastecimiento";
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error verificar stock bajo: {ex.Message}");
            }
        }

        private void BtnCargarListaCompras_Click(object sender, RoutedEventArgs e)
        {
            CargarProductosDesdeCarritoTemporal();
            VerificarProductosPendientes();
        }

        private void CargarProductosDesdeCarritoTemporal()
        {
            try
            {
                var db = new DatabaseManager();
                int count = Convert.ToInt32(db.ExecuteScalar(
                    "SELECT COUNT(*) FROM v_productos_stock_bajo"));

                if (count > 0)
                {
                    var res = MessageBox.Show(
                        $"⚠️ Hay {count} producto(s) con stock bajo.\n\n" +
                        "Puedes verlos en la pestaña 'STOCK BAJO' y agregarlos al carrito cuando los necesites.\n\n" +
                        "¿Deseas ir a esa pestaña ahora?",
                        "Productos con stock bajo", MessageBoxButton.YesNo, MessageBoxImage.Question);

                    if (res == MessageBoxResult.Yes && tabListaPendiente != null)
                        tabListaPendiente.IsSelected = true;
                }
                else
                {
                    MessageBox.Show("✅ No hay productos con stock bajo en este momento.",
                        "Stock OK", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CargarProductosPendientes()
        {
            try
            {
                var db = new DatabaseManager();
                var dt = db.ExecuteQuery(
                    @"SELECT codigo_barras, nombre_producto, categoria_id, categoria,
                     precio_compra, stock_actual, stock_minimo,
                     cantidad_faltante, cantidad_sugerida, estado_stock
              FROM v_productos_stock_bajo");

                var lista = new List<CarritoTemporalItem>();
                decimal tot = 0;
                foreach (System.Data.DataRow row in dt.Rows)
                {
                    var item = new CarritoTemporalItem
                    {
                        CodigoBarras = row["codigo_barras"].ToString(),
                        NombreProducto = row["nombre_producto"].ToString(),
                        CategoriaId = Convert.ToInt32(row["categoria_id"]),
                        Categoria = row["categoria"].ToString(),
                        PrecioCompra = Convert.ToDecimal(row["precio_compra"]),
                        StockActual = Convert.ToInt32(row["stock_actual"]),
                        StockMinimo = Convert.ToInt32(row["stock_minimo"]),
                        CantidadFaltante = Convert.ToInt32(row["cantidad_faltante"]),
                        EstadoStock = row["estado_stock"].ToString(),
                        CantidadSugerida = Convert.ToInt32(row["cantidad_sugerida"])
                    };
                    lista.Add(item);
                    tot += item.CantidadSugerida * item.PrecioCompra;
                }

                dgProductosPendientes.ItemsSource = lista;
                txtContadorPendientes.Text = $"{lista.Count} productos con stock bajo";
                txtTotalPendientes.Text = tot.ToString("C2");
                txtResumenPendientes.Text = lista.Count > 0
                    ? $"Hay {lista.Count} productos que necesitan reabastecimiento"
                    : "✅ Todos los productos tienen stock suficiente";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar stock bajo: {ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ChkProductoPendiente_Checked(object sender, RoutedEventArgs e)
        {
            if ((sender as CheckBox)?.Tag is string codigo) productosPendientesSeleccionados.Add(codigo);
        }

        private void ChkProductoPendiente_Unchecked(object sender, RoutedEventArgs e)
        {
            if ((sender as CheckBox)?.Tag is string codigo) productosPendientesSeleccionados.Remove(codigo);
        }

        private void ChkSeleccionarTodo_Checked(object sender, RoutedEventArgs e)
        {
            if (dgProductosPendientes.ItemsSource is List<CarritoTemporalItem> items)
            {
                foreach (var i in items)
                    productosPendientesSeleccionados.Add(i.CodigoBarras);
                ActualizarCheckBoxesEnDataGrid(true);
            }
        }
        private void ChkSeleccionarTodo_Unchecked(object sender, RoutedEventArgs e)
        {
            productosPendientesSeleccionados.Clear();
            ActualizarCheckBoxesEnDataGrid(false);
        }

        private void ActualizarCheckBoxesEnDataGrid(bool sel)
        {
            for (int i = 0; i < dgProductosPendientes.Items.Count; i++)
            {
                var row = dgProductosPendientes.ItemContainerGenerator.ContainerFromIndex(i) as DataGridRow;
                if (row != null) { var cb = FindVisualChild<CheckBox>(row); if (cb != null) cb.IsChecked = sel; }
            }
        }

        private T FindVisualChild<T>(DependencyObject parent) where T : DependencyObject
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                var child = VisualTreeHelper.GetChild(parent, i);
                if (child is T t) return t;
                var r = FindVisualChild<T>(child); if (r != null) return r;
            }
            return null;
        }

        private void BtnMoverSeleccionados_Click(object sender, RoutedEventArgs e)
        {
            if (productosPendientesSeleccionados.Count == 0)
            {
                MessageBox.Show("⚠ Selecciona al menos un producto", "Sin selección",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            if (dgProductosPendientes.ItemsSource is List<CarritoTemporalItem> items)
            {
                var seleccionados = items
                    .Where(i => productosPendientesSeleccionados.Contains(i.CodigoBarras))
                    .ToList();

                foreach (var item in seleccionados)
                    AgregarProductoAlCarritoDesdeStockBajo(item);

                ActualizarListaProductosOrden();
                CalcularTotalOrden();

                MessageBox.Show($"✅ Se agregaron {seleccionados.Count} producto(s) al carrito.",
                    "Productos agregados", MessageBoxButton.OK, MessageBoxImage.Information);

                productosPendientesSeleccionados.Clear();
                // Recargamos la lista para refrescar el stock actual
                CargarProductosPendientes();
            }
        }

        private void BtnMoverTodoACarrito_Click(object sender, RoutedEventArgs e)
        {
            if (!(dgProductosPendientes.ItemsSource is List<CarritoTemporalItem> pend) || pend.Count == 0)
            {
                MessageBox.Show("La lista de stock bajo está vacía", "Sin productos",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var conf = MessageBox.Show(
                $"¿Agregar los {pend.Count} producto(s) con stock bajo al carrito?",
                "Confirmar", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (conf != MessageBoxResult.Yes) return;

            foreach (var item in pend)
                AgregarProductoAlCarritoDesdeStockBajo(item);

            ActualizarListaProductosOrden();
            CalcularTotalOrden();

            MessageBox.Show($"✅ Se agregaron {pend.Count} producto(s) al carrito.",
                "Productos agregados", MessageBoxButton.OK, MessageBoxImage.Information);

            productosPendientesSeleccionados.Clear();
            CargarProductosPendientes();
        }

        private void BtnAgregarPendienteAlCarrito_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is CarritoTemporalItem item)
            {
                AgregarProductoAlCarritoDesdeStockBajo(item);
                ActualizarListaProductosOrden();
                CalcularTotalOrden();
                MessageBox.Show($"✅ {item.NombreProducto} se agregó al carrito",
                    "Producto agregado", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        // Helper privado: agrega un item de stock bajo a la lista de productos a comprar
        private void AgregarProductoAlCarritoDesdeStockBajo(CarritoTemporalItem item)
        {
            // Si ya está en el carrito, sumar la cantidad sugerida
            var existente = productosEnOrden.FirstOrDefault(p => p.CodigoBarras == item.CodigoBarras);
            if (existente != null)
            {
                existente.CantidadSolicitada += item.CantidadSugerida;
            }
            else
            {
                productosEnOrden.Add(new ProductoEnCompra
                {
                    CodigoBarras = item.CodigoBarras,
                    NombreProducto = item.NombreProducto,
                    CantidadSolicitada = item.CantidadSugerida,
                    PrecioUnitario = item.PrecioCompra
                });
            }
        }


        // ========================================
        // PROVEEDORES / CATEGORÍAS / PRODUCTOS
        // ========================================

        private void CargarProveedores()
        {
            try
            {
                var dt = new DatabaseManager().ExecuteQuery(
                    "SELECT id_proveedor,nombre_comercial,telefono,email FROM proveedor WHERE estado_proveedor='Activo' ORDER BY nombre_comercial");

                var lista = dt.Rows.Cast<System.Data.DataRow>().Select(r => new Proveedor
                {
                    IdProveedor = Convert.ToInt32(r["id_proveedor"]),
                    NombreComercial = r["nombre_comercial"].ToString(),
                    Telefono = r["telefono"]?.ToString() ?? "",
                    Email = r["email"]?.ToString() ?? ""
                }).ToList();

                cmbProveedores.DisplayMemberPath = "NombreComercial";
                cmbProveedores.SelectedValuePath = "IdProveedor";
                cmbProveedores.ItemsSource = lista;
                if (lista.Count > 0) cmbProveedores.SelectedIndex = 0;
            }
            catch (Exception ex) { MessageBox.Show($"Error al cargar proveedores: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private void CargarCategoriasProductos()
        {
            try
            {
                cmbCategoriasProductos.Items.Clear();
                cmbCategoriasProductos.Items.Add("Todas las categorías");

                var dt = new DatabaseManager().ExecuteQuery("SELECT nombre FROM categoria WHERE estado='Activo' ORDER BY nombre");
                foreach (System.Data.DataRow row in dt.Rows)
                    cmbCategoriasProductos.Items.Add(row["nombre"].ToString());

                cmbCategoriasProductos.SelectedIndex = 0;
            }
            catch (Exception ex) { MessageBox.Show($"Error al cargar categorías: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private void CargarProductosDisponibles(string categoria = null, string busqueda = null)
        {
            try
            {
                if (dgProductosDisponibles == null) return;
                busqueda = busqueda ?? "";
                string sql = @"SELECT p.codigo_barras, p.nombre, c.nombre AS categoria,
                                      p.precio_compra, p.precio_venta, p.stock_actual, p.stock_minimo
                               FROM producto p
                               LEFT JOIN categoria c ON p.categoria_id = c.id_categoria
                               WHERE p.estatus = 'Activo'";

                var pars = new List<MySqlParameter>();
                if (!string.IsNullOrEmpty(categoria) && categoria != "Todas las categorías")
                { sql += " AND c.nombre=@cat"; pars.Add(new MySqlParameter("@cat", categoria)); }
                if (!string.IsNullOrEmpty(busqueda))
                { sql += " AND (p.nombre LIKE @bus OR p.codigo_barras LIKE @bus)"; pars.Add(new MySqlParameter("@bus", $"%{busqueda}%")); }
                sql += " ORDER BY p.nombre";

                var dt = new DatabaseManager().ExecuteQuery(sql, pars.ToArray());
                var lista = dt.Rows.Cast<System.Data.DataRow>().Select(r => new ProductoDisponible
                {
                    CodigoBarras = r["codigo_barras"].ToString(),
                    Nombre = r["nombre"].ToString(),
                    Categoria = r["categoria"]?.ToString() ?? "Sin categoría",
                    PrecioCompra = Convert.ToDecimal(r["precio_compra"]),
                    PrecioVenta = Convert.ToDecimal(r["precio_venta"]),
                    StockActual = Convert.ToInt32(r["stock_actual"]),
                    StockMinimo = Convert.ToInt32(r["stock_minimo"])
                }).ToList();

                dgProductosDisponibles.ItemsSource = lista;
                txtResumenBusqueda.Text = $"{lista.Count} productos disponibles";
            }
            catch (Exception ex) { MessageBox.Show($"Error al cargar productos: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        // ========================================
        // CARRITO DE ORDEN ACTUAL
        // ========================================

        private void BtnAgregarProducto_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is ProductoDisponible prod)
            {
                var ex = productosEnOrden.FirstOrDefault(p => p.CodigoBarras == prod.CodigoBarras);
                if (ex != null) ex.CantidadSolicitada++;
                else productosEnOrden.Add(new ProductoEnCompra { CodigoBarras = prod.CodigoBarras, NombreProducto = prod.Nombre, CantidadSolicitada = 1, PrecioUnitario = prod.PrecioCompra });
                ActualizarListaProductosOrden(); CalcularTotalOrden();
            }
        }

        private void BtnAumentarCantidad_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is ProductoEnCompra p)
            { p.CantidadSolicitada++; ActualizarListaProductosOrden(); CalcularTotalOrden(); }
        }

        private void BtnDisminuirCantidad_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is ProductoEnCompra p)
            {
                if (p.CantidadSolicitada > 1) p.CantidadSolicitada--;
                else productosEnOrden.Remove(p);
                ActualizarListaProductosOrden(); CalcularTotalOrden();
            }
        }

        private void BtnEliminarProducto_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as Button)?.DataContext is ProductoEnCompra p)
            { productosEnOrden.Remove(p); ActualizarListaProductosOrden(); CalcularTotalOrden(); }
        }

        private void BtnLimpiarBusqueda_Click(object sender, RoutedEventArgs e)
        {
            txtBuscarProducto.Text = "";
            cmbCategoriasProductos.SelectedIndex = 0;
            CargarProductosDisponibles();
        }

        private void ActualizarListaProductosOrden()
        {
            dgProductosCompra.ItemsSource = null;
            dgProductosCompra.ItemsSource = productosEnOrden;
        }

        private void CalcularTotalOrden()
            => txtTotalCompra.Text = productosEnOrden.Sum(p => p.SubtotalSolicitado).ToString("C2");

        private void LimpiarOrdenActual()
        {
            productosEnOrden.Clear();
            ActualizarListaProductosOrden();
            CalcularTotalOrden();
            txtFolio.Text = "NUEVA";
            ordenActualFolio = "";
            modoEdicion = false;
            if (cmbProveedores.Items.Count > 0) cmbProveedores.SelectedIndex = 0;
        }

        // ========================================
        // DETECCIÓN Y ACTUALIZACIÓN DE PRECIOS
        // ========================================

        private void DetectarYActualizarCambiosPrecio(List<ProductoEnCompra> productos)
        {
            try
            {
                var db = new DatabaseManager();
                var cambios = new List<string>();
                var updates = new List<(string cod, decimal compra, decimal venta)>();

                foreach (var p in productos)
                {
                    var dt = db.ExecuteQuery("SELECT precio_compra,precio_venta,nombre FROM producto WHERE codigo_barras=@c",
                        new MySqlParameter("@c", p.CodigoBarras));
                    if (dt.Rows.Count == 0) continue;

                    decimal baseCompra = Convert.ToDecimal(dt.Rows[0]["precio_compra"]);
                    decimal baseVenta = Convert.ToDecimal(dt.Rows[0]["precio_venta"]);
                    string nombre = dt.Rows[0]["nombre"].ToString();

                    if (p.PrecioUnitario == baseCompra) continue;

                    decimal diff = p.PrecioUnitario - baseCompra;
                    decimal pct = baseCompra > 0 ? (diff / baseCompra) * 100 : 0;
                    decimal margen = baseCompra > 0 ? ((baseVenta - baseCompra) / baseCompra) * 100 : 0;
                    decimal newVenta = p.PrecioUnitario * (1 + margen / 100);

                    cambios.Add($"📦 {nombre}\n   Compra: ${baseCompra:F2} → ${p.PrecioUnitario:F2}  ({pct:+F2}%)\n   Venta:  ${baseVenta:F2} → ${newVenta:F2} (Margen {margen:F2}%)\n");
                    updates.Add((p.CodigoBarras, p.PrecioUnitario, newVenta));
                }

                if (cambios.Count == 0) return;

                var res = MessageBox.Show(
                    "🔍 SE DETECTARON CAMBIOS DE PRECIOS\n\n" + string.Join("\n", cambios) +
                    "\n¿Actualizar los precios base en el inventario?\n\n✅ SÍ: Actualiza precios de compra y venta\n❌ NO: Solo para esta compra",
                    "Actualizar Precios Base", MessageBoxButton.YesNo, MessageBoxImage.Question);

                if (res == MessageBoxResult.Yes)
                {
                    foreach (var (cod, compra, venta) in updates)
                        db.ExecuteNonQuery("UPDATE producto SET precio_compra=@c,precio_venta=@v WHERE codigo_barras=@k",
                            new MySqlParameter("@c", compra), new MySqlParameter("@v", venta), new MySqlParameter("@k", cod));
                    MessageBox.Show($"✅ Se actualizaron {updates.Count} productos", "Actualización", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex) { MessageBox.Show($"Error al detectar cambios de precio: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        // ========================================
        // GUARDAR ORDEN DE COMPRA
        // ========================================

        private void BtnGuardarCompra_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (cmbProveedores.SelectedValue == null)
                { MessageBox.Show("Selecciona un proveedor", "Validación", MessageBoxButton.OK, MessageBoxImage.Warning); return; }

                if (productosEnOrden.Count == 0)
                { MessageBox.Show("Agrega al menos un producto", "Validación", MessageBoxButton.OK, MessageBoxImage.Warning); return; }

                string formaPago = ((ComboBoxItem)cmbFormaPago.SelectedItem).Tag.ToString();
                int? plazoDias = null;
                DateTime? fechaVencimiento = null;

                if (formaPago == "Crédito")
                {
                    if (!int.TryParse(txtPlazoCredito?.Text, out int plazo) || plazo <= 0)
                    {
                        MessageBox.Show("Ingresa un plazo válido en días (número mayor a 0)", "Validación",
                            MessageBoxButton.OK, MessageBoxImage.Warning);
                        txtPlazoCredito?.Focus();
                        return;
                    }
                    plazoDias = plazo;
                    fechaVencimiento = DateTime.Now.AddDays(plazo);
                }

                DetectarYActualizarCambiosPrecio(productosEnOrden);

                int idProveedor = (int)cmbProveedores.SelectedValue;
                decimal total = productosEnOrden.Sum(p => p.SubtotalSolicitado);
                var db = new DatabaseManager();

                using var scope = db.AbrirTransaccion();
                try
                {
                    string folio = "";
                    string fechaActual = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

                    if (modoEdicion && !string.IsNullOrEmpty(ordenActualFolio))
                    {
                        var cmd = scope.CrearComando();
                        cmd.CommandText = @"UPDATE orden_compra
                            SET proveedor_id=@pid, monto_solicitado=@monto, forma_pago=@fp,
                                plazo_dias=@plazo, fecha_vencimiento=@fv
                            WHERE folio_orden=@folio";
                        cmd.Parameters.AddWithValue("@pid", idProveedor);
                        cmd.Parameters.AddWithValue("@monto", total);
                        cmd.Parameters.AddWithValue("@fp", formaPago);
                        cmd.Parameters.AddWithValue("@plazo", (object)plazoDias ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@fv", fechaVencimiento?.ToString("yyyy-MM-dd") ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@folio", ordenActualFolio);
                        cmd.ExecuteNonQuery();
                        folio = ordenActualFolio;
                    }
                    else
                    {
                        string year = DateTime.Now.ToString("yyyy");
                        int count = Convert.ToInt32(db.ExecuteScalar(
                            "SELECT COUNT(*) FROM orden_compra WHERE folio_orden LIKE @p",
                            new MySqlParameter("@p", $"OCT-{year}-%")));
                        folio = $"OCT-{year}-{count + 1:D9}";

                        var cmd = scope.CrearComando();
                        cmd.CommandText = @"INSERT INTO orden_compra
                            (folio_orden,fecha_creacion,proveedor_id,empleado_creo_id,
                             forma_pago,plazo_dias,fecha_vencimiento,monto_solicitado,estado)
                            VALUES(@folio,@fecha,@pid,@emp,@fp,@plazo,@fv,@monto,'Creado')";
                        cmd.Parameters.AddWithValue("@folio", folio);
                        cmd.Parameters.AddWithValue("@fecha", fechaActual);
                        cmd.Parameters.AddWithValue("@pid", idProveedor);
                        cmd.Parameters.AddWithValue("@emp", SesionActual.IdEmpleado);
                        cmd.Parameters.AddWithValue("@fp", formaPago);
                        cmd.Parameters.AddWithValue("@plazo", (object)plazoDias ?? DBNull.Value);
                        cmd.Parameters.AddWithValue("@fv", fechaVencimiento?.ToString("yyyy-MM-dd") ?? (object)DBNull.Value);
                        cmd.Parameters.AddWithValue("@monto", total);
                        cmd.ExecuteNonQuery();
                    }

                    if (modoEdicion && !string.IsNullOrEmpty(ordenActualFolio))
                    {
                        var del = scope.CrearComando();
                        del.CommandText = "DELETE FROM detalle_orden_compra WHERE folio_orden=@folio";
                        del.Parameters.AddWithValue("@folio", ordenActualFolio);
                        del.ExecuteNonQuery();
                    }

                    foreach (var prod in productosEnOrden)
                    {
                        var det = scope.CrearComando();
                        det.CommandText = @"INSERT INTO detalle_orden_compra
                            (folio_orden,producto_id,cantidad_solicitada,precio_unitario,subtotal_solicitado)
                            VALUES(@folio,@pid,@cant,@precio,@sub)";
                        det.Parameters.AddWithValue("@folio", folio);
                        det.Parameters.AddWithValue("@pid", prod.CodigoBarras);
                        det.Parameters.AddWithValue("@cant", prod.CantidadSolicitada);
                        det.Parameters.AddWithValue("@precio", prod.PrecioUnitario);
                        det.Parameters.AddWithValue("@sub", prod.SubtotalSolicitado);
                        det.ExecuteNonQuery();
                    }

                    scope.Commit();

                    var prov = (Proveedor)cmbProveedores.SelectedItem;
                    var resultado = MessageBox.Show(
                        $"✅ Orden {(modoEdicion ? "actualizada" : "guardada")} correctamente\n\n" +
                        $"Folio: {folio}\nProveedor: {prov.NombreComercial}\nTotal: {total:C2}\nForma de pago: {formaPago}" +
                        (formaPago == "Crédito" ? $"\nPlazo: {plazoDias} días  |  Vencimiento: {fechaVencimiento:dd/MM/yyyy}" : "") +
                        "\n\n¿Deseas crear otra orden?\n• Sí = Nueva orden\n• No = Ver lista",
                        "Orden Guardada", MessageBoxButton.YesNo, MessageBoxImage.Information);

                    LimpiarOrdenActual();
                    if (resultado == MessageBoxResult.No)
                    {
                        CargarOrdenesCompra(); ActualizarResumen();
                        (tabNuevaCompra.Parent as TabControl)?.Let(tc => tc.SelectedIndex = 0);
                    }
                }
                catch
                {
                    scope.Rollback();
                    throw;
                }
            }
            catch (Exception ex) { MessageBox.Show($"Error al guardar orden: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        // ========================================
        // CARGAR ÓRDENES / DETALLE
        // ========================================

        private void CargarOrdenesCompra(string filtroEstado = "TODOS")
        {
            try
            {
                if (dgCompras == null) return;
                string sql = @"SELECT oc.folio_orden, oc.proveedor_id,
                                      p.nombre_comercial AS nombre_proveedor,
                                      oc.monto_solicitado AS total, oc.estado,
                                      oc.fecha_creacion, oc.fecha_recepcion
                               FROM orden_compra oc
                               LEFT JOIN proveedor p ON oc.proveedor_id = p.id_proveedor
                               WHERE 1=1";
                var pars = new List<MySqlParameter>();
                if (filtroEstado != "TODOS" && filtroEstado != "Todos los estados")
                { sql += " AND oc.estado=@est"; pars.Add(new MySqlParameter("@est", filtroEstado)); }
                sql += " ORDER BY oc.fecha_creacion DESC";

                var dt = new DatabaseManager().ExecuteQuery(sql, pars.ToArray());
                dgCompras.ItemsSource = dt.Rows.Cast<System.Data.DataRow>().Select(r => new OrdenCompra
                {
                    FolioOrden = r["folio_orden"]?.ToString() ?? "N/A",
                    IdProveedor = r["proveedor_id"] == DBNull.Value ? 0 : Convert.ToInt32(r["proveedor_id"]),
                    NombreProveedor = r["nombre_proveedor"]?.ToString() ?? "Sin proveedor",
                    Total = r["total"] == DBNull.Value ? 0 : Convert.ToDecimal(r["total"]),
                    Estado = r["estado"]?.ToString() ?? "Creado",
                    FechaCreacion = FormatearFecha(r["fecha_creacion"]?.ToString() ?? ""),
                    FechaRecibido = FormatearFecha(r["fecha_recepcion"]?.ToString() ?? "")
                }).ToList();
            }
            catch (Exception ex) { MessageBox.Show($"Error al cargar órdenes: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private string FormatearFecha(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            return DateTime.TryParse(raw, out var d) ? d.ToString("dd/MM/yyyy HH:mm") : raw;
        }

        private void ActualizarResumen()
        {
            try
            {
                if (txtResumen == null) return;
                var dt = new DatabaseManager().ExecuteQuery(@"SELECT COUNT(*) AS tot,
                    SUM(CASE WHEN estado='Creado'    THEN 1 ELSE 0 END) AS cre,
                    SUM(CASE WHEN estado='Procesado' THEN 1 ELSE 0 END) AS pro,
                    SUM(CASE WHEN estado='Recibido'  THEN 1 ELSE 0 END) AS rec
                    FROM orden_compra");
                if (dt.Rows.Count > 0)
                {
                    var r = dt.Rows[0];
                    txtResumen.Text = $"{NV(r["tot"])} órdenes — {NV(r["cre"])} creadas, {NV(r["pro"])} procesadas, {NV(r["rec"])} recibidas";
                }
            }
            catch { if (txtResumen != null) txtResumen.Text = "Error al cargar resumen"; }
        }

        private static int NV(object o) => o == DBNull.Value ? 0 : Convert.ToInt32(o);

        private void CargarDetalleOrden(string folio)
        {
            try
            {
                if (PanelDetalleCompra == null) return;
                PanelDetalleCompra.Children.Clear();

                var db = new DatabaseManager();
                var dt = db.ExecuteQuery(@"SELECT doc.folio_orden, doc.producto_id,
                        p.nombre AS nombre_producto, p.codigo_barras,
                        doc.cantidad_solicitada, doc.cantidad_recibida,
                        doc.precio_unitario, doc.subtotal_solicitado, doc.subtotal_recibido
                    FROM detalle_orden_compra doc
                    LEFT JOIN producto p ON doc.producto_id = p.codigo_barras
                    WHERE doc.folio_orden=@folio",
                    new MySqlParameter("@folio", folio));

                var detalles = dt.Rows.Cast<System.Data.DataRow>().Select(r => new DetalleOrdenCompra
                {
                    FolioOrden = r["folio_orden"]?.ToString() ?? "",
                    ProductoId = r["producto_id"]?.ToString() ?? "",
                    NombreProducto = r["nombre_producto"]?.ToString() ?? "Producto no encontrado",
                    CodigoBarras = r["codigo_barras"]?.ToString() ?? "N/A",
                    CantidadSolicitada = r["cantidad_solicitada"] == DBNull.Value ? 0 : Convert.ToInt32(r["cantidad_solicitada"]),
                    CantidadRecibida = r["cantidad_recibida"] == DBNull.Value ? 0 : Convert.ToInt32(r["cantidad_recibida"]),
                    PrecioUnitario = r["precio_unitario"] == DBNull.Value ? 0 : Convert.ToDecimal(r["precio_unitario"]),
                    SubtotalSolicitado = r["subtotal_solicitado"] == DBNull.Value ? 0 : Convert.ToDecimal(r["subtotal_solicitado"]),
                    SubtotalRecibido = r["subtotal_recibido"] == DBNull.Value ? 0 : Convert.ToDecimal(r["subtotal_recibido"])
                }).ToList();

                var dtOrden = db.ExecuteQuery(@"SELECT oc.folio_orden, oc.fecha_creacion,
                        oc.proveedor_id, oc.monto_solicitado AS total, oc.estado,
                        oc.fecha_recepcion, p.nombre_comercial AS nombre_proveedor
                    FROM orden_compra oc
                    LEFT JOIN proveedor p ON oc.proveedor_id = p.id_proveedor
                    WHERE oc.folio_orden=@folio",
                    new MySqlParameter("@folio", folio));

                if (dtOrden.Rows.Count > 0)
                {
                    var r = dtOrden.Rows[0];
                    ordenSeleccionada = new OrdenCompra
                    {
                        FolioOrden = r["folio_orden"]?.ToString() ?? "N/A",
                        IdProveedor = r["proveedor_id"] == DBNull.Value ? 0 : Convert.ToInt32(r["proveedor_id"]),
                        NombreProveedor = r["nombre_proveedor"]?.ToString() ?? "Sin proveedor",
                        Total = r["total"] == DBNull.Value ? 0 : Convert.ToDecimal(r["total"]),
                        Estado = r["estado"]?.ToString() ?? "Creado",
                        FechaCreacion = FormatearFecha(r["fecha_creacion"]?.ToString() ?? ""),
                        FechaRecibido = FormatearFecha(r["fecha_recepcion"]?.ToString() ?? "")
                    };
                }

                MostrarDetallesEnPanel(detalles);
                ConfigurarBotonesPorEstado();
            }
            catch (Exception ex) { MessageBox.Show($"Error al cargar detalle: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error); }
        }

        private void ConfigurarBotonesPorEstado()
        {
            if (PanelAcciones == null) return;
            PanelAcciones.Visibility = Visibility.Visible;
            btnMarcarPendiente.Visibility = Visibility.Collapsed;
            btnMarcarEntregada.Visibility = Visibility.Collapsed;
            btnCancelarCompra.Visibility = Visibility.Collapsed;

            switch (ordenSeleccionada?.Estado ?? "Creado")
            {
                case "Creado":
                    btnMarcarPendiente.Content = "📦 MARCAR COMO PROCESADO";
                    btnMarcarPendiente.Visibility = Visibility.Visible;
                    btnCancelarCompra.Visibility = Visibility.Visible;
                    break;
                case "Procesado":
                    btnMarcarEntregada.Content = "✅ MARCAR COMO RECIBIDO";
                    btnMarcarEntregada.Visibility = Visibility.Visible;
                    btnCancelarCompra.Visibility = Visibility.Visible;
                    break;
                case "Recibido":
                case "Cancelado":
                    PanelAcciones.Visibility = Visibility.Collapsed;
                    break;
            }
        }

        // ========================================
        // CAMBIAR ESTADO - CON CONFIRMACIÓN DE RECEPCIÓN
        // ========================================

        private void CambiarEstadoOrden(string nuevoEstado)
        {
            try
            {
                var db = new DatabaseManager();

                // Leer info de la orden para auditoría
                var dtInfo = db.ExecuteQuery(
                    "SELECT forma_pago, plazo_dias, proveedor_id, monto_solicitado FROM orden_compra WHERE folio_orden = @f",
                    new MySqlParameter("@f", ordenSeleccionada.FolioOrden));

                string formaPago = "";
                int? plazoDias = null;
                int proveedorId = 0;
                decimal montoSolicitado = 0;

                if (dtInfo.Rows.Count > 0)
                {
                    formaPago = dtInfo.Rows[0]["forma_pago"].ToString();
                    plazoDias = dtInfo.Rows[0]["plazo_dias"] != DBNull.Value ? Convert.ToInt32(dtInfo.Rows[0]["plazo_dias"]) : (int?)null;
                    proveedorId = Convert.ToInt32(dtInfo.Rows[0]["proveedor_id"]);
                    montoSolicitado = Convert.ToDecimal(dtInfo.Rows[0]["monto_solicitado"]);
                }

                // ========================================
                // SI ES RECIBIDO, PRIMERO CONFIRMAR RECEPCIÓN
                // ========================================
                if (nuevoEstado == "Recibido")
                {
                    // Mostrar diálogo para confirmar cantidades y precios
                    bool confirmado = RegistrarRecepcion(ordenSeleccionada.FolioOrden);

                    if (!confirmado)
                    {
                        MessageBox.Show("Recepción cancelada. La orden NO se marcó como recibida.",
                            "Cancelado", MessageBoxButton.OK, MessageBoxImage.Information);
                        return; // Salir sin cambiar el estado
                    }
                }

                // Actualizar el estado de la orden (solo si llegamos aquí)
                db.ExecuteNonQuery(@"UPDATE orden_compra
                    SET estado = @est, 
                        fecha_recepcion = @fecha, 
                        empleado_recibio_id = @emp
                    WHERE folio_orden = @folio",
                    new MySqlParameter("@est", nuevoEstado),
                    new MySqlParameter("@fecha", DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")),
                    new MySqlParameter("@emp", SesionActual.IdEmpleado),
                    new MySqlParameter("@folio", ordenSeleccionada.FolioOrden));

                // Crear cuenta por pagar si aplica (solo cuando se recibe la orden)
                if (nuevoEstado == "Recibido" && formaPago == "Crédito" && plazoDias.HasValue)
                {
                    db.ExecuteNonQuery(@"INSERT INTO cuenta_por_pagar
                        (orden_compra_id, proveedor_id, monto, fecha_compra, fecha_vencimiento, estado)
                        VALUES(@oid, @pid, @monto, CURDATE(), @fv, 'Pendiente')",
                        new MySqlParameter("@oid", ordenSeleccionada.FolioOrden),
                        new MySqlParameter("@pid", proveedorId),
                        new MySqlParameter("@monto", montoSolicitado),
                        new MySqlParameter("@fv", DateTime.Now.AddDays(plazoDias.Value).ToString("yyyy-MM-dd")));
                }

                MessageBox.Show($"✅ Orden marcada como {nuevoEstado} correctamente\n\nEl stock y los precios se actualizaron según lo confirmado.",
                    "Éxito", MessageBoxButton.OK, MessageBoxImage.Information);

                CargarOrdenesCompra();
                ActualizarResumen();
                dgCompras.SelectedItem = null;
                PanelDetalleCompra.Children.Clear();
                PanelAcciones.Visibility = Visibility.Collapsed;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cambiar estado: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ========================================
        // REGISTRAR RECEPCIÓN CON CONFIRMACIÓN (DEVUELVE bool)
        // ========================================

        private bool RegistrarRecepcion(string folioOrden)
        {
            try
            {
                var db = new DatabaseManager();

                // Cargar detalles de la orden con información de categoría
                var dt = db.ExecuteQuery(@"
                    SELECT 
                        doc.producto_id, 
                        p.nombre, 
                        doc.cantidad_solicitada,
                        doc.cantidad_recibida, 
                        doc.precio_unitario,
                        c.id_categoria,
                        c.margen_minimo,
                        c.nombre as categoria_nombre
                    FROM detalle_orden_compra doc
                    LEFT JOIN producto p ON doc.producto_id = p.codigo_barras
                    LEFT JOIN categoria c ON p.categoria_id = c.id_categoria
                    WHERE doc.folio_orden = @folio",
                    new MySqlParameter("@folio", folioOrden));

                if (dt.Rows.Count == 0) return false;

                // ---- Construir diálogo de confirmación de recepción ----
                var dialogo = new Window
                {
                    Title = $"📦 CONFIRMAR RECEPCIÓN — {folioOrden}",
                    Width = 900,
                    Height = 600,
                    WindowStartupLocation = WindowStartupLocation.CenterOwner,
                    Owner = this,
                    Background = new SolidColorBrush(Color.FromRgb(245, 247, 250)),
                    ResizeMode = ResizeMode.CanResize
                };

                var mainPanel = new StackPanel { Margin = new Thickness(20) };

                // Título
                mainPanel.Children.Add(new TextBlock
                {
                    Text = "📋 CONFIRMAR RECEPCIÓN DE MERCANCÍA",
                    FontSize = 16,
                    FontWeight = FontWeights.Bold,
                    Foreground = new SolidColorBrush(Color.FromRgb(26, 35, 126)),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 15)
                });

                mainPanel.Children.Add(new TextBlock
                {
                    Text = "Verifica las cantidades y precios reales. El sistema actualizará automáticamente el stock y los precios de venta según el margen de cada categoría.",
                    FontSize = 11,
                    Foreground = new SolidColorBrush(Color.FromRgb(100, 100, 100)),
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(0, 0, 0, 15)
                });

                // Encabezados de la tabla
                var headerGrid = new Grid { Margin = new Thickness(0, 0, 0, 8) };
                headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
                headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
                headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
                headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
                headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
                headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });

                AddHeaderCell(headerGrid, 0, "PRODUCTO");
                AddHeaderCell(headerGrid, 1, "SOLICITADO");
                AddHeaderCell(headerGrid, 2, "RECIBIDO");
                AddHeaderCell(headerGrid, 3, "PRECIO SOLICITADO");
                AddHeaderCell(headerGrid, 4, "PRECIO REAL");
                AddHeaderCell(headerGrid, 5, "NUEVO PRECIO VENTA");

                mainPanel.Children.Add(headerGrid);

                // ScrollViewer para las filas
                var scrollViewer = new ScrollViewer
                {
                    MaxHeight = 350,
                    VerticalScrollBarVisibility = ScrollBarVisibility.Auto
                };

                var itemsPanel = new StackPanel();

                // Diccionarios para guardar los valores ingresados
                var cantidadesRecibidas = new Dictionary<string, TextBox>();
                var preciosReales = new Dictionary<string, TextBox>();
                var preciosVentaPreview = new Dictionary<string, TextBlock>();

                foreach (System.Data.DataRow row in dt.Rows)
                {
                    string productoId = row["producto_id"].ToString();
                    string nombre = row["nombre"]?.ToString() ?? productoId;
                    int solicitado = Convert.ToInt32(row["cantidad_solicitada"]);
                    decimal precioSolicitado = Convert.ToDecimal(row["precio_unitario"]);
                    int recibidoAnt = row["cantidad_recibida"] != DBNull.Value ? Convert.ToInt32(row["cantidad_recibida"]) : 0;
                    decimal margenMinimo = row["margen_minimo"] != DBNull.Value ? Convert.ToDecimal(row["margen_minimo"]) : 0;

                    int defaultCantidad = recibidoAnt > 0 ? recibidoAnt : solicitado;
                    decimal defaultPrecio = precioSolicitado;

                    var rowGrid = new Grid { Margin = new Thickness(0, 3, 0, 3) };
                    rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
                    rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
                    rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
                    rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
                    rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
                    rowGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });

                    AddDataCell(rowGrid, 0, nombre, TextAlignment.Left);
                    AddDataCell(rowGrid, 1, solicitado.ToString(), TextAlignment.Center);

                    // Cantidad recibida
                    var txtCantidad = new TextBox
                    {
                        Text = defaultCantidad.ToString(),
                        Width = 80,
                        TextAlignment = TextAlignment.Center,
                        BorderBrush = new SolidColorBrush(Color.FromRgb(52, 152, 219)),
                        BorderThickness = new Thickness(1.5),
                        Padding = new Thickness(4),
                        VerticalContentAlignment = VerticalAlignment.Center
                    };
                    Grid.SetColumn(txtCantidad, 2);
                    rowGrid.Children.Add(txtCantidad);
                    cantidadesRecibidas[productoId] = txtCantidad;

                    AddDataCell(rowGrid, 3, precioSolicitado.ToString("C2"), TextAlignment.Right);

                    // Precio real
                    var txtPrecio = new TextBox
                    {
                        Text = defaultPrecio.ToString("F2"),
                        Width = 90,
                        TextAlignment = TextAlignment.Right,
                        BorderBrush = new SolidColorBrush(Color.FromRgb(52, 152, 219)),
                        BorderThickness = new Thickness(1.5),
                        Padding = new Thickness(4),
                        VerticalContentAlignment = VerticalAlignment.Center
                    };
                    Grid.SetColumn(txtPrecio, 4);
                    rowGrid.Children.Add(txtPrecio);
                    preciosReales[productoId] = txtPrecio;

                    // Precio de venta
                    var txtPrecioVenta = new TextBlock
                    {
                        Text = "---",
                        TextAlignment = TextAlignment.Right,
                        Foreground = new SolidColorBrush(Color.FromRgb(39, 174, 96)),
                        FontWeight = FontWeights.Bold,
                        Margin = new Thickness(0, 0, 8, 0)
                    };
                    Grid.SetColumn(txtPrecioVenta, 5);
                    rowGrid.Children.Add(txtPrecioVenta);
                    preciosVentaPreview[productoId] = txtPrecioVenta;

                    // Evento para actualizar precio de venta
                    txtPrecio.TextChanged += (s, args) =>
                    {
                        if (decimal.TryParse(txtPrecio.Text, out decimal nuevoPrecioCompra) && nuevoPrecioCompra > 0)
                        {
                            decimal nuevoPrecioVenta = nuevoPrecioCompra * (1 + margenMinimo / 100);
                            txtPrecioVenta.Text = nuevoPrecioVenta.ToString("C2");
                            txtPrecioVenta.Foreground = new SolidColorBrush(Color.FromRgb(39, 174, 96));
                        }
                        else
                        {
                            txtPrecioVenta.Text = "Inválido";
                            txtPrecioVenta.Foreground = new SolidColorBrush(Color.FromRgb(231, 76, 60));
                        }
                    };

                    // Calcular valor inicial
                    if (defaultPrecio > 0)
                    {
                        decimal precioVentaInicial = defaultPrecio * (1 + margenMinimo / 100);
                        txtPrecioVenta.Text = precioVentaInicial.ToString("C2");
                    }

                    itemsPanel.Children.Add(rowGrid);
                }

                scrollViewer.Content = itemsPanel;
                mainPanel.Children.Add(scrollViewer);

                // Información de márgenes
                var infoMargenes = new Border
                {
                    Background = new SolidColorBrush(Color.FromRgb(236, 240, 241)),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(12),
                    Margin = new Thickness(0, 15, 0, 0)
                };
                infoMargenes.Child = new TextBlock
                {
                    Text = "ℹ️ Los precios de venta se calculan automáticamente usando el margen mínimo de cada categoría.\n" +
                           "Si el precio de compra cambia, el precio de venta se actualizará manteniendo el mismo porcentaje de ganancia.",
                    FontSize = 11,
                    Foreground = new SolidColorBrush(Color.FromRgb(80, 80, 80)),
                    TextWrapping = TextWrapping.Wrap
                };
                mainPanel.Children.Add(infoMargenes);

                // Botones
                var panelBotones = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 20, 0, 0)
                };

                var btnConfirmar = new Button
                {
                    Content = "✅ CONFIRMAR RECEPCIÓN",
                    Width = 200,
                    Height = 42,
                    Background = new SolidColorBrush(Color.FromRgb(39, 174, 96)),
                    Foreground = Brushes.White,
                    BorderThickness = new Thickness(0),
                    FontWeight = FontWeights.Bold,
                    Cursor = Cursors.Hand,
                    Margin = new Thickness(0, 0, 15, 0)
                };

                var btnCancelar = new Button
                {
                    Content = "❌ CANCELAR",
                    Width = 120,
                    Height = 42,
                    Background = new SolidColorBrush(Color.FromRgb(149, 165, 166)),
                    Foreground = Brushes.White,
                    BorderThickness = new Thickness(0),
                    Cursor = Cursors.Hand
                };

                panelBotones.Children.Add(btnConfirmar);
                panelBotones.Children.Add(btnCancelar);
                mainPanel.Children.Add(panelBotones);

                dialogo.Content = new ScrollViewer { Content = mainPanel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };

                bool confirmado = false;
                btnConfirmar.Click += (s, args) => { confirmado = true; dialogo.Close(); };
                btnCancelar.Click += (s, args) => dialogo.Close();

                dialogo.ShowDialog();

                if (!confirmado) return false;

                // ---- PROCESAR RECEPCIÓN ----
                using var scope = db.AbrirTransaccion();
                try
                {
                    List<string> preciosActualizados = new List<string>();

                    foreach (System.Data.DataRow row in dt.Rows)
                    {
                        string productoId = row["producto_id"].ToString();
                        decimal precioSolicitadoBD = Convert.ToDecimal(row["precio_unitario"]);
                        decimal margenMinimo = row["margen_minimo"] != DBNull.Value ? Convert.ToDecimal(row["margen_minimo"]) : 0;

                        if (!cantidadesRecibidas.TryGetValue(productoId, out TextBox tbCantidad)) continue;
                        if (!preciosReales.TryGetValue(productoId, out TextBox tbPrecio)) continue;

                        if (!int.TryParse(tbCantidad.Text.Trim(), out int cantRecibida) || cantRecibida < 0) cantRecibida = 0;
                        if (!decimal.TryParse(tbPrecio.Text.Trim(), out decimal precioReal) || precioReal < 0) precioReal = 0;

                        int cantidadAnterior = row["cantidad_recibida"] != DBNull.Value ? Convert.ToInt32(row["cantidad_recibida"]) : 0;
                        int cantidadAdicional = cantRecibida - cantidadAnterior;

                        if (cantidadAdicional == 0 && precioReal == precioSolicitadoBD) continue;

                        // 1. Actualizar detalle_orden_compra
                        var cmd = scope.CrearComando();
                        cmd.CommandText = @"UPDATE detalle_orden_compra
                            SET cantidad_recibida = @cr, 
                                subtotal_recibido = @sr,
                                precio_unitario = @precio_real
                            WHERE folio_orden = @folio AND producto_id = @pid";
                        cmd.Parameters.AddWithValue("@cr", cantRecibida);
                        cmd.Parameters.AddWithValue("@sr", cantRecibida * precioReal);
                        cmd.Parameters.AddWithValue("@precio_real", precioReal);
                        cmd.Parameters.AddWithValue("@folio", folioOrden);
                        cmd.Parameters.AddWithValue("@pid", productoId);
                        cmd.ExecuteNonQuery();

                        // 2. Si el precio cambió, actualizar producto y recalcular precio de venta
                        if (precioReal != precioSolicitadoBD && precioReal > 0)
                        {
                            decimal nuevoPrecioVenta = precioReal * (1 + margenMinimo / 100);

                            // Obtener valores anteriores para auditoría
                            var dtOld = db.ExecuteQuery(
                                "SELECT precio_compra, precio_venta, nombre FROM producto WHERE codigo_barras = @codigo",
                                new MySqlParameter("@codigo", productoId));

                            decimal oldCompra = 0, oldVenta = 0;
                            string nombreProducto = "";
                            if (dtOld.Rows.Count > 0)
                            {
                                oldCompra = Convert.ToDecimal(dtOld.Rows[0]["precio_compra"]);
                                oldVenta = Convert.ToDecimal(dtOld.Rows[0]["precio_venta"]);
                                nombreProducto = dtOld.Rows[0]["nombre"].ToString();
                            }

                            var cmdUpdateProducto = scope.CrearComando();
                            cmdUpdateProducto.CommandText = @"UPDATE producto 
                                SET precio_compra = @precio_compra, 
                                    precio_venta = @precio_venta
                                WHERE codigo_barras = @codigo";
                            cmdUpdateProducto.Parameters.AddWithValue("@precio_compra", precioReal);
                            cmdUpdateProducto.Parameters.AddWithValue("@precio_venta", nuevoPrecioVenta);
                            cmdUpdateProducto.Parameters.AddWithValue("@codigo", productoId);
                            cmdUpdateProducto.ExecuteNonQuery();

                            preciosActualizados.Add($"📦 {nombreProducto}: ${oldCompra:F2} → ${precioReal:F2} (Margen: {margenMinimo:F0}%) | Venta: ${oldVenta:F2} → ${nuevoPrecioVenta:F2}");
                        }
                    }

                    scope.Commit();

                    // Mostrar resumen de cambios
                    string mensajeResumen = "✅ RECEPCIÓN CONFIRMADA EXITOSAMENTE\n\n";
                    if (preciosActualizados.Count > 0)
                    {
                        mensajeResumen += "📊 PRECIOS ACTUALIZADOS:\n";
                        mensajeResumen += string.Join("\n", preciosActualizados);
                        mensajeResumen += "\n\n";
                    }
                    mensajeResumen += "📦 El stock ha sido actualizado correctamente.";

                    MessageBox.Show(mensajeResumen, "Recepción Exitosa", MessageBoxButton.OK, MessageBoxImage.Information);

                    return true;
                }
                catch
                {
                    scope.Rollback();
                    throw;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al registrar recepción: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }
        }

        // ========================================
        // MOSTRAR DETALLES EN PANEL
        // ========================================

        private void MostrarDetallesEnPanel(List<DetalleOrdenCompra> detalles)
        {
            if (PanelDetalleCompra == null) return;
            PanelDetalleCompra.Children.Clear();

            if (detalles.Count == 0)
            {
                PanelDetalleCompra.Children.Add(new TextBlock
                { Text = "No hay detalles para esta orden", FontSize = 12, Foreground = Brushes.Gray, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 20, 0, 0) });
                return;
            }

            var info = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            AddInfoRow(info, "Proveedor:", ordenSeleccionada?.NombreProveedor ?? "N/A");
            AddInfoRow(info, "Folio:", ordenSeleccionada?.FolioOrden ?? "N/A");
            AddInfoRow(info, "Estado:", ordenSeleccionada?.Estado ?? "N/A");
            AddInfoRow(info, "Total:", ordenSeleccionada?.Total.ToString("C2") ?? "$0.00");
            AddInfoRow(info, "Fecha Creación:", ordenSeleccionada?.FechaCreacion ?? "N/A");
            if (!string.IsNullOrEmpty(ordenSeleccionada?.FechaRecibido))
                AddInfoRow(info, "Fecha Recepción:", ordenSeleccionada.FechaRecibido);
            PanelDetalleCompra.Children.Add(info);

            PanelDetalleCompra.Children.Add(new TextBlock { Text = "Productos:", FontWeight = FontWeights.Bold, FontSize = 13, Margin = new Thickness(0, 10, 0, 5) });

            var stackProd = new StackPanel { Margin = new Thickness(0, 5, 0, 0) };
            var hdr = new Grid { Margin = new Thickness(0, 0, 0, 2) };
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(60) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
            hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });

            AddHeaderCell(hdr, 0, "Producto");
            AddHeaderCell(hdr, 1, "Cant.");
            AddHeaderCell(hdr, 2, "Precio");
            AddHeaderCell(hdr, 3, "Subtotal");
            AddHeaderCell(hdr, 4, "Recibido");
            stackProd.Children.Add(hdr);

            foreach (var d in detalles)
            {
                var rg = new Grid { Margin = new Thickness(0, 2, 0, 2) };
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(2, GridUnitType.Star) });
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(60) });
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });
                rg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(80) });

                AddDataCell(rg, 0, d.NombreProducto, TextAlignment.Left);
                AddDataCell(rg, 1, d.CantidadSolicitada.ToString(), TextAlignment.Center);
                AddDataCell(rg, 2, d.PrecioUnitario.ToString("C2"), TextAlignment.Right);
                AddDataCell(rg, 3, d.SubtotalSolicitado.ToString("C2"), TextAlignment.Right);
                AddDataCell(rg, 4, d.CantidadRecibida > 0 ? $"✓ {d.CantidadRecibida}" : "Pendiente", TextAlignment.Center);
                stackProd.Children.Add(rg);
            }

            PanelDetalleCompra.Children.Add(stackProd);
        }

        // ========================================
        // EVENTOS DEL FORMULARIO
        // ========================================

        private void BtnMarcarPendiente_Click(object sender, RoutedEventArgs e)
        {
            if (ordenSeleccionada?.Estado == "Creado" &&
                MessageBox.Show("¿Marcar esta orden como PROCESADO?\n\nEsto indica que el pedido ya fue enviado al proveedor.",
                    "Confirmar", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                CambiarEstadoOrden("Procesado");
        }

        private void BtnMarcarEntregada_Click(object sender, RoutedEventArgs e)
        {
            if (ordenSeleccionada?.Estado == "Procesado" &&
                MessageBox.Show("¿Marcar esta orden como RECIBIDO?\n\nEl stock se actualizará automáticamente.",
                    "Confirmar", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                CambiarEstadoOrden("Recibido");
        }

        private void BtnCancelarCompra_Click(object sender, RoutedEventArgs e)
        {
            if ((ordenSeleccionada?.Estado == "Creado" || ordenSeleccionada?.Estado == "Procesado") &&
                MessageBox.Show("¿Cancelar esta orden?\n\nEsta acción no se puede deshacer.",
                    "Confirmar Cancelación", MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes)
                CambiarEstadoOrden("Cancelado");
        }

        private void CmbFiltroEstatus_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cmbFiltroEstatus?.SelectedItem is ComboBoxItem item)
            {
                string val = item.Content.ToString();
                CargarOrdenesCompra(val == "Todos los estados" ? "TODOS" : val);
            }
        }

        private void DgCompras_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (dgCompras?.SelectedItem is OrdenCompra orden) CargarDetalleOrden(orden.FolioOrden);
        }

        private void BtnNuevaCompra_Click(object sender, RoutedEventArgs e) => tabNuevaCompra.IsSelected = true;
        private void BtnActualizar_Click(object sender, RoutedEventArgs e) { CargarOrdenesCompra(); ActualizarResumen(); }
        private void CmbProveedores_SelectionChanged(object sender, SelectionChangedEventArgs e) { }
        private void DgProductosDisponibles_SelectionChanged(object sender, SelectionChangedEventArgs e) { }

        private void BtnVolverMenu_Click(object sender, RoutedEventArgs e)
        {
            this.Owner?.Show();
            this.Close();
        }

        private void BtnCancelarCompraActual_Click(object sender, RoutedEventArgs e)
        {
            if (MessageBox.Show("¿Cancelar la orden actual? Se perderán todos los cambios.",
                    "Confirmar", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                LimpiarOrdenActual();
                (tabNuevaCompra.Parent as TabControl)?.Let(tc => tc.SelectedIndex = 0);
            }
        }

        private void CmbCategoriasProductos_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cmbCategoriasProductos.SelectedItem != null)
                CargarProductosDisponibles(cmbCategoriasProductos.SelectedItem.ToString(), txtBuscarProducto?.Text);
        }

        private void TxtBuscarProducto_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (txtBuscarProducto != null)
                CargarProductosDisponibles(cmbCategoriasProductos.SelectedItem?.ToString(), txtBuscarProducto.Text);
        }

        protected override void OnClosed(EventArgs e)
        {
            timer?.Stop();
            base.OnClosed(e);
            if (this.Owner != null && !this.Owner.IsVisible) this.Owner.Show();
        }
    }

    // ========================================
    // EXTENSIÓN AUXILIAR
    // ========================================
    internal static class ObjectExtensions
    {
        public static TResult Let<T, TResult>(this T obj, Func<T, TResult> func) => func(obj);
    }

    // ========================================
    // CONVERTIDORES
    // ========================================
    public class StatusToStyleConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture)
        {
            if (value is string estado)
            {
                bool isBg = (parameter as string) == "Background";
                return estado switch
                {
                    "Creado" => isBg ? (object)new SolidColorBrush(Color.FromRgb(52, 152, 219)) : Brushes.White,
                    "Procesado" => isBg ? new SolidColorBrush(Color.FromRgb(243, 156, 18)) : Brushes.White,
                    "Recibido" => isBg ? new SolidColorBrush(Color.FromRgb(39, 174, 96)) : Brushes.White,
                    "Cancelado" => isBg ? new SolidColorBrush(Color.FromRgb(231, 76, 60)) : Brushes.White,
                    _ => isBg ? (object)Brushes.LightGray : Brushes.Black
                };
            }
            return Brushes.Transparent;
        }
        public object ConvertBack(object value, Type targetType, object parameter, System.Globalization.CultureInfo culture) => throw new NotImplementedException();
    }

    public class PositiveNumberValidationRule : ValidationRule
    {
        public override ValidationResult Validate(object value, System.Globalization.CultureInfo cultureInfo)
        {
            if (value == null || !int.TryParse(value.ToString(), out int n) || n <= 0)
                return new ValidationResult(false, "La cantidad debe ser un número positivo");
            return ValidationResult.ValidResult;
        }
    }
}