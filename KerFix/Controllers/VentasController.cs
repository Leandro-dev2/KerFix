using System.ComponentModel.DataAnnotations;
using KerFix.Data;
using KerFix.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace KerFix.Controllers;

[ApiController]
[Route("api/ventas")]
public class VentasController(KerFixDbContext context) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Obtener()
    {
        return Ok(await context.Ventas.AsNoTracking().Include(v => v.Devolucion)
            .OrderByDescending(v => v.Fecha).ThenByDescending(v => v.Id).ToListAsync());
    }

    [HttpGet("solicitud/{solicitudId:guid}")]
    public async Task<IActionResult> ObtenerSolicitud(Guid solicitudId)
    {
        var venta = await context.Ventas.AsNoTracking().Include(v => v.Devolucion)
            .SingleOrDefaultAsync(v => v.SolicitudId == solicitudId);
        return venta == null ? NotFound() : Ok(venta);
    }

    [HttpPost]
    public async Task<IActionResult> Registrar(RegistrarVentaRequest datos)
    {
        if (datos.SolicitudId == Guid.Empty || datos.Tipo is not ("Producto" or "Repuesto"))
            return BadRequest("La solicitud de venta no es válida.");

        var existente = await context.Ventas.AsNoTracking()
            .SingleOrDefaultAsync(v => v.SolicitudId == datos.SolicitudId);
        if (existente != null)
            return ResponderExistente(existente, datos);

        await using var transaction = await context.Database.BeginTransactionAsync();
        try
        {
            var venta = new Venta
            {
                SolicitudId = datos.SolicitudId, Fecha = DateTime.Now,
                Tipo = datos.Tipo, Cantidad = datos.Cantidad
            };

            if (datos.Tipo == "Producto")
            {
                int modificados = await context.ProductosVenta
                    .Where(p => p.Id == datos.ArticuloId && p.Activo && p.Cantidad >= datos.Cantidad)
                    .ExecuteUpdateAsync(update => update.SetProperty(p => p.Cantidad, p => p.Cantidad - datos.Cantidad));
                if (modificados == 0)
                    return Conflict("Producto no disponible o existencias insuficientes.");

                var producto = await context.ProductosVenta.AsNoTracking()
                    .SingleAsync(p => p.Id == datos.ArticuloId);
                venta.ProductoVentaId = producto.Id;
                venta.Articulo = producto.Nombre;
                venta.PrecioUnitario = producto.Precio;
                venta.PrecioCompraUnitario = producto.PrecioCompra;
            }
            else
            {
                int modificados = await context.InventarioRepuestos
                    .Where(p => p.Id == datos.ArticuloId && p.Cantidad >= datos.Cantidad)
                    .ExecuteUpdateAsync(update => update.SetProperty(p => p.Cantidad, p => p.Cantidad - datos.Cantidad));
                if (modificados == 0)
                    return Conflict("Repuesto no disponible o existencias insuficientes.");

                var repuesto = await context.InventarioRepuestos.AsNoTracking()
                    .SingleAsync(p => p.Id == datos.ArticuloId);
                venta.InventarioRepuestoId = repuesto.Id;
                venta.Articulo = $"{repuesto.TipoRepuesto} {repuesto.Especificacion} {repuesto.Capacidad}".Trim();
                venta.PrecioUnitario = repuesto.Precio;
                venta.PrecioCompraUnitario = repuesto.PrecioCompra;
            }

            venta.Total = venta.PrecioUnitario * datos.Cantidad;
            if (venta.PrecioCompraUnitario == null)
                return Conflict("Completa el precio de compra en Inventario antes de vender este artículo.");
            if (venta.MontoReponer > 9999999999999999.99m)
                return BadRequest("El monto a reponer supera el máximo permitido.");
            if (venta.Total > 9999999999999999.99m)
                return BadRequest("El total de la venta supera el máximo permitido.");

            context.Ventas.Add(venta);
            await context.SaveChangesAsync();
            await transaction.CommitAsync();
            return Ok(venta);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" })
        {
            await transaction.RollbackAsync();
            await transaction.DisposeAsync();
            context.ChangeTracker.Clear();
            var venta = await context.Ventas.AsNoTracking()
                .SingleAsync(v => v.SolicitudId == datos.SolicitudId);
            return ResponderExistente(venta, datos);
        }
    }

    private IActionResult ResponderExistente(Venta venta, RegistrarVentaRequest datos)
    {
        int? articuloId = venta.Tipo == "Producto" ? venta.ProductoVentaId : venta.InventarioRepuestoId;
        if (venta.Tipo != datos.Tipo || articuloId != datos.ArticuloId || venta.Cantidad != datos.Cantidad)
            return Conflict("Esta solicitud ya pertenece a otra venta.");
        return Ok(venta);
    }

    [HttpPut("{id:int}/costo")]
    public async Task<IActionResult> CompletarCosto(int id, CompletarCostoRequest datos)
    {
        if (datos.PrecioCompraUnitario == null ||
            decimal.Round(datos.PrecioCompraUnitario.Value, 2) != datos.PrecioCompraUnitario)
            return BadRequest("Ingresa el costo histórico real con hasta dos decimales.");
        var venta = await context.Ventas.AsNoTracking().SingleOrDefaultAsync(v => v.Id == id);
        if (venta == null)
            return NotFound("Venta no encontrada.");
        if (venta.Cantidad * datos.PrecioCompraUnitario > 9999999999999999.99m)
            return BadRequest("El monto a reponer supera el máximo permitido.");
        int modificados = await context.Ventas.Where(v => v.Id == id && v.PrecioCompraUnitario == null)
            .ExecuteUpdateAsync(update => update.SetProperty(v => v.PrecioCompraUnitario, datos.PrecioCompraUnitario));
        if (modificados == 0 && await context.Ventas.AnyAsync(v => v.Id == id && v.PrecioCompraUnitario != datos.PrecioCompraUnitario))
            return Conflict("El costo histórico ya fue registrado y se conserva como parte de la venta.");
        return NoContent();
    }
}

public class CompletarCostoRequest
{
    [Required, Range(typeof(decimal), "0", "999999999.99", ParseLimitsInInvariantCulture = true)]
    public decimal? PrecioCompraUnitario { get; set; }
}

public class RegistrarVentaRequest
{
    public Guid SolicitudId { get; set; }
    public string Tipo { get; set; } = "";
    [Range(1, int.MaxValue)]
    public int ArticuloId { get; set; }
    [Range(1, int.MaxValue)]
    public int Cantidad { get; set; }
}
