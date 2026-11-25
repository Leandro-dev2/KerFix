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
            var ventasSeleccionadas = (ventas ?? Enumerable.Empty<Venta>())
                .Where(v => v.Fecha >= inicio && v.Fecha < fin).ToList();
            var ventasPorDia = ventasSeleccionadas.GroupBy(v => v.Fecha.Date)
                .ToDictionary(g => g.Key, g => g.ToList());
            var dias = new List<IngresoDiario>();
            for (DateTime dia = inicio; dia < fin; dia = dia.AddDays(1))
            {
                porDia.TryGetValue(dia, out var movimientos);
                ventasPorDia.TryGetValue(dia, out var ventasDia);
                dias.Add(new IngresoDiario
                {
                    Fecha = dia,
                    CantidadDespachos = movimientos?.Count ?? 0,
                    CantidadVentas = ventasDia?.Count ?? 0,
                    Total = (movimientos?.Sum(d => d.ValorTotal) ?? 0) +
                        (ventasDia?.Sum(v => v.Total) ?? 0)
                });
            }

            return new ResumenIngresos
            {
                Inicio = inicio,
                FinExclusivo = fin,
                Total = seleccionados.Sum(d => d.ValorTotal) + ventasSeleccionadas.Sum(v => v.Total),
                CantidadDespachos = seleccionados.Count,
                CantidadVentas = ventasSeleccionadas.Count,
                Dias = dias
            };
        }
    }

    public class IngresoDiario
    {
        public DateTime Fecha { get; init; }
        public int CantidadDespachos { get; init; }
        public int CantidadVentas { get; init; }
        public decimal Total { get; init; }
        public string FechaTexto => Fecha.ToString("dddd dd/MM/yyyy", CultureInfo.GetCultureInfo("es-CL"));
        public string TotalTexto => Total.ToString("C0", CultureInfo.GetCultureInfo("es-CL"));
    }
}
