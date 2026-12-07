using MongoDB.Bson;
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
                var dt = db.Aggregate("empleado", @"[
                    { $project: { id_empleado: 1, nombre: { $concat: ['$nombre', ' ', '$apellido_paterno'] } } },
                    { $sort: { nombre: 1 } } ]");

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
                var filtro = new BsonDocument("fecha_hora", new BsonDocument
                {
                    { "$gte", Mql.AFecha(fechaInicio) },
                    { "$lte", Mql.AFecha(fechaFin) }
                });
                if (accion != "Todas" && !string.IsNullOrEmpty(accion))
                    filtro["accion"] = accion;
                if (tabla != "Todas" && !string.IsNullOrEmpty(tabla))
                    filtro["tabla_afectada"] = tabla;
                if (usuarioId == "-1")
                    filtro["usuario_id"] = 0;
                else if (usuarioId != "0" && !string.IsNullOrEmpty(usuarioId))
                    filtro["usuario_id"] = int.Parse(usuarioId);

                var dt = db.Aggregate("auditoria", @"[
                    { $match: @0 },
                    { $sort: { fecha_hora: -1 } },
                    { $limit: 500 },
                    { $lookup: { from: 'empleado', localField: 'usuario_id', foreignField: '_id', as: 'e' } },
                    { $project: {
                        _id: 0,
                        id_auditoria: 1,
                        fecha_hora: { $dateToString: { date: '$fecha_hora', format: '%d/%m/%Y %H:%M:%S' } },
                        usuario: { $cond: [
                            { $gt: [ { $strLenCP: { $ifNull: ['$usuario', ''] } }, 0 ] }, '$usuario',
                            { $ifNull: [ { $concat: [ { $first: '$e.nombre' }, ' ', { $first: '$e.apellido_paterno' } ] }, 'SYSTEM' ] } ] },
                        accion: 1, tabla_afectada: 1, registro_afectado_id: 1,
                        valor_anterior: 1, valor_nuevo: 1, ip_address: 1 } } ]", filtro);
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
