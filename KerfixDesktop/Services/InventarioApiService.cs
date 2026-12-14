
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;

namespace KerfixDesktop.Services
{
    public class InventarioApiService
    {
        private readonly HttpClient _httpClient;

        public InventarioApiService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<List<InventarioRepuestoDto>> ObtenerRepuestosAsync()
        {
            return await _httpClient
                .GetFromJsonAsync<List<InventarioRepuestoDto>>(
                    "api/inventario")
                ?? new List<InventarioRepuestoDto>();
        }

        public async Task<InventarioRepuestoDto> CrearRepuestoAsync(
            InventarioRepuestoDto repuesto)
        {
            using var respuesta =
                await _httpClient.PostAsJsonAsync(
                    "api/inventario", repuesto);

            await VerificarRespuestaAsync(respuesta);

            return await respuesta.Content
                .ReadFromJsonAsync<InventarioRepuestoDto>()
                ?? throw new InvalidOperationException(
                    "La API no devolvió el repuesto creado.");
        }

        public async Task<InventarioRepuestoDto> ActualizarRepuestoAsync(
            int id,
            InventarioRepuestoDto repuesto)
        {
            using var respuesta =
                await _httpClient.PutAsJsonAsync(
                    $"api/inventario/{id}", repuesto);

            await VerificarRespuestaAsync(respuesta);

            return await respuesta.Content
                .ReadFromJsonAsync<InventarioRepuestoDto>()
                ?? throw new InvalidOperationException(
                    "La API no devolvió el repuesto actualizado.");
        }

        public async Task EliminarRepuestoAsync(int id)
        {
            using var respuesta =
                await _httpClient.DeleteAsync(
                    $"api/inventario/{id}");

            await VerificarRespuestaAsync(respuesta);
        }

        private static async Task VerificarRespuestaAsync(
            HttpResponseMessage respuesta)
        {
            if (respuesta.IsSuccessStatusCode)
                return;

            string detalle =
                await respuesta.Content.ReadAsStringAsync();

            throw new HttpRequestException(
                $"Error HTTP {(int)respuesta.StatusCode}: {detalle}");
        }
    }

    public class InventarioRepuestoDto
    {
        public int Id { get; set; }

        public string TipoRepuesto { get; set; } = "";
        public string Especificacion { get; set; } = "";
        public string Capacidad { get; set; } = "";

        public int Cantidad { get; set; }
        public decimal Precio { get; set; }
        public decimal? PrecioCompra { get; set; }
    }
}
