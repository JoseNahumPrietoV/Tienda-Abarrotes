using MongoDB.Bson;
using System;
using System.Collections.Generic;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace SistemaTienda
{
    public partial class VentanaCategorias : Window
    {
        public class Categoria
        {
            public int IdCategoria { get; set; }
            public string Nombre { get; set; }
            public string Descripcion { get; set; }
            public decimal MargenMinimo { get; set; }
            public string Estado { get; set; }
            public string FechaCreacion { get; set; }
        }

        public VentanaCategorias()
        {
            InitializeComponent();
            this.Loaded += VentanaCategorias_Loaded;
        }

        private void VentanaCategorias_Loaded(object sender, RoutedEventArgs e)
        {
            try
            {
                CargarCategorias();
            }
            catch (Exception ex)
            {
                MostrarMensaje($"❌ Error al cargar categorías: {ex.Message}", true);
            }
        }

        // ========================================
        // AGREGAR CATEGORÍA - ABRE DIÁLOGO
        // ========================================
        private void BtnAgregarCategoria_Click(object sender, RoutedEventArgs e)
        {
            MostrarDialogoCategoria(null);
        }

        // ========================================
        // EDITAR CATEGORÍA - ABRE DIÁLOGO CON DATOS
        // ========================================
        private void BtnEditarCategoria_Click(object sender, RoutedEventArgs e)
        {
            var button = (Button)sender;
            if (button.Tag != null && int.TryParse(button.Tag.ToString(), out int idCategoria))
            {
                var categoria = ObtenerCategoriaPorId(idCategoria);
                if (categoria != null)
                {
                    MostrarDialogoCategoria(categoria);
                }
            }
        }

        // ========================================
        // DIÁLOGO UNIFICADO PARA AGREGAR/EDITAR
        // ========================================
        private void MostrarDialogoCategoria(Categoria categoria)
        {
            bool esEdicion = categoria != null;
            string titulo = esEdicion ? "✏️ EDITAR CATEGORÍA" : "➕ NUEVA CATEGORÍA";

            var ventanaDialogo = new Window
            {
                Title = titulo,
                Width = 520,
                Height = 470,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                ResizeMode = ResizeMode.NoResize,
                Background = Brushes.White,
                WindowStyle = WindowStyle.ToolWindow,
                ShowInTaskbar = false,
                Owner = this
            };

            var mainGrid = new Grid { Margin = new Thickness(25) };
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mainGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // Título
            var tituloText = new TextBlock
            {
                Text = titulo,
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(26, 35, 126)),
                Margin = new Thickness(0, 0, 0, 15),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            Grid.SetRow(tituloText, 0);
            mainGrid.Children.Add(tituloText);

            // Campo Nombre
            var lblNombre = new TextBlock
            {
                Text = "Nombre:*",
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 5, 0, 5),
                Foreground = new SolidColorBrush(Color.FromRgb(44, 62, 80))
            };
            Grid.SetRow(lblNombre, 1);
            mainGrid.Children.Add(lblNombre);

            var txtNombre = new TextBox
            {
                Text = esEdicion ? categoria.Nombre : "",
                FontSize = 14,
                Height = 40,
                Padding = new Thickness(12, 10, 12, 10),
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 10),
                BorderBrush = new SolidColorBrush(Color.FromRgb(52, 152, 219)),
                BorderThickness = new Thickness(1.5)
            };
            Grid.SetRow(txtNombre, 2);
            mainGrid.Children.Add(txtNombre);

            // Campo Descripción
            var lblDescripcion = new TextBlock
            {
                Text = "Descripción:",
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 5, 0, 5),
                Foreground = new SolidColorBrush(Color.FromRgb(44, 62, 80))
            };
            Grid.SetRow(lblDescripcion, 3);
            mainGrid.Children.Add(lblDescripcion);

            var txtDescripcion = new TextBox
            {
                Text = esEdicion ? categoria.Descripcion : "",
                FontSize = 13,
                Height = 80,
                Padding = new Thickness(12, 10, 12, 10),
                TextWrapping = TextWrapping.Wrap,
                AcceptsReturn = true,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Margin = new Thickness(0, 0, 0, 10),
                BorderBrush = new SolidColorBrush(Color.FromRgb(52, 152, 219)),
                BorderThickness = new Thickness(1.5)
            };
            Grid.SetRow(txtDescripcion, 4);
            mainGrid.Children.Add(txtDescripcion);

            // En MostrarDialogoCategoria, reemplaza el TextBlock del margen:
            var lblMargen = new TextBlock
            {
                Text = "Margen mínimo de ganancia (%)",
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 5, 0, 5),
                Foreground = new SolidColorBrush(Color.FromRgb(44, 62, 80))
            };

            // Y agrega este pequeño texto explicativo debajo del campo margen:
            var infoMargen = new TextBlock
            {
                Text = "Porcentaje mínimo de utilidad sobre el costo del producto",
                FontSize = 10,
                Foreground = new SolidColorBrush(Color.FromRgb(127, 140, 141)),
                Margin = new Thickness(0, -5, 0, 10)
            };
            Grid.SetRow(infoMargen, 7); // Ajusta la fila según tu estructura
            mainGrid.Children.Add(infoMargen);

            var txtMargen = new TextBox
            {
                Text = esEdicion ? categoria.MargenMinimo.ToString("F2") : "0.00",
                FontSize = 14,
                Height = 40,
                Padding = new Thickness(12, 10, 12, 10),
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 15),
                BorderBrush = new SolidColorBrush(Color.FromRgb(52, 152, 219)),
                BorderThickness = new Thickness(1.5)
            };
            Grid.SetRow(txtMargen, 6);
            mainGrid.Children.Add(txtMargen);

            // Panel de botones
            var panelBotones = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 10, 0, 0)
            };

            var btnGuardar = new Button
            {
                Content = "💾 GUARDAR",
                Background = new SolidColorBrush(Color.FromRgb(39, 174, 96)),  // Verde éxito
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(30, 12, 30, 12),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Width = 130,
                Height = 45,
                FontSize = 14,
                Margin = new Thickness(0, 0, 15, 0)
            };

            var btnCancelar = new Button
            {
                Content = "❌ CANCELAR",
                Background = new SolidColorBrush(Color.FromRgb(231, 76, 60)),  // Rojo peligro
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(30, 12, 30, 12),
                BorderThickness = new Thickness(0),
                Cursor = Cursors.Hand,
                Width = 130,
                Height = 45,
                FontSize = 14
            };

            panelBotones.Children.Add(btnGuardar);
            panelBotones.Children.Add(btnCancelar);
            Grid.SetRow(panelBotones, 7);
            mainGrid.Children.Add(panelBotones);

            ventanaDialogo.Content = mainGrid;

            // Evento Guardar
            btnGuardar.Click += (s, args) =>
            {
                string nombre = txtNombre.Text.Trim();
                string descripcion = txtDescripcion.Text.Trim();

                if (!decimal.TryParse(txtMargen.Text, out decimal margen))
                {
                    margen = 0;
                }

                // Validaciones
                if (string.IsNullOrWhiteSpace(nombre))
                {
                    MessageBox.Show("El nombre de la categoría es obligatorio", "Validación",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    txtNombre.Focus();
                    return;
                }

                if (nombre.Length < 2)
                {
                    MessageBox.Show("El nombre debe tener al menos 2 caracteres", "Validación",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    txtNombre.Focus();
                    return;
                }

                if (nombre.Length > 40)
                {
                    MessageBox.Show("El nombre no puede tener más de 40 caracteres", "Validación",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    txtNombre.Focus();
                    return;
                }

                if (margen < 0 || margen > 99.99m)
                {
                    MessageBox.Show("El margen mínimo debe estar entre 0 y 99.99%", "Validación",
                        MessageBoxButton.OK, MessageBoxImage.Warning);
                    txtMargen.Focus();
                    return;
                }

                try
                {
                    if (esEdicion)
                    {
                        // Verificar nombre único excluyendo la actual
                        if (CategoriaExiste(nombre, categoria.IdCategoria))
                        {
                            MessageBox.Show("Ya existe otra categoría con ese nombre", "Validación",
                                MessageBoxButton.OK, MessageBoxImage.Warning);
                            txtNombre.Focus();
                            return;
                        }

                        ActualizarCategoriaEnBD(categoria.IdCategoria, nombre, descripcion, margen);
                        MostrarMensaje("✅ Categoría actualizada correctamente", false);
                    }
                    else
                    {
                        // Verificar nombre único
                        if (CategoriaExiste(nombre))
                        {
                            MessageBox.Show("Ya existe una categoría con ese nombre", "Validación",
                                MessageBoxButton.OK, MessageBoxImage.Warning);
                            txtNombre.Focus();
                            return;
                        }

                        GuardarCategoriaEnBD(nombre, descripcion, margen);
                        MostrarMensaje("✅ Categoría agregada correctamente", false);
                    }

                    ventanaDialogo.Close();
                    CargarCategorias();
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            };

            btnCancelar.Click += (s, args) => ventanaDialogo.Close();

            // Navegación con Enter
            txtNombre.KeyDown += (s, args) =>
            {
                if (args.Key == Key.Enter) txtDescripcion.Focus();
            };

            txtDescripcion.KeyDown += (s, args) =>
            {
                if (args.Key == Key.Enter) txtMargen.Focus();
            };

            txtMargen.KeyDown += (s, args) =>
            {
                if (args.Key == Key.Enter) btnGuardar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            };

            ventanaDialogo.ShowDialog();
        }

        // ========================================
        // MÉTODOS AUXILIARES
        // ========================================
        private bool CategoriaExiste(string nombreCategoria)
        {
            try
            {
                var db = new DatabaseManager();
                return db.Count("categoria", "{ nombre: { $regex: @0, $options: 'i' } }",
                    $"^{Mql.Like(nombreCategoria)}$") > 0;
            }
            catch (Exception ex)
            {
                throw new Exception($"Error al verificar categoría: {ex.Message}");
            }
        }

        private bool CategoriaExiste(string nombreCategoria, int idExcluir)
        {
            try
            {
                var db = new DatabaseManager();
                return db.Count("categoria", "{ nombre: { $regex: @0, $options: 'i' }, id_categoria: { $ne: @1 } }",
                    $"^{Mql.Like(nombreCategoria)}$", idExcluir) > 0;
            }
            catch (Exception ex)
            {
                throw new Exception($"Error al verificar categoría: {ex.Message}");
            }
        }

        private void GuardarCategoriaEnBD(string nombre, string descripcion, decimal margenMinimo)
        {
            try
            {
                var db = new DatabaseManager();
                int idCategoria = db.SiguienteId("categoria");
                db.Insert("categoria", new BsonDocument
                {
                    { "_id", idCategoria },
                    { "id_categoria", idCategoria },
                    { "nombre", nombre },
                    { "descripcion", Mql.Valor(string.IsNullOrEmpty(descripcion) ? null : descripcion) },
                    { "margen_minimo", margenMinimo },
                    { "estado", "Activo" },
                    { "fecha_creacion", Mql.Ahora }
                });

                // Auditoría (antes: trigger trg_categoria_insert)
                db.Auditar("INSERT", "categoria", idCategoria, null,
                    $"Categoría creada: {nombre} | Margen: {margenMinimo:0.00}%");

            }
            catch (Exception ex)
            {
                throw new Exception($"Error al guardar: {ex.Message}");
            }
        }

        private void ActualizarCategoriaEnBD(int idCategoria, string nuevoNombre, string descripcion, decimal margenMinimo)
        {
            try
            {
                var db = new DatabaseManager();

                // Obtener valores anteriores
                var categoriaAnterior = ObtenerCategoriaPorId(idCategoria);

                db.Update("categoria", "{ _id: @0 }",
                    "{ $set: { nombre: @1, descripcion: @2, margen_minimo: @3 } }",
                    idCategoria, nuevoNombre, string.IsNullOrEmpty(descripcion) ? null : descripcion, margenMinimo);

                // Auditoría (antes: trigger trg_categoria_update)
                if (categoriaAnterior != null &&
                    (categoriaAnterior.Nombre != nuevoNombre || categoriaAnterior.MargenMinimo != margenMinimo))
                {
                    db.Auditar("UPDATE", "categoria", idCategoria,
                        $"Nombre: {categoriaAnterior.Nombre} | Margen: {categoriaAnterior.MargenMinimo:0.00} | Estado: {categoriaAnterior.Estado}",
                        $"Nombre: {nuevoNombre} | Margen: {margenMinimo:0.00} | Estado: {categoriaAnterior.Estado}");
                }
            }
            catch (Exception ex)
            {
                throw new Exception($"Error al actualizar: {ex.Message}");
            }
        }

        private Categoria ObtenerCategoriaPorId(int idCategoria)
        {
            try
            {
                var db = new DatabaseManager();
                var dataTable = db.Find("categoria", "{ _id: @0 }", null, 0, idCategoria);

                if (dataTable.Rows.Count > 0)
                {
                    var row = dataTable.Rows[0];
                    return new Categoria
                    {
                        IdCategoria = Convert.ToInt32(row["id_categoria"]),
                        Nombre = row["nombre"].ToString(),
                        Descripcion = row["descripcion"]?.ToString() ?? "",
                        MargenMinimo = row["margen_minimo"] != DBNull.Value ? Convert.ToDecimal(row["margen_minimo"]) : 0,
                        Estado = row["estado"]?.ToString() ?? "Activo",
                        FechaCreacion = FormatearFecha(row["fecha_creacion"]?.ToString() ?? "")
                    };
                }
                return null;
            }
            catch (Exception ex)
            {
                throw new Exception($"Error al obtener categoría: {ex.Message}");
            }
        }

        private void CargarCategorias()
        {
            try
            {
                var db = new DatabaseManager();
                var dataTable = db.Find("categoria", "{}", "{ nombre: 1 }");
                var categorias = new List<Categoria>();

                foreach (DataRow row in dataTable.Rows)
                {
                    categorias.Add(new Categoria
                    {
                        IdCategoria = Convert.ToInt32(row["id_categoria"]),
                        Nombre = row["nombre"].ToString(),
                        Descripcion = row["descripcion"]?.ToString() ?? "",
                        MargenMinimo = row["margen_minimo"] != DBNull.Value ? Convert.ToDecimal(row["margen_minimo"]) : 0,
                        Estado = row["estado"]?.ToString() ?? "Activo",
                        FechaCreacion = FormatearFecha(row["fecha_creacion"]?.ToString() ?? "")
                    });
                }

                DgCategorias.ItemsSource = categorias;
                TxtContadorCategorias.Text = $"{categorias.Count} categorías";
            }
            catch (Exception ex)
            {
                throw new Exception($"Error al cargar categorías: {ex.Message}");
            }
        }

        private string FormatearFecha(string fechaRaw)
        {
            if (string.IsNullOrEmpty(fechaRaw)) return "";
            try
            {
                if (DateTime.TryParse(fechaRaw, out DateTime fecha))
                    return fecha.ToString("dd/MM/yyyy HH:mm");
                return fechaRaw;
            }
            catch { return fechaRaw; }
        }

        private void BtnToggleEstadoCategoria_Click(object sender, RoutedEventArgs e)
        {
            var button = (Button)sender;
            if (button.Tag != null && int.TryParse(button.Tag.ToString(), out int idCategoria))
            {
                var categoria = ObtenerCategoriaPorId(idCategoria);
                if (categoria != null)
                {
                    string nuevoEstado = categoria.Estado == "Activo" ? "Inactivo" : "Activo";
                    string mensaje = categoria.Estado == "Activo"
                        ? $"¿Desactivar la categoría '{categoria.Nombre}'?\n\nLos productos seguirán existiendo, pero no aparecerán en nuevas selecciones."
                        : $"¿Activar la categoría '{categoria.Nombre}'?";

                    if (MessageBox.Show(mensaje, "Confirmar", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                    {
                        CambiarEstadoCategoria(idCategoria, nuevoEstado);
                        CargarCategorias();
                        MostrarMensaje($"✅ Categoría {(nuevoEstado == "Activo" ? "activada" : "desactivada")} correctamente", false);
                    }
                }
            }
        }

        private void CambiarEstadoCategoria(int idCategoria, string nuevoEstado)
        {
            try
            {
                var db = new DatabaseManager();
                var anterior = ObtenerCategoriaPorId(idCategoria);
                db.Update("categoria", "{ _id: @0 }", "{ $set: { estado: @1 } }", idCategoria, nuevoEstado);

                // Auditoría (antes: trigger trg_categoria_update)
                if (anterior != null && anterior.Estado != nuevoEstado)
                    db.Auditar("UPDATE", "categoria", idCategoria,
                        $"Nombre: {anterior.Nombre} | Margen: {anterior.MargenMinimo:0.00} | Estado: {anterior.Estado}",
                        $"Nombre: {anterior.Nombre} | Margen: {anterior.MargenMinimo:0.00} | Estado: {nuevoEstado}");
            }
            catch (Exception ex)
            {
                throw new Exception($"Error al cambiar estado: {ex.Message}");
            }
        }

        private void MostrarMensaje(string mensaje, bool esError)
        {
            TxtMensaje.Text = mensaje;
            TxtMensaje.Foreground = esError
                ? new SolidColorBrush(Color.FromRgb(231, 76, 60))
                : new SolidColorBrush(Color.FromRgb(39, 174, 96));
        }

        private void BtnVolverDashboard_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (Application.Current.MainWindow is MainWindow mainWindow)
                {
                    mainWindow.MostrarDashboard();
                }
                this.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}