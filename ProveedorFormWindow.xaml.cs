using System;
using System.Data;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MySqlConnector;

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
                var dt = db.ExecuteQuery(
                    "SELECT id_categoria, nombre FROM categoria WHERE estado = 'Activo' ORDER BY nombre");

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
                    db.ExecuteNonQuery(@"
                        INSERT INTO proveedor 
                        (nombre_comercial, rfc, telefono, email, calle, ciudad, estado_republica, 
                         codigo_postal, acepta_efectivo, acepta_credito, acepta_tarjeta, estado_proveedor)
                        VALUES (@nombre, @rfc, @telefono, @email, @direccion, @ciudad, @estado,
                                @cp, @efectivo, @credito, @tarjeta, @estado)",
                        new MySqlParameter("@nombre", nombre),
                        new MySqlParameter("@rfc", rfc),
                        new MySqlParameter("@telefono", telefono),
                        new MySqlParameter("@email", email),
                        new MySqlParameter("@direccion", direccion),
                        new MySqlParameter("@ciudad", ciudad),
                        new MySqlParameter("@estado", estado),
                        new MySqlParameter("@cp", cp),
                        new MySqlParameter("@efectivo", efectivo),
                        new MySqlParameter("@credito", credito),
                        new MySqlParameter("@tarjeta", tarjeta),
                        new MySqlParameter("@estado", estadoProveedor));

                    MessageBox.Show("✅ Proveedor registrado correctamente.");
                }
                else
                {
                    // UPDATE proveedor existente
                    db.ExecuteNonQuery(@"
                        UPDATE proveedor SET
                            nombre_comercial = @nombre,
                            rfc = @rfc,
                            telefono = @telefono,
                            email = @email,
                            calle = @direccion,
                            ciudad = @ciudad,
                            estado_republica = @estado,
                            codigo_postal = @cp,
                            acepta_efectivo = @efectivo,
                            acepta_credito = @credito,
                            acepta_tarjeta = @tarjeta,
                            estado_proveedor = @estado_proveedor
                        WHERE id_proveedor = @id",
                        new MySqlParameter("@nombre", nombre),
                        new MySqlParameter("@rfc", rfc),
                        new MySqlParameter("@telefono", telefono),
                        new MySqlParameter("@email", email),
                        new MySqlParameter("@direccion", direccion),
                        new MySqlParameter("@ciudad", ciudad),
                        new MySqlParameter("@estado", estado),
                        new MySqlParameter("@cp", cp),
                        new MySqlParameter("@efectivo", efectivo),
                        new MySqlParameter("@credito", credito),
                        new MySqlParameter("@tarjeta", tarjeta),
                        new MySqlParameter("@estado_proveedor", estadoProveedor),
                        new MySqlParameter("@id", proveedorEditando.IdProveedor));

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