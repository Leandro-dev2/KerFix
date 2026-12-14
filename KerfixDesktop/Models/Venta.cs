using System.Globalization;

namespace KerfixDesktop.Models;

public class ProductoVenta
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public int Cantidad { get; set; }
    public decimal Precio { get; set; }
    public decimal? PrecioCompra { get; set; }
    public string PrecioCompraTexto => PrecioCompra?.ToString("C0", CultureInfo.GetCultureInfo("es-CL")) ?? "Pendiente";
}

public class Venta
{
    public int Id { get; set; }
    public Guid SolicitudId { get; set; }
    public DateTime Fecha { get; set; }
    public string Tipo { get; set; } = "";
    public int? ProductoVentaId { get; set; }
    public int? InventarioRepuestoId { get; set; }
    public string Articulo { get; set; } = "";
    public int Cantidad { get; set; }
    public decimal PrecioUnitario { get; set; }
    public decimal? PrecioCompraUnitario { get; set; }
    public decimal? MontoReponer => PrecioCompraUnitario * Cantidad;
    public decimal? Ganancia => Total - MontoReponer;
    public decimal? ImpactoDevolucion => Devolucion == null ? 0 :
        (Devolucion.ProductoEntregado ? MontoReponer : 0) - Devolucion.MontoDevuelto;
    public string MontoReponerTexto => MontoReponer?.ToString("C0", CultureInfo.GetCultureInfo("es-CL")) ?? "Pendiente";
    public string GananciaTexto => Ganancia?.ToString("C0", CultureInfo.GetCultureInfo("es-CL")) ?? "Pendiente";
    public bool CostoPendiente => PrecioCompraUnitario == null;
    public decimal Total { get; set; }
    public DevolucionVenta? Devolucion { get; set; }
    public string AccionDevolucion => Devolucion == null ? "Devolución" : "Ver devolución";
    public string FechaTexto => Fecha.ToString("dd/MM/yyyy HH:mm");
    public string TotalTexto => Total.ToString("C0", CultureInfo.GetCultureInfo("es-CL"));
}

public class DevolucionVenta
{
    public int Id { get; set; }
    public Guid SolicitudId { get; set; }
    public int VentaId { get; set; }
    public DateTime Fecha { get; set; }
    public string Motivo { get; set; } = "";
    public bool ProductoEntregado { get; set; }
    public decimal MontoDevuelto { get; set; }
    public int UnidadesReintegradas { get; set; }
}

public class RegistrarDevolucionRequest
{
    public Guid SolicitudId { get; set; }
    public string Motivo { get; set; } = "";
    public bool ProductoEntregado { get; set; }
    public decimal MontoDevuelto { get; set; }
}

public class RegistrarVentaRequest
{
    public Guid SolicitudId { get; set; }
    public string Tipo { get; set; } = "";
    public int ArticuloId { get; set; }
    public int Cantidad { get; set; }
}

public class ArticuloVenta
{
    public int Id { get; init; }
    public string Tipo { get; init; } = "";
    public string Nombre { get; init; } = "";
    public int Cantidad { get; init; }
    public decimal Precio { get; init; }
    public decimal? PrecioCompra { get; init; }
    public string PrecioTexto => Precio.ToString("C0", CultureInfo.GetCultureInfo("es-CL"));
}
