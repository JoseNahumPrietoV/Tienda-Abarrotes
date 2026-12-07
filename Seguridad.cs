namespace SistemaTienda
{
    public static class Seguridad
    {
        /// <summary>
        /// Verifica una contraseña contra lo guardado en empleado.contraseña.
        /// Acepta hashes BCrypt ($2a$/$2b$/$2y$) y, por compatibilidad, texto plano.
        /// </summary>
        public static bool VerificarPassword(string ingresado, string guardado)
        {
            if (string.IsNullOrEmpty(ingresado) || string.IsNullOrEmpty(guardado)) return false;
            if (guardado.StartsWith("$2a$") || guardado.StartsWith("$2b$") || guardado.StartsWith("$2y$"))
            {
                try { return BCrypt.Net.BCrypt.Verify(ingresado, guardado); }
                catch { return false; }
            }
            return ingresado == guardado;
        }
    }
}
