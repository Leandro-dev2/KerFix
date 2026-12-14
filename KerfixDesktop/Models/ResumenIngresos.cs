using System.Globalization;

namespace KerfixDesktop.Models
{
    public enum PeriodoIngresos
    {
        Dia,
        Semana,
        Mes
    }

    public class ResumenIngresos
    {
        public DateTime Inicio { get; private init; }
        public DateTime FinExclusivo { get; private init; }
        public decimal Total { get; private init; }
        public int CantidadDespachos { get; private init; }
        public int CantidadVentas { get; private init; }
        public int CantidadDevoluciones { get; private init; }
        public int CostosPendientes { get; private init; }
        public List<IngresoDiario> Dias { get; private init; } = new();

        public static ResumenIngresos Calcular(
            IEnumerable<Despacho> despachos, DateTime fecha, PeriodoIngresos periodo,
            IEnumerable<Venta>? ventas = null)
        {
            DateTime inicio = fecha.Date;
            if (periodo == PeriodoIngresos.Semana)
                inicio = inicio.AddDays(-((7 + (int)inicio.DayOfWeek - (int)DayOfWeek.Monday) % 7));
            if (periodo == PeriodoIngresos.Mes)
                inicio = new DateTime(fecha.Year, fecha.Month, 1);

            DateTime fin = periodo switch
            {
                PeriodoIngresos.Semana => inicio.AddDays(7),
                PeriodoIngresos.Mes => inicio.AddMonths(1),
                _ => inicio.AddDays(1)
            };

            // FechaTermino se almacena como hora local, sin zona horaria, en PostgreSQL.
            var seleccionados = despachos
                .Where(d => d.FechaTermino >= inicio && d.FechaTermino < fin)
                .ToList();
            var porDia = seleccionados.GroupBy(d => d.FechaTermino.Date)
                .ToDictionary(g => g.Key, g => g.ToList());
            var todasLasVentas = (ventas ?? Enumerable.Empty<Venta>()).ToList();
            var ventasSeleccionadas = todasLasVentas
                .Where(v => v.Fecha >= inicio && v.Fecha < fin).ToList();
            var ventasPorDia = ventasSeleccionadas.GroupBy(v => v.Fecha.Date)
                .ToDictionary(g => g.Key, g => g.ToList());
            var ventasDevueltas = todasLasVentas.Where(v => v.Devolucion != null && v.Devolucion.Fecha >= inicio && v.Devolucion.Fecha < fin).ToList();
            var devoluciones = todasLasVentas.Select(v => v.Devolucion).OfType<DevolucionVenta>()
                .Where(d => d.Fecha >= inicio && d.Fecha < fin).ToList();
            var devolucionesPorDia = devoluciones.GroupBy(d => d.Fecha.Date)
                .ToDictionary(g => g.Key, g => g.ToList());
            var dias = new List<IngresoDiario>();
            for (DateTime dia = inicio; dia < fin; dia = dia.AddDays(1))
            {
                porDia.TryGetValue(dia, out var movimientos);
                ventasPorDia.TryGetValue(dia, out var ventasDia);
                devolucionesPorDia.TryGetValue(dia, out var devolucionesDia);
                var ajustesDia = ventasDevueltas.Where(v => v.Devolucion!.Fecha.Date == dia).ToList();
                int pendientes = (ventasDia ?? new List<Venta>()).Concat(ajustesDia).DistinctBy(v => v.Id).Count(v => v.PrecioCompraUnitario == null);
                decimal devuelto = devolucionesDia?.Sum(d => d.MontoDevuelto) ?? 0;
                dias.Add(new IngresoDiario
                {
                    Fecha = dia,
                    CantidadDespachos = movimientos?.Count ?? 0,
                    CantidadVentas = ventasDia?.Count ?? 0,
                    MontoDevuelto = devuelto,
                    CostosPendientes = pendientes,
                    Total = (movimientos?.Sum(d => d.ValorTotal) ?? 0) +
                        (ventasDia?.Sum(v => v.Ganancia ?? 0) ?? 0) + ajustesDia.Sum(v => v.ImpactoDevolucion ?? 0)
                });
            }

            return new ResumenIngresos
            {
                Inicio = inicio,
                FinExclusivo = fin,
                Total = seleccionados.Sum(d => d.ValorTotal) + ventasSeleccionadas.Sum(v => v.Ganancia ?? 0) +
                    ventasDevueltas.Sum(v => v.ImpactoDevolucion ?? 0),
                CantidadDespachos = seleccionados.Count,
                CantidadVentas = ventasSeleccionadas.Count,
                CantidadDevoluciones = devoluciones.Count,
                CostosPendientes = ventasSeleccionadas.Concat(ventasDevueltas).DistinctBy(v => v.Id).Count(v => v.PrecioCompraUnitario == null),
                Dias = dias
            };
        }
    }

    public class IngresoDiario
    {
        public DateTime Fecha { get; init; }
        public int CantidadDespachos { get; init; }
        public int CantidadVentas { get; init; }
        public decimal MontoDevuelto { get; init; }
        public int CostosPendientes { get; init; }
        public decimal Total { get; init; }
        public string FechaTexto => Fecha.ToString("dddd dd/MM/yyyy", CultureInfo.GetCultureInfo("es-CL"));
        public string TotalTexto => CostosPendientes > 0 ? "Pendiente" : Total.ToString("C0", CultureInfo.GetCultureInfo("es-CL"));
        public string MontoDevueltoTexto => MontoDevuelto.ToString("C0", CultureInfo.GetCultureInfo("es-CL"));
    }
}
