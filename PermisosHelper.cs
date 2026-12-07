using System.Windows;

namespace SistemaTienda
{
    public static class PermisosHelper
    {
        // ========================================
        // VERIFICAR PERMISOS POR MÓDULO
        // ========================================
        public static bool PuedeAccederAuditoria()
        {
            return EsRol("Administrador");
        }
        public static bool PuedeAccederVentas()
        {
            return EsRol("Cajero", "Encargado", "Administrador");
        }

        public static bool PuedeAccederCorte()
        {
            return EsRol("Cajero", "Encargado", "Administrador");
        }

        public static bool PuedeAccederDevoluciones()
        {
            return EsRol("Encargado", "Administrador");
        }

        public static bool PuedeAccederProductos()
        {
            return EsRol("Almacenista", "Administrador");
        }

        public static bool PuedeAccederCategorias()
        {
            return EsRol("Almacenista", "Administrador");
        }

        public static bool PuedeAccederInventario()
        {
            return EsRol("Cajero", "Encargado", "Almacenista", "Administrador");
        }

        public static bool PuedeAccederLotes()
        {
            return EsRol("Almacenista", "Administrador");
        }

        public static bool PuedeAccederMermas()
        {
            return EsRol("Almacenista", "Administrador", "Encargado");
        }

        public static bool PuedeAccederCompras()
        {
            return EsRol("Almacenista", "Administrador");
        }

        public static bool PuedeAccederProveedores()
        {
            return EsRol("Almacenista", "Administrador");
        }

        public static bool PuedeAccederCuentasPorPagar()
        {
            return EsRol("Almacenista", "Administrador");
        }

        public static bool PuedeAccederEmpleados()
        {
            return EsRol("Administrador");
        }

        public static bool PuedeAccederReportes()
        {
            return EsRol("Encargado", "Almacenista", "Administrador");
        }


        // ========================================
        // PERMISOS ESPECIALES
        // ========================================

        public static bool PuedeModificarPrecios()
        {
            return EsRol("Administrador");
        }

        public static bool PuedeEliminarProductos()
        {
            return EsRol("Administrador");
        }

        public static bool PuedeCancelarVentas()
        {
            return EsRol("Encargado", "Administrador");
        }

        // ========================================
        // MÉTODO AUXILIAR
        // ========================================

        private static bool EsRol(params string[] rolesPermitidos)
        {
            string rolActual = SesionActual.Rol;

            foreach (string rol in rolesPermitidos)
            {
                if (rolActual == rol)
                    return true;
            }

            return false;
        }

        // ========================================
        // MENSAJES
        // ========================================

        public static void MostrarAccesoDenegado()
        {
            MessageBox.Show($"❌ No tienes permisos para acceder a este módulo.\n\n" +
                          $"Tu rol actual: {SesionActual.Rol}",
                          "Acceso Denegado",
                          MessageBoxButton.OK,
                          MessageBoxImage.Warning);
        }
    }
}