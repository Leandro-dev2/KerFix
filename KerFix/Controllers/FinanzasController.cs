using KerFix.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace KerFix.Controllers;

[ApiController]
[Route("api/finanzas")]
public class FinanzasController(KerFixDbContext context, IConfiguration configuration) : ControllerBase
{
    [HttpGet("mensual")]
    public async Task<IActionResult> Mensual(int anio, int mes)
    {
        if (anio < 1900 || anio > 9998 || mes < 1 || mes > 12)
            return BadRequest("El mes o año no es válido.");
        var inicio = new DateTime(anio, mes, 1);
        var fin = inicio.AddMonths(1);
        var ventas = await context.Ventas.AsNoTracking().Include(v => v.Devolucion)
            .Where(v => (v.Fecha >= inicio && v.Fecha < fin) ||
                (v.Devolucion != null && v.Devolucion.Fecha >= inicio && v.Devolucion.Fecha < fin)).ToListAsync();
        var delMes = ventas.Where(v => v.Fecha >= inicio && v.Fecha < fin).ToList();
        var devueltas = ventas.Where(v => v.Devolucion != null &&
            v.Devolucion.Fecha >= inicio && v.Devolucion.Fecha < fin).ToList();
        decimal servicios = await context.Despachos.AsNoTracking()
            .Where(d => d.FechaTermino >= inicio && d.FechaTermino < fin)
            .SumAsync(d => (decimal?)d.ValorTotal) ?? 0;
        int pendientes = ventas.Count(v => v.PrecioCompraUnitario == null);
        decimal ganancias = delMes.Sum(v => v.Ganancia ?? 0);
        decimal ajustes = devueltas.Sum(v => v.ImpactoDevolucion ?? 0);
        decimal reserva = configuration.GetValue<decimal>($"ReservasImpuestosMensuales:{anio:D4}-{mes:D2}");
        if (reserva < 0)
            return BadRequest("La reserva de impuestos configurada debe ser positiva o cero.");
        decimal ingresos = servicios + ganancias + ajustes;
        decimal? disponibles = pendientes == 0 ? Math.Max(0, ingresos - reserva) : null;
        return Ok(new
        {
            Anio = anio, Mes = mes, Pendientes = pendientes, IngresosServicios = servicios,
            VentasBrutas = delMes.Sum(v => v.Total),
            MontoReponer = pendientes == 0 ? delMes.Sum(v => v.MontoReponer) -
                devueltas.Where(v => v.Devolucion!.ProductoEntregado).Sum(v => v.MontoReponer) : null,
            GananciasVentas = pendientes == 0 ? (decimal?)(ganancias + ajustes) : null,
            AjustesDevoluciones = ajustes, IngresosConfirmados = ingresos, ReservaImpuestos = reserva,
            IngresosDisponibles = disponibles, Sueldo = disponibles * 0.60m,
            GastosOperativos = disponibles * 0.20m, Reinversion = disponibles * 0.20m
        });
    }
}
