using System.Globalization;
using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using KerfixDesktop.Models;
using KerfixDesktop.Services;

namespace KerfixDesktop;

public partial class ProductosVentaView : UserControl
{
    private readonly VentasApiService _api = new(new HttpClient { BaseAddress = new Uri("https://localhost:7184/") });
    private List<ProductoVenta> _productos = new();
    private int _idEdicion;
    private bool _guardando;
    private static readonly CultureInfo Chile = CultureInfo.GetCultureInfo("es-CL");

    public ProductosVentaView()
    {
        InitializeComponent();
    }

    public async Task RecargarAsync()
    {
        _productos = await _api.ObtenerProductosAsync();
        MostrarProductos();
    }

    private void MostrarProductos()
    {
        string buscar = TxtBuscar.Text.Trim();
        TablaProductos.ItemsSource = _productos.Where(p =>
            p.Nombre.Contains(buscar, StringComparison.OrdinalIgnoreCase) ||
            p.Descripcion.Contains(buscar, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private void Buscar_Cambiado(object sender, TextChangedEventArgs e)
    {
        if (TablaProductos != null)
            MostrarProductos();
    }

    private void Nuevo_Click(object sender, RoutedEventArgs e)
    {
        _idEdicion = 0;
        TxtTitulo.Text = "Nuevo producto";
        TxtNombre.Clear();
        TxtDescripcion.Clear();
        TxtStock.Text = "0";
        TxtPrecio.Clear();
        TxtPrecioCompra.Clear();
        TxtEstado.Text = "";
    }

    private void Editar_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: ProductoVenta producto })
            return;
        _idEdicion = producto.Id;
        TxtTitulo.Text = "Editar producto";
        TxtNombre.Text = producto.Nombre;
        TxtDescripcion.Text = producto.Descripcion;
        TxtStock.Text = producto.Cantidad.ToString();
        TxtPrecio.Text = producto.Precio.ToString("0.##", Chile);
        TxtPrecioCompra.Text = producto.PrecioCompra?.ToString("0.##", Chile) ?? "";
        TxtEstado.Text = "";
    }

    private async void Guardar_Click(object sender, RoutedEventArgs e)
    {
        if (_guardando)
            return;
        if (string.IsNullOrWhiteSpace(TxtNombre.Text) ||
            !int.TryParse(TxtStock.Text, out int cantidad) || cantidad < 0 ||
            !decimal.TryParse(TxtPrecio.Text, NumberStyles.Number, Chile, out decimal precio) ||
            precio < 0 || precio > 999999999.99m || decimal.Round(precio, 2) != precio ||
            !decimal.TryParse(TxtPrecioCompra.Text, NumberStyles.Number, Chile, out decimal compra) ||
            compra < 0 || compra > 999999999.99m || decimal.Round(compra, 2) != compra)
        {
            TxtEstado.Text = "Ingresa un nombre, cantidad entera desde cero y precios de compra y venta válidos con hasta dos decimales.";
            return;
        }
        _guardando = true;
        IsEnabled = false;
        try
        {
            await _api.GuardarProductoAsync(new ProductoVenta
            {
                Id = _idEdicion, Nombre = TxtNombre.Text.Trim(), Descripcion = TxtDescripcion.Text.Trim(),
                Cantidad = cantidad, Precio = precio, PrecioCompra = compra
            });
            Nuevo_Click(this, new RoutedEventArgs());
            TxtEstado.Text = "Producto guardado.";
            await RecargarAsync();
        }
        catch (Exception ex)
        {
            TxtEstado.Text = $"No se pudo guardar o actualizar la lista. {ex.Message}";
        }
        finally
        {
            _guardando = false;
            IsEnabled = true;
        }
    }

    private async void Eliminar_Click(object sender, RoutedEventArgs e)
    {
        if (_guardando || sender is not Button { Tag: ProductoVenta producto })
            return;
        if (Avisos.Show($"¿Eliminar {producto.Nombre} de los productos disponibles para venta?",
            "Eliminar producto", MessageBoxButton.YesNo, MessageBoxImage.Warning,
            MessageBoxResult.No) != MessageBoxResult.Yes)
            return;

        _guardando = true;
        IsEnabled = false;
        try
        {
            await _api.EliminarProductoAsync(producto.Id);
            if (_idEdicion == producto.Id)
                Nuevo_Click(this, new RoutedEventArgs());
            TxtEstado.Text = "Producto eliminado.";
            await RecargarAsync();
        }
        catch (Exception ex)
        {
            TxtEstado.Text = $"No se pudo eliminar o actualizar la lista. {ex.Message}";
        }
        finally
        {
            _guardando = false;
            IsEnabled = true;
        }
    }
}
