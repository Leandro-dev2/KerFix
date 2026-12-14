using System.Net.Http;
using System.Net.Http.Json;
using KerfixDesktop.Models;

namespace KerfixDesktop.Services;

public class VentasApiService(HttpClient httpClient)
{
    public async Task<List<ProductoVenta>> ObtenerProductosAsync()
    {
        return await httpClient.GetFromJsonAsync<List<ProductoVenta>>("api/productos-venta")
            ?? throw new InvalidOperationException("No se recibieron los productos.");
    }

    public async Task GuardarProductoAsync(ProductoVenta producto)
    {
        using var respuesta = producto.Id == 0
            ? await httpClient.PostAsJsonAsync("api/productos-venta", producto)
            : await httpClient.PutAsJsonAsync($"api/productos-venta/{producto.Id}", producto);
        await VerificarAsync(respuesta);
    }

    public async Task EliminarProductoAsync(int id)
    {
        using var respuesta = await httpClient.DeleteAsync($"api/productos-venta/{id}");
        await VerificarAsync(respuesta);
    }

    public async Task<List<Venta>> ObtenerVentasAsync()
    {
        return await httpClient.GetFromJsonAsync<List<Venta>>("api/ventas")
            ?? throw new InvalidOperationException("No se recibieron las ventas.");
    }

    public async Task<Venta> RegistrarVentaAsync(RegistrarVentaRequest datos)
    {
        using var respuesta = await httpClient.PostAsJsonAsync("api/ventas", datos);
        if ((int)respuesta.StatusCode >= 400 && (int)respuesta.StatusCode < 500)
            throw new VentaRechazadaException(await respuesta.Content.ReadAsStringAsync());

        await VerificarAsync(respuesta);
        return await respuesta.Content.ReadFromJsonAsync<Venta>()
            ?? throw new InvalidOperationException("No se recibió la confirmación de venta.");
    }

    public async Task<DevolucionVenta> RegistrarDevolucionAsync(int ventaId, RegistrarDevolucionRequest datos)
    {
        using var respuesta = await httpClient.PostAsJsonAsync($"api/ventas/{ventaId}/devolucion", datos);
        if ((int)respuesta.StatusCode >= 400 && (int)respuesta.StatusCode < 500)
            throw new VentaRechazadaException(await respuesta.Content.ReadAsStringAsync());

        await VerificarAsync(respuesta);
        return await respuesta.Content.ReadFromJsonAsync<DevolucionVenta>()
            ?? throw new InvalidOperationException("No se recibió la confirmación de devolución.");
    }

    private static async Task VerificarAsync(HttpResponseMessage respuesta)
    {
        if (!respuesta.IsSuccessStatusCode)
            throw new HttpRequestException(
                $"HTTP {(int)respuesta.StatusCode}: {await respuesta.Content.ReadAsStringAsync()}");
    }

    public async Task CompletarCostoAsync(int id, decimal precioCompraUnitario)
    {
        using var respuesta = await httpClient.PutAsJsonAsync($"api/ventas/{id}/costo", new { PrecioCompraUnitario = precioCompraUnitario });
        if ((int)respuesta.StatusCode >= 400 && (int)respuesta.StatusCode < 500)
            throw new VentaRechazadaException(await respuesta.Content.ReadAsStringAsync());
        await VerificarAsync(respuesta);
    }

    public async Task<ResumenFinanciero> ObtenerResumenAsync(int anio, int mes)
    {
        return await httpClient.GetFromJsonAsync<ResumenFinanciero>($"api/finanzas/mensual?anio={anio}&mes={mes}")
            ?? throw new InvalidOperationException("No se recibió el resumen del mes.");
    }
}

public class VentaRechazadaException(string mensaje) : Exception(mensaje);
