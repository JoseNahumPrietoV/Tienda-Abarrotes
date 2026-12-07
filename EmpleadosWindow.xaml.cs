using MongoDB.Bson;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using BCrypt.Net;

namespace SistemaTienda
{
    public partial class EmpleadosWindow : Window
    {
        public class Empleado
        {
            public int IdEmpleado { get; set; }
            public string Nombre { get; set; }
            public string ApellidoPaterno { get; set; }
            public string ApellidoMaterno { get; set; }
            public string NombreCompleto => $"{Nombre} {ApellidoPaterno} {ApellidoMaterno}".Trim();
            public string Rfc { get; set; }
            public DateTime FechaNacimiento { get; set; }
            public string Telefono { get; set; }
            public string Email { get; set; }
            public string Calle { get; set; }
            public string Numero { get; set; }
            public string Colonia { get; set; }
            public string Ciudad { get; set; }
            public string EstadoRepublica { get; set; }
            public string CodigoPostal { get; set; }
            public DateTime FechaContratacion { get; set; }
            public string Rol { get; set; }
            public string Turno { get; set; }
            public string Usuario { get; set; }
            // NOTA: ya no se guarda la contraseña en memoria; solo se lee para saber si ya tiene hash
            public bool TieneHashBCrypt { get; set; }
            public string EstadoEmpleado { get; set; }
        }

        private List<Empleado> empleadosOriginales = new List<Empleado>();

        public EmpleadosWindow()
        {
            InitializeComponent();
            this.Loaded += (s, e) => {
                cmbFiltroRol.SelectedIndex = 0;
                cmbFiltroEstado.SelectedIndex = 0;
                CargarEmpleados();
            };
        }

        private void CargarEmpleados()
        {
            try
            {
                empleadosOriginales.Clear();
                var db = new DatabaseManager();

                var dataTable = db.Find("empleado", "{}", "{ nombre: 1, apellido_paterno: 1 }");

                foreach (DataRow row in dataTable.Rows)
                {
                    string hash = row["contraseña"].ToString();
                    bool tieneBCrypt = hash.StartsWith("$2a$") || hash.StartsWith("$2b$") || hash.StartsWith("$2y$");

                    empleadosOriginales.Add(new Empleado
                    {
                        IdEmpleado = Convert.ToInt32(row["id_empleado"]),
                        Nombre = row["nombre"].ToString(),
                        ApellidoPaterno = row["apellido_paterno"].ToString(),
                        ApellidoMaterno = row["apellido_materno"]?.ToString() ?? "",
                        Rfc = row["rfc"]?.ToString() ?? "",
                        FechaNacimiento = Convert.ToDateTime(row["fecha_nacimiento"]),
                        Telefono = row["telefono"]?.ToString() ?? "",
                        Email = row["email"]?.ToString() ?? "",
                        Calle = row["calle"]?.ToString() ?? "",
                        Numero = row["numero"]?.ToString() ?? "",
                        Colonia = row["colonia"]?.ToString() ?? "",
                        Ciudad = row["ciudad"]?.ToString() ?? "",
                        EstadoRepublica = row["estado_republica"]?.ToString() ?? "",
                        CodigoPostal = row["codigo_postal"]?.ToString() ?? "",
                        FechaContratacion = Convert.ToDateTime(row["fecha_contratacion"]),
                        Rol = row["rol"].ToString(),
                        Turno = row["turno"].ToString(),
                        Usuario = row["usuario"].ToString(),
                        TieneHashBCrypt = tieneBCrypt,
                        EstadoEmpleado = row["estado_empleado"].ToString()
                    });
                }

                if (DgEmpleados != null) AplicarFiltros();
                if (TxtContadorEmpleados != null)
                    TxtContadorEmpleados.Text = $"{empleadosOriginales.Count} empleados";
            }
            catch (Exception ex)
            {
                if (TxtMensaje != null)
                {
                    TxtMensaje.Text = $"❌ Error: {ex.Message}";
                    TxtMensaje.Foreground = Brushes.Red;
                }
            }
        }

