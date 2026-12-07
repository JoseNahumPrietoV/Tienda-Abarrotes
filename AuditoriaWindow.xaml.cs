using MySqlConnector;
using System;
using System.Collections.Generic;
using System.Data;
using System.Windows;
using System.Windows.Controls;

namespace SistemaTienda
{
    public partial class AuditoriaWindow : Window
    {
        private DatabaseManager db;

        public AuditoriaWindow()
        {
            InitializeComponent();
            db = new DatabaseManager();

            dpFechaInicio.SelectedDate = DateTime.Today.AddDays(-7);
            dpFechaFin.SelectedDate = DateTime.Today;

            CargarUsuarios();
            CargarAuditoria();
        }

        private void CargarUsuarios()
        {
            try
            {
                string sql = @"SELECT id_empleado, CONCAT(nombre, ' ', apellido_paterno) as nombre
                               FROM empleado
                               ORDER BY nombre";
                var dt = db.ExecuteQuery(sql);

                cmbFiltroUsuario.Items.Clear();
                cmbFiltroUsuario.Items.Add(new ComboBoxItem { Content = "Todos", Tag = "0" });
                cmbFiltroUsuario.Items.Add(new ComboBoxItem { Content = "SYSTEM (externos)", Tag = "-1" });

                foreach (DataRow row in dt.Rows)
                {
                    cmbFiltroUsuario.Items.Add(new ComboBoxItem
                    {
                        Content = row["nombre"].ToString(),
                        Tag = row["id_empleado"].ToString()
                    });
                }
                cmbFiltroUsuario.SelectedIndex = 0;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error cargando usuarios: {ex.Message}");
            }
        }

        private void CargarAuditoria()
        {
            try
            {
                DateTime fechaInicio = dpFechaInicio.SelectedDate ?? DateTime.Today.AddDays(-7);
                DateTime fechaFin = dpFechaFin.SelectedDate ?? DateTime.Today;
                fechaFin = fechaFin.AddDays(1).AddSeconds(-1);

                string accion = "Todas";
                if (cmbFiltroAccion.SelectedItem is ComboBoxItem itemAccion)
                    accion = itemAccion.Content?.ToString() ?? "Todas";

                string tabla = "Todas";
                if (cmbFiltroTabla.SelectedItem is ComboBoxItem itemTabla)
                    tabla = itemTabla.Content?.ToString() ?? "Todas";

                string usuarioId = "0";
                if (cmbFiltroUsuario.SelectedItem is ComboBoxItem itemUsuario)
                    usuarioId = itemUsuario.Tag?.ToString() ?? "0";

                // La columna real en la BD se llama usuario_id (NO empleado_id)
                string sql = @"
                    SELECT 
                        a.id_auditoria,
                        DATE_FORMAT(a.fecha_hora, '%d/%m/%Y %H:%i:%s') as fecha_hora,
                        COALESCE(
                            NULLIF(a.usuario, ''),
                            CONCAT(e.nombre, ' ', e.apellido_paterno),
                            'SYSTEM'
                        ) as usuario,
                        a.accion,
                        a.tabla_afectada,
                        a.registro_afectado_id,
                        a.valor_anterior,
                        a.valor_nuevo,
                        a.ip_address
                    FROM auditoria a
                    LEFT JOIN empleado e ON a.usuario_id = e.id_empleado
                    WHERE a.fecha_hora BETWEEN @fecha_inicio AND @fecha_fin";

                var parameters = new List<MySqlParameter>
                {
                    new MySqlParameter("@fecha_inicio", fechaInicio.ToString("yyyy-MM-dd HH:mm:ss")),
                    new MySqlParameter("@fecha_fin", fechaFin.ToString("yyyy-MM-dd HH:mm:ss"))
                };

                if (accion != "Todas" && !string.IsNullOrEmpty(accion))
                {
                    sql += " AND a.accion = @accion";
                    parameters.Add(new MySqlParameter("@accion", accion));
                }

                if (tabla != "Todas" && !string.IsNullOrEmpty(tabla))
                {
                    sql += " AND a.tabla_afectada = @tabla";
                    parameters.Add(new MySqlParameter("@tabla", tabla));
                }

                if (usuarioId == "-1")
                {
                    sql += " AND a.usuario_id = 0";
                }
                else if (usuarioId != "0" && !string.IsNullOrEmpty(usuarioId))
                {
                    sql += " AND a.usuario_id = @usuario_id";
                    parameters.Add(new MySqlParameter("@usuario_id", usuarioId));
                }

                sql += " ORDER BY a.fecha_hora DESC LIMIT 500";

                var dt = db.ExecuteQuery(sql, parameters.ToArray());
                DgAuditoria.ItemsSource = dt.DefaultView;
                TxtContadorRegistros.Text = $"{dt.Rows.Count} registros";

                if (dt.Rows.Count == 0)
                    TxtMensaje.Text = "⚠ Sin registros en el período seleccionado";
                else
                    TxtMensaje.Text = $"✅ Mostrando {dt.Rows.Count} registros";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar auditoría:\n\n{ex.Message}", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                TxtMensaje.Text = "❌ Error al consultar";
            }
        }

        private void BtnBuscar_Click(object sender, RoutedEventArgs e)
        {
            CargarAuditoria();
        }

        private void BtnLimpiar_Click(object sender, RoutedEventArgs e)
        {
            dpFechaInicio.SelectedDate = DateTime.Today.AddDays(-7);
            dpFechaFin.SelectedDate = DateTime.Today;
            cmbFiltroAccion.SelectedIndex = 0;
            cmbFiltroTabla.SelectedIndex = 0;
            cmbFiltroUsuario.SelectedIndex = 0;
            CargarAuditoria();
        }

        private void BtnVolverMenu_Click(object sender, RoutedEventArgs e)
        {
            if (Owner is MainWindow mainWindow)
                mainWindow.Show();
            this.Close();
        }
    }
}
