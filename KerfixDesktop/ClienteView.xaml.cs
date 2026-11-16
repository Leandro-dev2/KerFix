
using System;
using System.Collections.ObjectModel;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using KerfixDesktop.Services;
using KerfixDesktop.Models;

namespace KerfixDesktop
{
    public partial class ClientesView : UserControl
    {
        private readonly HttpClient _httpClient;
        private readonly ClienteApiService _clienteApiService;
        private readonly RegistroApiService _registroApiService;

        private ObservableCollection<ClienteDemo> clientes = new();
        private ICollectionView vistaClientes;
        private string filtroActual = "Todos";

        public ClientesView()
        {
            _httpClient = new HttpClient
            {
                BaseAddress = new Uri("https://localhost:7184/")
            };

            _clienteApiService =
                new ClienteApiService(_httpClient);

            _registroApiService =
                new RegistroApiService(_httpClient);

            InitializeComponent();

            vistaClientes = CollectionViewSource
                .GetDefaultView(clientes);

            vistaClientes.Filter = FiltrarCliente;

            TablaClientes.ItemsSource = vistaClientes;

            Loaded += ClientesView_Loaded;

            ActualizarEstadisticas();
        }

        // ========================================
        // CARGAR CLIENTES
        // ========================================

        private async void ClientesView_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            try
            {
                await RecargarClientesAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Error al cargar clientes:\n{ex.Message}",
                    "KerFix Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        public async Task RecargarClientesAsync()
        {
            var clientesApi =
                await _clienteApiService.ObtenerClientesAsync();

            var registrosApi =
                await _registroApiService.ObtenerRegistrosAsync();

            var registrosPorCliente = registrosApi
                .GroupBy(r => r.IdCliente)
                .ToDictionary(
                    grupo => grupo.Key,
                    grupo => grupo.ToList()
                );

            int? idSeleccionado =
                (TablaClientes.SelectedItem as ClienteDemo)?.Id;

            clientes.Clear();

            foreach (var cliente in clientesApi)
            {
                var registrosCliente =
                    registrosPorCliente.TryGetValue(
                        cliente.Id,
                        out var encontrados)
                        ? encontrados
                        : new List<Registro>();

                var historial = registrosCliente
                    .Select(registro => new RegistroClienteDemo
                    {
                        Fecha = registro.FechaRecepcion,

                        Equipo =
                            $"{registro.Tipo} - {registro.Marca} {registro.Modelo}".Trim(),

                        Estado = registro.Estado == "En revision"
                            ? "En revisión"
                            : registro.Estado
                    })
                    .OrderByDescending(r => r.Fecha)
                    .ToList();

                clientes.Add(new ClienteDemo
                {
                    Id = cliente.Id,
                    Nombre = cliente.Nombre,
                    Telefono = cliente.Telefono,
                    Atenciones = registrosCliente.Count,
                    Registros = historial
                });
            }

            vistaClientes.Refresh();

            ActualizarEstadisticas();

            TablaClientes.SelectedItem = clientes
                .FirstOrDefault(c => c.Id == idSeleccionado)
                ?? vistaClientes.Cast<ClienteDemo>().FirstOrDefault();

            ActualizarDetalle(
                TablaClientes.SelectedItem as ClienteDemo);
        }

        // ========================================
        // ESTADÍSTICAS
        // ========================================

        private void ActualizarEstadisticas()
        {
            TxtTotalClientes.Text = clientes.Count.ToString();

            TxtTotalAtenciones.Text = clientes
                .Sum(c => c.Atenciones)
                .ToString();

            ActualizarCantidadMostrada();
        }

        private void ActualizarCantidadMostrada()
        {
            int cantidad = vistaClientes
                .Cast<object>()
                .Count();

            TxtMostrandoClientes.Text =
                $"Mostrando: {cantidad} clientes";
        }

        // ========================================
        // BUSCADOR Y FILTROS
        // ========================================

        private bool FiltrarCliente(object objeto)
        {
            if (objeto is not ClienteDemo cliente)
                return false;

            string busqueda = TxtBuscarCliente.Text.Trim();

            bool coincideBusqueda =
                string.IsNullOrWhiteSpace(busqueda) ||
                cliente.Nombre.Contains(
                    busqueda,
                    StringComparison.OrdinalIgnoreCase) ||
                cliente.Telefono.Contains(
                    busqueda,
                    StringComparison.OrdinalIgnoreCase);

            bool coincideFiltro = filtroActual switch
            {
                "Con" => cliente.Atenciones > 0,
                "Sin" => cliente.Atenciones == 0,
                _ => true
            };

            return coincideBusqueda && coincideFiltro;
        }

        private void TxtBuscarCliente_TextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            if (vistaClientes == null)
                return;

            ActualizarVista();
        }

        private void BtnFiltroClientes_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (BtnFiltroClientes.ContextMenu != null)
            {
                BtnFiltroClientes.ContextMenu.PlacementTarget =
                    BtnFiltroClientes;

                BtnFiltroClientes.ContextMenu.IsOpen = true;
            }
        }

