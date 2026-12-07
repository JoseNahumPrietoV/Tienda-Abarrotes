using MongoDB.Bson;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace SistemaTienda
{
    public partial class ProveedoresWindow : Window
    {
        public class Proveedor
        {
            public int IdProveedor { get; set; }
            public string NombreComercial { get; set; }
            public string RazonSocial { get; set; }
            public string Rfc { get; set; }
            public string ContactoPrincipal { get; set; }
            public string Telefono { get; set; }
            public string Email { get; set; }
            public string Calle { get; set; }
            public string Numero { get; set; }
            public string Colonia { get; set; }
            public string Ciudad { get; set; }
            public string Estado { get; set; }
            public string CodigoPostal { get; set; }
            public string CategoriasSurte { get; set; }
            public bool AceptaEfectivo { get; set; }
            public bool AceptaCredito { get; set; }
            public bool AceptaTarjeta { get; set; }
            public int? PlazoCredito { get; set; }
            public string EstadoProveedor { get; set; }
        }

        private List<Proveedor> proveedoresOriginales = new List<Proveedor>();

        public ProveedoresWindow()
        {
            InitializeComponent();
            CargarProveedores();
        }

        private void CargarProveedores()
        {
            try
            {
                proveedoresOriginales.Clear();
                var db = new DatabaseManager();

                var dataTable = db.Find("proveedor", "{}", "{ nombre_comercial: 1 }");

                foreach (DataRow row in dataTable.Rows)
                {
                    proveedoresOriginales.Add(new Proveedor
                    {
                        IdProveedor = Convert.ToInt32(row["id_proveedor"]),
                        NombreComercial = row["nombre_comercial"].ToString(),
                        RazonSocial = row["razon_social"]?.ToString() ?? "",
                        Rfc = row["rfc"]?.ToString() ?? "",
                        ContactoPrincipal = row["contacto_principal"]?.ToString() ?? "",
                        Telefono = row["telefono"]?.ToString() ?? "",
                        Email = row["email"]?.ToString() ?? "",
                        Calle = row["calle"]?.ToString() ?? "",
                        Numero = row["numero"]?.ToString() ?? "",
                        Colonia = row["colonia"]?.ToString() ?? "",
                        Ciudad = row["ciudad"]?.ToString() ?? "",
                        Estado = row["estado_republica"]?.ToString() ?? "",
                        CodigoPostal = row["codigo_postal"]?.ToString() ?? "",
                        CategoriasSurte = row["categorias_surte"]?.ToString() ?? "",
                        AceptaEfectivo = Convert.ToBoolean(row["acepta_efectivo"]),
                        AceptaCredito = Convert.ToBoolean(row["acepta_credito"]),
                        AceptaTarjeta = Convert.ToBoolean(row["acepta_tarjeta"]),
                        PlazoCredito = row["plazo_credito_habitual"] != DBNull.Value ? Convert.ToInt32(row["plazo_credito_habitual"]) : (int?)null,
                        EstadoProveedor = row["estado_proveedor"]?.ToString() ?? "Activo"
                    });
                }

                // ✅ Verificar que proveedoresOriginales tenga datos
                System.Diagnostics.Debug.WriteLine($"Proveedores cargados: {proveedoresOriginales.Count}");

                AplicarFiltros();
                TxtContadorProveedores.Text = $"{proveedoresOriginales.Count} proveedores";
            }
            catch (Exception ex)
            {
                TxtMensaje.Text = $"❌ Error: {ex.Message}";
                System.Diagnostics.Debug.WriteLine($"Error en CargarProveedores: {ex.Message}");
            }
        }

        private void AplicarFiltros()
        {
            try
            {
                // ✅ Verificar que la lista no sea nula
                if (proveedoresOriginales == null)
                {
                    proveedoresOriginales = new List<Proveedor>();
                }

                var filtrados = proveedoresOriginales.AsEnumerable();

                // Filtro por búsqueda
                string busqueda = txtBuscar.Text?.Trim() ?? "";
                if (!string.IsNullOrEmpty(busqueda))
                {
                    filtrados = filtrados.Where(p =>
                        p.NombreComercial.ToLower().Contains(busqueda.ToLower()) ||
                        p.Rfc.ToLower().Contains(busqueda.ToLower()) ||
                        (p.Telefono != null && p.Telefono.Contains(busqueda)));
                }

                // Filtro por estado
                if (cmbFiltroEstado.SelectedItem is ComboBoxItem item)
                {
                    string estado = item.Content.ToString();
                    if (estado == "🟢 Activo")
                        filtrados = filtrados.Where(p => p.EstadoProveedor == "Activo");
                    else if (estado == "🔴 Inactivo")
                        filtrados = filtrados.Where(p => p.EstadoProveedor == "Inactivo");
                }

                // ✅ Convertir a lista y asignar al DataGrid
                var listaFiltrada = filtrados.ToList();

                // ✅ Verificar que el DataGrid existe antes de asignar
                if (DgProveedores != null)
                {
                    DgProveedores.ItemsSource = listaFiltrada;
                    TxtContadorProveedores.Text = $"{listaFiltrada.Count} de {proveedoresOriginales.Count} proveedores";
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("Error: DgProveedores es null");
                }
            }
            catch (Exception ex)
            {
                TxtMensaje.Text = $"❌ Error al filtrar: {ex.Message}";
                System.Diagnostics.Debug.WriteLine($"Error en AplicarFiltros: {ex.Message}");
            }
        }

        private void TxtBuscar_TextChanged(object sender, TextChangedEventArgs e)
        {
            AplicarFiltros();
        }

        private void CmbFiltroEstado_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            AplicarFiltros();
        }

        private void BtnNuevoProveedor_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var form = new ProveedorFormWindow();
                form.Owner = this;
                if (form.ShowDialog() == true)
                {
                    CargarProveedores();
                    TxtMensaje.Text = "✅ Proveedor agregado correctamente";
                    TxtMensaje.Foreground = System.Windows.Media.Brushes.Green;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnEditarProveedor_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var button = (Button)sender;
                int idProveedor = (int)button.Tag;
                var proveedor = proveedoresOriginales.FirstOrDefault(p => p.IdProveedor == idProveedor);

                if (proveedor != null)
                {
                    var form = new ProveedorFormWindow(proveedor);
                    form.Owner = this;
                    if (form.ShowDialog() == true)
                    {
                        CargarProveedores();
                        TxtMensaje.Text = "✅ Proveedor actualizado correctamente";
                        TxtMensaje.Foreground = System.Windows.Media.Brushes.Green;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnEliminarProveedor_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var button = (Button)sender;
                int idProveedor = (int)button.Tag;
                var proveedor = proveedoresOriginales.FirstOrDefault(p => p.IdProveedor == idProveedor);

                if (proveedor == null) return;

                var db = new DatabaseManager();
                int comprasAsociadas = (int)db.Count("orden_compra", "{ proveedor_id: @0 }", idProveedor);

                if (comprasAsociadas > 0)
                {
                    MessageBox.Show($"❌ No se puede eliminar: tiene {comprasAsociadas} orden(es) de compra asociada(s).",
                        "No se puede eliminar", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return;
                }

                var resultado = MessageBox.Show($"¿Eliminar '{proveedor.NombreComercial}'?", "Confirmar",
                    MessageBoxButton.YesNo, MessageBoxImage.Warning);

                if (resultado == MessageBoxResult.Yes)
                {
                    db.Delete("proveedor", "{ _id: @0 }", idProveedor);
                    db.Auditar("DELETE", "proveedor", idProveedor, $"Proveedor: {proveedor.NombreComercial}", null);
                    CargarProveedores();
                    TxtMensaje.Text = "✅ Proveedor eliminado correctamente";
                    TxtMensaje.Foreground = System.Windows.Media.Brushes.Green;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show($"❌ Error: {ex.Message}", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void BtnVolverMenu_Click(object sender, RoutedEventArgs e)
        {
            if (Owner is MainWindow mainWindow)
                mainWindow.Show();
            this.Close();
        }
    }
}