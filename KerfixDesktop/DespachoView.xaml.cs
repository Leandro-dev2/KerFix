
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using Microsoft.Win32;
using KerfixDesktop.Services;

namespace KerfixDesktop
{
    public partial class DespachoView : UserControl
    {
        private readonly HttpClient _httpClient;
        private readonly RegistroApiService _registroApiService;
        private readonly ClienteApiService _clienteApiService;
        private readonly InventarioApiService _inventarioApiService;

        private readonly ObservableCollection<DespachoDemo> despachos = new();
        private readonly ObservableCollection<DetalleDespachoDemo> detallesEdicion = new();

        private readonly List<CatalogoDespachoDemo> servicios = new();
        private readonly List<CatalogoDespachoDemo> componentes = new();

        private ICollectionView? vistaDespachos;
        private DespachoDemo? despachoActual;

        private string filtroActual = "Todos";

        private bool cargando = false;
        private bool guardando = false;

        private static readonly CultureInfo CulturaChile =
            CultureInfo.GetCultureInfo("es-CL");

        public DespachoView()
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

            vistaDespachos = CollectionViewSource
                .GetDefaultView(despachos);

            vistaDespachos.Filter = FiltrarDespacho;

            TablaDespachos.ItemsSource = vistaDespachos;
            TablaDetalles.ItemsSource = detallesEdicion;
            detallesEdicion.CollectionChanged += DetallesCambiados;

            CmbServicios.DisplayMemberPath = "Nombre";
            CmbComponentes.DisplayMemberPath = "Nombre";

            CmbServicios.ItemsSource = servicios;
            CmbComponentes.ItemsSource = componentes;

            Loaded += DespachoView_Loaded;

            ActualizarEstadisticas();
        }

        // ========================================
        // CARGAR DESPACHOS
        // ========================================