        private void FiltroClientes_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (sender is MenuItem opcion)
            {
                filtroActual =
                    opcion.Tag?.ToString() ?? "Todos";

                ActualizarVista();
            }
        }

        private void ActualizarVista()
        {
            vistaClientes.Refresh();

            ActualizarCantidadMostrada();

            var visibles = vistaClientes
                .Cast<ClienteDemo>()
                .ToList();

            var seleccionado =
                TablaClientes.SelectedItem as ClienteDemo;

            if (seleccionado == null ||
                !visibles.Contains(seleccionado))
            {
                TablaClientes.SelectedItem =
                    visibles.FirstOrDefault();
            }

            ActualizarDetalle(
                TablaClientes.SelectedItem as ClienteDemo);
        }

        // ========================================
        // SELECCIONAR CLIENTE
        // ========================================

        private void TablaClientes_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (TxtDetalleNombre == null)
                return;

            ActualizarDetalle(
                TablaClientes.SelectedItem as ClienteDemo);
        }

        private void ActualizarDetalle(ClienteDemo? cliente)
        {
            if (cliente == null)
            {
                TxtDetalleNombre.Text = "Selecciona un cliente";
                TxtDetalleTelefono.Text = "-";
                TxtDetalleAtenciones.Text = "-";

                ListaRegistros.ItemsSource = null;

                TxtSinRegistros.Visibility =
                    Visibility.Visible;

                return;
            }

            TxtDetalleNombre.Text = cliente.Nombre;
            TxtDetalleTelefono.Text = cliente.Telefono;

            TxtDetalleAtenciones.Text =
                cliente.Atenciones.ToString();

            var recientes = cliente.Registros
                .OrderByDescending(r => r.Fecha)
                .Take(4)
                .ToList();

            ListaRegistros.ItemsSource = recientes;

            TxtSinRegistros.Visibility =
                recientes.Count == 0
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }

        // ========================================
        // EDITAR CLIENTE
        // ========================================

        private async void EditarCliente_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (sender is not Button boton ||
                boton.Tag is not ClienteDemo cliente)
            {
                return;
            }

            var ventana = new EditarClienteWindow(cliente)
            {
                Owner = Window.GetWindow(this)
            };

            if (ventana.ShowDialog() != true)
                return;

            try
            {
                boton.IsEnabled = false;

                var clienteActualizado = new Cliente
                {
                    Id = cliente.Id,
                    Nombre = ventana.NombreEditado,
                    Telefono = ventana.TelefonoEditado
                };

                await _clienteApiService.ActualizarClienteAsync(
                    cliente.Id,
                    clienteActualizado);

                await RecargarClientesAsync();

                MessageBox.Show(
                    "Cliente actualizado correctamente.",
                    "KerFix Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Error al actualizar el cliente:\n{ex.Message}",
                    "KerFix Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                boton.IsEnabled = true;
            }
        }

        // ========================================
        // ELIMINAR CLIENTE DESDE LA API
        // ========================================

        private async void EliminarCliente_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (sender is not Button boton ||
                boton.Tag is not ClienteDemo cliente)
            {
                return;
            }

            // Comprobar registros asociados en la API
            try
            {
                boton.IsEnabled = false;

                var registrosApi =
                    await _registroApiService.ObtenerRegistrosAsync();

                int atenciones = registrosApi.Count(r =>
                    r.IdCliente == cliente.Id);

                if (atenciones > 0)
                {
                    MessageBox.Show(
                        $"No puedes eliminar a {cliente.Nombre} " +
                        $"porque tiene {atenciones} registro(s) asociado(s).\n\n" +
                        "Debes conservar el historial de atención. " +
                        "Si deseas eliminarlo, primero revisa " +
                        "sus registros y despachos.",
                        "Cliente con historial",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }

                var confirmacion = MessageBox.Show(
                    $"¿Deseas eliminar al cliente {cliente.Nombre}?\n\n" +
                    $"ID: {cliente.Id}\n" +
                    $"Teléfono: {cliente.Telefono}\n\n" +
                    "El cliente se eliminará definitivamente " +
                    "de la base de datos.",
                    "Confirmar eliminación",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning);

                if (confirmacion != MessageBoxResult.Yes)
                    return;

                // Solicitud DELETE real a la API
                using var respuesta = await _httpClient.DeleteAsync(
                    $"api/clientes/{cliente.Id}");

                if (!respuesta.IsSuccessStatusCode)
                {
                    string detalle =
                        await respuesta.Content.ReadAsStringAsync();

                    MessageBox.Show(
                        $"No se pudo eliminar el cliente.\n\n" +
                        $"Código: {(int)respuesta.StatusCode}\n" +
                        detalle,
                        "KerFix Manager",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);

                    return;
                }

                // Recargar desde PostgreSQL
                await RecargarClientesAsync();

                MessageBox.Show(
                    "Cliente eliminado correctamente de la base de datos.",
                    "KerFix Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Error al eliminar el cliente:\n{ex.Message}",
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
    // MODELOS DE LA INTERFAZ
    // ========================================

    public class ClienteDemo
    {
        public int Id { get; set; }

        public string Nombre { get; set; } = "";
        public string Telefono { get; set; } = "";

        public int Atenciones { get; set; }

        public List<RegistroClienteDemo> Registros
        {
            get;
            set;
        } = new();
    }

    public class RegistroClienteDemo
    {
        public DateTime Fecha { get; set; }

        public string Equipo { get; set; } = "";

        public string Estado { get; set; } = "";
    }
}

