using MySqlConnector;
using SistemaTienda;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace TiendaAbarrotes
{
    public partial class Inventario : Window
    {
        private List<InventarioItem> productosCompletos;
        private const string PLACEHOLDER_TEXT = "Buscar...";

        public class InventarioItem
        {
            public string CodigoBarras { get; set; }
            public string NombreProducto { get; set; }
            public string Descripcion { get; set; }
            public string Marca { get; set; }
            public string Presentacion { get; set; }
            public string UnidadMedida { get; set; }
            public string Categoria { get; set; }
            public int IdCategoria { get; set; }
            public decimal PrecioCompra { get; set; }
            public decimal PrecioVenta { get; set; }
            public int Cantidad { get; set; }
            public int StockMinimo { get; set; }
            public int StockMaximo { get; set; }
            public string EstadoStock
            {
                get
                {
                    if (Cantidad == 0) return "❌ AGOTADO";
                    if (Cantidad <= StockMinimo) return "⚠️ STOCK BAJO";
                    return "✅ OPTIMO";
                }
            }
        }

        public class ProductoDTO
        {
            public string CodigoBarras { get; set; }
            public string Nombre { get; set; }
            public string Descripcion { get; set; }
            public string Marca { get; set; }
            public string Presentacion { get; set; }
            public string UnidadMedida { get; set; }
            public int IdCategoria { get; set; }
            public string CategoriaNombre { get; set; }
            public decimal PrecioCompra { get; set; }
            public decimal PrecioVenta { get; set; }
            public int StockActual { get; set; }
            public int StockMinimo { get; set; }
            public int StockMaximo { get; set; }
        }

        public Inventario()
        {
            InitializeComponent();
            CargarInventarioCompleto();
            CargarFiltros();
            ActualizarResumen();
            ActualizarContadorProductos();
        }

        private void CargarInventarioCompleto()
        {
            try
            {
                productosCompletos = new List<InventarioItem>();
                var db = new DatabaseManager();

                string query = @"SELECT 
                        p.codigo_barras,
                        p.nombre,
                        p.descripcion,
                        p.marca,
                        p.presentacion,
                        p.unidad_medida,
                        c.nombre as categoria,
                        p.categoria_id,
                        p.precio_compra,
                        p.precio_venta,
                        p.stock_actual,
                        p.stock_minimo,
                        p.stock_maximo
                    FROM producto p
                    LEFT JOIN categoria c ON p.categoria_id = c.id_categoria
                    WHERE p.estatus = 'Activo'
                    ORDER BY p.nombre";

                var dataTable = db.ExecuteQuery(query);

                foreach (DataRow row in dataTable.Rows)
                {
                    productosCompletos.Add(new InventarioItem
                    {
                        CodigoBarras = row["codigo_barras"].ToString(),
                        NombreProducto = row["nombre"].ToString(),
                        Descripcion = row["descripcion"]?.ToString() ?? "",
                        Marca = row["marca"]?.ToString() ?? "",
                        Presentacion = row["presentacion"]?.ToString() ?? "",
                        UnidadMedida = row["unidad_medida"]?.ToString() ?? "pieza",
                        Categoria = row["categoria"]?.ToString() ?? "Sin categoría",
                        IdCategoria = Convert.ToInt32(row["categoria_id"]),
                        PrecioCompra = Convert.ToDecimal(row["precio_compra"]),
                        PrecioVenta = Convert.ToDecimal(row["precio_venta"]),
                        Cantidad = Convert.ToInt32(row["stock_actual"]),
                        StockMinimo = Convert.ToInt32(row["stock_minimo"]),
                        StockMaximo = Convert.ToInt32(row["stock_maximo"])
                    });
                }

                dgInventario.ItemsSource = productosCompletos;
                txtEstado.Text = $"Sistema cargado - {productosCompletos.Count} productos";
                ActualizarContadorProductos();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar inventario: {ex.Message}", "Error");
            }
        }

        // ========================================
        // AGREGAR PRODUCTO (abre ProductoFormWindow)
        // ========================================
        private void BtnAgregarProducto_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var ventanaProducto = new ProductoFormWindow();
                ventanaProducto.Owner = this;

                if (ventanaProducto.ShowDialog() == true)
                {
                    CargarInventarioCompleto();
                    ActualizarResumen();
                    AplicarFiltros();

                    txtEstado.Text = "✅ Producto agregado correctamente";
                    txtEstado.Foreground = new SolidColorBrush(Color.FromRgb(39, 174, 96));
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al abrir el formulario: {ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        public void SeleccionarProductoPorCodigo(string codigoBarras)
        {
            try
            {
                if (string.IsNullOrEmpty(codigoBarras)) return;

                var producto = productosCompletos?.FirstOrDefault(p => p.CodigoBarras == codigoBarras);

                if (producto != null && dgInventario != null)
                {
                    dgInventario.SelectedItem = producto;
                    dgInventario.ScrollIntoView(producto);

                    if (dgInventario.SelectedItem != null)
                    {
                        txtEstado.Text = $"🔍 Producto seleccionado: {producto.NombreProducto} - Stock actual: {producto.Cantidad} unidades";

                        var result = MessageBox.Show(
                            $"¿Deseas agregar '{producto.NombreProducto}' a la lista de compras?\n\n" +
                            $"Stock actual: {producto.Cantidad}\n" +
                            $"Stock mínimo: {producto.StockMinimo}\n" +
                            $"Faltante: {Math.Max(0, producto.StockMinimo - producto.Cantidad)} unidades",
                            "Reabastecer Producto", MessageBoxButton.YesNo, MessageBoxImage.Question);

                        if (result == MessageBoxResult.Yes)
                        {
                            MostrarDialogoCantidadCompra(producto);
                        }
                    }
                }
                else
                {
                    MessageBox.Show($"No se encontró el producto con código: {codigoBarras}",
                        "Producto no encontrado", MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error al seleccionar producto: {ex.Message}");
            }
        }

        private void CargarFiltros()
        {
            try
            {
                cmbFiltroCategoria.Items.Clear();
                cmbFiltroCategoria.Items.Add("Todas las categorías");

                var db = new DatabaseManager();
                string query = "SELECT nombre FROM categoria ORDER BY nombre";
                var dataTable = db.ExecuteQuery(query);

                foreach (DataRow row in dataTable.Rows)
                {
                    cmbFiltroCategoria.Items.Add(row["nombre"].ToString());
                }

                cmbFiltroCategoria.SelectedIndex = 0;

                cmbFiltroStock.Items.Clear();
                cmbFiltroStock.Items.Add("Todo el stock");
                cmbFiltroStock.Items.Add("Stock bajo (≤ mínimo)");
                cmbFiltroStock.Items.Add("Sin stock");
                cmbFiltroStock.Items.Add("Stock suficiente");
                cmbFiltroStock.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar categorías: {ex.Message}", "Error");
            }
        }

        private void ActualizarResumen()
        {
            if (productosCompletos == null) return;

            int totalProductos = productosCompletos.Count;
            int sinStock = productosCompletos.Count(p => p.Cantidad == 0);
            int stockBajo = productosCompletos.Count(p => p.Cantidad > 0 && p.Cantidad <= p.StockMinimo);
            decimal valorTotal = productosCompletos.Sum(p => p.PrecioCompra * p.Cantidad);

            txtResumen.Text = $"{totalProductos} productos | {sinStock} agotados | {stockBajo} bajos | Valor: {valorTotal:C2}";
        }

        private void ActualizarContadorProductos()
        {
            if (dgInventario.ItemsSource is List<InventarioItem> productos)
            {
                txtContadorProductos.Text = $"Mostrando {productos.Count} de {productosCompletos?.Count ?? 0} productos";
            }
            else
            {
                txtContadorProductos.Text = $"Mostrando 0 de {productosCompletos?.Count ?? 0} productos";
            }
        }

        private void AplicarFiltros()
        {
            if (productosCompletos == null) return;

            var productosFiltrados = productosCompletos.AsEnumerable();

            if (cmbFiltroCategoria.SelectedIndex > 0)
            {
                string categoriaSeleccionada = cmbFiltroCategoria.SelectedItem.ToString();
                productosFiltrados = productosFiltrados.Where(p => p.Categoria == categoriaSeleccionada);
            }

            if (cmbFiltroStock.SelectedIndex > 0)
            {
                string filtroStock = cmbFiltroStock.SelectedItem.ToString();
                switch (filtroStock)
                {
                    case "Stock bajo (≤ mínimo)":
                        productosFiltrados = productosFiltrados.Where(p => p.Cantidad > 0 && p.Cantidad <= p.StockMinimo);
                        break;
                    case "Sin stock":
                        productosFiltrados = productosFiltrados.Where(p => p.Cantidad == 0);
                        break;
                    case "Stock suficiente":
                        productosFiltrados = productosFiltrados.Where(p => p.Cantidad > p.StockMinimo);
                        break;
                }
            }

            if (!string.IsNullOrWhiteSpace(txtBuscar.Text) && txtBuscar.Text != PLACEHOLDER_TEXT)
            {
                string busqueda = txtBuscar.Text.ToLower();
                productosFiltrados = productosFiltrados.Where(p =>
                    p.NombreProducto.ToLower().Contains(busqueda) ||
                    p.CodigoBarras.ToLower().Contains(busqueda) ||
                    p.Marca.ToLower().Contains(busqueda) ||
                    p.Categoria.ToLower().Contains(busqueda));
            }

            dgInventario.ItemsSource = productosFiltrados.ToList();
            txtEstado.Text = $"Mostrando {productosFiltrados.Count()} de {productosCompletos.Count} productos";
            ActualizarContadorProductos();
        }

        private void MostrarDialogoCantidadCompra(InventarioItem producto)
        {
            var ventanaDialogo = new Window
            {
                Title = $"➕ AGREGAR A LISTA DE COMPRAS - {producto.NombreProducto}",
                Width = 520,
                Height = 700,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                ResizeMode = ResizeMode.NoResize,
                Background = Brushes.White,
                WindowStyle = WindowStyle.ToolWindow,
                ShowInTaskbar = false,
                Owner = this,
                SizeToContent = SizeToContent.Manual
            };

            var mainGrid = new Grid { Margin = new Thickness(25) };

            for (int i = 0; i < 16; i++)
                mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            int row = 0;

            var titulo = new TextBlock
            {
                Text = "AGREGAR A LISTA DE COMPRAS",
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(26, 35, 126)),
                Margin = new Thickness(0, 0, 0, 20),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            Grid.SetRow(titulo, row++);
            mainGrid.Children.Add(titulo);

            AddLabel(mainGrid, "Producto:", row++);
            var txtProducto = new TextBox
            {
                Text = producto.NombreProducto,
                FontSize = 14,
                Height = 45,
                Padding = new Thickness(12, 12, 12, 12),
                IsEnabled = false,
                Background = new SolidColorBrush(Color.FromRgb(236, 240, 241)),
                Margin = new Thickness(0, 0, 0, 12),
                FontWeight = FontWeights.SemiBold
            };
            Grid.SetRow(txtProducto, row++);
            mainGrid.Children.Add(txtProducto);

            AddLabel(mainGrid, "Stock Actual:", row++);
            var txtStock = new TextBox
            {
                Text = producto.Cantidad.ToString(),
                FontSize = 14,
                Height = 45,
                Padding = new Thickness(12, 12, 12, 12),
                IsEnabled = false,
                Background = new SolidColorBrush(Color.FromRgb(236, 240, 241)),
                Margin = new Thickness(0, 0, 0, 12),
                FontWeight = FontWeights.SemiBold
            };
            Grid.SetRow(txtStock, row++);
            mainGrid.Children.Add(txtStock);

            AddLabel(mainGrid, "Stock Mínimo:", row++);
            var txtStockMin = new TextBox
            {
                Text = producto.StockMinimo.ToString(),
                FontSize = 14,
                Height = 45,
                Padding = new Thickness(12, 12, 12, 12),
                IsEnabled = false,
                Background = new SolidColorBrush(Color.FromRgb(236, 240, 241)),
                Margin = new Thickness(0, 0, 0, 12),
                FontWeight = FontWeights.SemiBold
            };
            Grid.SetRow(txtStockMin, row++);
            mainGrid.Children.Add(txtStockMin);

            AddLabel(mainGrid, "Cantidad a solicitar:*", row++);
            var txtCantidad = new TextBox
            {
                Text = (Math.Max(producto.StockMinimo * 2, producto.StockMinimo + producto.StockMinimo / 2)).ToString(),
                FontSize = 14,
                Height = 45,
                Padding = new Thickness(12, 12, 12, 12),
                Margin = new Thickness(0, 0, 0, 12),
                BorderBrush = new SolidColorBrush(Color.FromRgb(52, 152, 219)),
                BorderThickness = new Thickness(1.5),
                FontWeight = FontWeights.SemiBold
            };
            Grid.SetRow(txtCantidad, row++);
            mainGrid.Children.Add(txtCantidad);

            AddLabel(mainGrid, "Precio Compra:", row++);
            var txtPrecio = new TextBox
            {
                Text = producto.PrecioCompra.ToString("C2"),
                FontSize = 14,
                Height = 45,
                Padding = new Thickness(12, 12, 12, 12),
                IsEnabled = false,
                Background = new SolidColorBrush(Color.FromRgb(236, 240, 241)),
                Margin = new Thickness(0, 0, 0, 12),
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(39, 174, 96))
            };
            Grid.SetRow(txtPrecio, row++);
            mainGrid.Children.Add(txtPrecio);

            var infoPanel = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(255, 243, 224)),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(12),
                Margin = new Thickness(0, 5, 0, 15)
            };
            var infoText = new TextBlock
            {
                Text = "💡 Sugerencia: Compra al menos el doble del stock mínimo para evitar desabasto.",
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(230, 126, 34)),
                TextWrapping = TextWrapping.Wrap
            };
            infoPanel.Child = infoText;
            Grid.SetRow(infoPanel, row++);
            mainGrid.Children.Add(infoPanel);

            var panelBotones = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 10, 0, 10)
            };
            Grid.SetRow(panelBotones, row++);

            var btnAgregar = new Button
            {
                Content = "➕ AGREGAR A COMPRA",
                Background = new SolidColorBrush(Color.FromRgb(39, 174, 96)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(25, 12, 25, 12),
                Cursor = Cursors.Hand,
                Width = 180,
                Height = 45,
                FontSize = 13,
                Margin = new Thickness(0, 0, 15, 0)
            };
            var btnCancelar = new Button
            {
                Content = "❌ CANCELAR",
                Background = new SolidColorBrush(Color.FromRgb(231, 76, 60)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(25, 12, 25, 12),
                Cursor = Cursors.Hand,
                Width = 130,
                Height = 45,
                FontSize = 13
            };

            btnAgregar.Click += (s, args) =>
            {
                if (!int.TryParse(txtCantidad.Text, out int cantidad) || cantidad <= 0)
                {
                    MessageBox.Show("Ingresa una cantidad válida", "Error", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                ventanaDialogo.Close();
                MessageBox.Show($"Producto agregado a la lista de compras:\n\n" +
                               $"{producto.NombreProducto}\n" +
                               $"Cantidad: {cantidad}\n" +
                               $"Total estimado: {(cantidad * producto.PrecioCompra):C2}\n\n" +
                               $"Ve a la pestaña de COMPRAS para completar la orden.",
                               "Producto Agregado", MessageBoxButton.OK, MessageBoxImage.Information);
            };

            panelBotones.Children.Add(btnAgregar);
            panelBotones.Children.Add(btnCancelar);
            mainGrid.Children.Add(panelBotones);

            ventanaDialogo.Content = mainGrid;
            ventanaDialogo.ShowDialog();
        }

        private void AddLabel(Grid grid, string texto, int row)
        {
            var label = new TextBlock
            {
                Text = texto,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 5, 0, 5),
                Foreground = new SolidColorBrush(Color.FromRgb(44, 62, 80))
            };
            Grid.SetRow(label, row);
            grid.Children.Add(label);
        }

        // ========================================
        // EVENTOS DE FILTROS Y BÚSQUEDA
        // ========================================
        private void CmbFiltroCategoria_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            AplicarFiltros();
        }

        private void CmbFiltroStock_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            AplicarFiltros();
        }

        private void TxtBuscar_TextChanged(object sender, TextChangedEventArgs e)
        {
            if (txtBuscar.Text != PLACEHOLDER_TEXT && !string.IsNullOrWhiteSpace(txtBuscar.Text))
            {
                AplicarFiltros();
            }
        }

        private void TxtBuscar_GotFocus(object sender, RoutedEventArgs e)
        {
            if (txtBuscar.Text == PLACEHOLDER_TEXT)
            {
                txtBuscar.Text = "";
                txtBuscar.Foreground = Brushes.Black;
            }
        }

        private void TxtBuscar_LostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtBuscar.Text))
            {
                txtBuscar.Text = PLACEHOLDER_TEXT;
                txtBuscar.Foreground = Brushes.Gray;
            }
        }

        private void BtnBuscar_Click(object sender, RoutedEventArgs e)
        {
            AplicarFiltros();
        }

        private void BtnMostrarTodo_Click(object sender, RoutedEventArgs e)
        {
            txtBuscar.Text = PLACEHOLDER_TEXT;
            txtBuscar.Foreground = Brushes.Gray;
            cmbFiltroCategoria.SelectedIndex = 0;
            cmbFiltroStock.SelectedIndex = 0;
            dgInventario.ItemsSource = productosCompletos;
            ActualizarResumen();
            ActualizarContadorProductos();
            txtEstado.Text = $"Mostrando todos los {productosCompletos.Count} productos";
        }

        private void BtnActualizar_Click(object sender, RoutedEventArgs e)
        {
            CargarInventarioCompleto();
            ActualizarResumen();
            AplicarFiltros();
            MessageBox.Show("✅ Inventario actualizado correctamente", "Éxito", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnReporte_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show("📄 Generando reporte de inventario...", "Reporte");
        }

        private void BtnCerrar_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }

        // ========================================
        // TOGGLE ESTADO PRODUCTO
        // ========================================
        private void BtnToggleEstadoProducto_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is Button btn) || btn.Tag == null) return;
            string codigo = btn.Tag.ToString();

            try
            {
                var db = new DatabaseManager();
                string estadoActual = db.ExecuteScalar(
                    "SELECT estatus FROM producto WHERE codigo_barras = @c",
                    new MySqlParameter("@c", codigo))?.ToString() ?? "Activo";

                string nuevoEstado = (estadoActual == "Activo") ? "Inactivo" : "Activo";

                var resp = MessageBox.Show(
                    $"¿Cambiar el estado del producto a '{nuevoEstado}'?",
                    "Confirmar", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (resp != MessageBoxResult.Yes) return;

                db.ExecuteNonQuery(
                    "UPDATE producto SET estatus = @e WHERE codigo_barras = @c",
                    new MySqlParameter("@e", nuevoEstado),
                    new MySqlParameter("@c", codigo));

                db.RegistrarAuditoria(
                    SesionActual.IdEmpleado, "UPDATE", "producto",
                    codigo, estadoActual, nuevoEstado);

                MessageBox.Show($"✅ Producto cambiado a '{nuevoEstado}'", "Éxito",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                CargarInventarioCompleto();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error: {ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // ========================================
        // EDITAR PRODUCTO
        // ========================================
        private void BtnEditar_Click(object sender, RoutedEventArgs e)
        {
            if (!(sender is Button btn)) return;

            string codigo = btn.CommandParameter?.ToString();
            if (string.IsNullOrEmpty(codigo) && btn.Tag != null)
                codigo = btn.Tag.ToString();

            if (string.IsNullOrEmpty(codigo))
            {
                MessageBox.Show("No se pudo obtener el código del producto", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }

            var ventana = new ProductoFormWindow(codigo);
            ventana.Owner = this;
            if (ventana.ShowDialog() == true)
            {
                CargarInventarioCompleto();
                ActualizarResumen();
                AplicarFiltros();
            }
        }
    }
}