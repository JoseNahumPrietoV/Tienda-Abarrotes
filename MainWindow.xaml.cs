using MySqlConnector;
using System;
using System.Collections.Generic;
using System.Data;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace SistemaTienda
{
    public partial class MainWindow : Window
    {
        private DatabaseManager db;
        private DispatcherTimer _timerReloj;
        private DispatcherTimer _timerDashboard;
        private DispatcherTimer _timerConexion;
        private bool _sidebarColapsado = false;

        public MainWindow()
        {
            InitializeComponent();
            db = new DatabaseManager();

            // Suscribirse a eventos de cambio de estado de conexión
            // ✅ BIEN - usar la instancia db
            db.OnConnectionStateChanged += ActualizarIndicadorConexion;
            ActualizarIndicadorConexion(db.CurrentState);

            _timerReloj = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _timerReloj.Tick += (s, e) =>
            {
                var ahora = DateTime.Now;
                string fecha = ahora.ToString("dddd, dd 'de' MMMM yyyy",
                    new System.Globalization.CultureInfo("es-MX"));
                if (fecha.Length > 0) fecha = char.ToUpper(fecha[0]) + fecha.Substring(1);
                TxtFechaHora.Text = $"{fecha}  ·  {ahora:HH:mm:ss}";
            };
            _timerReloj.Start();

            _timerDashboard = new DispatcherTimer { Interval = TimeSpan.FromMinutes(5) };
            _timerDashboard.Tick += (s, e) =>
            {
                CargarEstadisticasDashboard();
                CargarAlertas();
            };
            _timerDashboard.Start();
            _timerConexion = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
            _timerConexion.Tick += (s, e) =>
            {
                Task.Run(() => db.TestConnection());
            };
            _timerConexion.Start();

            ConfigurarInterfazUsuario();
            ConfigurarPermisosPorRol();
            CargarEstadisticasDashboard();
            CargarAccesosRapidos();
            CargarAlertas();
        }

        // ========================================
        // INDICADOR DE ESTADO DE CONEXIÓN
        // ========================================
        private void ActualizarIndicadorConexion(DbConnectionState estado)
        {
            Dispatcher.Invoke(() =>
            {
                // Verificar que los controles existen
                if (ConnectionIndicator == null)
                {
                    System.Diagnostics.Debug.WriteLine("ConnectionIndicator es null");
                    return;
                }
                if (ConnectionDot == null)
                {
                    System.Diagnostics.Debug.WriteLine("ConnectionDot es null");
                    return;
                }
                if (TxtConnectionStatus == null)
                {
                    System.Diagnostics.Debug.WriteLine("TxtConnectionStatus es null");
                    return;
                }

                switch (estado)
                {
                    case DbConnectionState.Master:
                        ConnectionIndicator.Background = new SolidColorBrush(
                            (Color)ColorConverter.ConvertFromString("#ECFDF5"));
                        ConnectionDot.Fill = new SolidColorBrush(
                            (Color)ColorConverter.ConvertFromString("#10B981"));
                        TxtConnectionStatus.Text = "Maestro";
                        TxtConnectionStatus.Foreground = new SolidColorBrush(
                            (Color)ColorConverter.ConvertFromString("#10B981"));
                        break;

                    case DbConnectionState.Failover:
                        ConnectionIndicator.Background = new SolidColorBrush(
                            (Color)ColorConverter.ConvertFromString("#FEF3C7"));
                        ConnectionDot.Fill = new SolidColorBrush(
                            (Color)ColorConverter.ConvertFromString("#D97706"));
                        TxtConnectionStatus.Text = "Respaldo (solo lectura)";
                        TxtConnectionStatus.Foreground = new SolidColorBrush(
                            (Color)ColorConverter.ConvertFromString("#D97706"));
                        break;

                    case DbConnectionState.Disconnected:
                        ConnectionIndicator.Background = new SolidColorBrush(
                            (Color)ColorConverter.ConvertFromString("#FEE2E2"));
                        ConnectionDot.Fill = new SolidColorBrush(
                            (Color)ColorConverter.ConvertFromString("#DC2626"));
                        TxtConnectionStatus.Text = "Sin conexión";
                        TxtConnectionStatus.Foreground = new SolidColorBrush(
                            (Color)ColorConverter.ConvertFromString("#DC2626"));
                        break;
                }
            });
        }

        private void ConfigurarInterfazUsuario()
        {
            TxtBienvenida.Text = SesionActual.NombreCompleto;
            TxtUsuarioActual.Text = $"{SesionActual.Rol} · {SesionActual.Turno}";

            string iniciales = "";
            if (!string.IsNullOrEmpty(SesionActual.Nombre))
                iniciales += SesionActual.Nombre[0];
            if (!string.IsNullOrEmpty(SesionActual.ApellidoPaterno))
                iniciales += SesionActual.ApellidoPaterno[0];
            TxtAvatar.Text = iniciales.ToUpper();

            int hora = DateTime.Now.Hour;
            string saludo = hora < 12 ? "Buenos días" :
                            hora < 19 ? "Buenas tardes" : "Buenas noches";
            TxtSaludo.Text = $"{saludo}, {SesionActual.Nombre}";
        }

        private void ConfigurarPermisosPorRol()
        {
            BtnVentas.Visibility = Visibility.Collapsed;
            BtnCorteCaja.Visibility = Visibility.Collapsed;
            BtnInventario.Visibility = Visibility.Collapsed;
            BtnCompras.Visibility = Visibility.Collapsed;
            BtnDevoluciones.Visibility = Visibility.Collapsed;
            BtnReportes.Visibility = Visibility.Collapsed;
            BtnProveedores.Visibility = Visibility.Collapsed;
            BtnEmpleados.Visibility = Visibility.Collapsed;
            BtnCuentas.Visibility = Visibility.Collapsed;
            BtnConfiguracion.Visibility = Visibility.Collapsed;
            BtnCategorias.Visibility = Visibility.Collapsed;
            BtnMerma.Visibility = Visibility.Collapsed;
            BtnAuditoria.Visibility = Visibility.Collapsed;

            switch (SesionActual.Rol)
            {
                case "Cajero":
                    BtnVentas.Visibility = Visibility.Visible;
                    BtnCorteCaja.Visibility = Visibility.Visible;
                    break;

                case "Encargado":
                    BtnVentas.Visibility = Visibility.Visible;
                    BtnCorteCaja.Visibility = Visibility.Visible;
                    BtnDevoluciones.Visibility = Visibility.Visible;
                    BtnReportes.Visibility = Visibility.Visible;
                    BtnMerma.Visibility = Visibility.Visible;
                    break;

                case "Almacenista":
                    BtnInventario.Visibility = Visibility.Visible;
                    BtnCompras.Visibility = Visibility.Visible;
                    BtnProveedores.Visibility = Visibility.Visible;
                    BtnCategorias.Visibility = Visibility.Visible;
                    BtnMerma.Visibility = Visibility.Visible;
                    BtnCuentas.Visibility = Visibility.Visible;
                    BtnReportes.Visibility = Visibility.Visible;
                    break;

                case "Administrador":
                    BtnVentas.Visibility = Visibility.Visible;
                    BtnCorteCaja.Visibility = Visibility.Visible;
                    BtnInventario.Visibility = Visibility.Visible;
                    BtnCompras.Visibility = Visibility.Visible;
                    BtnDevoluciones.Visibility = Visibility.Visible;
                    BtnReportes.Visibility = Visibility.Visible;
                    BtnProveedores.Visibility = Visibility.Visible;
                    BtnEmpleados.Visibility = Visibility.Visible;
                    BtnCuentas.Visibility = Visibility.Visible;
                    BtnConfiguracion.Visibility = Visibility.Visible;
                    BtnCategorias.Visibility = Visibility.Visible;
                    BtnMerma.Visibility = Visibility.Visible;
                    BtnAuditoria.Visibility = Visibility.Visible;
                    break;
            }
        }

        private void BtnToggleSidebar_Click(object sender, RoutedEventArgs e)
        {
            _sidebarColapsado = !_sidebarColapsado;

            // Cambiar el ancho directamente sin animación
            SidebarCol.Width = new GridLength(_sidebarColapsado ? 68 : 220);

            Visibility v = _sidebarColapsado ? Visibility.Collapsed : Visibility.Visible;

            SidebarLogoText.Visibility = v;
            UserPanel.Visibility = v;
            LblSeccionOperaciones.Visibility = v;
            LblSeccionInventario.Visibility = v;
            LblSeccionAdmin.Visibility = v;

            LblVentas.Visibility = v;
            LblCorteCaja.Visibility = v;
            LblDevoluciones.Visibility = v;
            LblInventario.Visibility = v;
            LblCompras.Visibility = v;
            LblMerma.Visibility = v;
            LblCategorias.Visibility = v;
            LblProveedores.Visibility = v;
            LblReportes.Visibility = v;
            LblCuentas.Visibility = v;
            LblEmpleados.Visibility = v;
            LblAuditoria.Visibility = v;
            LblConfiguracion.Visibility = v;

            BtnToggleSidebar.ToolTip = _sidebarColapsado ? "Expandir menú" : "Colapsar menú";
        }

        private void TxtBusquedaGlobal_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;

            string texto = TxtBusquedaGlobal.Text?.Trim() ?? "";
            if (string.IsNullOrEmpty(texto)) return;

            try
            {
                var dt = db.ExecuteQuery(
                    @"SELECT codigo_barras, nombre, precio_venta, stock_actual
                  FROM producto
                  WHERE (codigo_barras = @t OR nombre LIKE @like)
                    AND estatus = 'Activo'
                  LIMIT 1",
                    new MySqlParameter("@t", texto),
                    new MySqlParameter("@like", $"%{texto}%"));

                if (dt.Rows.Count == 0)
                {
                    MessageBox.Show($"No se encontró ningún producto que coincida con \"{texto}\"",
                        "Búsqueda", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }

                var r = dt.Rows[0];
                MessageBox.Show(
                    $"Producto: {r["nombre"]}\n" +
                    $"Código: {r["codigo_barras"]}\n" +
                    $"Precio: {Convert.ToDecimal(r["precio_venta"]):C2}\n" +
                    $"Stock:  {r["stock_actual"]} unidades",
                    "Resultado de búsqueda",
                    MessageBoxButton.OK, MessageBoxImage.Information);

                TxtBusquedaGlobal.Text = "";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error en búsqueda: {ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CargarDashboardCajero()
        {
            PanelCards?.Children.Clear();

            MySqlParameter[] pars = {
                new MySqlParameter("@empleado_id", SesionActual.IdEmpleado),
                new MySqlParameter("@turno",       SesionActual.Turno)
            };

            var dtPropias = db.ExecuteQuery(@"
                SELECT
                    COUNT(*) AS total_ventas,
                    COALESCE(SUM(total), 0) AS total_monto,
                    COALESCE(SUM(CASE WHEN metodo_pago='Efectivo'    THEN total ELSE 0 END), 0) AS efectivo,
                    COALESCE(SUM(CASE WHEN metodo_pago LIKE 'Tarjeta%' THEN total ELSE 0 END), 0) AS tarjetas,
                    COALESCE(SUM(CASE WHEN metodo_pago='Transferencia' THEN total ELSE 0 END), 0) AS transferencia
                FROM venta
                WHERE empleado_id=@empleado_id AND turno=@turno
                AND DATE(fecha_hora)=CURDATE() AND estado='Completada'", pars);

            var dtProductos = db.ExecuteQuery(@"
                SELECT COALESCE(SUM(dv.cantidad),0) AS total_productos
                FROM detalle_venta dv
                INNER JOIN venta v ON dv.folio_venta=v.folio_venta
                WHERE v.empleado_id=@empleado_id AND v.turno=@turno
                AND DATE(v.fecha_hora)=CURDATE() AND v.estado='Completada'", pars);

            int totalVentas = 0;
            decimal totalMonto = 0, efectivo = 0, tarjetas = 0, transferencia = 0;
            int totalProductos = 0;

            if (dtPropias.Rows.Count > 0)
            {
                totalVentas = Convert.ToInt32(dtPropias.Rows[0]["total_ventas"]);
                totalMonto = Convert.ToDecimal(dtPropias.Rows[0]["total_monto"]);
                efectivo = Convert.ToDecimal(dtPropias.Rows[0]["efectivo"]);
                tarjetas = Convert.ToDecimal(dtPropias.Rows[0]["tarjetas"]);
                transferencia = Convert.ToDecimal(dtPropias.Rows[0]["transferencia"]);
            }
            if (dtProductos.Rows.Count > 0)
                totalProductos = Convert.ToInt32(dtProductos.Rows[0]["total_productos"]);

            decimal ticketPromedio = totalVentas > 0 ? totalMonto / totalVentas : 0;

            PanelCards.Children.Add(CrearCard("📊", "MIS VENTAS", $"{totalVentas}", "en tu turno", "#1A237E"));
            PanelCards.Children.Add(CrearCard("💰", "MI FACTURACIÓN", $"{totalMonto:C2}", $"{totalVentas} ventas", "#2C3E50", horizontal: true));
            PanelCards.Children.Add(CrearCard("💵", "EFECTIVO", $"{efectivo:C2}", "", "#27AE60"));
            PanelCards.Children.Add(CrearCard("💳", "TARJETAS", $"{tarjetas:C2}", "", "#3498DB"));
            PanelCards.Children.Add(CrearCard("🏦", "TRANSFERENCIA", $"{transferencia:C2}", "", "#9B59B6"));
            PanelCards.Children.Add(CrearCard("📦", "PRODUCTOS", $"{totalProductos}", "unidades vendidas", "#E67E22"));
            PanelCards.Children.Add(CrearCard("📈", "TICKET PROMEDIO", $"{ticketPromedio:C2}", "por venta", "#F39C12"));
        }

        private void CargarDashboardAlmacenista()
        {
            PanelCards?.Children.Clear();

            var dt = db.ExecuteQuery(@"
                SELECT
                    (SELECT COUNT(*) FROM producto WHERE stock_actual<=stock_minimo AND estatus='Activo') AS stock_bajo,
                    (SELECT COUNT(*) FROM lote WHERE DATEDIFF(fecha_caducidad,CURDATE()) BETWEEN 1 AND 15) AS proximos_caducar,
                    (SELECT COUNT(*) FROM orden_compra WHERE estado='Pendiente') AS ordenes_pendientes");

            if (dt.Rows.Count > 0)
            {
                var r = dt.Rows[0];
                PanelCards.Children.Add(CrearCard("📦", "STOCK BAJO", $"{r["stock_bajo"]}", "Productos requieren reorden", "#E67E22"));
                PanelCards.Children.Add(CrearCard("⚠️", "POR CADUCAR", $"{r["proximos_caducar"]}", "Lotes próximos 15 días", "#E74C3C"));
                PanelCards.Children.Add(CrearCard("📋", "ÓRDENES PENDIENTES", $"{r["ordenes_pendientes"]}", "Por recibir", "#3498DB"));
            }
        }

        private void CargarDashboardEncargado()
        {
            PanelCards?.Children.Clear();

            var dtVentas = db.ExecuteQuery(@"
                SELECT
                    COUNT(*) AS total_ventas,
                    COALESCE(SUM(total),0) AS total_monto,
                    COALESCE(SUM(CASE WHEN metodo_pago='Efectivo'      THEN total ELSE 0 END),0) AS efectivo,
                    COALESCE(SUM(CASE WHEN metodo_pago LIKE 'Tarjeta%' THEN total ELSE 0 END),0) AS tarjetas,
                    COALESCE(SUM(CASE WHEN metodo_pago='Transferencia' THEN total ELSE 0 END),0) AS transferencia
                FROM venta
                WHERE DATE(fecha_hora)=CURDATE() AND estado='Completada'");

            int totalVentas = 0;
            decimal totalMonto = 0, efectivo = 0, tarjetas = 0, transferencia = 0;
            if (dtVentas.Rows.Count > 0)
            {
                totalVentas = Convert.ToInt32(dtVentas.Rows[0]["total_ventas"]);
                totalMonto = Convert.ToDecimal(dtVentas.Rows[0]["total_monto"]);
                efectivo = Convert.ToDecimal(dtVentas.Rows[0]["efectivo"]);
                tarjetas = Convert.ToDecimal(dtVentas.Rows[0]["tarjetas"]);
                transferencia = Convert.ToDecimal(dtVentas.Rows[0]["transferencia"]);
            }

            var dtProductos = db.ExecuteQuery(@"
                SELECT COALESCE(SUM(dv.cantidad),0) AS total_productos
                FROM detalle_venta dv
                INNER JOIN venta v ON dv.folio_venta = v.folio_venta
                WHERE DATE(v.fecha_hora)=CURDATE() AND v.estado='Completada'");
            int totalProductos = dtProductos.Rows.Count > 0 ? Convert.ToInt32(dtProductos.Rows[0]["total_productos"]) : 0;

            decimal ticketPromedio = totalVentas > 0 ? totalMonto / totalVentas : 0;

            int stockBajo = Convert.ToInt32(db.ExecuteScalar(
                "SELECT COUNT(*) FROM producto WHERE stock_actual <= stock_minimo AND estatus='Activo'"));

            var dtDev = db.ExecuteQuery(@"
                SELECT COALESCE(SUM(monto_devuelto),0) AS total_devuelto, COUNT(*) AS num_dev
                FROM devolucion WHERE DATE(fecha_hora)=CURDATE()");
            decimal totalDevuelto = dtDev.Rows.Count > 0 ? Convert.ToDecimal(dtDev.Rows[0]["total_devuelto"]) : 0;
            int numDevoluciones = dtDev.Rows.Count > 0 ? Convert.ToInt32(dtDev.Rows[0]["num_dev"]) : 0;

            var dtTop = db.ExecuteQuery(@"
                SELECT p.nombre, SUM(dv.cantidad) AS cant
                FROM detalle_venta dv
                INNER JOIN venta v ON dv.folio_venta = v.folio_venta
                INNER JOIN producto p ON dv.producto_id = p.codigo_barras
                WHERE DATE(v.fecha_hora) = CURDATE() AND v.estado = 'Completada'
                GROUP BY p.nombre ORDER BY cant DESC LIMIT 3");

            string topTexto = dtTop.Rows.Count > 0
                ? string.Join(", ", dtTop.AsEnumerable().Select(row => $"{row["nombre"]} ({row["cant"]} und)"))
                : "Sin ventas hoy";

            var dtTurnos = db.ExecuteQuery(@"
                SELECT turno, COUNT(*) AS ventas, COALESCE(SUM(total),0) AS monto
                FROM venta WHERE DATE(fecha_hora)=CURDATE() AND estado='Completada'
                GROUP BY turno");
            string matutino = "0 ventas / $0", vespertino = "0 ventas / $0";
            foreach (DataRow r in dtTurnos.Rows)
            {
                string linea = $"{r["ventas"]} ventas / {Convert.ToDecimal(r["monto"]):C2}";
                if (r["turno"].ToString() == "Matutino") matutino = linea;
                else vespertino = linea;
            }

            PanelCards.Children.Add(CrearCard("💰", "VENTAS DEL DÍA", $"{totalMonto:C2}", $"{totalVentas} ventas realizadas", "#2C3E50"));
            PanelCards.Children.Add(CrearCard("💵", "EFECTIVO", $"{efectivo:C2}", "", "#27AE60"));
            PanelCards.Children.Add(CrearCard("💳", "TARJETAS", $"{tarjetas:C2}", "", "#3498DB"));
            PanelCards.Children.Add(CrearCard("🏦", "TRANSFERENCIA", $"{transferencia:C2}", "", "#9B59B6"));
            PanelCards.Children.Add(CrearCard("📦", "PRODUCTOS VENDIDOS", $"{totalProductos}", "unidades", "#E67E22"));
            PanelCards.Children.Add(CrearCard("📈", "TICKET PROMEDIO", $"{ticketPromedio:C2}", "por venta", "#F39C12"));
            PanelCards.Children.Add(CrearCard("⚠️", "STOCK BAJO", $"{stockBajo}", "productos críticos", "#E74C3C"));
            PanelCards.Children.Add(CrearCard("↩️", "DEVOLUCIONES", $"{totalDevuelto:C2}", $"{numDevoluciones} devoluciones", "#E67E22"));
            PanelCards.Children.Add(CrearCard("🏆", "TOP PRODUCTOS", topTexto, "más vendidos hoy", "#9B59B6"));
            PanelCards.Children.Add(CrearCard("🕐", "VENTAS POR TURNO",
                $"Mat: {matutino} | Vesp: {vespertino}", "desglose por turno", "#3498DB"));
        }

        private void CargarDashboardAdministrador()
        {
            PanelCards?.Children.Clear();

            var dt = db.ExecuteQuery(@"
                SELECT
                    (SELECT COUNT(*) FROM venta WHERE DATE(fecha_hora)=CURDATE() AND estado='Completada') AS ventas_hoy,
                    (SELECT COALESCE(SUM(total),0) FROM venta WHERE DATE(fecha_hora)=CURDATE() AND estado='Completada') AS monto_ventas,
                    (SELECT COUNT(*) FROM producto WHERE stock_actual<=stock_minimo AND estatus='Activo') AS stock_bajo,
                    (SELECT COUNT(*) FROM lote WHERE DATEDIFF(fecha_caducidad,CURDATE()) BETWEEN 1 AND 15) AS proximos_caducar,
                    (SELECT COALESCE(SUM(monto),0) FROM cuenta_por_pagar WHERE estado='Pendiente') AS cuentas_pendientes,
                    (SELECT COUNT(*) FROM cuenta_por_pagar WHERE estado='Pendiente') AS num_cuentas");

            if (dt.Rows.Count > 0)
            {
                var r = dt.Rows[0];
                PanelCards.Children.Add(CrearCard("💵", "VENTAS HOY", $"{Convert.ToDecimal(r["monto_ventas"]):C2}", $"{r["ventas_hoy"]} ventas", "#27AE60"));
                PanelCards.Children.Add(CrearCard("📦", "STOCK BAJO", $"{r["stock_bajo"]}", "Productos", "#E67E22"));
                PanelCards.Children.Add(CrearCard("⚠️", "POR CADUCAR", $"{r["proximos_caducar"]}", "Lotes", "#E74C3C"));
                PanelCards.Children.Add(CrearCard("💳", "CUENTAS PENDIENTES", $"{Convert.ToDecimal(r["cuentas_pendientes"]):C2}", $"{r["num_cuentas"]} cuentas", "#9B59B6"));
            }
        }

        private void CargarEstadisticasDashboard()
        {
            try
            {
                switch (SesionActual.Rol)
                {
                    case "Cajero": CargarDashboardCajero(); break;
                    case "Almacenista": CargarDashboardAlmacenista(); break;
                    case "Encargado": CargarDashboardEncargado(); break;
                    case "Administrador": CargarDashboardAdministrador(); break;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar dashboard: {ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private Border CrearCard(string icono, string titulo, string valor,
            string subtitulo, string colorHex, bool horizontal = false)
        {
            var (bgSoft, textAccent) = ColorSuave(colorHex);

            var border = new Border
            {
                Background = Brushes.White,
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                BorderBrush = new SolidColorBrush(Color.FromRgb(229, 231, 235)),
                Padding = new Thickness(16),
                Margin = new Thickness(8),
                Width = 175,
                Height = 100,
                UseLayoutRounding = true,
                SnapsToDevicePixels = true
            };

            border.MouseEnter += (s, e) =>
            {
                border.Effect = new System.Windows.Media.Effects.DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 12,
                    ShadowDepth = 2,
                    Opacity = 0.08
                };
                border.Cursor = Cursors.Hand;
            };
            border.MouseLeave += (s, e) => border.Effect = null;

            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

            var iconBox = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(8),
                Background = bgSoft,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            iconBox.Child = new TextBlock
            {
                Text = icono,
                FontSize = 13,
                FontFamily = new FontFamily("Segoe UI Emoji"),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetRow(iconBox, 0);

            var stackBottom = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
            stackBottom.Children.Add(new TextBlock
            {
                Text = titulo,
                FontSize = 10,
                Foreground = new SolidColorBrush(Color.FromRgb(107, 114, 128)),
                Margin = new Thickness(0, 0, 0, 4)
            });
            var rowValor = new StackPanel { Orientation = Orientation.Horizontal };
            rowValor.Children.Add(new TextBlock
            {
                Text = valor,
                FontSize = 18,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(Color.FromRgb(17, 24, 39))
            });
            if (!string.IsNullOrEmpty(subtitulo))
            {
                rowValor.Children.Add(new TextBlock
                {
                    Text = "  " + subtitulo,
                    FontSize = 10,
                    Foreground = textAccent,
                    VerticalAlignment = VerticalAlignment.Bottom,
                    Margin = new Thickness(6, 0, 0, 3)
                });
            }
            stackBottom.Children.Add(rowValor);
            Grid.SetRow(stackBottom, 1);

            grid.Children.Add(iconBox);
            grid.Children.Add(stackBottom);
            border.Child = grid;
            return border;
        }

        private (SolidColorBrush bgSoft, SolidColorBrush textAccent) ColorSuave(string colorHex)
        {
            switch (colorHex?.ToUpper())
            {
                case "#1A237E":
                case "#2C3E50":
                case "#3498DB":
                    return (new SolidColorBrush(Color.FromRgb(239, 242, 255)),
                            new SolidColorBrush(Color.FromRgb(79, 70, 229)));
                case "#27AE60":
                    return (new SolidColorBrush(Color.FromRgb(236, 253, 245)),
                            new SolidColorBrush(Color.FromRgb(16, 185, 129)));
                case "#E67E22":
                case "#F39C12":
                    return (new SolidColorBrush(Color.FromRgb(254, 243, 199)),
                            new SolidColorBrush(Color.FromRgb(217, 119, 6)));
                case "#E74C3C":
                    return (new SolidColorBrush(Color.FromRgb(254, 226, 226)),
                            new SolidColorBrush(Color.FromRgb(239, 68, 68)));
                case "#9B59B6":
                    return (new SolidColorBrush(Color.FromRgb(243, 232, 255)),
                            new SolidColorBrush(Color.FromRgb(147, 51, 234)));
                default:
                    return (new SolidColorBrush(Color.FromRgb(243, 244, 246)),
                            new SolidColorBrush(Color.FromRgb(107, 114, 128)));
            }
        }

        private void CargarAccesosRapidos()
        {
            PanelAccesosRapidos.Children.Clear();

            switch (SesionActual.Rol)
            {
                case "Cajero":
                    AgregarBotonRapido("💰 Nueva Venta", "#27AE60", "💰", BtnVentas_Click);
                    AgregarBotonRapido("💵 Corte de Caja", "#3498DB", "📊", BtnCorteCaja_Click);
                    AgregarBotonRapido("🔍 Consultar Precio", "#F39C12", "🔎", BtnConsultarPrecio_Click);
                    break;
                case "Encargado":
                    AgregarBotonRapido("💰 Nueva Venta", "#27AE60", "💰", BtnVentas_Click);
                    AgregarBotonRapido("📊 Reportes del Día", "#9B59B6", "📈", BtnReportes_Click);
                    AgregarBotonRapido("↩️ Devoluciones", "#E67E22", "🔄", BtnDevoluciones_Click);
                    break;
                case "Almacenista":
                    AgregarBotonRapido("📦 Ver Inventario", "#3498DB", "📦", BtnInventario_Click);
                    AgregarBotonRapido("🛒 Nueva Orden", "#27AE60", "📋", BtnCompras_Click);
                    AgregarBotonRapido("👥 Proveedores", "#9B59B6", "🤝", BtnProveedores_Click);
                    break;
                case "Administrador":
                    AgregarBotonRapido("💰 Nueva Venta", "#27AE60", "💰", BtnVentas_Click);
                    AgregarBotonRapido("📊 Reportes", "#9B59B6", "📈", BtnReportes_Click);
                    AgregarBotonRapido("📦 Inventario", "#3498DB", "📦", BtnInventario_Click);
                    AgregarBotonRapido("👤 Empleados", "#2C3E50", "👥", BtnEmpleados_Click);
                    AgregarBotonRapido("🏷️ Categorías", "#E67E22", "🏷️", BtnCategorias_Click);
                    break;
            }
        }

        private void AgregarBotonRapido(string texto, string colorHex, string icono, RoutedEventHandler handler)
        {
            bool esPrimario = PanelAccesosRapidos.Children.Count == 0;

            var violetaRelleno = new SolidColorBrush(Color.FromRgb(79, 70, 229));
            var fondoIconPrim = new SolidColorBrush(Color.FromArgb(51, 255, 255, 255));
            var fondoIconSec = new SolidColorBrush(Color.FromRgb(243, 244, 246));
            var textoPrim = Brushes.White;
            var textoSec = new SolidColorBrush(Color.FromRgb(17, 24, 39));
            var subtituloPrim = new SolidColorBrush(Color.FromRgb(199, 207, 254));
            var subtituloSec = new SolidColorBrush(Color.FromRgb(107, 114, 128));
            var borderSec = new SolidColorBrush(Color.FromRgb(229, 231, 235));

            string tituloLimpio = texto;
            string subtitulo = "";
            if (!string.IsNullOrEmpty(texto) && char.IsSurrogate(texto[0]))
            {
                int sp = texto.IndexOf(' ');
                if (sp > 0) tituloLimpio = texto.Substring(sp + 1).Trim();
            }

            var button = new Button
            {
                Background = esPrimario ? violetaRelleno : Brushes.White,
                BorderThickness = new Thickness(esPrimario ? 0 : 1),
                BorderBrush = borderSec,
                Margin = new Thickness(6),
                Padding = new Thickness(14, 10, 14, 10),
                Cursor = Cursors.Hand,
                MinWidth = 150,
                Height = 54
            };

            var template = new ControlTemplate(typeof(Button));
            var factory = new FrameworkElementFactory(typeof(Border));
            factory.SetValue(Border.BackgroundProperty,
                new TemplateBindingExtension(Button.BackgroundProperty));
            factory.SetValue(Border.BorderBrushProperty,
                new TemplateBindingExtension(Button.BorderBrushProperty));
            factory.SetValue(Border.BorderThicknessProperty,
                new TemplateBindingExtension(Button.BorderThicknessProperty));
            factory.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            factory.SetValue(Border.PaddingProperty,
                new TemplateBindingExtension(Button.PaddingProperty));

            var contentFactory = new FrameworkElementFactory(typeof(ContentPresenter));
            contentFactory.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            factory.AppendChild(contentFactory);
            template.VisualTree = factory;
            button.Template = template;

            var content = new Grid();
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            content.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var iconBox = new Border
            {
                Width = 28,
                Height = 28,
                CornerRadius = new CornerRadius(6),
                Background = esPrimario ? fondoIconPrim : fondoIconSec,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 10, 0)
            };
            iconBox.Child = new TextBlock
            {
                Text = icono,
                FontSize = 13,
                FontFamily = new FontFamily("Segoe UI Emoji"),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(iconBox, 0);

            var stack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            stack.Children.Add(new TextBlock
            {
                Text = tituloLimpio,
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Foreground = esPrimario ? textoPrim : textoSec
            });
            if (!string.IsNullOrEmpty(subtitulo))
            {
                stack.Children.Add(new TextBlock
                {
                    Text = subtitulo,
                    FontSize = 10,
                    Foreground = esPrimario ? subtituloPrim : subtituloSec,
                    Margin = new Thickness(0, 2, 0, 0)
                });
            }
            Grid.SetColumn(stack, 1);

            content.Children.Add(iconBox);
            content.Children.Add(stack);
            button.Content = content;

            button.MouseEnter += (s, ev) =>
            {
                if (esPrimario)
                    button.Background = new SolidColorBrush(Color.FromRgb(55, 48, 163));
                else
                    button.Background = new SolidColorBrush(Color.FromRgb(249, 250, 251));
            };
            button.MouseLeave += (s, ev) =>
            {
                button.Background = esPrimario ? violetaRelleno : (Brush)Brushes.White;
            };

            button.Click += handler;
            PanelAccesosRapidos.Children.Add(button);
        }

        private void CargarAlertas()
        {
            PanelAlertas.Children.Clear();
            try
            {
                var dtStock = db.ExecuteQuery(@"
                    SELECT p.codigo_barras, p.nombre, p.stock_actual, p.stock_minimo
                    FROM producto p
                    WHERE p.stock_actual <= p.stock_minimo AND p.estatus = 'Activo'
                    ORDER BY (p.stock_minimo - p.stock_actual) DESC
                    LIMIT 5");

                var dtCad = db.ExecuteQuery(@"
                    SELECT l.id_lote, p.nombre, l.fecha_caducidad,
                           DATEDIFF(l.fecha_caducidad, CURDATE()) AS dias
                    FROM lote l
                    INNER JOIN producto p ON l.producto_id = p.codigo_barras
                    WHERE DATEDIFF(l.fecha_caducidad, CURDATE()) BETWEEN 1 AND 15
                    ORDER BY l.fecha_caducidad ASC
                    LIMIT 3");

                var dtCuentas = db.ExecuteQuery(@"
                    SELECT COUNT(*) AS num, COALESCE(SUM(monto), 0) AS total
                    FROM cuenta_por_pagar
                    WHERE estado = 'Pendiente'
                      AND fecha_vencimiento <= CURDATE()");

                bool hayAlertas = false;

                foreach (DataRow r in dtStock.Rows)
                {
                    string nombre = r["nombre"].ToString();
                    int stock = Convert.ToInt32(r["stock_actual"]);
                    int minimo = Convert.ToInt32(r["stock_minimo"]);
                    AgregarFilaAlerta(
                        icono: "📦",
                        iconoBg: Color.FromRgb(254, 243, 199),
                        titulo: $"Stock bajo: {nombre}",
                        descripcion: $"Quedan {stock} unidades · mínimo configurado: {minimo}",
                        onVer: () => { if (BtnInventario.Visibility == Visibility.Visible) BtnInventario_Click(null, null); }
                    );
                    hayAlertas = true;
                }

                foreach (DataRow r in dtCad.Rows)
                {
                    string nombre = r["nombre"].ToString();
                    int dias = Convert.ToInt32(r["dias"]);
                    AgregarFilaAlerta(
                        icono: "⚠",
                        iconoBg: Color.FromRgb(254, 226, 226),
                        titulo: "Lote próximo a caducar",
                        descripcion: $"{nombre} caduca en {dias} día{(dias == 1 ? "" : "s")}",
                        onVer: () => { if (BtnInventario.Visibility == Visibility.Visible) BtnInventario_Click(null, null); }
                    );
                    hayAlertas = true;
                }

                if (dtCuentas.Rows.Count > 0 && Convert.ToInt32(dtCuentas.Rows[0]["num"]) > 0)
                {
                    int num = Convert.ToInt32(dtCuentas.Rows[0]["num"]);
                    decimal total = Convert.ToDecimal(dtCuentas.Rows[0]["total"]);
                    AgregarFilaAlerta(
                        icono: "📑",
                        iconoBg: Color.FromRgb(239, 242, 255),
                        titulo: $"{num} cuenta{(num == 1 ? "" : "s")} por pagar vencen hoy o están vencidas",
                        descripcion: $"Total: {total:C2}",
                        onVer: () => { if (BtnCuentas.Visibility == Visibility.Visible) BtnCuentas_Click(null, null); }
                    );
                    hayAlertas = true;
                }

                if (!hayAlertas)
                {
                    PanelAlertas.Children.Add(new TextBlock
                    {
                        Text = "✓  Todo en orden, no hay alertas en este momento.",
                        FontSize = 12,
                        Foreground = new SolidColorBrush(Color.FromRgb(107, 114, 128)),
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Padding = new Thickness(0, 20, 0, 20)
                    });
                }
            }
            catch (Exception ex)
            {
                PanelAlertas.Children.Add(new TextBlock
                {
                    Text = $"Error al cargar alertas: {ex.Message}",
                    FontSize = 11,
                    Foreground = Brushes.Red,
                    Padding = new Thickness(10)
                });
            }
        }

        private void AgregarFilaAlerta(string icono, Color iconoBg, string titulo,
            string descripcion, Action onVer)
        {
            int indiceActual = PanelAlertas.Children.Count;

            if (indiceActual > 0)
            {
                PanelAlertas.Children.Add(new Border
                {
                    Height = 1,
                    Background = new SolidColorBrush(Color.FromRgb(243, 244, 246)),
                    Margin = new Thickness(0, 4, 0, 4)
                });
            }

            var grid = new Grid { Margin = new Thickness(0, 6, 0, 6), Cursor = Cursors.Hand };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var iconBox = new Border
            {
                Width = 32,
                Height = 32,
                CornerRadius = new CornerRadius(8),
                Background = new SolidColorBrush(iconoBg),
                VerticalAlignment = VerticalAlignment.Center
            };
            iconBox.Child = new TextBlock
            {
                Text = icono,
                FontSize = 14,
                FontFamily = new FontFamily("Segoe UI Emoji"),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(iconBox, 0);

            var stack = new StackPanel
            {
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(12, 0, 0, 0)
            };
            stack.Children.Add(new TextBlock
            {
                Text = titulo,
                FontSize = 12,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(Color.FromRgb(17, 24, 39)),
                TextWrapping = TextWrapping.Wrap
            });
            stack.Children.Add(new TextBlock
            {
                Text = descripcion,
                FontSize = 11,
                Foreground = new SolidColorBrush(Color.FromRgb(107, 114, 128)),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 0)
            });
            Grid.SetColumn(stack, 1);

            var verBtn = new TextBlock
            {
                Text = "Ver →",
                FontSize = 11,
                FontWeight = FontWeights.Medium,
                Foreground = new SolidColorBrush(Color.FromRgb(79, 70, 229)),
                VerticalAlignment = VerticalAlignment.Center,
                Cursor = Cursors.Hand,
                Margin = new Thickness(12, 0, 4, 0)
            };
            Grid.SetColumn(verBtn, 2);

            grid.MouseLeftButtonUp += (s, e) => onVer?.Invoke();

            grid.Children.Add(iconBox);
            grid.Children.Add(stack);
            grid.Children.Add(verBtn);
            PanelAlertas.Children.Add(grid);
        }

        private void AbrirInventarioConProducto(string codigoBarras, string nombreProducto)
        {
            try
            {
                if (!PermisosHelper.PuedeAccederInventario())
                {
                    PermisosHelper.MostrarAccesoDenegado();
                    return;
                }

                var inventarioWindow = new TiendaAbarrotes.Inventario();
                inventarioWindow.Owner = this;
                inventarioWindow.Loaded += (s, e) =>
                {
                    inventarioWindow.SeleccionarProductoPorCodigo(codigoBarras);
                };

                this.Hide();
                inventarioWindow.ShowDialog();
                this.Show();
                CargarAlertas();
                CargarEstadisticasDashboard();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al abrir inventario: {ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void AbrirModulo<T>(Func<T> crear, bool refrescarDashboard = true) where T : Window
        {
            var w = crear();
            w.Owner = this;
            this.Hide();
            w.ShowDialog();
            this.Show();
            if (refrescarDashboard) CargarEstadisticasDashboard();
        }

        private void BtnVentas_Click(object sender, RoutedEventArgs e)
        {
            if (!PermisosHelper.PuedeAccederVentas()) { PermisosHelper.MostrarAccesoDenegado(); return; }
            AbrirModulo(() => new VentasWindow());
        }

        private void BtnMerma_Click(object sender, RoutedEventArgs e)
        {
            if (!PermisosHelper.PuedeAccederMermas()) { PermisosHelper.MostrarAccesoDenegado(); return; }
            AbrirModulo(() => new MermaWindow());
        }

        private void BtnCorteCaja_Click(object sender, RoutedEventArgs e)
        {
            if (!PermisosHelper.PuedeAccederCorte()) { PermisosHelper.MostrarAccesoDenegado(); return; }
            AbrirModulo(() => new CorteCajaWindow());
        }

        private void BtnInventario_Click(object sender, RoutedEventArgs e)
        {
            if (!PermisosHelper.PuedeAccederInventario()) { PermisosHelper.MostrarAccesoDenegado(); return; }
            AbrirModulo(() => new TiendaAbarrotes.Inventario());
        }

        private void BtnCompras_Click(object sender, RoutedEventArgs e)
        {
            if (!PermisosHelper.PuedeAccederCompras()) { PermisosHelper.MostrarAccesoDenegado(); return; }
            AbrirModulo(() => new ComprasWindow());
        }

        private void BtnDevoluciones_Click(object sender, RoutedEventArgs e)
        {
            if (!PermisosHelper.PuedeAccederDevoluciones()) { PermisosHelper.MostrarAccesoDenegado(); return; }
            AbrirModulo(() => new DevolucionWindow());
        }

        private void BtnReportes_Click(object sender, RoutedEventArgs e)
        {
            if (!PermisosHelper.PuedeAccederReportes()) { PermisosHelper.MostrarAccesoDenegado(); return; }
            AbrirModulo(() => new ReportesWindow(), refrescarDashboard: false);
        }

        private void BtnProveedores_Click(object sender, RoutedEventArgs e)
        {
            if (!PermisosHelper.PuedeAccederProveedores()) { PermisosHelper.MostrarAccesoDenegado(); return; }
            AbrirModulo(() => new ProveedoresWindow());
        }

        private void BtnEmpleados_Click(object sender, RoutedEventArgs e)
        {
            if (SesionActual.Rol != "Administrador") { PermisosHelper.MostrarAccesoDenegado(); return; }
            AbrirModulo(() => new EmpleadosWindow());
        }

        private void BtnCuentas_Click(object sender, RoutedEventArgs e)
        {
            if (!PermisosHelper.PuedeAccederCuentasPorPagar()) { PermisosHelper.MostrarAccesoDenegado(); return; }
            AbrirModulo(() => new CuentasWindow());
        }

        private void BtnCategorias_Click(object sender, RoutedEventArgs e)
        {
            if (!PermisosHelper.PuedeAccederCategorias()) { PermisosHelper.MostrarAccesoDenegado(); return; }
            AbrirModulo(() => new VentanaCategorias());
        }

        private void BtnAuditoria_Click(object sender, RoutedEventArgs e)
        {
            if (SesionActual.Rol != "Administrador") { PermisosHelper.MostrarAccesoDenegado(); return; }
            AbrirModulo(() => new AuditoriaWindow(), refrescarDashboard: false);
        }

        private void BtnConfiguracion_Click(object sender, RoutedEventArgs e)
        {
            if (SesionActual.Rol != "Administrador") { PermisosHelper.MostrarAccesoDenegado(); return; }
            MessageBox.Show("Módulo de Configuración en desarrollo", "Información",
                MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void BtnConsultarPrecio_Click(object sender, RoutedEventArgs e)
        {
            var ventana = new Window
            {
                Title = "🔍 Consultar Precio",
                Width = 500,
                Height = 400,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                Owner = this,
                Background = new SolidColorBrush(Color.FromRgb(248, 249, 250))
            };

            var stack = new StackPanel { Margin = new Thickness(20) };
            stack.Children.Add(new TextBlock
            {
                Text = "Escanea o ingresa el código de barras:",
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 10)
            });

            var txtCodigo = new TextBox
            {
                Height = 45,
                FontSize = 16,
                Padding = new Thickness(12),
                VerticalContentAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 15),
                BorderBrush = new SolidColorBrush(Color.FromRgb(52, 152, 219)),
                BorderThickness = new Thickness(1.5)
            };
            stack.Children.Add(txtCodigo);

            var borderResultado = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(236, 240, 241)),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(20),
                Margin = new Thickness(0, 10, 0, 0),
                Visibility = Visibility.Collapsed
            };
            var txtNombre = new TextBlock { FontSize = 18, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(44, 62, 80)) };
            var txtPrecio = new TextBlock { FontSize = 28, FontWeight = FontWeights.Bold, Foreground = new SolidColorBrush(Color.FromRgb(39, 174, 96)), Margin = new Thickness(0, 10, 0, 0) };
            var txtStock = new TextBlock { FontSize = 13, Margin = new Thickness(0, 10, 0, 0), Foreground = new SolidColorBrush(Color.FromRgb(127, 140, 141)) };
            var stackRes = new StackPanel();
            stackRes.Children.Add(txtNombre);
            stackRes.Children.Add(txtPrecio);
            stackRes.Children.Add(txtStock);
            borderResultado.Child = stackRes;
            stack.Children.Add(borderResultado);

            var btnBuscar = new Button
            {
                Content = "🔍 BUSCAR",
                Height = 48,
                Background = new SolidColorBrush(Color.FromRgb(52, 152, 219)),
                Foreground = Brushes.White,
                FontSize = 14,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0),
                Margin = new Thickness(0, 15, 0, 0),
                Cursor = Cursors.Hand
            };

            btnBuscar.Click += (s, args) =>
            {
                if (string.IsNullOrWhiteSpace(txtCodigo.Text)) { MessageBox.Show("Ingresa un código", "Error", MessageBoxButton.OK, MessageBoxImage.Warning); return; }
                try
                {
                    var dt = new DatabaseManager().ExecuteQuery(
                        "SELECT nombre, precio_venta, stock_actual FROM producto WHERE codigo_barras=@c AND estatus='Activo'",
                        new MySqlParameter("@c", txtCodigo.Text));
                    if (dt.Rows.Count > 0)
                    {
                        txtNombre.Text = dt.Rows[0]["nombre"].ToString();
                        txtPrecio.Text = Convert.ToDecimal(dt.Rows[0]["precio_venta"]).ToString("C2");
                        txtStock.Text = $"Stock disponible: {dt.Rows[0]["stock_actual"]} unidades";
                        borderResultado.Visibility = Visibility.Visible;
                    }
                    else
                    {
                        MessageBox.Show("Producto no encontrado", "Sin Resultados", MessageBoxButton.OK, MessageBoxImage.Information);
                        borderResultado.Visibility = Visibility.Collapsed;
                    }
                }
                catch (Exception ex) { MessageBox.Show($"Error: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error); }
            };

            txtCodigo.KeyDown += (s, args) => { if (args.Key == Key.Enter) btnBuscar.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); };
            stack.Children.Add(btnBuscar);
            ventana.Content = stack;
            txtCodigo.Focus();
            ventana.ShowDialog();
        }

        private void BtnCerrarSesion_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                new DatabaseManager().RegistrarAuditoria(
                    SesionActual.IdEmpleado, "LOGOUT", "empleado",
                    SesionActual.IdEmpleado.ToString(), null,
                    $"Cierre de sesión - {SesionActual.NombreCompleto}");
            }
            catch { }
            if (MessageBox.Show("¿Estás seguro de que deseas cerrar sesión?", "Cerrar Sesión",
                MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                SesionActual.CerrarSesion();
                new LoginWindow().Show();
                this.Close();
            }
        }

        public void MostrarDashboard()
        {
            CargarEstadisticasDashboard();
            CargarAlertas();
        }

        protected override void OnClosed(EventArgs e)
        {
            _timerReloj?.Stop();
            _timerDashboard?.Stop();
            // ✅ BIEN - usar la instancia db
            db.OnConnectionStateChanged -= ActualizarIndicadorConexion;
            base.OnClosed(e);
        }
    }
}