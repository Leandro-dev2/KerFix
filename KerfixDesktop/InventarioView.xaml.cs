
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using KerfixDesktop.Services;

namespace KerfixDesktop
{
    public partial class InventarioView : UserControl
    {
        private readonly HttpClient _httpClient;
        private readonly InventarioApiService _inventarioApiService;

        private readonly ObservableCollection<Repuesto> repuestos = new();
        private ICollectionView vistaRepuestos;

        private string categoriaActual = "Todo";
        private bool mostrandoVentas;

        public event EventHandler? SolicitarNuevoRepuesto;
        public event Action<Repuesto>? SolicitarEditarRepuesto;

        public InventarioView()
        {
            InitializeComponent();

            _httpClient = new HttpClient
            {
                BaseAddress = new Uri("https://localhost:7184/")
            };

            _inventarioApiService =
                new InventarioApiService(_httpClient);

            vistaRepuestos = CollectionViewSource
                .GetDefaultView(repuestos);

            vistaRepuestos.Filter = FiltrarRepuesto;
            TablaInventario.ItemsSource = vistaRepuestos;

            Loaded += InventarioView_Loaded;

            ActualizarTotal();
        }

        // CARGAR INVENTARIO DESDE API
        private async void InventarioView_Loaded(
            object sender, RoutedEventArgs e)
        {
            try
            {
                await RecargarInventarioAsync();
            }
            catch (Exception ex)
            {
                Avisos.Show(
                    $"Error al cargar el inventario:\n{ex.Message}",
                    "KerFix Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        public async Task RecargarInventarioAsync()
        {
            if (mostrandoVentas)
            {
                await PanelProductosVenta.RecargarAsync();
                return;
            }

            var datos =
                await _inventarioApiService.ObtenerRepuestosAsync();

            repuestos.Clear();

            foreach (var item in datos.OrderBy(r => r.Id))
            {
                repuestos.Add(new Repuesto
                {
                    Id = item.Id,
                    TipoRepuesto = item.TipoRepuesto ?? "",
                    Especificacion = item.Especificacion ?? "",
                    Capacidad = item.Capacidad ?? "",
                    Cantidad = item.Cantidad,
                    Precio = item.Precio,
                    PrecioCompra = item.PrecioCompra,
                    Categoria = ObtenerCategoria(
                        item.TipoRepuesto ?? "")
                });
            }

            vistaRepuestos.Refresh();
            ActualizarTotal();
        }

        // NORMALIZAR CATEGORÍAS
        private static string NormalizarTipo(string? tipo)
        {
            string valor = (tipo ?? "")
                .Trim()
                .ToLowerInvariant();

            return valor switch
            {
                "ram" => "RAM",
                "memoria ram" => "RAM",
                "memoria" => "RAM",

                "almacenamiento" => "Almacenamiento",
                "disco sólido" => "Almacenamiento",
                "disco solido" => "Almacenamiento",
                "disco duro" => "Almacenamiento",
                "ssd" => "Almacenamiento",
                "hdd" => "Almacenamiento",
                "nvme" => "Almacenamiento",

                "placa" => "Placa",
                "placas" => "Placa",
                "placa wi-fi" => "Placa",
                "placa wifi" => "Placa",
                "placa madre" => "Placa",

                "diverso" => "Vario",
                "varios" => "Vario",
                "vario" => "Vario",
                "todo" => "Todo",

                _ => tipo ?? "Vario"
            };
        }

        private static string ObtenerCategoria(string tipo)
        {
            string categoria = NormalizarTipo(tipo);

            if (categoria == "RAM" ||
                categoria == "Almacenamiento" ||
                categoria == "Placa")
            {
                return categoria;
            }

            return "Vario";
        }

        // CONTADOR: SUMA DE TODAS LAS UNIDADES
        private void ActualizarTotal()
        {
            TxtTotalRepuestos.Text = repuestos
                .Sum(r => r.Cantidad)
                .ToString();
        }

        // FILTROS
        private bool FiltrarRepuesto(object objeto)
        {
            if (objeto is not Repuesto repuesto)
                return false;

            string busqueda = TxtBuscar?.Text.Trim() ?? "";

            bool coincideCategoria =
                categoriaActual == "Todo" ||
                NormalizarTipo(repuesto.Categoria) ==
                NormalizarTipo(categoriaActual);

            bool coincideBusqueda =
                string.IsNullOrWhiteSpace(busqueda) ||
                repuesto.Id.ToString().Contains(busqueda) ||
                repuesto.TipoRepuesto.Contains(
                    busqueda,
                    StringComparison.OrdinalIgnoreCase) ||
                repuesto.Especificacion.Contains(
                    busqueda,
                    StringComparison.OrdinalIgnoreCase) ||
                repuesto.Capacidad.Contains(
                    busqueda,
                    StringComparison.OrdinalIgnoreCase);

            return coincideCategoria && coincideBusqueda;
        }

        private void TxtBuscar_TextChanged(
            object sender, TextChangedEventArgs e)
        {
            vistaRepuestos?.Refresh();
        }

        private void BtnFiltrar_Click(
            object sender, RoutedEventArgs e)
        {
            if (BtnFiltrar.ContextMenu != null)
            {
                BtnFiltrar.ContextMenu.PlacementTarget =
                    BtnFiltrar;

                BtnFiltrar.ContextMenu.IsOpen = true;
            }
        }

        private void Filtro_Click(
            object sender, RoutedEventArgs e)
        {
            if (sender is MenuItem opcion)
            {
                categoriaActual = NormalizarTipo(
                    opcion.Tag?.ToString() ?? "Todo");

                TxtFiltroActual.Text =
                    "Mostrando: " + categoriaActual;

                vistaRepuestos.Refresh();
            }
        }

        // PESTAÑAS
        private async void BtnRepuestos_Click(
            object sender, RoutedEventArgs e)
        {
            MostrarPestana(false);
            await RecargarPestanaAsync();
        }

        private async void BtnVentas_Click(
            object sender, RoutedEventArgs e)
        {
            MostrarPestana(true);
            await RecargarPestanaAsync();
        }

        private void MostrarPestana(bool ventas)
        {
            mostrandoVentas = ventas;
            ResumenRepuestos.Visibility = ventas ? Visibility.Collapsed : Visibility.Visible;
            FiltrosRepuestos.Visibility = ResumenRepuestos.Visibility;
            ListaRepuestos.Visibility = ResumenRepuestos.Visibility;
            PanelProductosVenta.Visibility = ventas ? Visibility.Visible : Visibility.Collapsed;
            var azul = new SolidColorBrush(Color.FromRgb(8, 102, 204));
            var oscuro = new SolidColorBrush(Color.FromRgb(18, 34, 68));
            BtnVentas.Background = ventas ? azul : Brushes.White;
            BtnVentas.Foreground = ventas ? Brushes.White : oscuro;
            BtnRepuestos.Background = ventas ? Brushes.White : azul;
            BtnRepuestos.Foreground = ventas ? oscuro : Brushes.White;
        }

        private async Task RecargarPestanaAsync()
        {
            try { await RecargarInventarioAsync(); }
            catch (Exception ex)
            {
                Avisos.Show($"No se pudo actualizar el inventario.\n{ex.Message}",
                    "KerFix Manager", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        // NUEVO REPUESTO
        private void NuevoRepuesto_Click(
            object sender, RoutedEventArgs e)
        {
            SolicitarNuevoRepuesto?.Invoke(
                this, EventArgs.Empty);
        }

        // EDITAR REPUESTO
        private void EditarRepuesto_Click(
            object sender, RoutedEventArgs e)
        {
            if (sender is Button boton &&
                boton.Tag is Repuesto repuesto)
            {
                SolicitarEditarRepuesto?.Invoke(repuesto);
            }
        }

        // COMPATIBILIDAD CON CÓDIGO ANTERIOR
        public void ActualizarRepuestoLocal(
            DatosRepuestoEventArgs datos)
        {
            // Actualmente se guarda mediante la API.
        }

        // ELIMINAR REPUESTO
        private async void EliminarRepuesto_Click(
            object sender, RoutedEventArgs e)
        {
            if (sender is not Button boton ||
                boton.Tag is not Repuesto repuesto)
            {
                return;
            }

            var confirmacion = Avisos.Show(
                $"¿Deseas eliminar el repuesto?\n\n" +
                $"ID: {repuesto.Id}\n" +
                $"Tipo: {repuesto.TipoRepuesto}\n" +
                $"Especificación: {repuesto.Especificacion}\n" +
                $"Capacidad: {repuesto.Capacidad}\n\n" +
                "Esta acción no se puede deshacer.",
                "Confirmar eliminación",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (confirmacion != MessageBoxResult.Yes)
                return;

            try
            {
                boton.IsEnabled = false;

                await _inventarioApiService
                    .EliminarRepuestoAsync(repuesto.Id);

                await RecargarInventarioAsync();

                Avisos.Show(
                    "Repuesto eliminado correctamente.",
                    "KerFix Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                Avisos.Show(
                    $"No se pudo eliminar el repuesto:\n{ex.Message}",
                    "KerFix Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                boton.IsEnabled = true;
            }
        }
    }

    // MODELO DE LA INTERFAZ
    public class Repuesto
    {
        public int Id { get; set; }
        public string TipoRepuesto { get; set; } = "";
        public string Especificacion { get; set; } = "";
        public string Capacidad { get; set; } = "";
        public string Categoria { get; set; } = "";
        public int Cantidad { get; set; }
        public decimal Precio { get; set; }
        public decimal? PrecioCompra { get; set; }
    }
}
