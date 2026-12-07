using MongoDB.Bson;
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
                int count = (int)db.Count("v_productos_stock_bajo");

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
                int count = (int)db.Count("v_productos_stock_bajo");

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
                var dt = db.Find("v_productos_stock_bajo");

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
                var dt = new DatabaseManager().Find("proveedor", "{ estado_proveedor: 'Activo' }", "{ nombre_comercial: 1 }");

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

                var dt = new DatabaseManager().Find("categoria", "{ estado: 'Activo' }", "{ nombre: 1 }");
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
                var filtro = new BsonDocument();
                if (!string.IsNullOrEmpty(categoria) && categoria != "Todas las categorías")
                    filtro["categoria"] = categoria;
                if (!string.IsNullOrEmpty(busqueda))
                    filtro["$or"] = new BsonArray
                    {
                        new BsonDocument("nombre", new BsonRegularExpression(Mql.Like(busqueda), "i")),
                        new BsonDocument("codigo_barras", new BsonRegularExpression(Mql.Like(busqueda), "i"))
                    };

                var dt = new DatabaseManager().Aggregate("producto", @"[
                    { $match: { estatus: 'Activo' } },
                    { $lookup: { from: 'categoria', localField: 'categoria_id', foreignField: '_id', as: 'c' } },
                    { $set: { categoria: { $ifNull: [ { $first: '$c.nombre' }, null ] } } },
                    { $match: @0 },
                    { $sort: { nombre: 1 } },
                    { $project: { codigo_barras: 1, nombre: 1, categoria: 1, precio_compra: 1,
                                  precio_venta: 1, stock_actual: 1, stock_minimo: 1 } } ]", filtro);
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
                    var dt = db.Find("producto", "{ _id: @0 }", null, 0, p.CodigoBarras);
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
                        db.Update("producto", "{ _id: @2 }", "{ $set: { precio_compra: @0, precio_venta: @1 } }",
                            compra, decimal.Round(venta, 2), cod);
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
                    DateTime? fv = fechaVencimiento?.Date;

                    if (modoEdicion && !string.IsNullOrEmpty(ordenActualFolio))
                    {
                        scope.Update("orden_compra", "{ _id: @0 }",
                            "{ $set: { proveedor_id: @1, monto_solicitado: @2, forma_pago: @3, plazo_dias: @4, fecha_vencimiento: @5 } }",
                            ordenActualFolio, idProveedor, total, formaPago, plazoDias, fv);
                        folio = ordenActualFolio;
                    }
                    else
                    {
                        string year = DateTime.Now.ToString("yyyy");
                        long count = db.Count("orden_compra", "{ folio_orden: { $regex: @0 } }", $"^OCT-{year}-");
                        folio = $"OCT-{year}-{count + 1:D9}";

                        scope.Insert("orden_compra", new BsonDocument
                        {
                            { "_id", folio },
                            { "folio_orden", folio },
                            { "fecha_creacion", Mql.Ahora },
                            { "fecha_recepcion", BsonNull.Value },
                            { "proveedor_id", idProveedor },
                            { "empleado_creo_id", SesionActual.IdEmpleado },
                            { "empleado_recibio_id", BsonNull.Value },
                            { "forma_pago", formaPago },
                            { "plazo_dias", Mql.Valor(plazoDias) },
                            { "fecha_vencimiento", Mql.Valor(fv) },
                            { "monto_solicitado", total },
                            { "monto_recibido", BsonNull.Value },
                            { "estado", "Creado" },
                            { "observaciones", BsonNull.Value }
                        });

                        // Auditoría (antes: trigger trg_orden_compra_insert)
                        scope.Auditar("INSERT", "orden_compra", folio, null,
                            $"Orden creada | Proveedor: {idProveedor} | Monto: ${total:0.00} | Pago: {formaPago}");
                    }

                    if (modoEdicion && !string.IsNullOrEmpty(ordenActualFolio))
                        scope.Delete("detalle_orden_compra", "{ folio_orden: @0 }", ordenActualFolio);

                    foreach (var prod in productosEnOrden)
                    {
                        scope.Insert("detalle_orden_compra", new BsonDocument
                        {
                            { "folio_orden", folio },
                            { "producto_id", prod.CodigoBarras },
                            { "cantidad_solicitada", prod.CantidadSolicitada },
                            { "cantidad_recibida", 0 },
                            { "precio_unitario", prod.PrecioUnitario },
                            { "subtotal_solicitado", prod.SubtotalSolicitado },
                            { "subtotal_recibido", BsonNull.Value }
                        });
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
                var filtro = new BsonDocument();
                if (filtroEstado != "TODOS" && filtroEstado != "Todos los estados")
                    filtro["estado"] = filtroEstado;

                var dt = new DatabaseManager().Aggregate("orden_compra",
                    $"[ {{ $match: @0 }}, {{ $sort: {{ fecha_creacion: -1 }} }}, {OrdenConProveedor} ]", filtro);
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
                var dt = new DatabaseManager().Aggregate("orden_compra", @"[ { $group: {
                    _id: null,
                    tot: { $sum: 1 },
                    cre: { $sum: { $cond: [ { $eq: ['$estado', 'Creado'] }, 1, 0 ] } },
                    pro: { $sum: { $cond: [ { $eq: ['$estado', 'Procesado'] }, 1, 0 ] } },
                    rec: { $sum: { $cond: [ { $eq: ['$estado', 'Recibido'] }, 1, 0 ] } } } } ]");
                if (dt.Rows.Count == 0) txtResumen.Text = "0 órdenes — 0 creadas, 0 procesadas, 0 recibidas";
                if (dt.Rows.Count > 0)
                {
                    var r = dt.Rows[0];
                    txtResumen.Text = $"{NV(r["tot"])} órdenes — {NV(r["cre"])} creadas, {NV(r["pro"])} procesadas, {NV(r["rec"])} recibidas";
                }
            }
            catch { if (txtResumen != null) txtResumen.Text = "Error al cargar resumen"; }
        }

        private static int NV(object o) => o == DBNull.Value ? 0 : Convert.ToInt32(o);

        /// <summary>Orden de compra con el nombre del proveedor (antes: LEFT JOIN proveedor).</summary>
        private const string OrdenConProveedor = @"
            { $lookup: { from: 'proveedor', localField: 'proveedor_id', foreignField: '_id', as: 'p' } },
            { $project: { folio_orden: 1, proveedor_id: 1,
                          nombre_proveedor: { $ifNull: [ { $first: '$p.nombre_comercial' }, null ] },
                          total: '$monto_solicitado', estado: 1, fecha_creacion: 1, fecha_recepcion: 1 } }";

        private void CargarDetalleOrden(string folio)
        {
            try
            {
                if (PanelDetalleCompra == null) return;
                PanelDetalleCompra.Children.Clear();

                var db = new DatabaseManager();
                var dt = db.Aggregate("detalle_orden_compra", @"[
                    { $match: { folio_orden: @0 } },
                    { $lookup: { from: 'producto', localField: 'producto_id', foreignField: '_id', as: 'p' } },
                    { $project: { folio_orden: 1, producto_id: 1,
                        nombre_producto: { $ifNull: [ { $first: '$p.nombre' }, null ] },
                        codigo_barras: { $ifNull: [ { $first: '$p.codigo_barras' }, null ] },
                        cantidad_solicitada: 1, cantidad_recibida: 1, precio_unitario: 1,
                        subtotal_solicitado: 1, subtotal_recibido: 1 } } ]", folio);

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

                var dtOrden = db.Aggregate("orden_compra",
                    $"[ {{ $match: {{ _id: @0 }} }}, {OrdenConProveedor} ]", folio);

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
                var dtInfo = db.Find("orden_compra", "{ _id: @0 }", null, 0, ordenSeleccionada.FolioOrden);
                string estadoAnterior = dtInfo.Rows.Count > 0 ? dtInfo.Rows[0]["estado"].ToString() : "";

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
                db.Update("orden_compra", "{ _id: @0 }",
                    "{ $set: { estado: @1, fecha_recepcion: @2, empleado_recibio_id: @3 } }",
                    ordenSeleccionada.FolioOrden, nuevoEstado, Mql.Ahora, SesionActual.IdEmpleado);

                // Auditoría (antes: trigger trg_orden_compra_update)
                if (estadoAnterior != nuevoEstado)
                    db.Auditar("UPDATE", "orden_compra", ordenSeleccionada.FolioOrden,
                        $"Estado: {estadoAnterior}", $"Estado: {nuevoEstado}");

                // Crear cuenta por pagar si aplica (solo cuando se recibe la orden)
                if (nuevoEstado == "Recibido" && formaPago == "Crédito" && plazoDias.HasValue)
                {
                    int idCuenta = db.SiguienteId("cuenta_por_pagar");
                    db.Insert("cuenta_por_pagar", new BsonDocument
                    {
                        { "_id", idCuenta },
                        { "id_cuenta", idCuenta },
                        { "orden_compra_id", ordenSeleccionada.FolioOrden },
                        { "proveedor_id", proveedorId },
                        { "monto", montoSolicitado },
                        { "fecha_compra", Mql.Hoy },
                        { "fecha_vencimiento", Mql.Hoy.AddDays(plazoDias.Value) },
                        { "estado", "Pendiente" },
                        { "fecha_pago", BsonNull.Value },
                        { "metodo_pago", BsonNull.Value },
                        { "referencia_pago", BsonNull.Value }
                    });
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
                var dt = db.Aggregate("detalle_orden_compra", @"[
                    { $match: { folio_orden: @0 } },
                    { $lookup: { from: 'producto', localField: 'producto_id', foreignField: '_id', as: 'p' } },
                    { $lookup: { from: 'categoria', localField: 'p.categoria_id', foreignField: '_id', as: 'c' } },
                    { $project: { producto_id: 1,
                        nombre: { $ifNull: [ { $first: '$p.nombre' }, null ] },
                        cantidad_solicitada: 1, cantidad_recibida: 1, precio_unitario: 1,
                        id_categoria: { $ifNull: [ { $first: '$c.id_categoria' }, null ] },
                        margen_minimo: { $ifNull: [ { $first: '$c.margen_minimo' }, null ] },
                        categoria_nombre: { $ifNull: [ { $first: '$c.nombre' }, null ] } } } ]", folioOrden);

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
                        scope.Update("detalle_orden_compra", "{ folio_orden: @0, producto_id: @1 }",
                            "{ $set: { cantidad_recibida: @2, subtotal_recibido: @3, precio_unitario: @4 } }",
                            folioOrden, productoId, cantRecibida, cantRecibida * precioReal, precioReal);

                        // Entrada de stock (antes: trigger trg_actualizar_stock_orden)
                        if (cantidadAdicional != 0)
                            scope.Update("producto", "{ _id: @0 }", "{ $inc: { stock_actual: @1 } }",
                                productoId, cantidadAdicional);

                        // 2. Si el precio cambió, actualizar producto y recalcular precio de venta
                        if (precioReal != precioSolicitadoBD && precioReal > 0)
                        {
                            decimal nuevoPrecioVenta = precioReal * (1 + margenMinimo / 100);

                            // Obtener valores anteriores para auditoría
                            var dtOld = DatabaseManager.ToDataTable(new[] { scope.FindOne("producto", "{ _id: @0 }", productoId) }
                                .Where(d => d != null));

                            decimal oldCompra = 0, oldVenta = 0;
                            string nombreProducto = "";
                            if (dtOld.Rows.Count > 0)
                            {
                                oldCompra = Convert.ToDecimal(dtOld.Rows[0]["precio_compra"]);
                                oldVenta = Convert.ToDecimal(dtOld.Rows[0]["precio_venta"]);
                                nombreProducto = dtOld.Rows[0]["nombre"].ToString();
                            }

                            scope.Update("producto", "{ _id: @0 }", "{ $set: { precio_compra: @1, precio_venta: @2 } }",
                                productoId, precioReal, decimal.Round(nuevoPrecioVenta, 2));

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