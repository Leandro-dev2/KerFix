using System.Windows;
using System.Windows.Threading;

namespace KerfixDesktop.Services;

internal static class ActualizacionVista
{
    public static void Activar(FrameworkElement vista, Func<Task> actualizar)
    {
        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        bool ejecutando = false;
        timer.Tick += async (_, _) =>
        {
            if (ejecutando || !vista.IsVisible || !vista.IsLoaded)
                return;
            ejecutando = true;
            try { await actualizar(); }
            finally { ejecutando = false; }
        };
        vista.Loaded += (_, _) => { if (vista.IsVisible) timer.Start(); };
        vista.Unloaded += (_, _) => timer.Stop();
        vista.IsVisibleChanged += (_, _) => { if (vista.IsVisible) timer.Start(); else timer.Stop(); };
    }
}
