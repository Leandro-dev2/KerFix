
using System;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using KerfixDesktop.Models;
using KerfixDesktop.Services;

namespace KerfixDesktop
{
    public partial class MainWindow : Window
    {
        private readonly HttpClient _httpClient;

        private readonly RegistroApiService _registroApiService;
        private readonly ClienteApiService _clienteApiService;
        private readonly InventarioApiService _inventarioApiService;

        private readonly Brush colorSeleccionado =
            new SolidColorBrush(Color.FromRgb(40, 103, 189));

        private bool _guardandoRepuesto = false;
        private bool _guardandoRegistro = false;

        public MainWindow()
        {
            InitializeComponent();

            _httpClient = new HttpClient
            {
                BaseAddress = new Uri("https://localhost:7184/")
            };

            _registroApiService =
                new RegistroApiService(_httpClient);

            _clienteApiService =
                new ClienteApiService(_httpClient);

            _inventarioApiService =
                new InventarioApiService(_httpClient);

            Loaded += MainWindow_Loaded;

            // ========================================
            // INVENTARIO
            // ========================================

            PanelInventario.SolicitarNuevoRepuesto += (s, e) =>
            {
                AbrirNuevoRepuesto();
            };

            PanelInventario.SolicitarEditarRepuesto += repuesto =>
            {
                AbrirEditarRepuesto(repuesto);
            };

            PanelFormularioRepuesto.Cancelado += (s, e) =>
            {
                MostrarInventario();
            };

            PanelFormularioRepuesto.Guardado += async (s, datos) =>
            {
                if (_guardandoRepuesto)
                    return;

                _guardandoRepuesto = true;

                try
                {
                    var repuesto = new InventarioRepuestoDto
                    {
                        Id = datos.Id ?? 0,
                        TipoRepuesto = datos.TipoRepuesto,
                        Especificacion = datos.Especificacion,
                        Capacidad = datos.Capacidad,
                        Cantidad = datos.Cantidad,
                        Precio = datos.Precio
                    };

                    if (datos.EsEdicion)
                    {
                        if (!datos.Id.HasValue)
                        {
                            MessageBox.Show(
                                "No se encontró el ID del repuesto.",
                                "KerFix Manager",
                                MessageBoxButton.OK,
                                MessageBoxImage.Warning);
                            return;
                        }

                        await _inventarioApiService
                            .ActualizarRepuestoAsync(
                                datos.Id.Value,
                                repuesto);

                        MessageBox.Show(
                            "Repuesto actualizado correctamente.",
                            "KerFix Manager",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information);
                    }
                    else
                    {
                        await _inventarioApiService
                            .CrearRepuestoAsync(repuesto);

                        MessageBox.Show(
                            "Repuesto guardado correctamente.",
                            "KerFix Manager",
                            MessageBoxButton.OK,
                            MessageBoxImage.Information);
                    }

                    MostrarInventario();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        $"Error al guardar el repuesto:\n{ex.Message}",
                        "KerFix Manager",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                }
                finally
                {
                    _guardandoRepuesto = false;
                }
            };

            // ========================================
            // REGISTROS
            // ========================================

            PanelRegistros.SolicitarNuevoRegistro += (s, e) =>
            {
                AbrirNuevoRegistro();
            };

            PanelNuevoRegistro.Cancelado += (s, e) =>
            {
                MostrarRegistros();
            };

            PanelNuevoRegistro.Guardado += async (s, datos) =>
            {
                if (_guardandoRegistro)
                    return;

                _guardandoRegistro = true;

                try
                {
                    if (string.IsNullOrWhiteSpace(datos.Tipo) ||
                        string.IsNullOrWhiteSpace(datos.Diagnostico))
                    {
                        MessageBox.Show(
                            "Completa los datos del equipo y el diagnóstico.",
                            "KerFix Manager",
                            MessageBoxButton.OK,
                            MessageBoxImage.Warning);
                        return;
                    }

                    int idCliente;

                    if (datos.ClienteNuevo)
                    {
                        var nuevoCliente = new Cliente
                        {
                            Nombre = datos.Nombre,
                            Telefono = datos.Telefono
                        };

                        var clienteCreado =
                            await _clienteApiService
                                .CrearClienteAsync(nuevoCliente);

                        idCliente = clienteCreado.Id;
                    }
                    else
                    {
                        if (datos.IdCliente is not int idExistente)
                        {
                            MessageBox.Show(
                                "Selecciona un cliente válido.");
                            return;
                        }

                        idCliente = idExistente;
                    }

                    var registro = new Registro
                    {
                        IdCliente = idCliente,
                        Tipo = datos.Tipo,
                        Marca = datos.Marca,
                        Modelo = datos.Modelo,
                        Serie = datos.Serie,
                        DiagnosticoCliente = datos.Diagnostico,
                        Estado = datos.Estado
                    };

                    var registroCreado =
                        await _registroApiService
                            .CrearRegistroAsync(registro);

                    MessageBox.Show(
                        $"Registro N.º {registroCreado.Id} creado correctamente.",
                        "KerFix Manager",
                        MessageBoxButton.OK,
                        MessageBoxImage.Information);

                    MostrarRegistros();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        $"Error al guardar el registro:\n{ex.Message}",
                        "KerFix Manager",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                }
                finally
                {
                    _guardandoRegistro = false;
                }
            };
        }

