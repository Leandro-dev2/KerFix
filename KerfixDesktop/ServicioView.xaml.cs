
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using KerfixDesktop.Models;
using KerfixDesktop.Services;

namespace KerfixDesktop
{
    public partial class ServicioView : UserControl
    {
        private readonly HttpClient _httpClient;
        private readonly ServicioApiService _servicioApiService;

        private readonly ObservableCollection<Servicio> servicios = new();
        private ICollectionView? vistaServicios;

        private Servicio? servicioEditando;
        private bool modoEdicion = false;
        private bool guardando = false;

        private static readonly CultureInfo CulturaChile =
            CultureInfo.GetCultureInfo("es-CL");

        public ServicioView()
        {
            InitializeComponent();

            _httpClient = new HttpClient
            {
                BaseAddress = new Uri("https://localhost:7184/")
            };

            _servicioApiService = new ServicioApiService(_httpClient);

            vistaServicios = CollectionViewSource
                .GetDefaultView(servicios);

            vistaServicios.Filter = FiltrarServicio;

            TablaServicios.ItemsSource = vistaServicios;

            ActualizarContadores();

            Loaded += ServicioView_Loaded;
        }

        // ========================================
        // CARGAR SERVICIOS DESDE LA API
        // ========================================

        private async void ServicioView_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            try
            {
                await RecargarServiciosAsync();
            }
            catch (Exception ex)
            {
                MostrarError(
                    "No se pudieron cargar los servicios.",
                    ex);
            }
        }

        public async Task RecargarServiciosAsync()
        {
            var serviciosApi =
                await _servicioApiService.ObtenerServiciosAsync();

            int? idSeleccionado =
                (TablaServicios.SelectedItem as Servicio)?.Id;

            servicios.Clear();

            foreach (var servicio in serviciosApi.OrderBy(s => s.Id))
            {
                servicios.Add(servicio);
            }

            vistaServicios?.Refresh();

            ActualizarContadores();

            var visibles = vistaServicios?
                .Cast<Servicio>()
                .ToList();

            TablaServicios.SelectedItem =
                visibles?.FirstOrDefault(s => s.Id == idSeleccionado)
                ?? visibles?.FirstOrDefault();

            ActualizarDetalle();
        }

        // ========================================
        // CONTADORES
        // ========================================

        private void ActualizarContadores()
        {
            TxtTotalServicios.Text = servicios.Count.ToString();
            ActualizarCantidadMostrada();
        }

        private void ActualizarCantidadMostrada()
        {
            if (vistaServicios == null)
                return;

            int cantidad = vistaServicios
                .Cast<Servicio>()
                .Count();

            TxtMostrandoServicios.Text =
                $"Mostrando: {cantidad} servicios";
        }

        // ========================================
        // BUSCADOR
        // ========================================

        private bool FiltrarServicio(object objeto)
        {
            if (objeto is not Servicio servicio)
                return false;

            string busqueda =
                TxtBuscarServicio.Text.Trim();

            return string.IsNullOrWhiteSpace(busqueda)
                || servicio.Tipo.Contains(
                    busqueda,
                    StringComparison.OrdinalIgnoreCase)
                || (servicio.Descripcion?.Contains(
                    busqueda,
                    StringComparison.OrdinalIgnoreCase) ?? false);
        }

        private void TxtBuscarServicio_TextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            if (vistaServicios == null)
                return;

