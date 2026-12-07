using System.Threading;
using System.Windows;

namespace POSLicoreria   // ← verifica que coincida con tu namespace
{
    public partial class App : Application
    {
        private Mutex _mutex;

        protected override void OnStartup(StartupEventArgs e)
        {
            _mutex = new Mutex(true, "POSLicoreria_UniqueInstance", out bool esNueva);

            if (!esNueva)
            {
                MessageBox.Show(
                    "El POS ya está abierto en esta computadora.",
                    "Ya en ejecución",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
                Shutdown();
                return;
            }

            base.OnStartup(e);
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _mutex?.ReleaseMutex();
            _mutex?.Dispose();
            base.OnExit(e);
        }
    }
}