using System.Globalization;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using KerfixDesktop.Models;
using KerfixDesktop.Services;

namespace KerfixDesktop;

public partial class VentaView : UserControl
{
    private readonly HttpClient _http = new() { BaseAddress = new Uri("https://localhost:7184/") };
    private readonly VentasApiService _ventas;
    private readonly InventarioApiService _inventario;
    private List<ArticuloVenta> _articulos = new();
    private RegistrarVentaRequest? _pendiente;
    private Venta? _ventaDevolucion;
    private RegistrarDevolucionRequest? _devolucionPendiente;
    private bool _guardandoDevolucion;
    private List<Venta> _historial = new();
    private Venta? _ventaCosto;
    private decimal? _costoPendiente;
    private bool _guardandoCosto;
    private bool _cargando;
    private bool _guardando;
    private static readonly CultureInfo Chile = CultureInfo.GetCultureInfo("es-CL");

    public VentaView()
    {
        InitializeComponent();
        _ventas = new VentasApiService(_http);
        _inventario = new InventarioApiService(_http);
        ActualizacionVista.Activar(this, ActualizarPeriodicamenteAsync);
    }

    public async Task RecargarAsync()
    {
        if (_cargando || _pendiente != null || _devolucionPendiente != null || _costoPendiente != null)
            return;
        _cargando = true;
        BtnActualizar.IsEnabled = false;
        BtnVender.IsEnabled = false;
        var anterior = TablaArticulos.SelectedItem as ArticuloVenta;
        try
        {
            var productosTask = _ventas.ObtenerProductosAsync();
            var repuestosTask = _inventario.ObtenerRepuestosAsync();
            var historialTask = _ventas.ObtenerVentasAsync();
            await Task.WhenAll(productosTask, repuestosTask, historialTask);
            _articulos = productosTask.Result.Select(p => new ArticuloVenta
            {
                Id = p.Id, Tipo = "Producto", Nombre = p.Nombre, Cantidad = p.Cantidad, Precio = p.Precio, PrecioCompra = p.PrecioCompra
            }).Concat(repuestosTask.Result.Select(p => new ArticuloVenta
            {
                Id = p.Id, Tipo = "Repuesto",
                Nombre = $"{p.TipoRepuesto} {p.Especificacion} {p.Capacidad}".Trim(),
                Cantidad = p.Cantidad, Precio = p.Precio, PrecioCompra = p.PrecioCompra
            })).OrderBy(p => p.Nombre).ToList();
            _historial = historialTask.Result;
            ActualizarHistorial();
            var actual = historialTask.Result.FirstOrDefault(v => v.Id == _ventaDevolucion?.Id);
            if (actual?.Devolucion != null)
                MostrarDevolucion(actual);
            MostrarArticulos(anterior);
        }
        catch
        {
            _articulos.Clear();
            TablaArticulos.ItemsSource = null;
            TablaHistorial.ItemsSource = null;
            TxtVentasBrutas.Text = TxtMontoReponer.Text = TxtGanancias.Text = "—";
            throw;
        }
        finally
        {
            _cargando = false;
            BtnActualizar.IsEnabled = true;
            ActualizarFormulario();
        }
    }

    private void MostrarArticulos(ArticuloVenta? anterior)
    {
        string buscar = TxtBuscar.Text.Trim();
        var visibles = _articulos.Where(p => p.Nombre.Contains(buscar, StringComparison.OrdinalIgnoreCase) ||
            p.Tipo.Contains(buscar, StringComparison.OrdinalIgnoreCase)).ToList();
        TablaArticulos.ItemsSource = visibles;
        TablaArticulos.SelectedItem = visibles.FirstOrDefault(p => p.Id == anterior?.Id && p.Tipo == anterior.Tipo);
    }

    private void Buscar_Cambiado(object sender, TextChangedEventArgs e)
    {
        if (TablaArticulos != null && _pendiente == null)
            MostrarArticulos(TablaArticulos.SelectedItem as ArticuloVenta);
    }