        private void AplicarFiltros()
        {
            try
            {
                if (DgEmpleados == null) return;

                if (empleadosOriginales == null || empleadosOriginales.Count == 0)
                {
                    DgEmpleados.ItemsSource = new List<Empleado>();
                    TxtContadorEmpleados.Text = "0 de 0 empleados";
                    return;
                }

                var filtrados = empleadosOriginales.AsEnumerable();

                string busqueda = txtBuscar?.Text?.Trim() ?? "";
                if (!string.IsNullOrEmpty(busqueda))
                {
                    filtrados = filtrados.Where(e =>
                        (e.NombreCompleto?.ToLower().Contains(busqueda.ToLower()) ?? false) ||
                        (e.Rfc?.ToLower().Contains(busqueda.ToLower()) ?? false) ||
                        (e.Usuario?.ToLower().Contains(busqueda.ToLower()) ?? false));
                }

                if (cmbFiltroRol?.SelectedItem is ComboBoxItem itemRol)
                {
                    string contenido = itemRol.Content.ToString();
                    if (contenido != "Todos")
                    {
                        string rol = contenido
                            .Replace("👤 ", "").Replace("👔 ", "")
                            .Replace("📦 ", "").Replace("👑 ", "").Replace("🚚 ", "");
                        filtrados = filtrados.Where(e => e.Rol == rol);
                    }
                }

                if (cmbFiltroEstado?.SelectedItem is ComboBoxItem itemEstado)
                {
                    string contenido = itemEstado.Content.ToString();
                    if (contenido != "Todos")
                    {
                        string estado = contenido == "🟢 Activo" ? "Activo" : "Inactivo";
                        filtrados = filtrados.Where(e => e.EstadoEmpleado == estado);
                    }
                }

                var listaFiltrada = filtrados.ToList();
                DgEmpleados.ItemsSource = listaFiltrada;

                if (TxtContadorEmpleados != null)
                    TxtContadorEmpleados.Text = $"{listaFiltrada.Count} de {empleadosOriginales.Count} empleados";
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error en AplicarFiltros: {ex.Message}");
                if (TxtMensaje != null)
                    TxtMensaje.Text = $"Error al filtrar: {ex.Message}";
            }
        }

        private void TxtBuscar_TextChanged(object sender, TextChangedEventArgs e) => AplicarFiltros();
        private void CmbFiltroRol_SelectionChanged(object sender, SelectionChangedEventArgs e) => AplicarFiltros();
        private void CmbFiltroEstado_SelectionChanged(object sender, SelectionChangedEventArgs e) => AplicarFiltros();

        // ========================================
        // NUEVO EMPLEADO
        // ========================================
        private void BtnNuevoEmpleado_Click(object sender, RoutedEventArgs e) => MostrarDialogoEmpleado(null);

        // ========================================
        // EDITAR EMPLEADO
        // ========================================
        private void BtnEditarEmpleado_Click(object sender, RoutedEventArgs e)
        {
            var button = (Button)sender;
            int idEmpleado = (int)button.Tag;
            var empleado = empleadosOriginales.FirstOrDefault(emp => emp.IdEmpleado == idEmpleado);
            if (empleado != null)
                MostrarDialogoEmpleado(empleado);
        }

