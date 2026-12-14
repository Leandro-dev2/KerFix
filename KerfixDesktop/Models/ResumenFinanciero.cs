namespace KerfixDesktop.Models;

public class ResumenFinanciero
{
    public int Anio { get; set; }
    public int Mes { get; set; }
    public int Pendientes { get; set; }
    public decimal IngresosServicios { get; set; }
    public decimal VentasBrutas { get; set; }
    public decimal? MontoReponer { get; set; }
    public decimal? GananciasVentas { get; set; }
    public decimal AjustesDevoluciones { get; set; }
    public decimal IngresosConfirmados { get; set; }
    public decimal ReservaImpuestos { get; set; }
    public decimal? IngresosDisponibles { get; set; }
    public decimal? Sueldo { get; set; }
    public decimal? GastosOperativos { get; set; }
    public decimal? Reinversion { get; set; }
}