            ActualizarVista();
        }

        private void ActualizarVista()
        {
            if (vistaServicios == null)
                return;

            vistaServicios.Refresh();

            ActualizarCantidadMostrada();

            var visibles = vistaServicios
                .Cast<Servicio>()
                .ToList();

            if (TablaServicios.SelectedItem is not Servicio seleccionado
                || !visibles.Contains(seleccionado))
            {
                TablaServicios.SelectedItem =
                    visibles.FirstOrDefault();
            }

            ActualizarDetalle();
        }

        // ========================================
        // SELECCIONAR SERVICIO
        // ========================================

        private void TablaServicios_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (TxtDetalleId == null)
                return;

            ActualizarDetalle();

            if (PanelFormulario.Visibility != Visibility.Visible)
            {
                MostrarDetalle();
            }
        }

        private void ActualizarDetalle()
        {
            if (TablaServicios.SelectedItem is not Servicio servicio)
            {
                TxtDetalleId.Text = "-";
                TxtDetalleTipo.Text = "Selecciona un servicio";
                TxtDetalleDescripcion.Text = "-";
                TxtDetalleValor.Text = "-";
                return;
            }

            TxtDetalleId.Text = servicio.Id.ToString();
            TxtDetalleTipo.Text = servicio.Tipo;

            TxtDetalleDescripcion.Text =
                string.IsNullOrWhiteSpace(servicio.Descripcion)
                    ? "Sin descripción"
                    : servicio.Descripcion;

            TxtDetalleValor.Text =
                FormatearPrecio(servicio.Valor);
        }

        private static string FormatearPrecio(decimal valor)
        {
            return "$" + valor.ToString("N0", CulturaChile);
        }

        // ========================================
        // MOSTRAR DETALLE
        // ========================================

        private void MostrarDetalle()
        {
            PanelFormulario.Visibility = Visibility.Collapsed;
            PanelDetalle.Visibility = Visibility.Visible;

            ActualizarDetalle();
        }

        // ========================================
        // NUEVO SERVICIO
        // ========================================

        private void NuevoServicio_Click(
            object sender,
            RoutedEventArgs e)
        {
            modoEdicion = false;
            servicioEditando = null;

            TxtTituloFormulario.Text = "Nuevo servicio";
            BtnGuardarServicio.Content = "Guardar servicio";

            TxtNombreServicio.Clear();
            TxtDescripcionServicio.Clear();
            TxtValorServicio.Clear();

            PanelDetalle.Visibility = Visibility.Collapsed;
            PanelFormulario.Visibility = Visibility.Visible;

            Secciones.Mostrar(true);
            TxtNombreServicio.Focus();
        }

        // ========================================
        // EDITAR SERVICIO
        // ========================================

        private void EditarServicio_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (sender is Button boton &&
                boton.Tag is Servicio servicio)
            {
                PrepararEdicion(servicio);
            }
        }

        private void EditarSeleccionado_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (TablaServicios.SelectedItem is Servicio servicio)
            {
                PrepararEdicion(servicio);
            }
        }

        private void PrepararEdicion(Servicio servicio)
        {
            modoEdicion = true;
            servicioEditando = servicio;

            TablaServicios.SelectedItem = servicio;

            TxtTituloFormulario.Text = "Editar servicio";
            BtnGuardarServicio.Content = "Guardar cambios";

            TxtNombreServicio.Text = servicio.Tipo;
            TxtDescripcionServicio.Text =
                servicio.Descripcion ?? "";

            TxtValorServicio.Text =
                servicio.Valor.ToString("0.##", CulturaChile);

            PanelDetalle.Visibility = Visibility.Collapsed;
            PanelFormulario.Visibility = Visibility.Visible;

            Secciones.Mostrar(true);
            TxtNombreServicio.Focus();
        }

        // ========================================
        // VALIDAR NÚMEROS
        // ========================================

        private void SoloNumeros(
            object sender,
            TextCompositionEventArgs e)
        {
            e.Handled = !e.Text.All(char.IsDigit);
        }

        // ========================================
        // GUARDAR SERVICIO EN LA API
        // ========================================

        private async void GuardarServicio_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (guardando)
                return;

            string nombre = TxtNombreServicio.Text.Trim();
            string descripcion =
                TxtDescripcionServicio.Text.Trim();

            if (string.IsNullOrWhiteSpace(nombre))
            {
                Aviso("Ingresa el nombre del servicio.");
                return;
            }

            if (string.IsNullOrWhiteSpace(descripcion))
            {
                Aviso("Ingresa la descripción del servicio.");
                return;
            }

            if (!decimal.TryParse(
                    TxtValorServicio.Text,
                    NumberStyles.Number,
                    CulturaChile,
                    out decimal valor) || valor < 0)
            {
                Aviso("Ingresa un valor válido.");
                return;
            }

            var servicio = new Servicio
            {
                Tipo = nombre,
                Descripcion = descripcion,
                Valor = valor
            };

            try
            {
                guardando = true;
                BtnGuardarServicio.IsEnabled = false;

                int idGuardado;
                string mensaje;

                if (modoEdicion && servicioEditando != null)
                {
                    idGuardado = servicioEditando.Id;
                    servicio.Id = idGuardado;

                    await _servicioApiService.ActualizarServicioAsync(
                        idGuardado,
                        servicio);

                    mensaje = "Servicio actualizado correctamente.";
                }
                else
                {
                    var creado =
                        await _servicioApiService.CrearServicioAsync(servicio);

                    idGuardado = creado.Id;
                    mensaje = "Servicio creado correctamente.";
                }

                await RecargarServiciosAsync();

                TablaServicios.SelectedItem =
                    servicios.FirstOrDefault(s => s.Id == idGuardado);

                modoEdicion = false;
                servicioEditando = null;

                MostrarDetalle();

                Avisos.Show(
                    mensaje,
                    "KerFix Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MostrarError(
                    "No se pudo guardar el servicio.",
                    ex);
            }
            finally
            {
                guardando = false;
                BtnGuardarServicio.IsEnabled = true;
            }
        }

        // ========================================
        // CANCELAR FORMULARIO
        // ========================================

        private void Cancelar_Click(
            object sender,
            RoutedEventArgs e)
        {
            modoEdicion = false;
            servicioEditando = null;

            MostrarDetalle();
        }

        // ========================================
        // ELIMINAR SERVICIO
        // ========================================

        private async void EliminarServicio_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (sender is Button boton &&
                boton.Tag is Servicio servicio)
            {
                await EliminarServicioAsync(servicio);
            }
        }

        private async void EliminarSeleccionado_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (TablaServicios.SelectedItem is Servicio servicio)
            {
                await EliminarServicioAsync(servicio);
            }
        }

        private async Task EliminarServicioAsync(Servicio servicio)
        {
            var respuesta = Avisos.Show(
                $"¿Eliminar el servicio \"{servicio.Tipo}\"?\n\n" +
                "Esta acción no se puede deshacer.",
                "Confirmar eliminación",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (respuesta != MessageBoxResult.Yes)
                return;

            try
            {
                await _servicioApiService.EliminarServicioAsync(
                    servicio.Id);

                await RecargarServiciosAsync();

                MostrarDetalle();

                Avisos.Show(
                    "Servicio eliminado correctamente.",
                    "KerFix Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MostrarError(
                    "No se pudo eliminar el servicio.",
                    ex);
            }
        }

        // ========================================
        // AVISOS
        // ========================================

        private void Aviso(string mensaje)
        {
            Avisos.Show(
                mensaje,
                "KerFix Manager",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }

        private void MostrarError(string mensaje, Exception ex)
        {
            Avisos.Show(
                $"{mensaje}\n\n{ex.Message}",
                "KerFix Manager",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }
}
