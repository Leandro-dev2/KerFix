using System.ComponentModel.DataAnnotations;
using KerFix.Data;
using KerFix.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace KerFix.Controllers;

[ApiController]
[Route("api/ventas/{ventaId:int}/devolucion")]
public class DevolucionesVentaController(KerFixDbContext context) : ControllerBase
{
    [HttpPost]
    public async Task<IActionResult> Registrar(int ventaId, RegistrarDevolucionRequest datos)
    {
        if (datos.SolicitudId == Guid.Empty || string.IsNullOrWhiteSpace(datos.Motivo) ||
            datos.ProductoEntregado == null || datos.MontoDevuelto == null ||
            decimal.Round(datos.MontoDevuelto.Value, 2) != datos.MontoDevuelto)
            return BadRequest("Completa el motivo, la entrega del producto y un monto con hasta dos decimales.");

        var solicitud = await context.DevolucionesVenta.AsNoTracking()
            .SingleOrDefaultAsync(d => d.SolicitudId == datos.SolicitudId);
        if (solicitud != null)
            return ResponderExistente(solicitud, ventaId, datos);

        await using var transaction = await context.Database.BeginTransactionAsync();
        try
        {
            // Serializa las devoluciones del mismo registro, incluso entre distintas instancias.
            await context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT id FROM venta WHERE id = {ventaId} FOR UPDATE");
            var venta = await context.Ventas.AsNoTracking().SingleOrDefaultAsync(v => v.Id == ventaId);
            if (venta == null)
                return NotFound("Venta no encontrada.");

            var anterior = await context.DevolucionesVenta.AsNoTracking()
                .SingleOrDefaultAsync(d => d.VentaId == ventaId);
            if (anterior != null)
                return ResponderExistente(anterior, ventaId, datos);

            if (datos.MontoDevuelto > venta.Total)
                return BadRequest("El monto devuelto no puede superar el total de la venta.");

            int unidades = datos.ProductoEntregado.Value ? await ReintegrarInventario(venta) : 0;
            var devolucion = new DevolucionVenta
            {
                SolicitudId = datos.SolicitudId, VentaId = ventaId, Fecha = DateTime.Now,
                Motivo = datos.Motivo.Trim(), ProductoEntregado = datos.ProductoEntregado.Value,
                MontoDevuelto = datos.MontoDevuelto.Value, UnidadesReintegradas = unidades
            };
            context.DevolucionesVenta.Add(devolucion);
            await context.SaveChangesAsync();
            await transaction.CommitAsync();
            return Ok(devolucion);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" })
        {
            await transaction.RollbackAsync();
            await transaction.DisposeAsync();
            context.ChangeTracker.Clear();
            var existente = await context.DevolucionesVenta.AsNoTracking()
                .SingleAsync(d => d.SolicitudId == datos.SolicitudId);
            return ResponderExistente(existente, ventaId, datos);
        }
        catch (InvalidOperationException ex)
        {
            await transaction.RollbackAsync();
            return Conflict(ex.Message);
        }
    }

    private async Task<int> ReintegrarInventario(Venta venta)
    {
        int limite = int.MaxValue - venta.Cantidad;
        if (venta.Tipo == "Producto" && venta.ProductoVentaId is int productoId)
        {
            int modificados = await context.ProductosVenta.Where(p => p.Id == productoId && p.Cantidad <= limite)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(p => p.Cantidad, p => p.Cantidad + venta.Cantidad)
                    .SetProperty(p => p.Activo, true));
            if (modificados == 0 && await context.ProductosVenta.AnyAsync(p => p.Id == productoId))
                throw new InvalidOperationException("La cantidad resultante supera el límite del inventario.");
            return modificados == 0 ? 0 : venta.Cantidad;
        }
        if (venta.Tipo == "Repuesto" && venta.InventarioRepuestoId is int repuestoId)
        {
            int modificados = await context.InventarioRepuestos.Where(p => p.Id == repuestoId && p.Cantidad <= limite)
                .ExecuteUpdateAsync(update => update.SetProperty(p => p.Cantidad, p => p.Cantidad + venta.Cantidad));
            if (modificados == 0 && await context.InventarioRepuestos.AnyAsync(p => p.Id == repuestoId))
                throw new InvalidOperationException("La cantidad resultante supera el límite del inventario.");
            return modificados == 0 ? 0 : venta.Cantidad;
        }
        // Las ventas históricas pueden corresponder a repuestos eliminados del catálogo.
        return 0;
    }

    private IActionResult ResponderExistente(DevolucionVenta devolucion, int ventaId, RegistrarDevolucionRequest datos)
    {
        if (devolucion.SolicitudId != datos.SolicitudId || devolucion.VentaId != ventaId ||
            devolucion.Motivo != datos.Motivo.Trim() || devolucion.ProductoEntregado != datos.ProductoEntregado ||
            devolucion.MontoDevuelto != datos.MontoDevuelto)
            return Conflict("La venta ya tiene una devolución o la solicitud pertenece a otra operación.");
        return Ok(devolucion);
    }
}

public class RegistrarDevolucionRequest
{
    public Guid SolicitudId { get; set; }
    [Required, StringLength(1000)]
    public string Motivo { get; set; } = "";
    [Required]
    public bool? ProductoEntregado { get; set; }
    [Required, Range(typeof(decimal), "0", "9999999999999999.99", ParseLimitsInInvariantCulture = true)]
    public decimal? MontoDevuelto { get; set; }
}
