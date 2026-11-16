
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using KerFix.Data;
using KerFix.Models;

namespace KerFix.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class RegistrosController : ControllerBase
    {
        private readonly KerFixDbContext _context;

        public RegistrosController(KerFixDbContext context)
        {
            _context = context;
        }

        // OBTENER TODOS LOS REGISTROS
        [HttpGet]
        public async Task<ActionResult<IEnumerable<Registro>>> ObtenerRegistros()
        {
            var registros = await _context.Registros.ToListAsync();
            return Ok(registros);
        }

        // OBTENER REGISTRO POR ID
        [HttpGet("{id:int}")]
        public async Task<ActionResult<Registro>> ObtenerRegistro(int id)
        {
            var registro = await _context.Registros.FindAsync(id);

            if (registro is null)
                return NotFound("Registro no encontrado");

            return Ok(registro);
        }

        // CREAR REGISTRO
        [HttpPost]
        public async Task<ActionResult<Registro>> CrearRegistro(
            [FromBody] Registro registro)
        {
            var clienteExiste = await _context.Clientes
                .AnyAsync(c => c.Id == registro.IdCliente);

            if (!clienteExiste)
                return BadRequest("El cliente indicado no existe");

            string estado = NormalizarEstado(registro.Estado);

            if (estado != "Pendiente" &&
                estado != "En revision")
            {
                return BadRequest("Estado inicial no válido");
            }

            registro.FechaRecepcion = DateTime.UtcNow;
            registro.Estado = estado;

            _context.Registros.Add(registro);
            await _context.SaveChangesAsync();

            return CreatedAtAction(
                nameof(ObtenerRegistro),
                new { id = registro.Id },
                registro);
        }

        // EDITAR REGISTRO
        [HttpPut("{id:int}")]
        public async Task<ActionResult<Registro>> EditarRegistro(
            int id,
            [FromBody] Registro datos)
        {
            var registro = await _context.Registros.FindAsync(id);

            if (registro is null)
                return NotFound("Registro no encontrado");

            var clienteExiste = await _context.Clientes
                .AnyAsync(c => c.Id == datos.IdCliente);

            if (!clienteExiste)
                return BadRequest("El cliente indicado no existe");

            string estado = NormalizarEstado(datos.Estado);

            if (estado != "Pendiente" &&
                estado != "En revision" &&
                estado != "Completado")
            {
                return BadRequest("Estado no válido");
            }

            registro.IdCliente = datos.IdCliente;
            registro.Tipo = datos.Tipo;
            registro.Marca = datos.Marca;
            registro.Modelo = datos.Modelo;
            registro.Serie = datos.Serie;
            registro.DiagnosticoCliente = datos.DiagnosticoCliente;
            registro.Estado = estado;

            // Conservar fecha original
            await _context.SaveChangesAsync();

            return Ok(registro);
        }

        // ELIMINAR REGISTRO
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> EliminarRegistro(int id)
        {
            var registro = await _context.Registros.FindAsync(id);

            if (registro is null)
                return NotFound("Registro no encontrado");

            _context.Registros.Remove(registro);
            await _context.SaveChangesAsync();

            return NoContent();
        }

        // NORMALIZAR ESTADOS PARA POSTGRESQL
        private static string NormalizarEstado(string? estado)
        {
            string valor = (estado ?? "").Trim();

            return valor.ToLowerInvariant() switch
            {
                "pendiente" => "Pendiente",
                "en revisión" => "En revision",
                "en revision" => "En revision",
                "completado" => "Completado",
                _ => valor
            };
        }
    }
}
