using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using KerfixDesktop.Models;

namespace KerfixDesktop.Services
{
    public class ServicioApiService
    {
        private readonly HttpClient _httpClient;

        public ServicioApiService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        // OBTENER TODOS LOS SERVICIOS
        public async Task<List<Servicio>> ObtenerServiciosAsync()
        {
            return await _httpClient
                .GetFromJsonAsync<List<Servicio>>("api/servicios")
                ?? new List<Servicio>();
        }

        // OBTENER SERVICIO POR ID
        public async Task<Servicio?> ObtenerServicioAsync(int id)
        {
            return await _httpClient
                .GetFromJsonAsync<Servicio>($"api/servicios/{id}");
        }

        // CREAR SERVICIO
        public async Task<Servicio> CrearServicioAsync(Servicio servicio)
        {
            var respuesta = await _httpClient.PostAsJsonAsync(
                "api/servicios",
                servicio);

            respuesta.EnsureSuccessStatusCode();

            return await respuesta.Content.ReadFromJsonAsync<Servicio>()
                ?? throw new InvalidOperationException(
                    "La API no devolvió el servicio creado.");
        }

        // ACTUALIZAR SERVICIO
        public async Task<Servicio> ActualizarServicioAsync(
            int id,
            Servicio servicio)
        {
            var respuesta = await _httpClient.PutAsJsonAsync(
                $"api/servicios/{id}",
                servicio);

            respuesta.EnsureSuccessStatusCode();

            return await respuesta.Content.ReadFromJsonAsync<Servicio>()
                ?? throw new InvalidOperationException(
                    "La API no devolvió el servicio actualizado.");
        }

        // ELIMINAR SERVICIO
        public async Task EliminarServicioAsync(int id)
        {
            var respuesta = await _httpClient.DeleteAsync(
                $"api/servicios/{id}");

            respuesta.EnsureSuccessStatusCode();
        }
    }
}