        // ========================================
        // ACTIVAR / DESACTIVAR EMPLEADO
        // ========================================
        private void BtnToggleEstadoEmpleado_Click(object sender, RoutedEventArgs e)
        {
            var button = (Button)sender;
            int idEmpleado = (int)button.Tag;
            var empleado = empleadosOriginales.FirstOrDefault(emp => emp.IdEmpleado == idEmpleado);

            if (empleado == null) return;

            string nuevoEstado = empleado.EstadoEmpleado == "Activo" ? "Inactivo" : "Activo";
            string mensaje = empleado.EstadoEmpleado == "Activo"
                ? $"¿Desactivar al empleado '{empleado.NombreCompleto}'?\n\nNo podrá iniciar sesión ni realizar operaciones."
                : $"¿Activar al empleado '{empleado.NombreCompleto}'?\n\nPodrá iniciar sesión nuevamente.";

            if (MessageBox.Show(mensaje, "Confirmar", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                try
                {
                    var db = new DatabaseManager();
                    string valorAnterior = $"Estado: {empleado.EstadoEmpleado}";
                    string valorNuevo = $"Estado: {nuevoEstado}";

                    db.Update("empleado", "{ _id: @0 }", "{ $set: { estado_empleado: @1 } }", idEmpleado, nuevoEstado);

                    // Auditoría (antes: trigger trg_empleado_update)
                    db.Auditar("UPDATE", "empleado", idEmpleado,
                        $"Rol: {empleado.Rol} | Estado: {empleado.EstadoEmpleado} | Turno: {empleado.Turno}",
                        $"Rol: {empleado.Rol} | Estado: {nuevoEstado} | Turno: {empleado.Turno}");

                    CargarEmpleados();
                    TxtMensaje.Text = $"✅ Empleado {(nuevoEstado == "Activo" ? "activado" : "desactivado")} correctamente";
                    TxtMensaje.Foreground = Brushes.Green;
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"Error: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            }
        }

        // ========================================
        // DIÁLOGO AGREGAR / EDITAR EMPLEADO
        // ========================================
        private void MostrarDialogoEmpleado(Empleado empleado)
        {
            bool esEdicion = empleado != null;
            string titulo = esEdicion ? "✏️ EDITAR EMPLEADO" : "➕ NUEVO EMPLEADO";

            var ventanaDialogo = new Window
            {
                Title = titulo,
                Width = 750,
                Height = 750,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                ResizeMode = ResizeMode.CanResize,
                Background = Brushes.White,
                WindowStyle = WindowStyle.ToolWindow,
                ShowInTaskbar = false,
                Owner = this
            };

            var scrollViewer = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };

            var mainPanel = new StackPanel { Margin = new Thickness(20) };

            // ---- TÍTULO ----
            mainPanel.Children.Add(new TextBlock
            {
                Text = titulo,
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(26, 35, 126)),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 15)
            });
            mainPanel.Children.Add(new Border
            {
                Height = 1,
                Background = new SolidColorBrush(Color.FromRgb(232, 232, 232)),
                Margin = new Thickness(0, 0, 0, 15)
            });

            // ---- DATOS PERSONALES ----
            AgregarSeccion(mainPanel, "📋 DATOS PERSONALES");

            mainPanel.Children.Add(new TextBlock { Text = "Nombre:*", FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 5, 0, 3) });
            var txtNombre = new TextBox { Text = empleado?.Nombre ?? "", FontSize = 13, Height = 35, Margin = new Thickness(0, 0, 0, 10) };
            mainPanel.Children.Add(txtNombre);

            mainPanel.Children.Add(new TextBlock { Text = "Apellido Paterno:*", FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 5, 0, 3) });
            var txtApellidoPaterno = new TextBox { Text = empleado?.ApellidoPaterno ?? "", FontSize = 13, Height = 35, Margin = new Thickness(0, 0, 0, 10) };
            mainPanel.Children.Add(txtApellidoPaterno);

