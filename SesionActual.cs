using System;

namespace SistemaTienda
{
    // =====================================================
    // PUNTO 5 — SesionActual ya no es solo una clase
    // estática monolítica. Se extrae a su propio archivo
    // y se define una interfaz ISesionActual.
    //
    // HOY: todos los módulos siguen usando SesionActual.*
    // igual que antes — cero cambios en el resto del código.
    //
    // MAÑANA: si necesitas pruebas unitarias o múltiples
    // sesiones, inyectas ISesionActual por constructor y
    // sustituyes la implementación sin tocar la UI.
    // =====================================================

    /// <summary>
    /// Contrato de sesión. Permite sustituir la implementación
    /// estática por una inyectable sin cambiar los módulos.
    /// </summary>
    public interface ISesionActual
    {
        int IdEmpleado { get; }
        string Nombre { get; }
        string ApellidoPaterno { get; }
        string ApellidoMaterno { get; }
        string NombreCompleto { get; }
        string Rol { get; }
        string Turno { get; }
        bool EstaAutenticado { get; }
    }

    /// <summary>
    /// Implementación estática de la sesión activa.
    /// Usada por todos los módulos WPF directamente.
    /// Implementa ISesionActual para que el día que se
    /// necesite inyección de dependencias ya esté lista.
    /// </summary>
    public static class SesionActual
    {
        public static int IdEmpleado { get; set; }
        public static string Nombre { get; set; } = "";
        public static string ApellidoPaterno { get; set; } = "";
        public static string ApellidoMaterno { get; set; } = "";
        public static string NombreCompleto { get; set; } = "";
        public static string Rol { get; set; } = "";
        public static string Turno { get; set; } = "";

        /// <summary>
        /// Devuelve true si hay un empleado autenticado.
        /// Útil para guardar con que el window no se abra sin sesión.
        /// </summary>
        public static bool EstaAutenticado => IdEmpleado > 0 && !string.IsNullOrEmpty(Rol);

        /// <summary>
        /// Limpia todos los datos de sesión al cerrar sesión.
        /// </summary>
        public static void CerrarSesion()
        {
            IdEmpleado = 0;
            Nombre = "";
            ApellidoPaterno = "";
            ApellidoMaterno = "";
            NombreCompleto = "";
            Rol = "";
            Turno = "";
        }

        /// <summary>
        /// Devuelve una vista de solo lectura de la sesión actual
        /// que implementa ISesionActual. Útil para pasar a clases
        /// que solo deben leer la sesión, no modificarla.
        /// </summary>
        public static ISesionActual ComoInterfaz() => new SesionSnapshot(
            IdEmpleado, Nombre, ApellidoPaterno, ApellidoMaterno,
            NombreCompleto, Rol, Turno);
    }

    /// <summary>
    /// Snapshot inmutable de la sesión en un momento dado.
    /// Implementa ISesionActual. Se usa para pasar la sesión
    /// a servicios o repositorios sin exponer el estado mutable.
    /// </summary>
    internal sealed class SesionSnapshot : ISesionActual
    {
        public int IdEmpleado { get; }
        public string Nombre { get; }
        public string ApellidoPaterno { get; }
        public string ApellidoMaterno { get; }
        public string NombreCompleto { get; }
        public string Rol { get; }
        public string Turno { get; }
        public bool EstaAutenticado => IdEmpleado > 0 && !string.IsNullOrEmpty(Rol);

        internal SesionSnapshot(int id, string nombre, string ap, string am,
            string nombreCompleto, string rol, string turno)
        {
            IdEmpleado = id;
            Nombre = nombre;
            ApellidoPaterno = ap;
            ApellidoMaterno = am;
            NombreCompleto = nombreCompleto;
            Rol = rol;
            Turno = turno;
        }
    }
}