        // ========================================
        // CARGA INICIAL
        // ========================================

        private async void MainWindow_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            try
            {
                await CargarHistorialInicioAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Error al cargar el panel principal:\n{ex.Message}",
                    "KerFix Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        // ========================================
        // PANEL PRINCIPAL
        // ========================================

        private async Task CargarHistorialInicioAsync()
        {
            var registros =
                await _registroApiService.ObtenerRegistrosAsync();

            var clientes =
                await _clienteApiService.ObtenerClientesAsync();

            var inventario =
                await _inventarioApiService.ObtenerRepuestosAsync();

            var clientesPorId =
                clientes.ToDictionary(c => c.Id);

            var historial = registros
                .OrderByDescending(r => r.FechaRecepcion)
                .Take(10)
                .Select(r =>
                {
                    clientesPorId.TryGetValue(
                        r.IdCliente,
                        out var cliente);

                    string estadoVisible =
                        r.Estado == "En revision"
                            ? "En revisión"
                            : r.Estado;

                    return new RegistroInicio
                    {
                        Id = r.Id,
                        Cliente = cliente?.Nombre
                            ?? "Cliente no encontrado",
                        Equipo =
                            $"{r.Tipo} - {r.Marca} {r.Modelo}".Trim(),
                        Servicio = r.DiagnosticoCliente,
                        Estado = estadoVisible,
                        Fecha = r.FechaRecepcion
                            .ToLocalTime()
                            .ToString("dd/MM/yyyy HH:mm")
                    };
                })
                .ToList();

            TablaRegistros.ItemsSource = historial;

            TxtInicioPendientes.Text = registros
                .Count(r => r.Estado == "Pendiente")
                .ToString();

            TxtInicioEnReparacion.Text = registros
                .Count(r =>
                    r.Estado == "En revision" ||
                    r.Estado == "En revisión")
                .ToString();

            TxtInicioFinalizados.Text = registros
                .Count(r => r.Estado == "Completado")
                .ToString();

            TxtInicioRepuestos.Text = inventario
                .Sum(r => r.Cantidad)
                .ToString();
        }

        // ========================================
        // OCULTAR PANELES
        // ========================================

        private void OcultarPaneles()
        {
            PanelInicio.Visibility = Visibility.Collapsed;
            PanelClientes.Visibility = Visibility.Collapsed;
            PanelInventario.Visibility = Visibility.Collapsed;
            PanelFormularioRepuesto.Visibility = Visibility.Collapsed;
            PanelRegistros.Visibility = Visibility.Collapsed;
            PanelNuevoRegistro.Visibility = Visibility.Collapsed;
            PanelServicios.Visibility = Visibility.Collapsed;
            PanelDespachos.Visibility = Visibility.Collapsed;
            PanelIngresos.Visibility = Visibility.Collapsed;
            PanelVenta.Visibility = Visibility.Collapsed;
        }

        // ========================================
        // MENÚ LATERAL
        // ========================================

        private void SeleccionarMenu(string seccion)
        {
            BtnInicio.Background = Brushes.Transparent;
            BtnClientes.Background = Brushes.Transparent;
            BtnRegistros.Background = Brushes.Transparent;
            BtnDespachos.Background = Brushes.Transparent;
            BtnInventario.Background = Brushes.Transparent;
            BtnServicios.Background = Brushes.Transparent;
            BtnIngresos.Background = Brushes.Transparent;
            BtnVenta.Background = Brushes.Transparent;

            switch (seccion)
            {
                case "Inicio":
                    BtnInicio.Background = colorSeleccionado;
                    break;

                case "Clientes":
                    BtnClientes.Background = colorSeleccionado;
                    break;

                case "Registros":
                    BtnRegistros.Background = colorSeleccionado;
                    break;

                case "Despachos":
                    BtnDespachos.Background = colorSeleccionado;
                    break;

                case "Inventario":
                    BtnInventario.Background = colorSeleccionado;
                    break;

                case "Servicios":
                    BtnServicios.Background = colorSeleccionado;
                    break;

                case "Ingresos":
                    BtnIngresos.Background = colorSeleccionado;
                    break;

                case "Venta":
                    BtnVenta.Background = colorSeleccionado;
                    break;
            }
        }

        // ========================================
        // INICIO
        // ========================================

        private async void Inicio_Click(
            object sender,
            RoutedEventArgs e)
        {
            OcultarPaneles();

            PanelInicio.Visibility = Visibility.Visible;
            SeleccionarMenu("Inicio");

            try
            {
                await CargarHistorialInicioAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Error al cargar el historial:\n{ex.Message}",
                    "KerFix Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        // ========================================
        // CLIENTES
        // ========================================

        private async void Clientes_Click(
            object sender,
            RoutedEventArgs e)
        {
            OcultarPaneles();

            PanelClientes.Visibility = Visibility.Visible;
            SeleccionarMenu("Clientes");

            try
            {
                await PanelClientes.RecargarClientesAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"No se pudieron actualizar los clientes:\n{ex.Message}",
                    "KerFix Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        // ========================================
        // REGISTROS
        // ========================================

        private void Registros_Click(
            object sender,
            RoutedEventArgs e)
        {
            MostrarRegistros();
        }

        private async void MostrarRegistros()
        {
            OcultarPaneles();

            PanelRegistros.Visibility = Visibility.Visible;
            SeleccionarMenu("Registros");

            try
            {
                await PanelRegistros.RecargarRegistrosAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"No se pudieron actualizar los registros:\n{ex.Message}",
                    "KerFix Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void AbrirNuevoRegistro()
        {
            PanelNuevoRegistro.PrepararNuevo();

            OcultarPaneles();
            PanelNuevoRegistro.Visibility = Visibility.Visible;

            SeleccionarMenu("Registros");
        }

        private void NuevoRegistroInicio_Click(
            object sender,
            RoutedEventArgs e)
        {
            AbrirNuevoRegistro();
        }

        // ========================================
        // DESPACHOS
        // ========================================

        private async void Despachos_Click(
            object sender,
            RoutedEventArgs e)
        {
            OcultarPaneles();

            PanelDespachos.Visibility = Visibility.Visible;
            SeleccionarMenu("Despachos");

            // ACTUALIZAR SIEMPRE DESDE POSTGRESQL
            try
            {
                await PanelDespachos.RecargarDespachosAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"No se pudieron cargar los despachos:\n{ex.Message}",
                    "KerFix Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        // ========================================
        // INVENTARIO
        // ========================================

        private void Inventario_Click(
            object sender,
            RoutedEventArgs e)
        {
            MostrarInventario();
        }

        private async void MostrarInventario()
        {
            OcultarPaneles();

            PanelInventario.Visibility = Visibility.Visible;
            SeleccionarMenu("Inventario");

            try
            {
                await PanelInventario.RecargarInventarioAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"No se pudo actualizar el inventario:\n{ex.Message}",
                    "KerFix Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void AbrirNuevoRepuesto()
        {
            PanelFormularioRepuesto.PrepararNuevo();
            MostrarFormularioRepuesto();
        }

        private void IngresarInventario_Click(
            object sender,
            RoutedEventArgs e)
        {
            AbrirNuevoRepuesto();
        }

        private void AbrirEditarRepuesto(Repuesto repuesto)
        {
            PanelFormularioRepuesto.PrepararEdicion(repuesto);
            MostrarFormularioRepuesto();
        }

        private void MostrarFormularioRepuesto()
        {
            OcultarPaneles();

            PanelFormularioRepuesto.Visibility = Visibility.Visible;
            SeleccionarMenu("Inventario");
        }

        // ========================================
        // SERVICIOS
        // ========================================

        private async void Servicios_Click(
            object sender,
            RoutedEventArgs e)
        {
            OcultarPaneles();

            PanelServicios.Visibility = Visibility.Visible;
            SeleccionarMenu("Servicios");

            try
            {
                await PanelServicios.RecargarServiciosAsync();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"No se pudieron actualizar los servicios:\n{ex.Message}",
                    "KerFix Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        // ========================================
        // COMPATIBILIDAD
        // ========================================

        private async void Ingresos_Click(object sender, RoutedEventArgs e)
        {
            OcultarPaneles();
            PanelIngresos.Visibility = Visibility.Visible;
            SeleccionarMenu("Ingresos");
            await PanelIngresos.RecargarIngresosAsync();
        }

        private async void Venta_Click(object sender, RoutedEventArgs e)
        {
            OcultarPaneles();
            PanelVenta.Visibility = Visibility.Visible;
            SeleccionarMenu("Venta");
            try { await PanelVenta.RecargarAsync(); }
            catch (Exception ex)
            {
                MessageBox.Show($"No se pudieron cargar los productos y ventas.\n{ex.Message}",
                    "KerFix Manager", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void Button_Click(
            object sender,
            RoutedEventArgs e)
        {
        }
    }

    public class RegistroInicio
    {
        public int Id { get; set; }

        public string Cliente { get; set; } = "";
        public string Equipo { get; set; } = "";
        public string Servicio { get; set; } = "";
        public string Estado { get; set; } = "";
        public string Fecha { get; set; } = "";
    }
}
