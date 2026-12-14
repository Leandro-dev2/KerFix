using KerFix.Data;
using KerFix.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KerFix.Controllers;

[ApiController]
[Route("api/productos-venta")]
public class ProductosVentaController(KerFixDbContext context) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Obtener()
    {
        return Ok(await context.ProductosVenta.AsNoTracking()
            .Where(p => p.Activo).OrderBy(p => p.Nombre).ToListAsync());
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> ObtenerProducto(int id)
    {
        var producto = await context.ProductosVenta.AsNoTracking()
            .SingleOrDefaultAsync(p => p.Id == id && p.Activo);
        return producto == null ? NotFound("Producto no encontrado.") : Ok(producto);
    }

    [HttpPost]
    public async Task<IActionResult> Crear(ProductoVenta datos)
    {
        if (string.IsNullOrWhiteSpace(datos.Nombre) || datos.PrecioCompra == null ||
            decimal.Round(datos.Precio, 2) != datos.Precio || decimal.Round(datos.PrecioCompra.Value, 2) != datos.PrecioCompra)
            return BadRequest("Ingresa el nombre del producto.");

        var producto = new ProductoVenta
        {
            Nombre = datos.Nombre.Trim(),
            Descripcion = datos.Descripcion.Trim(),
            Cantidad = datos.Cantidad,
            Precio = datos.Precio,
            PrecioCompra = datos.PrecioCompra
        };
        context.ProductosVenta.Add(producto);
        await context.SaveChangesAsync();
        return CreatedAtAction(nameof(ObtenerProducto), new { id = producto.Id }, producto);
    }

    [HttpPut("{id:int}")]
    public async Task<IActionResult> Editar(int id, ProductoVenta datos)
    {
        if (string.IsNullOrWhiteSpace(datos.Nombre) || datos.PrecioCompra == null ||
            decimal.Round(datos.Precio, 2) != datos.Precio || decimal.Round(datos.PrecioCompra.Value, 2) != datos.PrecioCompra)
            return BadRequest("Ingresa el nombre del producto.");

        int actualizados = await context.ProductosVenta.Where(p => p.Id == id && p.Activo)
            .ExecuteUpdateAsync(update => update
                .SetProperty(p => p.Nombre, datos.Nombre.Trim())
                .SetProperty(p => p.Descripcion, datos.Descripcion.Trim())
                .SetProperty(p => p.Cantidad, datos.Cantidad)
                .SetProperty(p => p.Precio, datos.Precio)
                .SetProperty(p => p.PrecioCompra, datos.PrecioCompra));
        return actualizados == 0 ? NotFound("Producto no encontrado.") : NoContent();
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Eliminar(int id)
    {
        int eliminados = await context.ProductosVenta.Where(p => p.Id == id && p.Activo)
            .ExecuteUpdateAsync(update => update.SetProperty(p => p.Activo, false));
        return eliminados == 0 ? NotFound("Producto no encontrado.") : NoContent();
    }
}
