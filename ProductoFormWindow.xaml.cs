using System;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MySqlConnector;

namespace SistemaTienda
{
    public partial class ProductoFormWindow : Window
    {
        private DatabaseManager db;
        private string codigoEditar;
        private bool esEdicion;
        private string estatusOriginal;

        // Constructor SIN parámetros (nuevo producto)
        public ProductoFormWindow()
        {
            InitializeComponent();
            db = new DatabaseManager();
            codigoEditar = null;
            esEdicion = false;

            InicializarFormulario();

            // ========================================
            // ENTER EN CÓDIGO → SALTAR AL SIGUIENTE CAMPO (Cambio 2)
            // ========================================
            ConfigurarEventoKeyDown();

            // ========================================
            // FOCO AUTOMÁTICO AL ABRIR (Cambio 3)
            // ========================================
            this.Loaded += (s, e) =>
            {
                if (string.IsNullOrEmpty(codigoEditar))
                    TxtCodigoBarras.Focus(); // nuevo producto → poner foco en código
                else
                    TxtNombre.Focus();       // editar → foco en nombre
            };
        }

        // Constructor CON parámetros (editar producto)
        public ProductoFormWindow(string codigoBarras)
        {
            InitializeComponent();
            db = new DatabaseManager();
            codigoEditar = codigoBarras;
            esEdicion = true;

            InicializarFormulario();

            // ========================================
            // ENTER EN CÓDIGO → SALTAR AL SIGUIENTE CAMPO (Cambio 2)
            // ========================================
            ConfigurarEventoKeyDown();

            // ========================================
            // FOCO AUTOMÁTICO AL ABRIR (Cambio 3)
            // ========================================
            this.Loaded += (s, e) =>
            {
                if (string.IsNullOrEmpty(codigoEditar))
                    TxtCodigoBarras.Focus(); // nuevo producto → poner foco en código
                else
                    TxtNombre.Focus();       // editar → foco en nombre
            };
        }