        private async void DespachoView_Loaded(
            object sender,
            RoutedEventArgs e)
        {
            try
            {
                await RecargarDespachosAsync();
            }
            catch (Exception ex)
            {
                Avisos.Show(
                    $"Error al cargar despachos:\n{ex.Message}",
                    "KerFix Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        public async Task RecargarDespachosAsync()
        {
            if (cargando)
                return;

            cargando = true;

            try
            {
                int? seleccionado =
                    despachoActual?.RegistroId;

                var registrosApi =
                    await _registroApiService.ObtenerRegistrosAsync();

                var clientesApi =
                    await _clienteApiService.ObtenerClientesAsync();

                var inventarioApi =
                    await _inventarioApiService.ObtenerRepuestosAsync();

                var despachosApi =
                    await _httpClient.GetFromJsonAsync<List<DespachoApi>>(
                        "api/despachos")
                    ?? new();

                var serviciosApi =
                    await _httpClient.GetFromJsonAsync<List<ServicioDespachoApi>>(
                        "api/servicios")
                    ?? new();

                var clientesPorId =
                    clientesApi.ToDictionary(c => c.Id);

                var despachosPorRegistro = despachosApi
                    .GroupBy(d => d.RegistroId)
                    .ToDictionary(
                        g => g.Key,
                        g => g.First());

                // SERVICIOS REALES
                servicios.Clear();

                foreach (var servicio in serviciosApi)
                {
                    servicios.Add(new CatalogoDespachoDemo
                    {
                        Id = servicio.Id,
                        Nombre = servicio.Tipo,
                        Valor = servicio.Valor,
                        CantidadDisponible = int.MaxValue
                    });
                }

                CmbServicios.ItemsSource = null;
                CmbServicios.ItemsSource = servicios;
                CmbServicios.DisplayMemberPath = "Nombre";

                // COMPONENTES REALES
                componentes.Clear();

                foreach (var repuesto in inventarioApi)
                {
                    componentes.Add(new CatalogoDespachoDemo
                    {
                        Id = repuesto.Id,

                        Nombre =
                            $"{repuesto.TipoRepuesto} - " +
                            $"{repuesto.Especificacion} " +
                            $"{repuesto.Capacidad}".Trim(),

                        Valor = repuesto.Precio,
                        CantidadDisponible = repuesto.Cantidad
                    });
                }

                CmbComponentes.ItemsSource = null;
                CmbComponentes.ItemsSource = componentes;
                CmbComponentes.DisplayMemberPath = "Nombre";

                despachos.Clear();

                // SOLO REGISTROS COMPLETADOS
                foreach (var registro in registrosApi
                    .Where(r => string.Equals(
                        r.Estado?.Trim(),
                        "Completado",
                        StringComparison.OrdinalIgnoreCase))
                    .OrderByDescending(r => r.FechaRecepcion))
                {
                    clientesPorId.TryGetValue(
                        registro.IdCliente,
                        out var cliente);

                    despachosPorRegistro.TryGetValue(
                        registro.Id,
                        out var despachoApi);

                    var item = new DespachoDemo
                    {
                        RegistroId = registro.Id,

                        Cliente = cliente?.Nombre
                            ?? "Cliente no encontrado",

                        Equipo =
                            $"{registro.Tipo} - " +
                            $"{registro.Marca} {registro.Modelo}".Trim(),

                        FechaIngreso = registro.FechaRecepcion,
                        DespachoId = despachoApi?.Id,
                        Preparado = despachoApi != null,
                        FechaTermino = despachoApi?.FechaTermino,
                        Observaciones = despachoApi?.ObsRecom ?? "",
                        EstadoRegistro = registro.Estado,
                        DescuentoTipo = despachoApi?.DescuentoTipo ?? "Ninguno",
                        DescuentoValor = despachoApi?.DescuentoValor ?? 0,
                        DescuentoMonto = despachoApi?.DescuentoMonto ?? 0,
                        MotivoDescuento = despachoApi?.MotivoDescuento,

                        ValorTotalGuardado =
                            despachoApi?.ValorTotal ?? 0
                    };

                    if (despachoApi != null)
                    {
                        foreach (var detalle in despachoApi.Detalles)
                        {
                            bool esComponente =
                                detalle.InventarioRepuestoId.HasValue;
                            bool personalizado = !esComponente && !detalle.ServicioId.HasValue;

                            int idCatalogo = esComponente
                                ? detalle.InventarioRepuestoId!.Value
                                : detalle.ServicioId ?? 0;

                            var catalogo = esComponente
                                ? componentes.FirstOrDefault(c =>
                                    c.Id == idCatalogo)
                                : servicios.FirstOrDefault(c =>
                                    c.Id == idCatalogo);

                            decimal unitario = detalle.Cantidad > 0
                                ? detalle.Valor / detalle.Cantidad
                                : 0;

                            item.Detalles.Add(new DetalleDespachoDemo
                            {
                                Tipo = personalizado ? "Personalizado" : esComponente
                                    ? "Componente"
                                    : "Servicio",

                                CatalogoId = idCatalogo,

                                Descripcion = personalizado ? detalle.Descripcion ?? "Cargo personalizado"
                                    : catalogo?.Nombre ?? $"Elemento #{idCatalogo}",

                                Cantidad = detalle.Cantidad,
                                ValorUnitario = unitario
                            });
                        }
                    }

                    despachos.Add(item);
                }

                vistaDespachos?.Refresh();
                ActualizarEstadisticas();

                TablaDespachos.SelectedItem =
                    despachos.FirstOrDefault(d =>
                        d.RegistroId == seleccionado &&
                        FiltrarDespacho(d))
                    ?? vistaDespachos?
                        .Cast<DespachoDemo>()
                        .FirstOrDefault();

                MostrarSeleccionado();
            }
            finally
            {
                cargando = false;
            }
        }

        // ========================================
        // ESTADÍSTICAS
        // ========================================

        private void ActualizarEstadisticas()
        {
            TxtPorPreparar.Text =
                despachos.Count(d => !d.Preparado).ToString();

            TxtPreparados.Text =
                despachos.Count(d => d.Preparado).ToString();

            ActualizarCantidadMostrada();
        }

        private void ActualizarCantidadMostrada()
        {
            if (vistaDespachos == null)
                return;

            int cantidad = vistaDespachos
                .Cast<DespachoDemo>()
                .Count();

            TxtCantidadMostrada.Text =
                $"Mostrando: {cantidad} registros completados";
        }

        // ========================================
        // FILTROS
        // ========================================

        private bool FiltrarDespacho(object objeto)
        {
            if (objeto is not DespachoDemo despacho)
                return false;

            string texto =
                TxtBuscarDespacho?.Text.Trim() ?? "";

            bool coincideBusqueda =
                string.IsNullOrWhiteSpace(texto) ||
                despacho.RegistroTexto.Contains(
                    texto,
                    StringComparison.OrdinalIgnoreCase) ||
                despacho.Cliente.Contains(
                    texto,
                    StringComparison.OrdinalIgnoreCase) ||
                despacho.Equipo.Contains(
                    texto,
                    StringComparison.OrdinalIgnoreCase);

            bool coincideFiltro = filtroActual switch
            {
                "Por preparar" => !despacho.Preparado,
                "Preparados" => despacho.Preparado,
                _ => true
            };

            return coincideBusqueda && coincideFiltro;
        }

        private void BtnFiltrarDespacho_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (BtnFiltrarDespacho.ContextMenu != null)
            {
                BtnFiltrarDespacho.ContextMenu.PlacementTarget =
                    BtnFiltrarDespacho;

                BtnFiltrarDespacho.ContextMenu.IsOpen = true;
            }
        }

        private void FiltroDespacho_Click(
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

        private void Buscar_TextChanged(
            object sender,
            TextChangedEventArgs e)
        {
            if (vistaDespachos != null)
                ActualizarVista();
        }

        private void ActualizarVista()
        {
            if (vistaDespachos == null)
                return;

            vistaDespachos.Refresh();
            ActualizarCantidadMostrada();

            var visibles = vistaDespachos
                .Cast<DespachoDemo>()
                .ToList();

            if (TablaDespachos.SelectedItem
                is not DespachoDemo actual ||
                !visibles.Contains(actual))
            {
                TablaDespachos.SelectedItem =
                    visibles.FirstOrDefault();
            }

            MostrarSeleccionado();
        }

        // ========================================
        // SELECCIÓN
        // ========================================

        private void TablaDespachos_SelectionChanged(
            object sender,
            SelectionChangedEventArgs e)
        {
            if (PanelDetalle == null)
                return;

            MostrarSeleccionado();
        }

        private void MostrarSeleccionado()
        {
            if (PanelDetalle == null ||
                PanelFormulario == null)
                return;

            despachoActual =
                TablaDespachos.SelectedItem as DespachoDemo;

            PanelFormulario.Visibility = Visibility.Collapsed;
            PanelDetalle.Visibility = Visibility.Visible;

            if (despachoActual == null)
            {
                TxtTituloRegistro.Text = "Selecciona un registro";

                TxtCliente.Text = "";
                TxtEquipo.Text = "";
                TxtFecha.Text = "";
                TxtSituacion.Text = "";

                TxtObservacionesDetalle.Text = "";
                TxtTotalDetalle.Text = "Total: $0";

                ListaDetalleLectura.ItemsSource = null;

                BtnPrepararEditar.IsEnabled = false;
                BtnGenerarPdf.IsEnabled = false;
                BtnEliminarDespacho.IsEnabled = false;

                return;
            }

            TxtTituloRegistro.Text =
                "Registro " + despachoActual.RegistroTexto;

            TxtCliente.Text =
                "Cliente: " + despachoActual.Cliente;

            TxtEquipo.Text =
                "Equipo: " + despachoActual.Equipo;

            TxtFecha.Text =
                "Ingreso: " +
                despachoActual.FechaIngreso.ToString("dd/MM/yyyy");

            TxtSituacion.Text =
                "Situación: " + despachoActual.Situacion;

            TxtObservacionesDetalle.Text =
                despachoActual.Preparado
                    ? despachoActual.Observaciones
                    : "Todavía no se ha preparado el despacho.";

            ListaDetalleLectura.ItemsSource =
                despachoActual.Preparado
                    ? despachoActual.Detalles
                    : null;

            TxtTotalDetalle.Text =
                despachoActual.DescuentoMonto > 0
                    ? $"Subtotal: {Precio(despachoActual.Total + despachoActual.DescuentoMonto)}\n" +
                      $"Descuento: -{Precio(despachoActual.DescuentoMonto)}" +
                      (string.IsNullOrWhiteSpace(despachoActual.MotivoDescuento) ? "" : $" · {despachoActual.MotivoDescuento}") +
                      $"\nTotal: {Precio(despachoActual.Total)}"
                    : "Total: " + Precio(despachoActual.Total);

            BtnPrepararEditar.Content =
                despachoActual.Preparado
                    ? "Editar despacho"
                    : "Preparar despacho";

            BtnPrepararEditar.IsEnabled = true;

            BtnGenerarPdf.IsEnabled = despachoActual.Preparado;
            BtnEliminarDespacho.IsEnabled = despachoActual.Preparado && !guardando;

            BtnGenerarPdf.Opacity =
                despachoActual.Preparado ? 1.0 : 0.5;
        }

        // ========================================
        // PREPARAR / EDITAR
        // ========================================

        private void PrepararEditar_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (despachoActual == null)
                return;

            TxtTituloFormulario.Text =
                despachoActual.Preparado
                    ? "Editar despacho"
                    : "Preparar despacho";

            TxtObservaciones.Text =
                despachoActual.Observaciones;

            detallesEdicion.Clear();

            foreach (var detalle in despachoActual.Detalles)
            {
                detallesEdicion.Add(new DetalleDespachoDemo
                {
                    Tipo = detalle.Tipo,
                    CatalogoId = detalle.CatalogoId,
                    Descripcion = detalle.Descripcion,
                    Cantidad = detalle.Cantidad,
                    ValorUnitario = detalle.ValorUnitario
                });
            }

            CmbServicios.SelectedIndex = -1;
            CmbComponentes.SelectedIndex = -1;

            TxtCantidadServicio.Text = "1";
            TxtCantidadComponente.Text = "1";
            TxtConceptoPersonalizado.Clear();
            TxtMontoPersonalizado.Clear();
            CmbDescuento.SelectedIndex = despachoActual.DescuentoTipo switch
            {
                "Monto" => 1,
                "Porcentaje" => 2,
                _ => 0
            };
            TxtDescuento.Text = despachoActual.DescuentoValor.ToString("0.##", CulturaChile);
            TxtMotivoDescuento.Text = despachoActual.MotivoDescuento ?? "";

            ActualizarTotal();

            PanelDetalle.Visibility = Visibility.Collapsed;
            PanelFormulario.Visibility = Visibility.Visible;
        }

        // ========================================
        // AGREGAR SERVICIO / COMPONENTE
        // ========================================

        private void AgregarServicio_Click(
            object sender,
            RoutedEventArgs e)
        {
            AgregarDetalle(
                CmbServicios.SelectedItem as CatalogoDespachoDemo,
                TxtCantidadServicio.Text,
                "Servicio");
        }

        private void AgregarComponente_Click(
            object sender,
            RoutedEventArgs e)
        {
            AgregarDetalle(
                CmbComponentes.SelectedItem as CatalogoDespachoDemo,
                TxtCantidadComponente.Text,
                "Componente");
        }

        private void AgregarCargoPersonalizado_Click(object sender, RoutedEventArgs e)
        {
            string descripcion = TxtConceptoPersonalizado.Text.Trim();
            if (string.IsNullOrWhiteSpace(descripcion) || descripcion.Length > 200 ||
                !decimal.TryParse(TxtMontoPersonalizado.Text, NumberStyles.Number, CulturaChile, out decimal monto) ||
                monto < 0 || monto > 9999999999999999.99m || decimal.Round(monto, 2) != monto)
            {
                Aviso("Ingresa la descripción del trabajo adicional y un monto válido con hasta dos decimales.");
                return;
            }
            detallesEdicion.Add(new DetalleDespachoDemo
            {
                Tipo = "Personalizado",
                Descripcion = descripcion,
                Cantidad = 1,
                ValorUnitario = monto
            });
            TxtConceptoPersonalizado.Clear();
            TxtMontoPersonalizado.Clear();
            ActualizarTotal();
        }

        private void AgregarDetalle(
            CatalogoDespachoDemo? item,
            string textoCantidad,
            string tipo)
        {
            if (item == null)
            {
                Aviso(
                    tipo == "Servicio"
                        ? "Selecciona un servicio."
                        : "Selecciona un componente.");

                return;
            }

            if (!int.TryParse(textoCantidad, out int cantidad) ||
                cantidad <= 0)
            {
                Aviso("Ingresa una cantidad mayor a cero.");
                return;
            }

            var existente = detallesEdicion.FirstOrDefault(d =>
                d.Tipo == tipo &&
                d.CatalogoId == item.Id);

            int cantidadAnterior = existente?.Cantidad ?? 0;

            if ((long)cantidadAnterior + cantidad > int.MaxValue)
            {
                Aviso("La cantidad supera el límite permitido.");
                return;
            }

            if (tipo == "Componente")
            {
                int disponible = item.CantidadDisponible;

                if (despachoActual?.Preparado == true)
                {
                    disponible += despachoActual.Detalles
                        .Where(d =>
                            d.Tipo == "Componente" &&
                            d.CatalogoId == item.Id)
                        .Sum(d => d.Cantidad);
                }

                if (cantidadAnterior + cantidad > disponible)
                {
                    Aviso(
                        $"Inventario insuficiente.\n" +
                        $"Unidades disponibles: {disponible}");

                    return;
                }
            }

            if (existente != null)
            {
                existente.Cantidad += cantidad;
                TablaDetalles.Items.Refresh();
            }
            else
            {
                detallesEdicion.Add(new DetalleDespachoDemo
                {
                    Tipo = tipo,
                    CatalogoId = item.Id,
                    Descripcion = item.Nombre,
                    Cantidad = cantidad,
                    ValorUnitario = item.Valor
                });
            }

            ActualizarTotal();
        }

        private void QuitarDetalle_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (sender is Button boton &&
                boton.Tag is DetalleDespachoDemo detalle)
            {
                detallesEdicion.Remove(detalle);
                ActualizarTotal();
            }
        }

        private void ActualizarTotal()
        {
            if (TxtTotalFormulario == null || TxtSubtotalFormulario == null)
                return;
            if (detallesEdicion.Any(d => !d.PrecioValido))
            {
                TxtSubtotalFormulario.Text = "Revisa los precios unitarios.";
                TxtDescuentoAplicado.Text = "";
                TxtTotalFormulario.Text = "—";
                return;
            }
            decimal subtotal = detallesEdicion.Sum(d => d.Subtotal);
            if (subtotal > 9999999999999999.99m)
            {
                TxtSubtotalFormulario.Text = "El subtotal supera el máximo permitido.";
                TxtDescuentoAplicado.Text = "";
                TxtTotalFormulario.Text = "—";
                return;
            }
            TxtSubtotalFormulario.Text = "Subtotal: " + Precio(subtotal);
            bool valido = CalcularDescuento(subtotal, out _, out _, out decimal descuento);
            TxtDescuentoAplicado.Text = valido ? "Descuento: -" + Precio(descuento) : "Revisa el descuento.";
            TxtTotalFormulario.Text = valido ? Precio(subtotal - descuento) : "—";
        }

        internal static string Precio(decimal monto)
        {
            return "$" + monto.ToString(monto == decimal.Truncate(monto) ? "N0" : "N2", CulturaChile);
        }

        private void DetallesCambiados(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.OldItems != null)
                foreach (DetalleDespachoDemo detalle in e.OldItems)
                    detalle.PropertyChanged -= PrecioCambiado;
            if (e.NewItems != null)
                foreach (DetalleDespachoDemo detalle in e.NewItems)
                    detalle.PropertyChanged += PrecioCambiado;
            ActualizarTotal();
        }

