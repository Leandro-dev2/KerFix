
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using KerfixDesktop.Services;

namespace KerfixDesktop
{
    public partial class NuevoRegistroView : UserControl
    {
        private readonly HttpClient _httpClient;
        private readonly ClienteApiService _clienteApiService;
        private readonly RegistroApiService _registroApiService;

        public event EventHandler? Cancelado;
        public event EventHandler<NuevoRegistroDatos>? Guardado;

        private readonly List<ClienteRegistroPrueba> clientes = new();

        private int _versionCargaEquipos = 0;
        private bool _cargandoClientes = false;

        public NuevoRegistroView()
        {
            InitializeComponent();

            _httpClient = new HttpClient
            {
                BaseAddress = new Uri("https://localhost:7184/")
            };

            _clienteApiService =
                new ClienteApiService(_httpClient);

            _registroApiService =
                new RegistroApiService(_httpClient);

            PrepararNuevo();

            Loaded += NuevoRegistroView_Loaded;
        }

        // ========================================
        // CARGAR CLIENTES
        // ========================================

        private async void NuevoRegistroView_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            try
            {
                _cargandoClientes = true;

                int? clienteSeleccionado =
                    (CmbClienteExistente.SelectedItem
                        as ClienteRegistroPrueba)?.Id;

                var clientesApi =
                    await _clienteApiService.ObtenerClientesAsync();

                clientes.Clear();

                foreach (var cliente in clientesApi)
                {
                    clientes.Add(new ClienteRegistroPrueba
                    {
                        Id = cliente.Id,
                        Nombre = cliente.Nombre,
                        Telefono = cliente.Telefono,
                        Equipos = new List<EquipoRegistroPrueba>()
                    });
                }

                CmbClienteExistente.ItemsSource = null;
                CmbClienteExistente.ItemsSource = clientes;

                _cargandoClientes = false;

                if (clienteSeleccionado.HasValue)
                {
                    var cliente = clientes.FirstOrDefault(c =>
                        c.Id == clienteSeleccionado.Value);

                    CmbClienteExistente.SelectedItem = cliente;
                }
                else if (RbClienteExistenteSeleccionado())
                {
                    CmbClienteExistente.SelectedIndex =
                        clientes.Count > 0 ? 0 : -1;
                }

                if (CmbClienteExistente.SelectedItem
                    is ClienteRegistroPrueba seleccionado)
                {
                    await CargarEquiposClienteAsync(seleccionado);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Error al cargar clientes:\n{ex.Message}",
                    "KerFix Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                _cargandoClientes = false;
            }
        }

        private bool RbClienteExistenteSeleccionado()
        {
            return RbNuevoCliente.IsChecked != true;
        }

        // ========================================
        // CARGAR EQUIPOS DESDE LA API
        // ========================================