    private void Articulo_Seleccionado(object sender, SelectionChangedEventArgs e)
    {
        ActualizarFormulario();
        if (!_cargando && TablaArticulos.IsKeyboardFocusWithin && TablaArticulos.SelectedItem != null
            && PanelRegistrarVenta.Visibility == Visibility.Visible)
            Secciones.Mostrar(true);
    }
    private void Cantidad_Cambiada(object sender, TextChangedEventArgs e)
    {
        if (TxtTotal != null)
            ActualizarFormulario();
    }

    private void ActualizarFormulario()
    {
        if (_pendiente != null)
            return;
        var articulo = TablaArticulos.SelectedItem as ArticuloVenta;
        TxtArticulo.Text = articulo?.Nombre ?? "Selecciona un artículo de la lista";
        TxtDisponible.Text = articulo == null ? "" :
            $"{articulo.Tipo} · Disponibles {articulo.Cantidad}\nPrecio {articulo.PrecioTexto}" +
            (articulo.PrecioCompra == null ? "\nCompleta el precio de compra en Inventario para vender este artículo." : "");
        bool cantidadValida = int.TryParse(TxtCantidad.Text, out int cantidad) && cantidad > 0;
        decimal total = articulo != null && cantidadValida ? articulo.Precio * cantidad : 0;
        TxtTotal.Text = "Total " + total.ToString("C0", Chile);
        BtnVender.IsEnabled = !_cargando && !_guardando && articulo != null &&
            cantidadValida && cantidad <= articulo.Cantidad && articulo.PrecioCompra != null;
    }

