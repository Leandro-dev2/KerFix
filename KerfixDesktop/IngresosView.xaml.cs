using System.Globalization;
using System.Net.Http;
using System.Net.Http.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KerfixDesktop.Models;
using KerfixDesktop.Services;

namespace KerfixDesktop
{
    public partial class IngresosView : UserControl
    {
        private readonly HttpClient _httpClient = new()
        {
            BaseAddress = new Uri("https://localhost:7184/")
        };
        private List<Despacho>? _despachos;
        private List<Venta> _ventas = new();
        private bool _cargando;
        private static readonly CultureInfo Chile = CultureInfo.GetCultureInfo("es-CL");

        public IngresosView()
        {
            InitializeComponent();
            FechaReferencia.SelectedDate = DateTime.Today;
            ActualizacionVista.Activar(this, RecargarIngresosAsync);
        }

        public async Task RecargarIngresosAsync()
        {
            if (PanelPorcentajes.Visibility == Visibility.Visible)
            {
                await PanelPorcentajes.RecargarAsync();
                return;
            }
            if (_cargando)
                return;

            _cargando = true;
            BtnActualizar.IsEnabled = false;
            TxtEstado.Text = "Cargando ingresos…";
            try
            {
                _despachos = await _httpClient.GetFromJsonAsync<List<Despacho>>("api/despachos")
                    ?? throw new InvalidOperationException("La API devolvió una respuesta vacía.");
                _ventas = await new VentasApiService(_httpClient).ObtenerVentasAsync();
                ActualizarResumen();
            }
            catch (Exception ex)
            {
                _despachos = null;
                LimpiarResumen();
                TxtEstado.Text = $"No se pudieron cargar los ingresos. {ex.Message}";
            }
            finally
            {
                _cargando = false;
                BtnActualizar.IsEnabled = true;
            }
        }

        private void Filtro_Cambiado(object sender, SelectionChangedEventArgs e)
        {
            if (TxtEstado != null && !_cargando)
                ActualizarResumen();
        }

        private async void Actualizar_Click(object sender, RoutedEventArgs e)
        {
            await RecargarIngresosAsync();
        }

        private void ActualizarResumen()
        {
            if (FechaReferencia.SelectedDate is not DateTime fecha)
            {
                LimpiarResumen();
                TxtEstado.Text = "Selecciona una fecha válida para consultar los ingresos.";
                return;
            }
            if (_despachos == null)
                return;

            var dia = ResumenIngresos.Calcular(_despachos, fecha, PeriodoIngresos.Dia, _ventas);
            var semana = ResumenIngresos.Calcular(_despachos, fecha, PeriodoIngresos.Semana, _ventas);
            var mes = ResumenIngresos.Calcular(_despachos, fecha, PeriodoIngresos.Mes, _ventas);
            TxtDia.Text = dia.CostosPendientes > 0 ? "Pendiente" : dia.Total.ToString("C0", Chile);
            TxtSemana.Text = semana.CostosPendientes > 0 ? "Pendiente" : semana.Total.ToString("C0", Chile);
            TxtMes.Text = mes.CostosPendientes > 0 ? "Pendiente" : mes.Total.ToString("C0", Chile);

            var resumen = CmbPeriodo.SelectedIndex switch
            {
                1 => semana,
                2 => mes,
                _ => dia
            };
            TxtPeriodo.Text = $"{resumen.Inicio:dd/MM/yyyy} al {resumen.FinExclusivo.AddDays(-1):dd/MM/yyyy}" +
                " · Total " + (resumen.CostosPendientes > 0 ? "Pendiente" : resumen.Total.ToString("C0", Chile));
            TxtEstado.Text = $"{resumen.CantidadDespachos} despacho(s) · {resumen.CantidadVentas} venta(s) · " +
                $"{resumen.CantidadDevoluciones} devolución(es). Semana de lunes a domingo." +
                (resumen.CantidadDespachos + resumen.CantidadVentas + resumen.CantidadDevoluciones == 0
                    ? " Sin movimientos en este período." : "");
            if (resumen.CostosPendientes > 0)
                TxtEstado.Text += $" {resumen.CostosPendientes} venta(s) requieren completar su costo histórico en Venta.";
            TablaIngresos.ItemsSource = resumen.Dias;
        }

        private async void Registro_Click(object sender, RoutedEventArgs e)
        {
            MostrarRegistro(true);
            await RecargarIngresosAsync();
        }
        private async void Porcentajes_Click(object sender, RoutedEventArgs e)
        {
            MostrarRegistro(false);
            await PanelPorcentajes.RecargarAsync(true);
        }
        private void MostrarRegistro(bool registro)
        {
            FiltrosRegistro.Visibility = TarjetasRegistro.Visibility = ResumenRegistro.Visibility =
                TablaRegistro.Visibility = registro ? Visibility.Visible : Visibility.Collapsed;
            PanelPorcentajes.Visibility = registro ? Visibility.Collapsed : Visibility.Visible;
            var azul = new SolidColorBrush(Color.FromRgb(8, 102, 204));
            BtnRegistro.Background = registro ? azul : Brushes.White;
            BtnRegistro.Foreground = registro ? Brushes.White : new SolidColorBrush(Color.FromRgb(18, 34, 68));
            BtnPorcentajes.Background = registro ? Brushes.White : azul;
            BtnPorcentajes.Foreground = registro ? new SolidColorBrush(Color.FromRgb(18, 34, 68)) : Brushes.White;
        }

        private void LimpiarResumen()
        {
            TxtDia.Text = "—";
            TxtSemana.Text = "—";
            TxtMes.Text = "—";
            TxtPeriodo.Text = "";
            TablaIngresos.ItemsSource = null;
        }
    }
}