        private async System.Threading.Tasks.Task
            CargarEquiposClienteAsync(
                ClienteRegistroPrueba cliente)
        {
            int versionActual = ++_versionCargaEquipos;

            try
            {
                CmbEquipoExistente.ItemsSource = null;
                TxtTelefonoExistente.Text =
                    "Teléfono: " + cliente.Telefono;

                var registrosApi =
                    await _registroApiService.ObtenerRegistrosAsync();

                // Ignorar una carga anterior si se cambió de cliente
                if (versionActual != _versionCargaEquipos)
                    return;

                if (CmbClienteExistente.SelectedItem
                    is not ClienteRegistroPrueba actual ||
                    actual.Id != cliente.Id)
                {
                    return;
                }

                // Obtener registros del cliente seleccionado
                var registrosCliente = registrosApi
                    .Where(r => r.IdCliente == cliente.Id)
                    .OrderByDescending(r => r.FechaRecepcion)
                    .ToList();

                // Agrupar equipos para no repetirlos
                var equipos = registrosCliente
                    .GroupBy(r => new
                    {
                        Tipo = (r.Tipo ?? "")
                            .Trim().ToLowerInvariant(),

                        Marca = (r.Marca ?? "")
                            .Trim().ToLowerInvariant(),

                        Modelo = (r.Modelo ?? "")
                            .Trim().ToLowerInvariant(),

                        Serie = (r.Serie ?? "")
                            .Trim().ToLowerInvariant()
                    })
                    .Select(g => g.First())
                    .Select(r => new EquipoRegistroPrueba
                    {
                        Id = r.Id,
                        Tipo = r.Tipo ?? "",
                        Marca = r.Marca ?? "",
                        Modelo = r.Modelo ?? "",
                        Serie = r.Serie ?? "",
                        EsNuevo = false
                    })
                    .ToList();

                cliente.Equipos = equipos;

                // Añadir alternativa para ingresar otro equipo
                var opciones =
                    new List<EquipoRegistroPrueba>(equipos);

                opciones.Add(new EquipoRegistroPrueba
                {
                    EsNuevo = true
                });

                CmbEquipoExistente.ItemsSource = opciones;

                // Seleccionar equipo existente si hay uno
                // De lo contrario seleccionar equipo nuevo
                if (equipos.Count > 0)
                {
                    CmbEquipoExistente.SelectedIndex = 0;
                }
                else
                {
                    CmbEquipoExistente.SelectedItem =
                        opciones.Last();
                }

                ActualizarPaneles();
            }
            catch (Exception ex)
            {
                if (versionActual != _versionCargaEquipos)
                    return;

                MessageBox.Show(
                    $"No se pudieron obtener los equipos:\n{ex.Message}",
                    "KerFix Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        // ========================================
        // PREPARAR NUEVO REGISTRO
        // ========================================

        public void PrepararNuevo()
        {
            _versionCargaEquipos++;

            RbNuevoCliente.IsChecked = true;
            RbPendiente.IsChecked = true;

            TxtNombreNuevo.Clear();
            TxtTelefonoNuevo.Clear();

            CmbClienteExistente.SelectedIndex = -1;
            CmbEquipoExistente.ItemsSource = null;

            CmbTipoEquipo.SelectedIndex = -1;

            TxtMarca.Clear();
            TxtModelo.Clear();
            TxtSerie.Clear();
            TxtDiagnostico.Clear();

            TxtTelefonoExistente.Text = "";

            ActualizarPaneles();
        }

        // ========================================
        // CAMBIAR NUEVO / EXISTENTE
        // ========================================

        private void ModoCliente_Checked(
            object sender,
            RoutedEventArgs e)
        {
            if (PanelNuevoCliente == null ||
                PanelClienteExistente == null ||
                PanelEquipoNuevo == null)
            {
                return;
            }

            ActualizarPaneles();

            if (RbNuevoCliente.IsChecked != true &&
                CmbClienteExistente.SelectedItem == null &&
                clientes.Count > 0)
            {
                CmbClienteExistente.SelectedIndex = 0;
            }
        }

        private void ActualizarPaneles()
        {
            if (PanelNuevoCliente == null ||
                PanelClienteExistente == null ||
                PanelEquipoNuevo == null)
            {
                return;
            }

            bool nuevoCliente =
                RbNuevoCliente.IsChecked == true;

            PanelNuevoCliente.Visibility =
                nuevoCliente
                    ? Visibility.Visible
                    : Visibility.Collapsed;

            PanelClienteExistente.Visibility =
                nuevoCliente
                    ? Visibility.Collapsed
                    : Visibility.Visible;

            bool equipoNuevo = nuevoCliente ||
                (CmbEquipoExistente.SelectedItem
                    is EquipoRegistroPrueba equipo &&
                 equipo.EsNuevo);

            PanelEquipoNuevo.Visibility =
                equipoNuevo
                    ? Visibility.Visible
                    : Visibility.Collapsed;
        }

        // ========================================
        // CLIENTE SELECCIONADO
        // ========================================

        private async void ClienteExistente_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (CmbEquipoExistente == null ||
                TxtTelefonoExistente == null ||
                _cargandoClientes)
            {
                return;
            }

            _versionCargaEquipos++;

            CmbEquipoExistente.ItemsSource = null;
            TxtTelefonoExistente.Text = "";

            if (CmbClienteExistente.SelectedItem
                is ClienteRegistroPrueba cliente)
            {
                await CargarEquiposClienteAsync(cliente);
            }

            ActualizarPaneles();
        }

        // ========================================
        // EQUIPO SELECCIONADO
        // ========================================

        private void EquipoExistente_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (PanelEquipoNuevo == null)
                return;

            ActualizarPaneles();
        }

        // ========================================
        // CANCELAR
        // ========================================

        private void Cancelar_Click(
            object sender,
            RoutedEventArgs e)
        {
            Cancelado?.Invoke(this, EventArgs.Empty);
        }

        // ========================================
        // GUARDAR
        // ========================================

        private void Guardar_Click(
            object sender,
            RoutedEventArgs e)
        {
            bool nuevoCliente =
                RbNuevoCliente.IsChecked == true;

            var datos = new NuevoRegistroDatos
            {
                ClienteNuevo = nuevoCliente,

                Estado = RbRevisar.IsChecked == true
                    ? "En revisión"
                    : "Pendiente"
            };

            // CLIENTE NUEVO
            if (nuevoCliente)
            {
                datos.Nombre = TxtNombreNuevo.Text.Trim();
                datos.Telefono = TxtTelefonoNuevo.Text.Trim();

                if (string.IsNullOrWhiteSpace(datos.Nombre))
                {
                    Aviso("Ingresa el nombre del cliente.");
                    return;
                }

                if (string.IsNullOrWhiteSpace(datos.Telefono))
                {
                    Aviso("Ingresa el teléfono del cliente.");
                    return;
                }

                datos.EquipoNuevo = true;
            }
            else
            {
                // CLIENTE EXISTENTE
                if (CmbClienteExistente.SelectedItem
                    is not ClienteRegistroPrueba cliente)
                {
                    Aviso("Selecciona un cliente.");
                    return;
                }

                if (CmbEquipoExistente.SelectedItem
                    is not EquipoRegistroPrueba equipo)
                {
                    Aviso("Selecciona un equipo.");
                    return;
                }

                datos.IdCliente = cliente.Id;
                datos.Nombre = cliente.Nombre;
                datos.Telefono = cliente.Telefono;

                datos.EquipoNuevo = equipo.EsNuevo;

                // RECUPERAR DATOS DE EQUIPO EXISTENTE
                if (!equipo.EsNuevo)
                {
                    datos.IdEquipo = equipo.Id;
                    datos.Tipo = equipo.Tipo;
                    datos.Marca = equipo.Marca;
                    datos.Modelo = equipo.Modelo;
                    datos.Serie = equipo.Serie;
                }
            }

            // EQUIPO NUEVO
            if (datos.EquipoNuevo)
            {
                if (CmbTipoEquipo.SelectedItem
                    is not ComboBoxItem tipoSeleccionado)
                {
                    Aviso("Selecciona el tipo de equipo.");
                    return;
                }

                datos.Tipo =
                    tipoSeleccionado.Content?.ToString() ?? "";

                datos.Marca = TxtMarca.Text.Trim();
                datos.Modelo = TxtModelo.Text.Trim();
                datos.Serie = TxtSerie.Text.Trim();

                if (string.IsNullOrWhiteSpace(datos.Marca))
                {
                    Aviso("Ingresa la marca del equipo.");
                    return;
                }

                if (string.IsNullOrWhiteSpace(datos.Modelo))
                {
                    Aviso("Ingresa el modelo del equipo.");
                    return;
                }
            }

            // DIAGNÓSTICO
            datos.Diagnostico = TxtDiagnostico.Text.Trim();

            if (string.IsNullOrWhiteSpace(datos.Diagnostico))
            {
                Aviso("Ingresa el diagnóstico del cliente.");
                return;
            }

            Guardado?.Invoke(this, datos);
        }

        private void Aviso(string mensaje)
        {
            MessageBox.Show(
                mensaje,
                "KerFix Manager",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    // ========================================
    // DATOS DEL REGISTRO
    // ========================================

    public class NuevoRegistroDatos : EventArgs
    {
        public bool ClienteNuevo { get; set; }
        public int? IdCliente { get; set; }

        public string Nombre { get; set; } = "";
        public string Telefono { get; set; } = "";

        public bool EquipoNuevo { get; set; }
        public int? IdEquipo { get; set; }

        public string Tipo { get; set; } = "";
        public string Marca { get; set; } = "";
        public string Modelo { get; set; } = "";
        public string Serie { get; set; } = "";

        public string Diagnostico { get; set; } = "";
        public string Estado { get; set; } = "Pendiente";
    }

    // ========================================
    // CLIENTES
    // ========================================

    public class ClienteRegistroPrueba
    {
        public int Id { get; set; }

        public string Nombre { get; set; } = "";
        public string Telefono { get; set; } = "";

        public List<EquipoRegistroPrueba> Equipos { get; set; }
            = new();
    }

    // ========================================
    // EQUIPOS
    // ========================================

    public class EquipoRegistroPrueba
    {
        public int Id { get; set; }

        public string Tipo { get; set; } = "";
        public string Marca { get; set; } = "";
        public string Modelo { get; set; } = "";
        public string Serie { get; set; } = "";

        public bool EsNuevo { get; set; }

        public string Descripcion
        {
            get
            {
                if (EsNuevo)
                    return "＋ Equipo nuevo";

                string nombre =
                    $"{Tipo} - {Marca} {Modelo}".Trim();

                if (!string.IsNullOrWhiteSpace(Serie))
                    nombre += $" | S/N: {Serie}";

                return nombre;
            }
            set { }
        }
    }
}