    private async void Actualizar_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            await RecargarAsync();
            TxtEstado.Text = "Existencias e historial actualizados.";
        }
        catch (Exception ex) { TxtEstado.Text = $"No se pudo actualizar. {ex.Message}"; }
    }

    private async void Vender_Click(object sender, RoutedEventArgs e)
    {
        if (_guardando || _cargando || _guardandoDevolucion || _devolucionPendiente != null)
            return;
        if (_pendiente == null)
        {
            if (TablaArticulos.SelectedItem is not ArticuloVenta articulo ||
                !int.TryParse(TxtCantidad.Text, out int cantidad) ||
                cantidad <= 0 || cantidad > articulo.Cantidad)
            {
                TxtEstado.Text = "Selecciona un artículo y una cantidad disponible mayor a cero.";
                return;
            }
            _pendiente = new RegistrarVentaRequest
            {
                SolicitudId = Guid.NewGuid(), Tipo = articulo.Tipo,
                ArticuloId = articulo.Id, Cantidad = cantidad
            };
        }

        _guardando = true;
        BloquearSolicitud(true);
        BtnVender.IsEnabled = false;
        TxtEstado.Text = "Guardando venta…";
        try
        {
            var venta = await _ventas.RegistrarVentaAsync(_pendiente);
            _pendiente = null;
            TxtEstado.Text = $"Venta N.º {venta.Id} guardada. {venta.Cantidad} unidad(es) · {venta.TotalTexto}";
            TxtCantidad.Text = "1";
            try { await RecargarAsync(); }
            catch (Exception ex) { TxtEstado.Text += $"\nActualiza las existencias. {ex.Message}"; }
        }
        catch (VentaRechazadaException ex)
        {
            _pendiente = null;
            TxtEstado.Text = $"Venta rechazada. {ex.Message}";
            try { await RecargarAsync(); }
            catch (Exception error) { TxtEstado.Text += $"\n{error.Message}"; }
        }
        catch (Exception ex)
        {
            TxtEstado.Text = "No se confirmó la venta. Pulsa Reintentar venta para comprobarla sin duplicarla." +
                $"\n{ex.Message}";
        }
        finally
        {
            _guardando = false;
            BloquearSolicitud(_pendiente != null);
            BtnVender.Content = _pendiente == null ? "Guardar venta" : "Reintentar venta";
            if (_pendiente != null)
                BtnVender.IsEnabled = true;
            else
                ActualizarFormulario();
        }
    }

    private void BloquearSolicitud(bool bloquear)
    {
        TablaArticulos.IsEnabled = !bloquear;
        TablaHistorial.IsEnabled = !bloquear;
        TxtCantidad.IsEnabled = !bloquear;
        TxtBuscar.IsEnabled = !bloquear;
        BtnActualizar.IsEnabled = !bloquear;
        PeriodoVentas.IsEnabled = !bloquear;
    }

    private void Devolucion_Click(object sender, RoutedEventArgs e)
    {
        if (_guardandoCosto || _costoPendiente != null || _guardando || _cargando || _pendiente != null || _guardandoDevolucion ||
            _devolucionPendiente != null || sender is not Button { Tag: Venta venta })
            return;
        MostrarDevolucion(venta);
    }

    private void MostrarDevolucion(Venta venta)
    {
        _ventaDevolucion = venta;
        _ventaCosto = null;
        PanelCosto.Visibility = Visibility.Collapsed;
        PanelRegistrarVenta.Visibility = Visibility.Collapsed;
        PanelDevolucion.Visibility = Visibility.Visible;
        Secciones.Mostrar(true);
        TxtVentaDevolucion.Text = $"Venta N.º {venta.Id} · {venta.Articulo}";
        TxtResumenDevolucion.Text = $"{venta.Cantidad} unidad(es) · Total {venta.TotalTexto}\n" +
            "La entrega corresponde a todas las unidades de esta venta.";
        var devolucion = venta.Devolucion;
        TxtMotivoDevolucion.Text = devolucion?.Motivo ?? "";
        RadioEntregoSi.IsChecked = devolucion?.ProductoEntregado == true;
        RadioEntregoNo.IsChecked = devolucion?.ProductoEntregado == false;
        TxtMontoDevolucion.Text = (devolucion?.MontoDevuelto ?? venta.Total).ToString("0.##", Chile);
        BtnGuardarDevolucion.Visibility = devolucion == null ? Visibility.Visible : Visibility.Collapsed;
        BtnGuardarDevolucion.Content = "Guardar devolución";
        BtnCancelarDevolucion.Content = devolucion == null ? "Cancelar" : "Volver a venta";
        BloquearFormularioDevolucion(devolucion != null);
        TxtEstadoDevolucion.Text = devolucion == null ? "" : DescribirDevolucion(devolucion);
    }

    private static string DescribirDevolucion(DevolucionVenta devolucion)
    {
        string estado = $"Devolución registrada el {devolucion.Fecha:dd/MM/yyyy HH:mm}.";
        if (!devolucion.ProductoEntregado)
            return estado + "\nProducto pendiente de entrega.";
        if (devolucion.UnidadesReintegradas == 0)
            return estado + "\nProducto recibido. El artículo fue eliminado del inventario; incorpóralo manualmente.";
        return estado + $"\nSe reintegraron {devolucion.UnidadesReintegradas} unidad(es) al inventario.";
    }

    private void BloquearFormularioDevolucion(bool bloquear)
    {
        TxtMotivoDevolucion.IsReadOnly = bloquear;
        TxtMontoDevolucion.IsReadOnly = bloquear;
        RadioEntregoSi.IsEnabled = !bloquear;
        RadioEntregoNo.IsEnabled = !bloquear;
    }

    private void CancelarDevolucion_Click(object sender, RoutedEventArgs e)
    {
        if (_guardandoDevolucion || _devolucionPendiente != null)
            return;
        _ventaDevolucion = null;
        PanelDevolucion.Visibility = Visibility.Collapsed;
        PanelRegistrarVenta.Visibility = Visibility.Visible;
        ActualizarFormulario();
    }

    private async void GuardarDevolucion_Click(object sender, RoutedEventArgs e)
    {
        if (_guardandoDevolucion || _guardando || _cargando || _pendiente != null ||
            _ventaDevolucion == null || _ventaDevolucion.Devolucion != null)
            return;

        if (_devolucionPendiente == null)
        {
            if (string.IsNullOrWhiteSpace(TxtMotivoDevolucion.Text) ||
                (RadioEntregoSi.IsChecked != true && RadioEntregoNo.IsChecked != true) ||
                !decimal.TryParse(TxtMontoDevolucion.Text, NumberStyles.Number, Chile, out decimal monto) ||
                monto < 0 || monto > _ventaDevolucion.Total || decimal.Round(monto, 2) != monto)
            {
                TxtEstadoDevolucion.Text = "Ingresa el motivo, indica si entregó el producto y un monto entre cero y el total de la venta, con hasta dos decimales.";
                return;
            }
            _devolucionPendiente = new RegistrarDevolucionRequest
            {
                SolicitudId = Guid.NewGuid(), Motivo = TxtMotivoDevolucion.Text.Trim(),
                ProductoEntregado = RadioEntregoSi.IsChecked == true, MontoDevuelto = monto
            };
        }

        _guardandoDevolucion = true;
        BloquearSolicitud(true);
        BloquearFormularioDevolucion(true);
        BtnGuardarDevolucion.IsEnabled = false;
        BtnCancelarDevolucion.IsEnabled = false;
        TxtEstadoDevolucion.Text = "Guardando devolución…";
        try
        {
            var devolucion = await _ventas.RegistrarDevolucionAsync(_ventaDevolucion.Id, _devolucionPendiente);
            _devolucionPendiente = null;
            _ventaDevolucion.Devolucion = devolucion;
            MostrarDevolucion(_ventaDevolucion);
            try { await RecargarAsync(); }
            catch (Exception ex) { TxtEstadoDevolucion.Text += $"\nActualiza el historial y las existencias. {ex.Message}"; }
        }
        catch (VentaRechazadaException ex)
        {
            _devolucionPendiente = null;
            TxtEstadoDevolucion.Text = $"Devolución rechazada. {ex.Message}";
            try { await RecargarAsync(); }
            catch (Exception error) { TxtEstadoDevolucion.Text += $"\n{error.Message}"; }
        }
        catch (Exception ex)
        {
            TxtEstadoDevolucion.Text = "No se confirmó la devolución. Reintenta para comprobarla sin duplicarla." +
                $"\n{ex.Message}";
        }
        finally
        {
            _guardandoDevolucion = false;
            bool pendiente = _devolucionPendiente != null;
            BloquearSolicitud(pendiente);
            BloquearFormularioDevolucion(pendiente || _ventaDevolucion.Devolucion != null);
            BtnGuardarDevolucion.IsEnabled = true;
            BtnGuardarDevolucion.Content = pendiente ? "Reintentar devolución" : "Guardar devolución";
            BtnCancelarDevolucion.IsEnabled = !pendiente;
            ActualizarFormulario();
        }
    }

    private void ActualizarHistorial()
    {
        var inicio = new DateTime(PeriodoVentas.Anio, PeriodoVentas.Mes, 1);
        var fin = inicio.AddMonths(1);
        var seleccionadas = _historial.Where(v => v.Fecha >= inicio && v.Fecha < fin).ToList();
        TablaHistorial.ItemsSource = seleccionadas;
        var devueltas = _historial.Where(v => v.Devolucion != null &&
            v.Devolucion.Fecha >= inicio && v.Devolucion.Fecha < fin).ToList();
        bool pendientes = seleccionadas.Concat(devueltas).Any(v => v.CostoPendiente);
        TxtVentasBrutas.Text = seleccionadas.Sum(v => v.Total).ToString("C0", Chile);
        TxtMontoReponer.Text = pendientes ? "Pendiente" : (seleccionadas.Sum(v => v.MontoReponer ?? 0) -
            devueltas.Where(v => v.Devolucion!.ProductoEntregado).Sum(v => v.MontoReponer ?? 0)).ToString("C0", Chile);
        TxtGanancias.Text = pendientes ? "Pendiente" : (seleccionadas.Sum(v => v.Ganancia ?? 0) +
            devueltas.Sum(v => v.ImpactoDevolucion ?? 0)).ToString("C0", Chile);
    }
    private void PeriodoVentas_Cambiado(object? sender, EventArgs e)
    {
        if (TablaHistorial != null) ActualizarHistorial();
    }
    private async Task ActualizarPeriodicamenteAsync()
    {
        if (_guardando || _guardandoCosto || _guardandoDevolucion || PanelCosto.Visibility == Visibility.Visible) return;
        try { await RecargarAsync(); }
        catch (Exception ex) { TxtEstado.Text = $"No se pudo actualizar. {ex.Message}"; }
    }
    private void CompletarCosto_Click(object sender, RoutedEventArgs e)
    {
        if (_guardando || _cargando || _guardandoCosto || _pendiente != null || _devolucionPendiente != null ||
            _costoPendiente != null || sender is not Button { Tag: Venta venta } || !venta.CostoPendiente) return;
        _ventaCosto = venta;
        _ventaDevolucion = null;
        PanelRegistrarVenta.Visibility = PanelDevolucion.Visibility = Visibility.Collapsed;
        PanelCosto.Visibility = Visibility.Visible;
        Secciones.Mostrar(true);
        TxtVentaCosto.Text = $"Venta N.º {venta.Id} · {venta.Articulo}\n{venta.FechaTexto} · {venta.Cantidad} unidad(es)";
        TxtCostoHistorico.Clear();
        TxtCostoHistorico.IsReadOnly = false;
        BtnGuardarCosto.IsEnabled = BtnCancelarCosto.IsEnabled = true;
        TxtEstadoCosto.Text = "Ingresa el costo real de la fecha de venta. Una vez confirmado queda conservado.";
    }
    private void CancelarCosto_Click(object sender, RoutedEventArgs e)
    {
        if (_guardandoCosto || _costoPendiente != null) return;
        _ventaCosto = null;
        PanelCosto.Visibility = Visibility.Collapsed;
        PanelRegistrarVenta.Visibility = Visibility.Visible;
    }
    private async void GuardarCosto_Click(object sender, RoutedEventArgs e)
    {
        if (_ventaCosto == null || _guardandoCosto) return;
        if (_costoPendiente == null)
        {
            if (!decimal.TryParse(TxtCostoHistorico.Text, NumberStyles.Number, Chile, out decimal costo) ||
                costo < 0 || costo > 999999999.99m || decimal.Round(costo, 2) != costo)
            { TxtEstadoCosto.Text = "Ingresa un costo histórico válido con hasta dos decimales."; return; }
            _costoPendiente = costo;
        }
        _guardandoCosto = true;
        BloquearSolicitud(true);
        TxtCostoHistorico.IsReadOnly = true;
        BtnGuardarCosto.IsEnabled = BtnCancelarCosto.IsEnabled = false;
        try
        {
            await _ventas.CompletarCostoAsync(_ventaCosto.Id, _costoPendiente.Value);
            _costoPendiente = null;
            _ventaCosto = null;
            PanelCosto.Visibility = Visibility.Collapsed;
            PanelRegistrarVenta.Visibility = Visibility.Visible;
            TxtEstado.Text = "Costo histórico guardado.";
            try { await RecargarAsync(); }
            catch (Exception ex) { TxtEstado.Text += $" Actualiza el historial. {ex.Message}"; }
        }
        catch (VentaRechazadaException ex)
        {
            _costoPendiente = null;
            TxtCostoHistorico.IsReadOnly = false;
            TxtEstadoCosto.Text = ex.Message;
            try { await RecargarAsync(); }
            catch (Exception error) { TxtEstadoCosto.Text += $" {error.Message}"; }
        }
        catch (Exception ex) { TxtEstadoCosto.Text = $"No se confirmó el costo. Reintenta con el mismo valor. {ex.Message}"; }
        finally
        {
            _guardandoCosto = false;
            BloquearSolicitud(_costoPendiente != null);
            BtnGuardarCosto.IsEnabled = true;
            BtnCancelarCosto.IsEnabled = _costoPendiente == null;
        }
    }
}
