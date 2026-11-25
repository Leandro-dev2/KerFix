using System.Globalization;
using System.Net.Http;
using System.Net.Http.Json;
using System.Windows;
using System.Windows.Controls;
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
        }

        public async Task RecargarIngresosAsync()
        {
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
            TxtDia.Text = dia.Total.ToString("C0", Chile);
            TxtSemana.Text = semana.Total.ToString("C0", Chile);
            TxtMes.Text = mes.Total.ToString("C0", Chile);

            var resumen = CmbPeriodo.SelectedIndex switch
            {
                1 => semana,
                2 => mes,
                _ => dia
            };
            TxtPeriodo.Text = $"{resumen.Inicio:dd/MM/yyyy} al {resumen.FinExclusivo.AddDays(-1):dd/MM/yyyy}" +
                $" · Total {resumen.Total.ToString("C0", Chile)}";
            TxtEstado.Text = $"{resumen.CantidadDespachos} despacho(s) · {resumen.CantidadVentas} venta(s). Semana de lunes a domingo." +
                (resumen.CantidadDespachos + resumen.CantidadVentas == 0 ? " Sin ingresos en este período." : "");
            TablaIngresos.ItemsSource = resumen.Dias;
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
