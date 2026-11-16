
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using KerfixDesktop.Models;
using KerfixDesktop.Services;

namespace KerfixDesktop
{
    public partial class RegistroView : UserControl
    {
        private readonly HttpClient _httpClient;
        private readonly RegistroApiService _registroApiService;
        private readonly ClienteApiService _clienteApiService;

        private ObservableCollection<RegistroDemo> registros = new();
        private ICollectionView vistaRegistros;
        private string filtroActual = "Todos";

        private readonly Dictionary<int, Registro> registrosPorId = new();

        public RegistroView()
        {
            InitializeComponent();

            _httpClient = new HttpClient
            {
                BaseAddress = new Uri("https://localhost:7184/")
            };

            _registroApiService = new RegistroApiService(_httpClient);
            _clienteApiService = new ClienteApiService(_httpClient);

            vistaRegistros = CollectionViewSource
                .GetDefaultView(registros);

            vistaRegistros.Filter = FiltrarRegistro;
            TablaRegistros.ItemsSource = vistaRegistros;

            Loaded += RegistroView_Loaded;
            ActualizarEstadisticas();
        }

        // ========================================
        // CARGAR REGISTROS
        // ========================================

        private async void RegistroView_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            try
            {
                await RecargarRegistrosAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Error al cargar los registros:\n{ex.Message}",
                    "KerFix Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        public async Task RecargarRegistrosAsync()
        {
            var registrosApi =
                await _registroApiService.ObtenerRegistrosAsync();

            var clientesApi =
                await _clienteApiService.ObtenerClientesAsync();

            var clientesPorId = clientesApi.ToDictionary(c => c.Id);

            registros.Clear();
            registrosPorId.Clear();

            foreach (var registro in registrosApi)
            {
                registrosPorId[registro.Id] = registro;

                clientesPorId.TryGetValue(
                    registro.IdCliente,
                    out var cliente);

                registros.Add(new RegistroDemo
                {
                    Id = registro.Id,
                    Cliente = cliente?.Nombre ?? "Cliente no encontrado",
                    Telefono = cliente?.Telefono ?? "",
                    FechaRecepcion = registro.FechaRecepcion,
                    Tipo = registro.Tipo,
                    Marca = registro.Marca ?? "",
                    Modelo = registro.Modelo ?? "",
                    Serie = registro.Serie,
                    DiagnosticoCliente = registro.DiagnosticoCliente,
                    Estado = EstadoVisible(registro.Estado),
                    Actualizaciones = new()
                });
            }

            ActualizarEstadisticas();
            ActualizarVista();
        }

        // ========================================
        // NORMALIZAR ESTADO PARA LA INTERFAZ
        // ========================================

        private static string EstadoVisible(string? estado)
        {
            return string.Equals(
                estado?.Trim(),
                "En revision",
                StringComparison.OrdinalIgnoreCase)
                ? "En revisión"
                : estado?.Trim() ?? "";
        }

        // ========================================
        // ESTADÍSTICAS
        // ========================================

        private void ActualizarEstadisticas()
        {
            TxtPendientes.Text = registros.Count(r =>
                string.Equals(
                    EstadoVisible(r.Estado),
                    "Pendiente",
                    StringComparison.OrdinalIgnoreCase)
            ).ToString();

            TxtEnReparacion.Text = registros.Count(r =>
                string.Equals(
                    EstadoVisible(r.Estado),
                    "En revisión",
                    StringComparison.OrdinalIgnoreCase)
            ).ToString();

            ActualizarCantidadMostrada();
        }

        private void ActualizarCantidadMostrada()
        {
            int cantidad = vistaRegistros
                .Cast<object>()
                .Count();

            TxtMostrandoRegistros.Text =
                $"Mostrando: {cantidad} registros";
        }

        // ========================================
        // BUSCADOR Y FILTRO
        // ========================================

        private bool FiltrarRegistro(object objeto)
        {
            if (objeto is not RegistroDemo registro)
                return false;

            string busqueda = TxtBuscarRegistro.Text.Trim();

            bool coincideBusqueda =
                string.IsNullOrWhiteSpace(busqueda) ||
                registro.Id.ToString().Contains(busqueda) ||
                registro.Cliente.Contains(
                    busqueda, StringComparison.OrdinalIgnoreCase) ||
                registro.Tipo.Contains(
                    busqueda, StringComparison.OrdinalIgnoreCase) ||
                registro.Marca.Contains(
                    busqueda, StringComparison.OrdinalIgnoreCase) ||
                registro.Modelo.Contains(
                    busqueda, StringComparison.OrdinalIgnoreCase) ||
                registro.DiagnosticoCliente.Contains(
                    busqueda, StringComparison.OrdinalIgnoreCase);

            bool coincideEstado =
                filtroActual == "Todos" ||
                string.Equals(
                    EstadoVisible(registro.Estado),
                    EstadoVisible(filtroActual),
                    StringComparison.OrdinalIgnoreCase);

            return coincideBusqueda && coincideEstado;
        }

        private void TxtBuscarRegistro_TextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            if (vistaRegistros == null)
                return;

            ActualizarVista();
        }