        private void PrecioCambiado(object? sender, PropertyChangedEventArgs e) => ActualizarTotal();

        private void Descuento_Cambiado(object sender, SelectionChangedEventArgs e)
        {
            if (TxtDescuento == null || TxtMotivoDescuento == null)
                return;
            bool aplica = CmbDescuento.SelectedIndex > 0;
            TxtDescuento.IsEnabled = aplica;
            TxtMotivoDescuento.IsEnabled = aplica;
            if (!aplica)
                TxtDescuento.Text = "0";
            ActualizarTotal();
        }

        private void Descuento_TextChanged(object sender, TextChangedEventArgs e) => ActualizarTotal();

        private bool CalcularDescuento(decimal subtotal, out string tipo, out decimal valor, out decimal monto)
        {
            tipo = (CmbDescuento.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "Ninguno";
            valor = 0;
            monto = 0;
            if (subtotal > 9999999999999999.99m)
                return false;
            if (tipo == "Ninguno")
                return true;
            if (!decimal.TryParse(TxtDescuento.Text, NumberStyles.Number, CulturaChile, out valor) ||
                valor < 0 || valor > 9999999999999999.99m || decimal.Round(valor, 2) != valor ||
                (tipo == "Porcentaje" && valor > 100))
                return false;
            monto = tipo == "Porcentaje"
                ? decimal.Round(subtotal * valor / 100, 2, MidpointRounding.AwayFromZero) : valor;
            return monto <= subtotal;
        }

        // ========================================
        // GUARDAR DESPACHO
        // ========================================

        private async void GuardarDespacho_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (despachoActual == null || guardando)
                return;

            string observaciones =
                TxtObservaciones.Text.Trim();

            if (string.IsNullOrWhiteSpace(observaciones))
            {
                Aviso("Ingresa las observaciones o recomendaciones.");
                return;
            }

            if (detallesEdicion.Count == 0)
            {
                Aviso("Agrega al menos un servicio o componente.");
                return;
            }

            if (detallesEdicion.Any(d => !d.PrecioValido) ||
                !CalcularDescuento(detallesEdicion.Sum(d => d.Subtotal), out string descuentoTipo,
                    out decimal descuentoValor, out _))
            {
                Aviso("Revisa los precios y el descuento. El descuento no puede superar el subtotal ni el cien por ciento.");
                return;
            }

            var detalles = detallesEdicion.Select(d =>
                new DetalleDespachoRequest
                {
                    ServicioId = d.Tipo == "Servicio"
                        ? d.CatalogoId
                        : null,

                    InventarioRepuestoId = d.Tipo == "Componente"
                        ? d.CatalogoId
                        : null,

                    Cantidad = d.Cantidad,
                    ValorUnitario = d.ValorUnitario,
                    Descripcion = d.Tipo == "Personalizado" ? d.Descripcion : null
                }).ToList();

            guardando = true;
            IsEnabled = false;

            try
            {
                HttpResponseMessage respuesta;

                if (despachoActual.Preparado &&
                    despachoActual.DespachoId.HasValue)
                {
                    respuesta = await _httpClient.PutAsJsonAsync(
                        $"api/despachos/{despachoActual.DespachoId.Value}",
                        new
                        {
                            ObsRecom = observaciones,
                            DescuentoTipo = descuentoTipo,
                            DescuentoValor = descuentoValor,
                            MotivoDescuento = TxtMotivoDescuento.Text.Trim(),
                            Detalles = detalles
                        });
                }
                else
                {
                    respuesta = await _httpClient.PostAsJsonAsync(
                        "api/despachos",
                        new
                        {
                            RegistroId = despachoActual.RegistroId,
                            ObsRecom = observaciones,
                            DescuentoTipo = descuentoTipo,
                            DescuentoValor = descuentoValor,
                            MotivoDescuento = TxtMotivoDescuento.Text.Trim(),
                            Detalles = detalles
                        });
                }

                using (respuesta)
                {
                    if (!respuesta.IsSuccessStatusCode)
                    {
                        string error =
                            await respuesta.Content.ReadAsStringAsync();

                        Avisos.Show(
                            $"No se pudo guardar.\n\n" +
                            $"HTTP {(int)respuesta.StatusCode}\n{error}",
                            "KerFix Manager",
                            MessageBoxButton.OK,
                            MessageBoxImage.Error);

                        return;
                    }
                }

                await RecargarDespachosAsync();

                Avisos.Show(
                    "Despacho guardado correctamente.",
                    "KerFix Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                Avisos.Show(
                    $"Error al guardar despacho:\n{ex.Message}",
                    "KerFix Manager",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                guardando = false;
                IsEnabled = true;
            }
        }

        private async void EliminarDespacho_Click(object sender, RoutedEventArgs e)
        {
            if (guardando || despachoActual?.DespachoId is not int id)
                return;

            if (Avisos.Show(
                $"¿Eliminar el despacho D-{id:0000} de {despachoActual.Cliente}?\n\n" +
                "Se devolverán sus repuestos al inventario y el registro quedará disponible para preparar nuevamente.",
                "Eliminar despacho", MessageBoxButton.YesNo,
                MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
                return;

            guardando = true;
            IsEnabled = false;
            BtnEliminarDespacho.IsEnabled = false;
            BtnPrepararEditar.IsEnabled = false;
            BtnGenerarPdf.IsEnabled = false;
            try
            {
                using var respuesta = await _httpClient.DeleteAsync($"api/despachos/{id}");
                if (!respuesta.IsSuccessStatusCode)
                    throw new InvalidOperationException(await respuesta.Content.ReadAsStringAsync());

                await RecargarDespachosAsync();
                Avisos.Show("Despacho eliminado y repuestos devueltos al inventario.",
                    "KerFix Manager", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                Avisos.Show($"No se pudo completar la eliminación o actualizar la lista.\n{ex.Message}",
                    "KerFix Manager", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            finally
            {
                guardando = false;
                IsEnabled = true;
                MostrarSeleccionado();
            }
        }

        private void Cancelar_Click(
            object sender,
            RoutedEventArgs e)
        {
            detallesEdicion.Clear();
            MostrarSeleccionado();
        }

        // ========================================
        // GENERAR PDF
        // ========================================

        private async void GenerarPdf_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (despachoActual == null ||
                !despachoActual.Preparado ||
                !despachoActual.DespachoId.HasValue)
            {
                Aviso("Primero debes preparar y guardar el despacho.");
                return;
            }

            var seleccionado = despachoActual;

            try
            {
                // Recuperar los datos reales del cliente y equipo.
                var registros =
                    await _registroApiService.ObtenerRegistrosAsync();

                var clientes =
                    await _clienteApiService.ObtenerClientesAsync();

                var registro = registros.FirstOrDefault(r =>
                    r.Id == seleccionado.RegistroId);

                if (registro == null)
                {
                    Aviso("No se encontró el registro en la API.");
                    return;
                }

                var cliente = clientes.FirstOrDefault(c =>
                    c.Id == registro.IdCliente);

                // Recuperar el despacho actualizado de PostgreSQL.
                var despacho = await _httpClient
                    .GetFromJsonAsync<DespachoApi>(
                        $"api/despachos/{seleccionado.DespachoId.Value}");

                if (despacho == null)
                {
                    Aviso("No se encontró el despacho.");
                    return;
                }

                var detallesPdf = new List<DespachoPdfDetalle>();

                foreach (var detalle in despacho.Detalles)
                {
                    bool componente =
                        detalle.InventarioRepuestoId.HasValue;
                    bool personalizado = !componente && !detalle.ServicioId.HasValue;

                    int catalogoId = componente
                        ? detalle.InventarioRepuestoId!.Value
                        : detalle.ServicioId ?? 0;

                    var catalogo = componente
                        ? componentes.FirstOrDefault(x =>
                            x.Id == catalogoId)
                        : servicios.FirstOrDefault(x =>
                            x.Id == catalogoId);

                    decimal unitario = detalle.Cantidad > 0
                        ? detalle.Valor / detalle.Cantidad
                        : 0;

                    detallesPdf.Add(new DespachoPdfDetalle
                    {
                        Descripcion = personalizado ? detalle.Descripcion ?? "Cargo personalizado" :
                            catalogo?.Nombre ?? $"Elemento #{catalogoId}",

                        Tipo = personalizado ? "Adicional" : componente
                            ? "Repuesto"
                            : "Servicio",

                        Cantidad = detalle.Cantidad,
                        ValorUnitario = unitario,
                        Subtotal = detalle.Valor
                    });
                }

                var datosPdf = new DespachoPdfDatos
                {
                    IdDespacho = despacho.Id,
                    IdRegistro = registro.Id,

                    Cliente = cliente?.Nombre ??
                        seleccionado.Cliente,

                    Telefono = cliente?.Telefono ?? "",

                    TipoEquipo = registro.Tipo,
                    Marca = registro.Marca ?? "",
                    Modelo = registro.Modelo ?? "",
                    Serie = registro.Serie,

                    FechaIngreso = registro.FechaRecepcion,
                    FechaDespacho = despacho.FechaTermino,

                    Observaciones = despacho.ObsRecom ?? "",

                    Detalles = detallesPdf,
                    DescuentoTipo = despacho.DescuentoTipo,
                    DescuentoValor = despacho.DescuentoValor,
                    DescuentoMonto = despacho.DescuentoMonto,
                    MotivoDescuento = despacho.MotivoDescuento,
                    Total = despacho.ValorTotal
                };

                // Elegir dónde guardar.
                var guardar = new SaveFileDialog
                {
                    Title = "Guardar guía de despacho KerFix",
                    Filter = "Documento PDF (*.pdf)|*.pdf",
                    DefaultExt = ".pdf",
                    AddExtension = true,
                    FileName = $"KerFix_Despacho_D-{despacho.Id:0000}.pdf",
                    OverwritePrompt = true
                };

                if (guardar.ShowDialog() != true)
                    return;

                // Generar el archivo.
                await Task.Run(() =>
                    DespachoPdfService.Generar(
                        datosPdf,
                        guardar.FileName));

                Avisos.Show(
                    $"PDF generado correctamente.\n\n{guardar.FileName}",
                    "KerFix",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                Avisos.Show(
                    $"No se pudo generar el PDF:\n\n{ex.Message}",
                    "KerFix",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void Aviso(string mensaje)
        {
            Avisos.Show(
                mensaje,
                "KerFix",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
        }
    }

    // ========================================
    // MODELOS DE LA INTERFAZ
    // ========================================

    public class DespachoDemo
    {
        public int RegistroId { get; set; }
        public int? DespachoId { get; set; }

        public string Cliente { get; set; } = "";
        public string Equipo { get; set; } = "";
        public string EstadoRegistro { get; set; } = "";

        public DateTime FechaIngreso { get; set; }
        public DateTime? FechaTermino { get; set; }

        public bool Preparado { get; set; }

        public string Observaciones { get; set; } = "";

        public decimal ValorTotalGuardado { get; set; }
        public string DescuentoTipo { get; set; } = "Ninguno";
        public decimal DescuentoValor { get; set; }
        public decimal DescuentoMonto { get; set; }
        public string? MotivoDescuento { get; set; }

        public List<DetalleDespachoDemo> Detalles { get; set; } = new();

        public string RegistroTexto =>
            $"R-{RegistroId:0000}";

        public string Situacion =>
            Preparado ? "Preparado" : "Por preparar";

        public decimal Total =>
            Preparado
                ? ValorTotalGuardado
                : Detalles.Sum(d => d.Subtotal);

        public string TotalTexto =>
            Preparado
                ? DespachoView.Precio(Total)
                : "—";
    }

    public class DetalleDespachoDemo : INotifyPropertyChanged
    {
        public string Tipo { get; set; } = "";
        public int CatalogoId { get; set; }

        public string Descripcion { get; set; } = "";

        public int Cantidad { get; set; }
        private decimal valorUnitario;
        private string precioEditable = "0";
        public event PropertyChangedEventHandler? PropertyChanged;
        public bool PrecioValido { get; private set; } = true;
        public decimal ValorUnitario
        {
            get => valorUnitario;
            set
            {
                valorUnitario = value;
                precioEditable = value.ToString("0.############################", CultureInfo.GetCultureInfo("es-CL"));
                PrecioValido = value >= 0 && value <= 9999999999999999.99m && decimal.Round(value, 2) == value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
            }
        }
        public string PrecioEditable
        {
            get => precioEditable;
            set
            {
                precioEditable = value;
                PrecioValido = decimal.TryParse(value, NumberStyles.Number, CultureInfo.GetCultureInfo("es-CL"),
                    out decimal precio) && precio >= 0 && precio <= 9999999999999999.99m &&
                    decimal.Round(precio, 2) == precio;
                if (PrecioValido)
                    valorUnitario = precio;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(""));
            }
        }

        public decimal Subtotal =>
            Cantidad * ValorUnitario;

        public string SubtotalTexto => PrecioValido ? DespachoView.Precio(Subtotal) : "—";

        public string ResumenPrecio =>
            $"{Tipo} · {Cantidad} × " +
            DespachoView.Precio(ValorUnitario) +
            " = " + SubtotalTexto;
    }

    public class CatalogoDespachoDemo
    {
        public int Id { get; set; }

        public string Nombre { get; set; } = "";

        public decimal Valor { get; set; }

        public int CantidadDisponible { get; set; }
    }

    // ========================================
    // MODELOS DE LA API
    // ========================================

    public class DespachoApi
    {
        public int Id { get; set; }
        public int RegistroId { get; set; }

        public DateTime FechaTermino { get; set; }

        public string? ObsRecom { get; set; }
        public decimal ValorTotal { get; set; }
        public string DescuentoTipo { get; set; } = "Ninguno";
        public decimal DescuentoValor { get; set; }
        public decimal DescuentoMonto { get; set; }
        public string? MotivoDescuento { get; set; }

        public List<DetalleDespachoApi> Detalles { get; set; } = new();
    }

    public class DetalleDespachoApi
    {
        public int Id { get; set; }
        public int DespachoId { get; set; }

        public int? InventarioRepuestoId { get; set; }
        public int? ServicioId { get; set; }

        public int Cantidad { get; set; }
        public decimal Valor { get; set; }
        public string? Descripcion { get; set; }
    }

    public class DetalleDespachoRequest
    {
        public int? InventarioRepuestoId { get; set; }
        public int? ServicioId { get; set; }
        public int Cantidad { get; set; }
        public decimal ValorUnitario { get; set; }
        public string? Descripcion { get; set; }
    }

    public class ServicioDespachoApi
    {
        public int Id { get; set; }

        public string Tipo { get; set; } = "";
        public string Descripcion { get; set; } = "";

        public decimal Valor { get; set; }
    }
}