        // ========================================
        // CONFIGURAR EVENTO KEYDOWN PARA CÓDIGO DE BARRAS (Cambio 2)
        // ========================================
        private void ConfigurarEventoKeyDown()
        {
            TxtCodigoBarras.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    // Si es modo nuevo y el código tiene datos, verificar que no exista
                    if (string.IsNullOrEmpty(codigoEditar) &&
                        !string.IsNullOrWhiteSpace(TxtCodigoBarras.Text))
                    {
                        string cod = TxtCodigoBarras.Text.Trim();
                        var db = new DatabaseManager();
                        var existe = db.ExecuteScalar(
                            "SELECT nombre FROM producto WHERE codigo_barras = @c",
                            new MySqlParameter("@c", cod));

                        if (existe != null && existe != DBNull.Value)
                        {
                            var resp = MessageBox.Show(
                                $"El producto '{existe}' ya está registrado con ese código.\n\n" +
                                "¿Quieres editar ese producto?",
                                "Código duplicado",
                                MessageBoxButton.YesNo,
                                MessageBoxImage.Question);

                            if (resp == MessageBoxResult.Yes)
                            {
                                // Reabrir en modo edición
                                var editar = new ProductoFormWindow(cod) { Owner = this.Owner };
                                editar.ShowDialog();
                                this.DialogResult = false;
                                this.Close();
                                return;
                            }
                            else
                            {
                                TxtCodigoBarras.Clear();
                                TxtCodigoBarras.Focus();
                                return;
                            }
                        }
                    }

                    TxtNombre.Focus();
                    e.Handled = true;
                }
            };
        }

        private void InicializarFormulario()
        {
            CargarCategorias();

            TxtPrecioCompra.TextChanged += (s, e) => CalcularMargen();
            TxtPrecioVenta.TextChanged += (s, e) => CalcularMargen();

            if (esEdicion)
            {
                TituloVentana.Text = "Editar producto";
                TxtCodigoBarras.IsReadOnly = true;
                TxtCodigoBarras.Background = System.Windows.Media.Brushes.LightGray;
                CargarProducto();
            }
            else
            {
                TituloVentana.Text = "Nuevo producto";
                if (CmbUnidadMedida.Items.Count > 0) CmbUnidadMedida.SelectedIndex = 0;
                if (CmbEstatus.Items.Count > 0) CmbEstatus.SelectedIndex = 0;
            }
        }

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left) this.DragMove();
        }

        private void CalcularMargen()
        {
            if (TxtMargen == null) return;

            decimal compra = 0, venta = 0;
            decimal.TryParse(TxtPrecioCompra.Text, out compra);
            decimal.TryParse(TxtPrecioVenta.Text, out venta);

            if (compra > 0)
            {
                decimal margen = ((venta - compra) / compra) * 100;
                TxtMargen.Text = $"{margen:F2}%";
                TxtMargen.Foreground = margen < 0
                    ? System.Windows.Media.Brushes.Red
                    : System.Windows.Media.Brushes.Green;
            }
            else
            {
                TxtMargen.Text = "0.00%";
                TxtMargen.Foreground = System.Windows.Media.Brushes.Gray;
            }
        }

        private void CargarCategorias()
        {
            try
            {
                var dt = db.ExecuteQuery(
                    "SELECT id_categoria, nombre FROM categoria WHERE estado = 'Activo' ORDER BY nombre");

                if (dt.Rows.Count == 0)
                {
                    MessageBox.Show("No hay categorías activas. Debes crear una categoría primero.",
                        "Advertencia", MessageBoxButton.OK, MessageBoxImage.Warning);
                }

                CmbCategoria.DisplayMemberPath = "nombre";
                CmbCategoria.SelectedValuePath = "id_categoria";
                CmbCategoria.ItemsSource = dt.DefaultView;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar categorías: {ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CargarProducto()
        {
            try
            {
                var dt = db.ExecuteQuery(
                    @"SELECT codigo_barras, nombre, descripcion, marca, presentacion,
                             categoria_id, unidad_medida, precio_compra, precio_venta,
                             stock_actual, stock_minimo, stock_maximo, ubicacion_anaquel, estatus
                      FROM producto WHERE codigo_barras = @c",
                    new MySqlParameter("@c", codigoEditar));

                if (dt.Rows.Count == 0)
                {
                    MessageBox.Show("Producto no encontrado.", "Error");
                    Close();
                    return;
                }

                var r = dt.Rows[0];
                TxtCodigoBarras.Text = r["codigo_barras"].ToString();
                TxtNombre.Text = r["nombre"].ToString();
                TxtDescripcion.Text = r["descripcion"]?.ToString() ?? "";
                TxtMarca.Text = r["marca"]?.ToString() ?? "";
                TxtPresentacion.Text = r["presentacion"]?.ToString() ?? "";
                TxtPrecioCompra.Text = Convert.ToDecimal(r["precio_compra"]).ToString("F2");
                TxtPrecioVenta.Text = Convert.ToDecimal(r["precio_venta"]).ToString("F2");
                TxtStockActual.Text = r["stock_actual"].ToString();
                TxtStockMinimo.Text = r["stock_minimo"].ToString();
                TxtStockMaximo.Text = r["stock_maximo"].ToString();
                TxtUbicacion.Text = r["ubicacion_anaquel"]?.ToString() ?? "";
                estatusOriginal = r["estatus"].ToString();

                // Seleccionar categoría
                if (CmbCategoria.Items.Count > 0)
                {
                    int catId = Convert.ToInt32(r["categoria_id"]);
                    CmbCategoria.SelectedValue = catId;
                }

                // Seleccionar unidad de medida
                string unidad = r["unidad_medida"].ToString();
                foreach (ComboBoxItem item in CmbUnidadMedida.Items)
                {
                    if (item.Content.ToString() == unidad)
                    {
                        CmbUnidadMedida.SelectedItem = item;
                        break;
                    }
                }

                // Seleccionar estatus
                foreach (ComboBoxItem item in CmbEstatus.Items)
                {
                    if (item.Content.ToString() == estatusOriginal)
                    {
                        CmbEstatus.SelectedItem = item;
                        break;
                    }
                }

                CalcularMargen();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar producto: {ex.Message}", "Error");
            }
        }

        private void BtnGuardar_Click(object sender, RoutedEventArgs e)
        {
            // ========================================
            // VALIDACIONES
            // ========================================
            if (string.IsNullOrWhiteSpace(TxtCodigoBarras.Text))
            {
                MessageBox.Show("El código de barras es obligatorio.", "Validación");
                TxtCodigoBarras.Focus();
                return;
            }
            if (string.IsNullOrWhiteSpace(TxtNombre.Text))
            {
                MessageBox.Show("El nombre es obligatorio.", "Validación");
                TxtNombre.Focus();
                return;
            }
            if (CmbCategoria.SelectedValue == null)
            {
                MessageBox.Show("Selecciona una categoría.", "Validación");
                CmbCategoria.Focus();
                return;
            }
            if (CmbUnidadMedida.SelectedItem == null)
            {
                MessageBox.Show("Selecciona unidad de medida.", "Validación");
                CmbUnidadMedida.Focus();
                return;
            }

            if (!decimal.TryParse(TxtPrecioCompra.Text, out decimal precioCompra) || precioCompra < 0)
            {
                MessageBox.Show("Precio de compra inválido.", "Validación");
                TxtPrecioCompra.Focus();
                return;
            }
            if (!decimal.TryParse(TxtPrecioVenta.Text, out decimal precioVenta) || precioVenta < 0)
            {
                MessageBox.Show("Precio de venta inválido.", "Validación");
                TxtPrecioVenta.Focus();
                return;
            }
            if (precioVenta < precioCompra)
            {
                if (MessageBox.Show("El precio de venta es menor al de compra. ¿Continuar?",
                    "Advertencia", MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                    return;
            }

            if (!int.TryParse(TxtStockActual.Text, out int stockActual) || stockActual < 0)
            {
                MessageBox.Show("Stock actual inválido.", "Validación");
                TxtStockActual.Focus();
                return;
            }
            if (!int.TryParse(TxtStockMinimo.Text, out int stockMinimo) || stockMinimo < 0)
            {
                MessageBox.Show("Stock mínimo inválido.", "Validación");
                TxtStockMinimo.Focus();
                return;
            }
            if (!int.TryParse(TxtStockMaximo.Text, out int stockMaximo) || stockMaximo <= 0)
            {
                stockMaximo = 100;
            }
            if (stockMaximo < stockMinimo)
            {
                MessageBox.Show("El stock máximo no puede ser menor al mínimo.", "Validación");
                return;
            }
            if (stockActual > stockMaximo)
            {
                MessageBox.Show($"El stock actual ({stockActual}) no puede ser mayor al stock máximo ({stockMaximo}).",
                    "Validación", MessageBoxButton.OK, MessageBoxImage.Warning);
                TxtStockActual.Focus();
                return;
            }

            string codigo = TxtCodigoBarras.Text.Trim();
            string nombre = TxtNombre.Text.Trim();
            string descripcion = string.IsNullOrWhiteSpace(TxtDescripcion.Text) ? null : TxtDescripcion.Text.Trim();
            string marca = string.IsNullOrWhiteSpace(TxtMarca.Text) ? null : TxtMarca.Text.Trim();
            string presentacion = string.IsNullOrWhiteSpace(TxtPresentacion.Text) ? null : TxtPresentacion.Text.Trim();
            string ubicacion = string.IsNullOrWhiteSpace(TxtUbicacion.Text) ? null : TxtUbicacion.Text.Trim();
            int categoriaId = Convert.ToInt32(CmbCategoria.SelectedValue);
            string unidad = ((ComboBoxItem)CmbUnidadMedida.SelectedItem).Content.ToString();
            string estatus = ((ComboBoxItem)CmbEstatus.SelectedItem)?.Content?.ToString() ?? "Activo";

            try
            {
                if (esEdicion)
                {
                    // ========================================
                    // OBTENER VALORES ANTERIORES PARA AUDITORÍA
                    // ========================================
                    var dtOld = db.ExecuteQuery(
                        "SELECT nombre, precio_compra, precio_venta, estatus FROM producto WHERE codigo_barras = @c",
                        new MySqlParameter("@c", codigoEditar));

                    string nombreAnterior = "", estatusAnterior = "";
                    decimal precioCompraAnterior = 0, precioVentaAnterior = 0;

                    if (dtOld.Rows.Count > 0)
                    {
                        nombreAnterior = dtOld.Rows[0]["nombre"].ToString();
                        precioCompraAnterior = Convert.ToDecimal(dtOld.Rows[0]["precio_compra"]);
                        precioVentaAnterior = Convert.ToDecimal(dtOld.Rows[0]["precio_venta"]);
                        estatusAnterior = dtOld.Rows[0]["estatus"].ToString();
                    }

                    string valorAnterior = $"Nombre: {nombreAnterior}, Precio compra: {precioCompraAnterior:F2}, Precio venta: {precioVentaAnterior:F2}, Estatus: {estatusAnterior}";
                    string valorNuevo = $"Nombre: {nombre}, Precio compra: {precioCompra:F2}, Precio venta: {precioVenta:F2}, Estatus: {estatus}";

                    // ========================================
                    // ACTUALIZAR PRODUCTO
                    // ========================================
                    db.ExecuteNonQuery(@"
                        UPDATE producto SET
                            nombre = @nombre,
                            descripcion = @descripcion,
                            marca = @marca,
                            presentacion = @presentacion,
                            categoria_id = @categoria_id,
                            unidad_medida = @unidad,
                            precio_compra = @precio_compra,
                            precio_venta = @precio_venta,
                            stock_actual = @stock_actual,
                            stock_minimo = @stock_minimo,
                            stock_maximo = @stock_maximo,
                            ubicacion_anaquel = @ubicacion,
                            estatus = @estatus
                        WHERE codigo_barras = @codigo",
                        new MySqlParameter("@nombre", nombre),
                        new MySqlParameter("@descripcion", descripcion ?? (object)DBNull.Value),
                        new MySqlParameter("@marca", marca ?? (object)DBNull.Value),
                        new MySqlParameter("@presentacion", presentacion ?? (object)DBNull.Value),
                        new MySqlParameter("@categoria_id", categoriaId),
                        new MySqlParameter("@unidad", unidad),
                        new MySqlParameter("@precio_compra", precioCompra),
                        new MySqlParameter("@precio_venta", precioVenta),
                        new MySqlParameter("@stock_actual", stockActual),
                        new MySqlParameter("@stock_minimo", stockMinimo),
                        new MySqlParameter("@stock_maximo", stockMaximo),
                        new MySqlParameter("@ubicacion", ubicacion ?? (object)DBNull.Value),
                        new MySqlParameter("@estatus", estatus),
                        new MySqlParameter("@codigo", codigoEditar));

                    // ========================================
                    // REGISTRAR AUDITORÍA
                    // ========================================
                    if (SesionActual.EstaAutenticado)
                    {
                        db.RegistrarAuditoria(
                            SesionActual.IdEmpleado,
                            "UPDATE",
                            "producto",
                            codigoEditar,
                            valorAnterior,
                            valorNuevo
                        );
                    }

                    MessageBox.Show("✅ Producto actualizado correctamente.", "Éxito",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }
                else
                {
                    // ========================================
                    // INSERTAR NUEVO PRODUCTO
                    // ========================================
                    db.ExecuteNonQuery(@"
                        INSERT INTO producto
                            (codigo_barras, nombre, descripcion, marca, presentacion,
                             categoria_id, unidad_medida, precio_compra, precio_venta,
                             stock_actual, stock_minimo, stock_maximo, ubicacion_anaquel, estatus)
                        VALUES
                            (@codigo, @nombre, @descripcion, @marca, @presentacion,
                             @categoria_id, @unidad, @precio_compra, @precio_venta,
                             @stock_actual, @stock_minimo, @stock_maximo, @ubicacion, 'Activo')",
                        new MySqlParameter("@codigo", codigo),
                        new MySqlParameter("@nombre", nombre),
                        new MySqlParameter("@descripcion", descripcion ?? (object)DBNull.Value),
                        new MySqlParameter("@marca", marca ?? (object)DBNull.Value),
                        new MySqlParameter("@presentacion", presentacion ?? (object)DBNull.Value),
                        new MySqlParameter("@categoria_id", categoriaId),
                        new MySqlParameter("@unidad", unidad),
                        new MySqlParameter("@precio_compra", precioCompra),
                        new MySqlParameter("@precio_venta", precioVenta),
                        new MySqlParameter("@stock_actual", stockActual),
                        new MySqlParameter("@stock_minimo", stockMinimo),
                        new MySqlParameter("@stock_maximo", stockMaximo),
                        new MySqlParameter("@ubicacion", ubicacion ?? (object)DBNull.Value));

                    // ========================================
                    // REGISTRAR AUDITORÍA
                    // ========================================
                    if (SesionActual.EstaAutenticado)
                    {
                        string valorNuevo = $"Nombre: {nombre}, Precio compra: {precioCompra:F2}, Precio venta: {precioVenta:F2}, Estatus: Activo";
                        db.RegistrarAuditoria(
                            SesionActual.IdEmpleado,
                            "INSERT",
                            "producto",
                            codigo,
                            null,
                            valorNuevo
                        );
                    }

                    MessageBox.Show("✅ Producto registrado correctamente.", "Éxito",
                        MessageBoxButton.OK, MessageBoxImage.Information);
                }

                this.DialogResult = true;
                this.Close();
            }
            catch (MySqlException sqlEx) when (sqlEx.Number == 1062)
            {
                MessageBox.Show("Ya existe un producto con ese código de barras.", "Duplicado",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al guardar: {ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnCancelar_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
            this.Close();
        }
    }
}