        private void BtnFiltrarRegistro_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (BtnFiltrarRegistro.ContextMenu != null)
            {
                BtnFiltrarRegistro.ContextMenu.PlacementTarget =
                    BtnFiltrarRegistro;

                BtnFiltrarRegistro.ContextMenu.IsOpen = true;
            }
        }

        private void FiltroRegistro_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (sender is MenuItem opcion)
            {
                filtroActual = opcion.Tag?.ToString() ?? "Todos";
                ActualizarVista();
            }
        }

        private void ActualizarVista()
        {
            vistaRegistros.Refresh();
            ActualizarCantidadMostrada();

            if (TablaRegistros.SelectedItem == null)
            {
                TablaRegistros.SelectedItem = vistaRegistros
                    .Cast<RegistroDemo>()
                    .FirstOrDefault();
            }

            ActualizarDetalle(
                TablaRegistros.SelectedItem as RegistroDemo);
        }

        // ========================================
        // SELECCIÓN Y DETALLES
        // ========================================

        private void TablaRegistros_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (TxtDetalleCliente == null)
                return;

            ActualizarDetalle(
                TablaRegistros.SelectedItem as RegistroDemo);
        }

        private void ActualizarDetalle(RegistroDemo? registro)
        {
            if (registro == null)
            {
                TxtIdDetalle.Text = "-";
                TxtDetalleCliente.Text = "Selecciona un registro";
                TxtDetalleTelefono.Text = "-";
                TxtDetalleFecha.Text = "-";
                TxtDetalleTipo.Text = "-";
                TxtDetalleMarca.Text = "-";
                TxtDetalleModelo.Text = "-";
                TxtDetalleSerie.Text = "-";
                TxtDetalleDiagnostico.Text = "-";
                TxtDetalleEstado.Text = "-";

                ListaActualizaciones.ItemsSource = null;
                TxtSinActualizaciones.Visibility = Visibility.Visible;
                return;
            }

            TxtIdDetalle.Text = $"R-{registro.Id:0000}";
            TxtDetalleCliente.Text = registro.Cliente;
            TxtDetalleTelefono.Text = registro.Telefono;
            TxtDetalleFecha.Text =
                registro.FechaRecepcion.ToString("dd/MM/yyyy");

            TxtDetalleTipo.Text = registro.Tipo;
            TxtDetalleMarca.Text = registro.Marca;
            TxtDetalleModelo.Text = registro.Modelo;
            TxtDetalleSerie.Text = registro.Serie;
            TxtDetalleDiagnostico.Text = registro.DiagnosticoCliente;
            TxtDetalleEstado.Text = registro.Estado;

            var recientes = registro.Actualizaciones
                .OrderByDescending(a => a.Fecha)
                .Take(4)
                .ToList();

            ListaActualizaciones.ItemsSource = recientes;

            TxtSinActualizaciones.Visibility =
                recientes.Count == 0
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }

        // ========================================
        // NUEVO REGISTRO
        // ========================================

        public event EventHandler? SolicitarNuevoRegistro;

        private void NuevoRegistro_Click(
            object sender,
            RoutedEventArgs e)
        {
            SolicitarNuevoRegistro?.Invoke(this, EventArgs.Empty);
        }

        // ========================================
        // EDITAR REGISTRO
        // ========================================

        private void EditarRegistro_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (sender is not Button boton ||
                boton.Tag is not RegistroDemo seleccionado ||
                !registrosPorId.TryGetValue(
                    seleccionado.Id, out var original))
            {
                return;
            }

            var ventana = new Window
            {
                Title = $"Editar registro R-{original.Id:0000}",
                Width = 480,
                Height = 620,
                MinWidth = 420,
                MinHeight = 500,
                WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ResizeMode = ResizeMode.CanResize,
                Background = Brushes.White,
                Owner = Window.GetWindow(this)
            };

            var contenido = new StackPanel
            {
                Margin = new Thickness(22)
            };

            void AgregarTitulo(string titulo)
            {
                contenido.Children.Add(new TextBlock
                {
                    Text = titulo,
                    FontWeight = FontWeights.SemiBold,
                    Margin = new Thickness(0, 10, 0, 5),
                    Foreground = Brushes.DarkSlateGray
                });
            }

            TextBox AgregarCampo(
                string titulo,
                string valor,
                bool multilinea = false)
            {
                AgregarTitulo(titulo);

                var campo = new TextBox
                {
                    Text = valor,
                    Padding = new Thickness(8),
                    MinHeight = multilinea ? 85 : 34,
                    TextWrapping = multilinea
                        ? TextWrapping.Wrap
                        : TextWrapping.NoWrap,
                    AcceptsReturn = multilinea,
                    VerticalScrollBarVisibility = multilinea
                        ? ScrollBarVisibility.Auto
                        : ScrollBarVisibility.Disabled
                };

                contenido.Children.Add(campo);
                return campo;
            }

            contenido.Children.Add(new TextBlock
            {
                Text = $"Cliente: {seleccionado.Cliente}  |  " +
                       $"Fecha: {original.FechaRecepcion:dd/MM/yyyy}",
                TextWrapping = TextWrapping.Wrap,
                Foreground = Brushes.Gray
            });

            var tipo = AgregarCampo(
                "Tipo de equipo", original.Tipo ?? "");

            var marca = AgregarCampo(
                "Marca", original.Marca ?? "");

            var modelo = AgregarCampo(
                "Modelo", original.Modelo ?? "");

            var serie = AgregarCampo(
                "Número de serie", original.Serie ?? "");

            var diagnostico = AgregarCampo(
                "Diagnóstico del cliente",
                original.DiagnosticoCliente ?? "",
                true);

            AgregarTitulo("Estado");

            var estado = new ComboBox
            {
                MinHeight = 34
            };

            estado.Items.Add("Pendiente");
            estado.Items.Add("En revisión");
            estado.Items.Add("Completado");

            estado.SelectedItem = EstadoVisible(original.Estado);

            if (estado.SelectedIndex < 0)
                estado.SelectedIndex = 0;

            contenido.Children.Add(estado);

            var acciones = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                HorizontalAlignment = HorizontalAlignment.Right,
                Margin = new Thickness(0, 20, 0, 0)
            };

            var cancelar = new Button
            {
                Content = "Cancelar",
                Width = 95,
                Height = 36,
                Margin = new Thickness(0, 0, 10, 0)
            };

            cancelar.Click += (s, ev) => ventana.Close();

            var guardar = new Button
            {
                Content = "Guardar cambios",
                Width = 140,
                Height = 36,
                Background = new SolidColorBrush(
                    Color.FromRgb(8, 102, 204)),
                Foreground = Brushes.White
            };

            guardar.Click += async (s, ev) =>
            {
                if (string.IsNullOrWhiteSpace(tipo.Text) ||
                    string.IsNullOrWhiteSpace(diagnostico.Text))
                {
                    MessageBox.Show(
                        "Completa el tipo de equipo y el diagnóstico.",
                        "KerFix Manager",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }

                guardar.IsEnabled = false;

                try
                {
                    var actualizado = new Registro
                    {
                        Id = original.Id,
                        IdCliente = original.IdCliente,
                        FechaRecepcion = original.FechaRecepcion,
                        Tipo = tipo.Text.Trim(),
                        Marca = marca.Text.Trim(),
                        Modelo = modelo.Text.Trim(),
                        Serie = serie.Text.Trim(),
                        DiagnosticoCliente = diagnostico.Text.Trim(),
                        Estado = estado.SelectedItem?.ToString()
                            ?? original.Estado
                    };

                    await _registroApiService
                        .ActualizarRegistroAsync(
                            original.Id, actualizado);

                    ventana.Close();

                    await RecargarRegistrosAsync();

                    MessageBox.Show(
                        "Registro actualizado correctamente.",
                        "KerFix Manager",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        $"No se pudo actualizar el registro:\n{ex.Message}",
                        "KerFix Manager",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                }
                finally
                {
                    guardar.IsEnabled = true;
                }
            };

            acciones.Children.Add(cancelar);
            acciones.Children.Add(guardar);
            contenido.Children.Add(acciones);

            ventana.Content = new ScrollViewer
            {
                Content = contenido,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto
            };

            ventana.ShowDialog();
        }

        // ========================================
        // ELIMINAR REGISTRO
        // ========================================

        private async void EliminarRegistro_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (sender is not Button boton ||
                boton.Tag is not RegistroDemo registro)
            {
                return;
            }

            var confirmacion = MessageBox.Show(
                $"¿Deseas eliminar el registro N.º {registro.Id}?\n\n" +
                $"Cliente: {registro.Cliente}\n" +
                $"Equipo: {registro.Tipo} {registro.Marca} {registro.Modelo}\n\n" +
                "Esta acción no se puede deshacer.",
                "Confirmar eliminación",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (confirmacion != MessageBoxResult.Yes)
                return;

            try
            {
                boton.IsEnabled = false;

                await _registroApiService
                    .EliminarRegistroAsync(registro.Id);

                await RecargarRegistrosAsync();

                MessageBox.Show(
                    "Registro eliminado correctamente.",
                    "KerFix Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (HttpRequestException ex)
            {
                MessageBox.Show(
                    $"Error al eliminar el registro:\n{ex.Message}",
                    "KerFix Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Error inesperado:\n{ex.Message}",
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

    // ========================================
    // MODELOS TEMPORALES
    // ========================================

    public class RegistroDemo
    {
        public int Id { get; set; }

        public string Cliente { get; set; } = "";
        public string Telefono { get; set; } = "";

        public DateTime FechaRecepcion { get; set; }

        public string Tipo { get; set; } = "";
        public string Marca { get; set; } = "";
        public string Modelo { get; set; } = "";
        public string Serie { get; set; } = "";

        public string DiagnosticoCliente { get; set; } = "";
        public string Estado { get; set; } = "";

        public List<ActualizacionRegistroDemo> Actualizaciones
        {
            get;
            set;
        } = new();
    }

    public class ActualizacionRegistroDemo
    {
        public DateTime Fecha { get; set; }

        public string Descripcion { get; set; } = "";
    }
}
