using System;
using System.Windows;
using System.Windows.Input;
using MySqlConnector;
using BCrypt.Net;

namespace SistemaTienda
{
    public partial class LoginWindow : Window
    {
        private DatabaseManager db;

        public LoginWindow()
        {
            InitializeComponent();
            db = new DatabaseManager();
            // Prueba de conexión

            string resultado = db.TestConnections();
            MessageBox.Show(resultado);

            if (!db.TestConnection())
            {
                MessageBox.Show(
                    "❌ Error al conectar con la base de datos.\n\n" +
                    "Verifica que MySQL esté funcionando y que appsettings.json tenga las credenciales correctas.",
                    "Error de Conexión",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }

            TxtUsuario.Focus();
        }

        private void DragBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ChangedButton == MouseButton.Left)
                this.DragMove();
        }

        private void BtnIngresar_Click(object sender, RoutedEventArgs e) => IniciarSesion();

        private void TxtUsuario_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) TxtPassword.Focus();
        }

        private void TxtPassword_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) IniciarSesion();
        }

        private void MostrarError(string msg)
        {
            if (string.IsNullOrEmpty(msg))
            {
                TxtError.Text = "";
                ErrorBox.Visibility = Visibility.Collapsed;
            }
            else
            {
                TxtError.Text = msg;
                ErrorBox.Visibility = Visibility.Visible;
            }
        }

        private void IniciarSesion()
        {
            MostrarError("");

            if (string.IsNullOrWhiteSpace(TxtUsuario.Text))
            {
                MostrarError("Por favor ingresa tu usuario");
                TxtUsuario.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(TxtPassword.Password))
            {
                MostrarError("Por favor ingresa tu contraseña");
                TxtPassword.Focus();
                return;
            }

            try
            {
                string sql = @"SELECT
                    id_empleado,
                    nombre,
                    apellido_paterno,
                    apellido_materno,
                    rol,
                    turno,
                    contraseña,
                    estado_empleado
                FROM empleado
                WHERE usuario = @usuario
                AND estado_empleado = 'Activo'";

                var resultado = db.ExecuteQuery(sql,
                    new MySqlParameter("@usuario", TxtUsuario.Text.Trim()));

                if (resultado.Rows.Count > 0)
                {
                    var row = resultado.Rows[0];
                    string hashGuardado = row["contraseña"].ToString();
                    string passwordIngresado = TxtPassword.Password;

                    bool passwordValido = VerificarPassword(passwordIngresado, hashGuardado);

                    if (!passwordValido)
                    {
                        // ★ REGISTRAR INTENTO FALLIDO - CONTRASEÑA INCORRECTA
                        try
                        {
                            db.RegistrarAuditoria(
                                0,
                                "LOGIN_FALLIDO",
                                "empleado",
                                null,
                                null,
                                $"Intento fallido - Contraseña incorrecta | Usuario: {TxtUsuario.Text.Trim()}");
                        }
                        catch (Exception ex)
                        {
                            MessageBox.Show($"Error al registrar LOGIN_FALLIDO: {ex.Message}", "Error Auditoría");
                        }

                        MostrarError("Usuario o contraseña incorrectos");
                        TxtPassword.Password = "";
                        TxtPassword.Focus();
                        return;
                    }

                    SesionActual.IdEmpleado = Convert.ToInt32(row["id_empleado"]);
                    SesionActual.Nombre = row["nombre"].ToString();
                    SesionActual.ApellidoPaterno = row["apellido_paterno"].ToString();
                    SesionActual.ApellidoMaterno = row["apellido_materno"]?.ToString() ?? "";
                    SesionActual.Rol = row["rol"].ToString();
                    SesionActual.Turno = row["turno"].ToString();
                    SesionActual.NombreCompleto = $"{row["nombre"]} {row["apellido_paterno"]}";

                    db.RegistrarAuditoria(
                        SesionActual.IdEmpleado,
                        "LOGIN",
                        "empleado",
                        SesionActual.IdEmpleado.ToString(),
                        null,
                        $"Inicio de sesión exitoso - Rol: {SesionActual.Rol}");

                    RegistrarAcceso(SesionActual.IdEmpleado, "LOGIN");

                    MainWindow mainWindow = new MainWindow();
                    mainWindow.Show();
                    this.Close();
                }
                else
                {
                    // ★ REGISTRAR INTENTO FALLIDO - USUARIO NO EXISTE
                    try
                    {
                        db.RegistrarAuditoria(
                            0,
                            "LOGIN_FALLIDO",
                            "empleado",
                            null,
                            null,
                            $"Intento fallido - Usuario no existe: {TxtUsuario.Text.Trim()}");
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show($"Error al registrar LOGIN_FALLIDO: {ex.Message}", "Error Auditoría");
                    }

                    MostrarError("Usuario o contraseña incorrectos");
                    TxtPassword.Password = "";
                    TxtPassword.Focus();
                }
            }
            catch (Exception ex)
            {
                try
                {
                    db.RegistrarAuditoria(0, "LOGIN_ERROR", "empleado", null, null,
                        $"Error en login: {ex.Message} - Usuario: {TxtUsuario.Text.Trim()}");
                }
                catch (Exception ex2)
                {
                    MessageBox.Show($"Error al registrar LOGIN_ERROR: {ex2.Message}", "Error Auditoría");
                }
                MessageBox.Show($"Error al iniciar sesión: {ex.Message}", "Error");
            }
        }

        private bool VerificarPassword(string passwordIngresado, string hashGuardado)
        {
            if (hashGuardado.StartsWith("$2a$") || hashGuardado.StartsWith("$2b$") || hashGuardado.StartsWith("$2y$"))
            {
                try
                {
                    return BCrypt.Net.BCrypt.Verify(passwordIngresado, hashGuardado);  // ← Nombre completo
                }
                catch
                {
                    return false;
                }
            }

            if (passwordIngresado == hashGuardado)
            {
                MigrarPasswordABCrypt(passwordIngresado);
                return true;
            }

            return false;
        }

        private void MigrarPasswordABCrypt(string passwordPlano)
        {
            try
            {
                string nuevoHash = BCrypt.Net.BCrypt.HashPassword(passwordPlano, workFactor: 12);  // ← Nombre completo
                db.ExecuteNonQuery(
                    "UPDATE empleado SET contraseña = @hash WHERE usuario = @usuario",
                    new MySqlParameter("@hash", nuevoHash),
                    new MySqlParameter("@usuario", TxtUsuario.Text.Trim()));

                System.Diagnostics.Debug.WriteLine(
                    $"[BCrypt] Contraseña migrada para usuario: {TxtUsuario.Text.Trim()}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"[BCrypt] Error al migrar: {ex.Message}");
            }
        }

        private void RegistrarAcceso(int idEmpleado, string accion)
        {
            try
            {
                string sql = @"INSERT INTO acceso_sistema
                    (fecha_hora, usuario_id, accion, ip_address)
                    VALUES (NOW(), @usuario, @accion, '127.0.0.1')";

                db.ExecuteNonQuery(sql,
                    new MySqlParameter("@usuario", idEmpleado),
                    new MySqlParameter("@accion", accion));
            }
            catch
            {
                // Si falla el registro de acceso, el login sigue funcionando
            }
        }

        private void BtnCerrar_Click(object sender, RoutedEventArgs e)
        {
            Application.Current.Shutdown();
        }
    }
}