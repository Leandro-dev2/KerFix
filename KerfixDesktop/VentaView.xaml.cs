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
    private bool _cargando;
    private bool _guardando;
    private static readonly CultureInfo Chile = CultureInfo.GetCultureInfo("es-CL");

    public VentaView()
    {
        InitializeComponent();
        _ventas = new VentasApiService(_http);
        _inventario = new InventarioApiService(_http);
    }

    public async Task RecargarAsync()
    {
        if (_cargando || _pendiente != null)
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
                Id = p.Id, Tipo = "Producto", Nombre = p.Nombre, Cantidad = p.Cantidad, Precio = p.Precio
            }).Concat(repuestosTask.Result.Select(p => new ArticuloVenta
            {
                Id = p.Id, Tipo = "Repuesto",
                Nombre = $"{p.TipoRepuesto} {p.Especificacion} {p.Capacidad}".Trim(),
                Cantidad = p.Cantidad, Precio = p.Precio
            })).OrderBy(p => p.Nombre).ToList();
            TablaHistorial.ItemsSource = historialTask.Result;
            MostrarArticulos(anterior);
        }
        catch
        {
            _articulos.Clear();
            TablaArticulos.ItemsSource = null;
            TablaHistorial.ItemsSource = null;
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

    private void Articulo_Seleccionado(object sender, SelectionChangedEventArgs e) => ActualizarFormulario();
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
            $"{articulo.Tipo} · Disponibles {articulo.Cantidad}\nPrecio {articulo.PrecioTexto}";
        bool cantidadValida = int.TryParse(TxtCantidad.Text, out int cantidad) && cantidad > 0;
        decimal total = articulo != null && cantidadValida ? articulo.Precio * cantidad : 0;
        TxtTotal.Text = "Total " + total.ToString("C0", Chile);
        BtnVender.IsEnabled = !_cargando && !_guardando && articulo != null &&
            cantidadValida && cantidad <= articulo.Cantidad;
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
        if (_guardando || _cargando)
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
        TxtCantidad.IsEnabled = !bloquear;
        TxtBuscar.IsEnabled = !bloquear;
        BtnActualizar.IsEnabled = !bloquear;
    }
}