            mainPanel.Children.Add(new TextBlock { Text = "Apellido Materno:", FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 5, 0, 3) });
            var txtApellidoMaterno = new TextBox { Text = empleado?.ApellidoMaterno ?? "", FontSize = 13, Height = 35, Margin = new Thickness(0, 0, 0, 10) };
            mainPanel.Children.Add(txtApellidoMaterno);

            var (txtRFC, dpFechaNac) = AgregarFila2(mainPanel,
                "RFC:*", empleado?.Rfc ?? "",
                "Fecha Nacimiento:*", null,
                empleado?.FechaNacimiento ?? DateTime.Now.AddYears(-25));

            var (txtTelefono, txtEmail) = AgregarFila2Texto(mainPanel,
                "Teléfono:", empleado?.Telefono ?? "",
                "Email:", empleado?.Email ?? "");

            // ---- DIRECCIÓN ----
            AgregarSeparador(mainPanel);
            AgregarSeccion(mainPanel, "📍 DIRECCIÓN");

            var (txtCalle, txtNumero) = AgregarFila2Texto(mainPanel,
                "Calle:", empleado?.Calle ?? "",
                "Número:", empleado?.Numero ?? "");
            var (txtColonia, txtCiudad) = AgregarFila2Texto(mainPanel,
                "Colonia:", empleado?.Colonia ?? "",
                "Ciudad:", empleado?.Ciudad ?? "");
            var (txtEstado, txtCP) = AgregarFila2Texto(mainPanel,
                "Estado:", empleado?.EstadoRepublica ?? "",
                "Código Postal:", empleado?.CodigoPostal ?? "");

            // ---- DATOS LABORALES ----
            AgregarSeparador(mainPanel);
            AgregarSeccion(mainPanel, "💼 DATOS LABORALES");

            // Fecha contratación + Rol
            var gridLab = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            gridLab.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            gridLab.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(15) });
            gridLab.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var panelFechaCont = new StackPanel();
            panelFechaCont.Children.Add(new TextBlock { Text = "Fecha Contratación:*", FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 3) });
            var dpFechaCont = new DatePicker { SelectedDate = empleado?.FechaContratacion ?? DateTime.Today, Height = 35 };
            panelFechaCont.Children.Add(dpFechaCont);
            Grid.SetColumn(panelFechaCont, 0);
            gridLab.Children.Add(panelFechaCont);

            var panelRol = new StackPanel();
            panelRol.Children.Add(new TextBlock { Text = "Rol:*", FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 3) });
            var cmbRol = new ComboBox { Height = 35 };
            cmbRol.Items.Add(new ComboBoxItem { Content = "👤 Cajero", Tag = "Cajero" });
            cmbRol.Items.Add(new ComboBoxItem { Content = "👔 Encargado", Tag = "Encargado" });
            cmbRol.Items.Add(new ComboBoxItem { Content = "📦 Almacenista", Tag = "Almacenista" });
            cmbRol.Items.Add(new ComboBoxItem { Content = "👑 Administrador", Tag = "Administrador" });
            cmbRol.Items.Add(new ComboBoxItem { Content = "🚚 Surtidor", Tag = "Surtidor" });
            cmbRol.SelectedIndex = 0;
            if (empleado != null)
                foreach (ComboBoxItem item in cmbRol.Items)
                    if (item.Tag.ToString() == empleado.Rol) { cmbRol.SelectedItem = item; break; }
            panelRol.Children.Add(cmbRol);
            Grid.SetColumn(panelRol, 2);
            gridLab.Children.Add(panelRol);
            mainPanel.Children.Add(gridLab);

            mainPanel.Children.Add(new TextBlock { Text = "Turno:*", FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 5, 0, 3) });
            var cmbTurno = new ComboBox { Height = 35, Margin = new Thickness(0, 0, 0, 10) };
            cmbTurno.Items.Add(new ComboBoxItem { Content = "🌅 Matutino", Tag = "Matutino" });
            cmbTurno.Items.Add(new ComboBoxItem { Content = "🌙 Vespertino", Tag = "Vespertino" });
            cmbTurno.SelectedIndex = (empleado?.Turno == "Vespertino") ? 1 : 0;
            mainPanel.Children.Add(cmbTurno);

            // ---- CREDENCIALES ----
            AgregarSeparador(mainPanel);
            AgregarSeccion(mainPanel, "🔐 CREDENCIALES DE ACCESO");

            mainPanel.Children.Add(new TextBlock { Text = "Usuario:*", FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 5, 0, 3) });
            var txtUsuario = new TextBox { Text = empleado?.Usuario ?? "", FontSize = 13, Height = 35, Margin = new Thickness(0, 0, 0, 10) };
            mainPanel.Children.Add(txtUsuario);

            // CORRECCIÓN BUG #3:
            // En el formulario NUNCA mostramos la contraseña actual.
            // Si el campo queda vacío en edición → se conserva el hash existente.
            // Si se ingresa algo → se hashea con BCrypt antes de guardarlo.
            string labelPass = esEdicion
                ? "Contraseña (dejar vacío para no cambiarla):"
                : "Contraseña:*";
            mainPanel.Children.Add(new TextBlock { Text = labelPass, FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 5, 0, 3) });

            var passwordPanel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            var txtPassword = new PasswordBox { Height = 35, Width = 350 };
            var txtPasswordVisible = new TextBox { Height = 35, Width = 350, Visibility = Visibility.Collapsed };
            passwordPanel.Children.Add(txtPassword);
            passwordPanel.Children.Add(txtPasswordVisible);

            bool isPasswordVisible = false;
            var btnTogglePassword = new Button
            {
                Content = "👁️",
                Width = 40,
                Height = 35,
                Margin = new Thickness(5, 0, 0, 0),
                Cursor = Cursors.Hand,
                ToolTip = "Mostrar/Ocultar contraseña"
            };
            btnTogglePassword.Click += (s, args) =>
            {
                isPasswordVisible = !isPasswordVisible;
                if (isPasswordVisible)
                {
                    txtPasswordVisible.Text = txtPassword.Password;
                    txtPassword.Visibility = Visibility.Collapsed;
                    txtPasswordVisible.Visibility = Visibility.Visible;
                    btnTogglePassword.Content = "🙈";
                }
                else
                {
                    txtPassword.Password = txtPasswordVisible.Text;
                    txtPasswordVisible.Visibility = Visibility.Collapsed;
                    txtPassword.Visibility = Visibility.Visible;
                    btnTogglePassword.Content = "👁️";
                }
            };
            passwordPanel.Children.Add(btnTogglePassword);
            mainPanel.Children.Add(passwordPanel);

            // Estado (solo en edición)
            ComboBox cmbEstado = null;
            if (esEdicion)
            {
                mainPanel.Children.Add(new TextBlock { Text = "Estado:", FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 5, 0, 3) });
                cmbEstado = new ComboBox { Height = 35, Margin = new Thickness(0, 0, 0, 10) };
                cmbEstado.Items.Add(new ComboBoxItem { Content = "🟢 Activo", Tag = "Activo" });
                cmbEstado.Items.Add(new ComboBoxItem { Content = "🔴 Inactivo", Tag = "Inactivo" });
                cmbEstado.SelectedIndex = empleado.EstadoEmpleado == "Activo" ? 0 : 1;
                mainPanel.Children.Add(cmbEstado);
            }

            // ---- BOTONES ----
            var panelBotones = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 20, 0, 10)
            };

            var btnGuardar = new Button
            {
                Content = "💾 GUARDAR",
                Background = new SolidColorBrush(Color.FromRgb(39, 174, 96)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(30, 12, 30, 12),
                Margin = new Thickness(0, 0, 20, 0),
                Cursor = Cursors.Hand,
                Width = 150,
                Height = 45,
                FontSize = 13
            };
            var btnCancelar = new Button
            {
                Content = "❌ CANCELAR",
                Background = new SolidColorBrush(Color.FromRgb(231, 76, 60)),
                Foreground = Brushes.White,
                FontWeight = FontWeights.Bold,
                Padding = new Thickness(30, 12, 30, 12),
                Cursor = Cursors.Hand,
                Width = 150,
                Height = 45,
                FontSize = 13
            };

            panelBotones.Children.Add(btnGuardar);
            panelBotones.Children.Add(btnCancelar);
            mainPanel.Children.Add(panelBotones);

            scrollViewer.Content = mainPanel;
            ventanaDialogo.Content = scrollViewer;

            // ---- EVENTO GUARDAR ----
            btnGuardar.Click += (s, args) =>
            {
                if (!ValidarFormulario(txtNombre, txtApellidoPaterno, txtRFC,
                    dpFechaNac, dpFechaCont, cmbRol, cmbTurno, txtUsuario, txtPassword, esEdicion))
                    return;

                try
                {
                    var db = new DatabaseManager();
                    string rol = ((ComboBoxItem)cmbRol.SelectedItem).Tag.ToString();
                    string turno = ((ComboBoxItem)cmbTurno.SelectedItem).Tag.ToString();

                    // CORRECCIÓN BUG #3: hashear la contraseña con BCrypt antes de persistir
                    string passwordNuevo = isPasswordVisible ? txtPasswordVisible.Text : txtPassword.Password;
                    bool cambioPassword = !string.IsNullOrWhiteSpace(passwordNuevo);
                    string hashNuevo = cambioPassword
                        ? BCrypt.Net.BCrypt.HashPassword(passwordNuevo, workFactor: 12)
                        : null;

                    if (esEdicion)
                    {
                        string nuevoEstado = empleado.EstadoEmpleado;
                        if (cmbEstado?.SelectedItem is ComboBoxItem itemEstado)
                            nuevoEstado = itemEstado.Tag.ToString();

                        string valorAnterior = $"Nombre: {empleado.Nombre} {empleado.ApellidoPaterno}, " +
                                               $"Rol: {empleado.Rol}, Turno: {empleado.Turno}, " +
                                               $"Usuario: {empleado.Usuario}, Estado: {empleado.EstadoEmpleado}";
                        string valorNuevo = $"Nombre: {txtNombre.Text.Trim()} {txtApellidoPaterno.Text.Trim()}, " +
                                               $"Rol: {rol}, Turno: {turno}, " +
                                               $"Usuario: {txtUsuario.Text.Trim()}, Estado: {nuevoEstado}";

                        var cambios = new BsonDocument
                        {
                            { "nombre",             txtNombre.Text.Trim() },
                            { "apellido_paterno",   txtApellidoPaterno.Text.Trim() },
                            { "apellido_materno",   Mql.Valor(NullOrValue(txtApellidoMaterno.Text)) },
                            { "rfc",                txtRFC.Text.Trim().ToUpper() },
                            { "fecha_nacimiento",   Mql.AFecha(dpFechaNac.SelectedDate.Value.Date) },
                            { "telefono",           Mql.Valor(NullOrValue(txtTelefono.Text)) },
                            { "email",              Mql.Valor(NullOrValue(txtEmail.Text)) },
                            { "calle",              Mql.Valor(NullOrValue(txtCalle.Text)) },
                            { "numero",             Mql.Valor(NullOrValue(txtNumero.Text)) },
                            { "colonia",            Mql.Valor(NullOrValue(txtColonia.Text)) },
                            { "ciudad",             Mql.Valor(NullOrValue(txtCiudad.Text)) },
                            { "estado_republica",   Mql.Valor(NullOrValue(txtEstado.Text)) },
                            { "codigo_postal",      Mql.Valor(NullOrValue(txtCP.Text)) },
                            { "fecha_contratacion", Mql.AFecha(dpFechaCont.SelectedDate.Value.Date) },
                            { "rol",                rol },
                            { "turno",              turno },
                            { "usuario",            txtUsuario.Text.Trim() },
                            { "estado_empleado",    nuevoEstado }
                        };
                        // Solo actualizamos contraseña si se proporcionó una nueva
                        if (cambioPassword) cambios["contraseña"] = hashNuevo;

                        db.Col("empleado").UpdateOne(new BsonDocument("_id", empleado.IdEmpleado),
                            new BsonDocument("$set", cambios));

                        // Auditoría (antes: trigger trg_empleado_update)
                        if (empleado.Rol != rol || empleado.EstadoEmpleado != nuevoEstado ||
                            empleado.Turno != turno || empleado.Usuario != txtUsuario.Text.Trim())
                            db.Auditar("UPDATE", "empleado", empleado.IdEmpleado,
                                $"Rol: {empleado.Rol} | Estado: {empleado.EstadoEmpleado} | Turno: {empleado.Turno}",
                                $"Rol: {rol} | Estado: {nuevoEstado} | Turno: {turno}");
                        else if (cambioPassword)
                            db.Auditar("UPDATE", "empleado", empleado.IdEmpleado,
                                "Contraseña anterior", "Contraseña actualizada");
                    }
                    else
                    {
                        // Nuevo empleado: contraseña obligatoria → siempre hasheada
                        int idNuevo = db.SiguienteId("empleado");
                        db.Insert("empleado", new BsonDocument
                        {
                            { "_id",                idNuevo },
                            { "id_empleado",        idNuevo },
                            { "nombre",             txtNombre.Text.Trim() },
                            { "apellido_paterno",   txtApellidoPaterno.Text.Trim() },
                            { "apellido_materno",   Mql.Valor(NullOrValue(txtApellidoMaterno.Text)) },
                            { "rfc",                txtRFC.Text.Trim().ToUpper() },
                            { "fecha_nacimiento",   Mql.AFecha(dpFechaNac.SelectedDate.Value.Date) },
                            { "telefono",           Mql.Valor(NullOrValue(txtTelefono.Text)) },
                            { "email",              Mql.Valor(NullOrValue(txtEmail.Text)) },
                            { "calle",              Mql.Valor(NullOrValue(txtCalle.Text)) },
                            { "numero",             Mql.Valor(NullOrValue(txtNumero.Text)) },
                            { "colonia",            Mql.Valor(NullOrValue(txtColonia.Text)) },
                            { "ciudad",             Mql.Valor(NullOrValue(txtCiudad.Text)) },
                            { "estado_republica",   Mql.Valor(NullOrValue(txtEstado.Text)) },
                            { "codigo_postal",      Mql.Valor(NullOrValue(txtCP.Text)) },
                            { "fecha_contratacion", Mql.AFecha(dpFechaCont.SelectedDate.Value.Date) },
                            { "rol",                rol },
                            { "turno",              turno },
                            { "usuario",            txtUsuario.Text.Trim() },
                            { "contraseña",         hashNuevo },
                            { "estado_empleado",    "Activo" }
                        });

                        // Auditoría (antes: trigger trg_empleado_insert)
                        db.Auditar("INSERT", "empleado", idNuevo, null,
                            $"Empleado creado: {txtNombre.Text.Trim()} {txtApellidoPaterno.Text.Trim()} | Rol: {rol} | Usuario: {txtUsuario.Text.Trim()}");

                        string valorNuevo = $"Nombre: {txtNombre.Text.Trim()} {txtApellidoPaterno.Text.Trim()}, " +
                                            $"Rol: {rol}, Turno: {turno}, Usuario: {txtUsuario.Text.Trim()}";
                    }

                    ventanaDialogo.Close();
                    CargarEmpleados();
                    TxtMensaje.Text = esEdicion
                        ? "✅ Empleado actualizado correctamente"
                        : "✅ Empleado agregado correctamente";
                    TxtMensaje.Foreground = Brushes.Green;
                }
                catch (MongoDB.Driver.MongoWriteException ex)
                {
                    if (ex.WriteError?.Category == MongoDB.Driver.ServerErrorCategory.DuplicateKey)
                        MessageBox.Show("❌ Ya existe un empleado con ese RFC o nombre de usuario",
                            "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                    else
                        MessageBox.Show($"❌ Error: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
                catch (Exception ex)
                {
                    MessageBox.Show($"❌ Error: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                }
            };

            btnCancelar.Click += (s, args) => ventanaDialogo.Close();
            ventanaDialogo.ShowDialog();
        }

        // ========================================
        // HELPERS DE UI
        // ========================================

        private void AgregarSeccion(StackPanel panel, string titulo)
        {
            panel.Children.Add(new TextBlock
            {
                Text = titulo,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                Foreground = new SolidColorBrush(Color.FromRgb(26, 35, 126)),
                Margin = new Thickness(0, 0, 0, 10)
            });
        }

        private void AgregarSeparador(StackPanel panel)
        {
            panel.Children.Add(new Border
            {
                Height = 1,
                Background = new SolidColorBrush(Color.FromRgb(232, 232, 232)),
                Margin = new Thickness(0, 10, 0, 15)
            });
        }

        // Devuelve una fila de 2 columnas con DatePicker en la segunda columna
        private (TextBox txtA, DatePicker dp) AgregarFila2(
            StackPanel panel,
            string labelA, string valorA,
            string labelB, object _ignored,
            DateTime fechaB)
        {
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(15) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var pA = new StackPanel();
            pA.Children.Add(new TextBlock { Text = labelA, FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 3) });
            var txtA = new TextBox { Text = valorA, FontSize = 13, Height = 35 };
            pA.Children.Add(txtA);
            Grid.SetColumn(pA, 0);
            grid.Children.Add(pA);

            var pB = new StackPanel();
            pB.Children.Add(new TextBlock { Text = labelB, FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 3) });
            var dp = new DatePicker { SelectedDate = fechaB, Height = 35 };
            pB.Children.Add(dp);
            Grid.SetColumn(pB, 2);
            grid.Children.Add(pB);

            panel.Children.Add(grid);
            return (txtA, dp);
        }

        private (TextBox txtA, TextBox txtB) AgregarFila2Texto(
            StackPanel panel,
            string labelA, string valorA,
            string labelB, string valorB)
        {
            var grid = new Grid { Margin = new Thickness(0, 0, 0, 10) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(15) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var pA = new StackPanel();
            pA.Children.Add(new TextBlock { Text = labelA, FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 3) });
            var txtA = new TextBox { Text = valorA, FontSize = 13, Height = 35 };
            pA.Children.Add(txtA);
            Grid.SetColumn(pA, 0);
            grid.Children.Add(pA);

            var pB = new StackPanel();
            pB.Children.Add(new TextBlock { Text = labelB, FontSize = 12, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 3) });
            var txtB = new TextBox { Text = valorB, FontSize = 13, Height = 35 };
            pB.Children.Add(txtB);
            Grid.SetColumn(pB, 2);
            grid.Children.Add(pB);

            panel.Children.Add(grid);
            return (txtA, txtB);
        }

        private static object NullOrValue(string s) =>
            string.IsNullOrWhiteSpace(s) ? (object)DBNull.Value : s.Trim();

        private bool ValidarFormulario(
            TextBox txtNombre, TextBox txtApellidoPaterno, TextBox txtRFC,
            DatePicker dpFechaNac, DatePicker dpFechaCont,
            ComboBox cmbRol, ComboBox cmbTurno,
            TextBox txtUsuario, PasswordBox txtPassword, bool esEdicion)
        {
            if (string.IsNullOrWhiteSpace(txtNombre.Text))
            { MessageBox.Show("El nombre es obligatorio", "Validación", MessageBoxButton.OK, MessageBoxImage.Warning); txtNombre.Focus(); return false; }

            if (string.IsNullOrWhiteSpace(txtApellidoPaterno.Text))
            { MessageBox.Show("El apellido paterno es obligatorio", "Validación", MessageBoxButton.OK, MessageBoxImage.Warning); txtApellidoPaterno.Focus(); return false; }

            if (string.IsNullOrWhiteSpace(txtRFC.Text))
            { MessageBox.Show("El RFC es obligatorio", "Validación", MessageBoxButton.OK, MessageBoxImage.Warning); txtRFC.Focus(); return false; }

            if (dpFechaNac.SelectedDate == null)
            { MessageBox.Show("La fecha de nacimiento es obligatoria", "Validación", MessageBoxButton.OK, MessageBoxImage.Warning); return false; }

            if (dpFechaCont.SelectedDate == null)
            { MessageBox.Show("La fecha de contratación es obligatoria", "Validación", MessageBoxButton.OK, MessageBoxImage.Warning); return false; }

            if (cmbRol.SelectedItem == null)
            { MessageBox.Show("Selecciona un rol", "Validación", MessageBoxButton.OK, MessageBoxImage.Warning); return false; }

            if (cmbTurno.SelectedItem == null)
            { MessageBox.Show("Selecciona un turno", "Validación", MessageBoxButton.OK, MessageBoxImage.Warning); return false; }

            if (string.IsNullOrWhiteSpace(txtUsuario.Text))
            { MessageBox.Show("El usuario es obligatorio", "Validación", MessageBoxButton.OK, MessageBoxImage.Warning); txtUsuario.Focus(); return false; }

            if (!esEdicion && string.IsNullOrWhiteSpace(txtPassword.Password))
            { MessageBox.Show("La contraseña es obligatoria", "Validación", MessageBoxButton.OK, MessageBoxImage.Warning); txtPassword.Focus(); return false; }

            return true;
        }

        private void BtnVolverMenu_Click(object sender, RoutedEventArgs e)
        {
            if (Owner is MainWindow mainWindow)
                mainWindow.Show();
            this.Close();
        }
    }
}