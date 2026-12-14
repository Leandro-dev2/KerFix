using System.Globalization;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using KerfixDesktop.Services;

namespace KerfixDesktop;

public partial class PorcentajesView : UserControl
{
    private readonly VentasApiService api = new(new HttpClient { BaseAddress = new Uri("https://localhost:7184/") });
    private int version;
    private bool cargando;
    private static string Dinero(decimal? valor) => valor?.ToString("C0", CultureInfo.GetCultureInfo("es-CL")) ?? "Pendiente";
    public PorcentajesView() { InitializeComponent(); }
    public async Task RecargarAsync(bool forzar = false)
    {
        if (cargando && !forzar) return;
        int actual = ++version;
        cargando = true;
        BtnActualizar.IsEnabled = false;
        try
        {
            var resumen = await api.ObtenerResumenAsync(Periodo.Anio, Periodo.Mes);
            if (actual != version) return;
            TxtDisponible.Text = "Ingresos disponibles del mes: " + Dinero(resumen.IngresosDisponibles);
            TxtReserva.Text = $"Ingresos confirmados {Dinero(resumen.IngresosConfirmados)} · Reserva de impuestos {Dinero(resumen.ReservaImpuestos)}";
            TxtSueldo.Text = Dinero(resumen.Sueldo);
            TxtGastos.Text = Dinero(resumen.GastosOperativos);
            TxtReinversion.Text = Dinero(resumen.Reinversion);
            TxtEstado.Text = resumen.Pendientes > 0
                ? $"{resumen.Pendientes} venta(s) pendientes de costo. Completa su costo real en el historial de Venta para calcular el reparto."
                : resumen.IngresosConfirmados - resumen.ReservaImpuestos < 0
                    ? "El período presenta saldo negativo. El dinero disponible para repartir es cero."
                    : "Distribución calculada sobre los ingresos disponibles del período.";
        }
        catch (Exception ex)
        {
            if (actual != version) return;
            TxtDisponible.Text = "Ingresos disponibles: —";
            TxtSueldo.Text = TxtGastos.Text = TxtReinversion.Text = "—";
            TxtReserva.Text = "";
            TxtEstado.Text = $"No se pudo actualizar el período. {ex.Message}";
        }
        finally
        {
            if (actual == version) { cargando = false; BtnActualizar.IsEnabled = true; }
        }
    }
    private async void Periodo_Cambiado(object? sender, EventArgs e) => await RecargarAsync(true);
    private async void Actualizar_Click(object sender, RoutedEventArgs e) => await RecargarAsync(true);
}
