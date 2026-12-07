using System;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MongoDB.Bson;

namespace SistemaTienda
{
    public partial class ProveedorFormWindow : Window
    {
        private DatabaseManager db;
        private ProveedoresWindow.Proveedor proveedorEditando;

        // Constructor SIN parámetros (para nuevo proveedor)
        public ProveedorFormWindow()
        {
            InitializeComponent();
            db = new DatabaseManager();
            proveedorEditando = null;
            TituloVentana.Text = "Nuevo proveedor";
            CargarCategorias();
        }

        // Constructor CON parámetros (para editar)
        public ProveedorFormWindow(ProveedoresWindow.Proveedor proveedor)
        {
            InitializeComponent();
            db = new DatabaseManager();
            proveedorEditando = proveedor;
            TituloVentana.Text = "Editar proveedor";
            CargarCategorias();
            CargarDatosProveedor();
        }

        private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left) this.DragMove();
        }

        private void CargarCategorias()
        {
            try
            {
                var dt = db.Find("categoria", "{ estado: 'Activo' }", "{ nombre: 1 }");

                CmbCategorias.DisplayMemberPath = "nombre";
                CmbCategorias.SelectedValuePath = "id_categoria";
                CmbCategorias.ItemsSource = dt.DefaultView;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al cargar categorías: {ex.Message}");
            }
        }

        private void CargarDatosProveedor()
        {
            if (proveedorEditando == null) return;

            TxtNombreComercial.Text = proveedorEditando.NombreComercial;
            TxtRfc.Text = proveedorEditando.Rfc;
            TxtTelefono.Text = proveedorEditando.Telefono;
            TxtEmail.Text = proveedorEditando.Email;
            TxtDireccion.Text = proveedorEditando.Calle;
            TxtCiudad.Text = proveedorEditando.Ciudad;
            TxtEstado.Text = proveedorEditando.Estado;
            TxtCp.Text = proveedorEditando.CodigoPostal;

            ChkEfectivo.IsChecked = proveedorEditando.AceptaEfectivo;
            ChkCredito.IsChecked = proveedorEditando.AceptaCredito;
            ChkTarjeta.IsChecked = proveedorEditando.AceptaTarjeta;

            // Seleccionar estado
            foreach (ComboBoxItem item in CmbEstado.Items)
            {
                if (item.Content.ToString() == proveedorEditando.EstadoProveedor)
                {
                    CmbEstado.SelectedItem = item;
                    break;
                }
            }
        }

        private void BtnGuardar_Click(object sender, RoutedEventArgs e)
        {
            // Validaciones
            if (string.IsNullOrWhiteSpace(TxtNombreComercial.Text))
            {
                MessageBox.Show("El nombre comercial es obligatorio.");
                TxtNombreComercial.Focus();
                return;
            }
            if (string.IsNullOrWhiteSpace(TxtRfc.Text))
            {
                MessageBox.Show("El RFC es obligatorio.");
                TxtRfc.Focus();
                return;
            }

            string nombre = TxtNombreComercial.Text.Trim();
            string rfc = TxtRfc.Text.Trim().ToUpper();
            string telefono = TxtTelefono.Text.Trim();
            string email = TxtEmail.Text.Trim();
            string direccion = TxtDireccion.Text.Trim();
            string ciudad = TxtCiudad.Text.Trim();
            string estado = TxtEstado.Text.Trim();
            string cp = TxtCp.Text.Trim();
            bool efectivo = ChkEfectivo.IsChecked == true;
            bool credito = ChkCredito.IsChecked == true;
            bool tarjeta = ChkTarjeta.IsChecked == true;
            string estadoProveedor = ((ComboBoxItem)CmbEstado.SelectedItem)?.Content?.ToString() ?? "Activo";

            try
            {
                if (proveedorEditando == null)
                {
                    // INSERT nuevo proveedor
                    int id = db.SiguienteId("proveedor");
                    db.Insert("proveedor", new BsonDocument
                    {
                        { "_id", id },
                        { "id_proveedor", id },
                        { "nombre_comercial", nombre },
                        { "razon_social", nombre },
                        { "rfc", rfc },
                        { "contacto_principal", BsonNull.Value },
                        { "telefono", telefono },
                        { "email", email },
                        { "calle", direccion },
                        { "numero", BsonNull.Value },
                        { "colonia", BsonNull.Value },
                        { "ciudad", ciudad },
                        { "estado_republica", estado },
                        { "codigo_postal", cp },
                        { "categorias_surte", BsonNull.Value },
                        { "acepta_efectivo", efectivo },
                        { "acepta_credito", credito },
                        { "acepta_tarjeta", tarjeta },
                        { "plazo_credito_habitual", BsonNull.Value },
                        { "estado_proveedor", estadoProveedor }
                    });
                    // Auditoría (antes: trigger trg_proveedor_insert)
                    db.Auditar("INSERT", "proveedor", id, null, $"Proveedor creado: {nombre} | RFC: {rfc}");

                    MessageBox.Show("✅ Proveedor registrado correctamente.");
                }
                else
                {
                    // UPDATE proveedor existente
                    db.Update("proveedor", "{ _id: @0 }", @"{ $set: {
                            nombre_comercial: @1, rfc: @2, telefono: @3, email: @4, calle: @5,
                            ciudad: @6, estado_republica: @7, codigo_postal: @8,
                            acepta_efectivo: @9, acepta_credito: @10, acepta_tarjeta: @11,
                            estado_proveedor: @12 } }",
                        proveedorEditando.IdProveedor, nombre, rfc, telefono, email, direccion,
                        ciudad, estado, cp, efectivo, credito, tarjeta, estadoProveedor);

                    // Auditoría (antes: trigger trg_proveedor_update)
                    var p = proveedorEditando;
                    if (p.NombreComercial != nombre || p.Rfc != rfc || p.Telefono != telefono || p.EstadoProveedor != estadoProveedor)
                        db.Auditar("UPDATE", "proveedor", p.IdProveedor,
                            $"Nombre: {p.NombreComercial} | Estado: {p.EstadoProveedor}",
                            $"Nombre: {nombre} | Estado: {estadoProveedor}");

                    MessageBox.Show("✅ Proveedor actualizado correctamente.");
                }

                this.DialogResult = true;
                this.Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error al guardar: {ex.Message}");
            }
        }

        private void BtnCancelar_Click(object sender, RoutedEventArgs e)
        {
            this.DialogResult = false;
            this.Close();
        }
    }
}