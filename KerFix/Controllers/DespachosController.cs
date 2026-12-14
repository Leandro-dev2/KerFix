
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using KerFix.Data;
using KerFix.Models;
using System.Data;

namespace KerFix.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class DespachosController : ControllerBase
    {
        private readonly KerFixDbContext _context;

        public DespachosController(KerFixDbContext context)
        {
            _context = context;
        }

        // CONSULTAR DESPACHOS
        [HttpGet]
        public async Task<IActionResult> ObtenerDespachos()
        {
            var despachos = await _context.Despachos
                .AsNoTracking()
                .Select(d => new
                {
                    d.Id,
                    d.RegistroId,
                    d.FechaTermino,
                    d.ObsRecom,
                    d.ValorTotal,
                    Subtotal = d.ValorTotal + d.DescuentoMonto,
                    d.DescuentoTipo,
                    d.DescuentoValor,
                    d.DescuentoMonto,
                    d.MotivoDescuento,
                    Detalles = _context.DespachoDetalles
                        .Where(det => det.DespachoId == d.Id)
                        .ToList()
                })
                .ToListAsync();

            return Ok(despachos);
        }

        // CONSULTAR POR ID
        [HttpGet("{id:int}")]
        public async Task<IActionResult> ObtenerDespacho(int id)
        {
            var despacho = await _context.Despachos
                .AsNoTracking()
                .Where(d => d.Id == id)
                .Select(d => new
                {
                    d.Id,
                    d.RegistroId,
                    d.FechaTermino,
                    d.ObsRecom,
                    d.ValorTotal,
                    Subtotal = d.ValorTotal + d.DescuentoMonto,
                    d.DescuentoTipo,
                    d.DescuentoValor,
                    d.DescuentoMonto,
                    d.MotivoDescuento,
                    Detalles = _context.DespachoDetalles
                        .Where(det => det.DespachoId == d.Id)
                        .ToList()
                })
                .FirstOrDefaultAsync();

            if (despacho == null)
                return NotFound("Despacho no encontrado");

            return Ok(despacho);
        }

        // CREAR DESPACHO
        [HttpPost]
        public async Task<IActionResult> CrearDespacho(
            [FromBody] GuardarDespachoRequest datos)
        {
            var error = ValidarDetalles(datos.Detalles);

            if (error != null)
                return BadRequest(error);

            await using var transaccion =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable);

            try
            {
                var registro = await _context.Registros
                    .FindAsync(datos.RegistroId);

                if (registro == null)
                    return BadRequest("Registro no encontrado");

                // Solo equipos completados pueden despacharse.
                if (registro.Estado != "Completado")
                {
                    return BadRequest(
                        "Solo puedes preparar despachos " +
                        "de registros completados.");
                }

                bool existe = await _context.Despachos
                    .AnyAsync(d => d.RegistroId == datos.RegistroId);

                if (existe)
                    return BadRequest(
                        "Este registro ya tiene un despacho.");

                var despacho = new Despacho
                {
                    RegistroId = datos.RegistroId,
                    FechaTermino = DateTime.Now,
                    ObsRecom = datos.ObsRecom,
                    ValorTotal = 0
                };

                _context.Despachos.Add(despacho);
                await _context.SaveChangesAsync();

                decimal subtotal = await AgregarDetalles(despacho.Id, datos.Detalles);
                AplicarDescuento(despacho, subtotal, datos.DescuentoTipo ?? "Ninguno",
                    datos.DescuentoValor ?? 0, datos.MotivoDescuento);

                // El registro ya está completado.
                // No necesitamos cambiar su estado.

                await _context.SaveChangesAsync();
                await transaccion.CommitAsync();

                return CreatedAtAction(
                    nameof(ObtenerDespacho),
                    new { id = despacho.Id },
                    new
                    {
                        despacho.Id,
                        despacho.RegistroId,
                        despacho.ValorTotal,
                        Mensaje = "Despacho creado correctamente"
                    });
            }
            catch (ArgumentException ex)
            {
                await transaccion.RollbackAsync();
                return BadRequest(ex.Message);
            }
            catch (Exception)
            {
                await transaccion.RollbackAsync();
                return StatusCode(
                    500, "No se pudo crear el despacho");
            }
        }

        // EDITAR DESPACHO
        [HttpPut("{id:int}")]
        public async Task<IActionResult> EditarDespacho(
            int id,
            [FromBody] EditarDespachoRequest datos)
        {
            var error = ValidarDetalles(datos.Detalles);

            if (error != null)
                return BadRequest(error);

            await using var transaccion =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable);

            try
            {
                var despacho = await _context.Despachos
                    .FindAsync(id);

                if (despacho == null)
                    return NotFound("Despacho no encontrado");

                var registro = await _context.Registros
                    .FindAsync(despacho.RegistroId);

                if (registro == null ||
                    registro.Estado != "Completado")
                {
                    return BadRequest(
                        "El registro debe estar completado " +
                        "para editar su despacho.");
                }

                var anteriores = await _context.DespachoDetalles
                    .Where(d => d.DespachoId == id)
                    .ToListAsync();

                await DevolverInventario(anteriores);

                _context.DespachoDetalles.RemoveRange(anteriores);

                await _context.SaveChangesAsync();

                despacho.ObsRecom = datos.ObsRecom;

                decimal subtotal = await AgregarDetalles(id, datos.Detalles);
                AplicarDescuento(despacho, subtotal,
                    datos.DescuentoTipo ?? despacho.DescuentoTipo,
                    datos.DescuentoValor ?? despacho.DescuentoValor,
                    datos.DescuentoTipo == null ? despacho.MotivoDescuento : datos.MotivoDescuento);

                await _context.SaveChangesAsync();
                await transaccion.CommitAsync();

                return Ok(new
                {
                    despacho.Id,
                    despacho.ValorTotal,
                    Mensaje = "Despacho actualizado correctamente"
                });
            }
            catch (ArgumentException ex)
            {
                await transaccion.RollbackAsync();
                return BadRequest(ex.Message);
            }
            catch (Exception)
            {
                await transaccion.RollbackAsync();
                return StatusCode(
                    500, "No se pudo actualizar el despacho");
            }
        }

        // ANULAR DESPACHO
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> AnularDespacho(int id)
        {
            await using var transaccion =
                await _context.Database.BeginTransactionAsync(
                    IsolationLevel.Serializable);

            try
            {
                var despacho = await _context.Despachos.FindAsync(id);

                if (despacho == null)
                    return NotFound("Despacho no encontrado");

                var detalles = await _context.DespachoDetalles
                    .Where(d => d.DespachoId == id)
                    .ToListAsync();

                await DevolverInventario(detalles);

                // El estado del registro no cambia.
                // Sigue completado y puede prepararse nuevamente.

                _context.DespachoDetalles.RemoveRange(detalles);
                _context.Despachos.Remove(despacho);

                await _context.SaveChangesAsync();
                await transaccion.CommitAsync();

                return Ok(new
                {
                    Mensaje = "Despacho anulado correctamente",
                    InventarioRestaurado = true
                });
            }
            catch (Exception)
            {
                await transaccion.RollbackAsync();
                return StatusCode(
                    500, "No se pudo anular el despacho");
            }
        }

        // VALIDAR DETALLES
        private static string? ValidarDetalles(
            List<DetalleRequest>? detalles)
        {
            if (detalles == null || detalles.Count == 0)
                return "Debes agregar un servicio o repuesto";

            foreach (var item in detalles)
            {
                if (item.Cantidad <= 0)
                    return "La cantidad debe ser mayor a cero";
                if (item.ValorUnitario is decimal precio &&
                    (precio < 0 || precio > 9999999999999999.99m || decimal.Round(precio, 2) != precio))
                    return "El valor unitario debe ser positivo o cero y tener hasta dos decimales.";

                bool tieneRepuesto =
                    item.InventarioRepuestoId.HasValue;

                bool tieneServicio =
                    item.ServicioId.HasValue;

                if (tieneRepuesto && tieneServicio)
                    return "Cada detalle debe indicar un solo origen.";
                if (!tieneRepuesto && !tieneServicio &&
                    (string.IsNullOrWhiteSpace(item.Descripcion) || item.Descripcion.Trim().Length > 200 ||
                     item.ValorUnitario == null))
                    return "El cargo personalizado requiere una descripción de hasta 200 caracteres y un valor.";
            }

            return null;
        }

        // AGREGAR DETALLES Y DESCONTAR INVENTARIO
        private async Task<decimal> AgregarDetalles(
            int despachoId,
            List<DetalleRequest> detalles)
        {
            decimal total = 0;

            foreach (var item in detalles)
            {
                decimal precio;

                if (item.InventarioRepuestoId.HasValue)
                {
                    var repuesto = await _context.InventarioRepuestos
                        .FindAsync(item.InventarioRepuestoId.Value);

                    if (repuesto == null)
                        throw new ArgumentException(
                            "Repuesto no encontrado");

                    if (repuesto.Cantidad < item.Cantidad)
                        throw new ArgumentException(
                            "Inventario insuficiente");

                    precio = repuesto.Precio;
                    repuesto.Cantidad -= item.Cantidad;
                }
                else if (item.ServicioId.HasValue)
                {
                    var servicio = await _context.Servicios
                        .FindAsync(item.ServicioId!.Value);

                    if (servicio == null)
                        throw new ArgumentException(
                            "Servicio no encontrado");

                    precio = servicio.Valor;
                }
                else
                {
                    precio = item.ValorUnitario!.Value;
                }

                precio = item.ValorUnitario ?? precio;
                decimal subtotal = precio * item.Cantidad;
                if (subtotal > 9999999999999999.99m || total + subtotal > 9999999999999999.99m)
                    throw new ArgumentException("El subtotal supera el máximo permitido.");

                _context.DespachoDetalles.Add(
                    new DespachoDetalle
                    {
                        DespachoId = despachoId,
                        InventarioRepuestoId = item.InventarioRepuestoId,
                        ServicioId = item.ServicioId,
                        Cantidad = item.Cantidad,
                        Valor = subtotal,
                        Descripcion = !item.ServicioId.HasValue && !item.InventarioRepuestoId.HasValue
                            ? item.Descripcion!.Trim() : null
                    });

                total += subtotal;
            }

            return total;
        }

        // RESTAURAR INVENTARIO
        private static void AplicarDescuento(Despacho despacho, decimal subtotal,
            string tipo, decimal valor, string? motivo)
        {
            if (tipo is not ("Ninguno" or "Monto" or "Porcentaje") ||
                valor < 0 || valor > 9999999999999999.99m || decimal.Round(valor, 2) != valor)
                throw new ArgumentException("El descuento no es válido.");
            if ((tipo == "Ninguno" && valor != 0) || (tipo == "Porcentaje" && valor > 100))
                throw new ArgumentException("El porcentaje debe estar entre cero y cien.");
            if (motivo?.Trim().Length > 200)
                throw new ArgumentException("El motivo del descuento admite hasta 200 caracteres.");

            decimal monto = tipo switch
            {
                "Monto" => valor,
                "Porcentaje" => decimal.Round(subtotal * valor / 100, 2, MidpointRounding.AwayFromZero),
                _ => 0
            };
            if (monto > subtotal)
                throw new ArgumentException("El descuento no puede superar el subtotal.");

            despacho.DescuentoTipo = tipo;
            despacho.DescuentoValor = valor;
            despacho.DescuentoMonto = monto;
            despacho.MotivoDescuento = monto > 0 ? motivo?.Trim() : null;
            despacho.ValorTotal = subtotal - monto;
        }

        private async Task DevolverInventario(
            List<DespachoDetalle> detalles)
        {
            foreach (var detalle in detalles)
            {
                if (!detalle.InventarioRepuestoId.HasValue)
                    continue;

                var repuesto = await _context.InventarioRepuestos
                    .FindAsync(detalle.InventarioRepuestoId.Value);

                if (repuesto == null)
                {
                    throw new ArgumentException(
                        "No se encontró el repuesto " +
                        "para restaurar el inventario");
                }

                repuesto.Cantidad += detalle.Cantidad;
            }
        }

        public class GuardarDespachoRequest
        {
            public int RegistroId { get; set; }
            public string? ObsRecom { get; set; }
            public List<DetalleRequest> Detalles { get; set; } = new();
            public string? DescuentoTipo { get; set; }
            public decimal? DescuentoValor { get; set; }
            public string? MotivoDescuento { get; set; }
        }

        public class EditarDespachoRequest
        {
            public string? ObsRecom { get; set; }
            public List<DetalleRequest> Detalles { get; set; } = new();
            public string? DescuentoTipo { get; set; }
            public decimal? DescuentoValor { get; set; }
            public string? MotivoDescuento { get; set; }
        }

        public class DetalleRequest
        {
            public int? InventarioRepuestoId { get; set; }
            public int? ServicioId { get; set; }
            public int Cantidad { get; set; }
            public decimal? ValorUnitario { get; set; }
            public string? Descripcion { get; set; }
        }
    }
}
