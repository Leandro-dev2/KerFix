using System.Globalization;

namespace KerfixDesktop.Models;

public class ProductoVenta
{
    public int Id { get; set; }
    public string Nombre { get; set; } = "";
    public string Descripcion { get; set; } = "";
    public int Cantidad { get; set; }
    public decimal Precio { get; set; }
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
    public decimal Total { get; set; }
    public string FechaTexto => Fecha.ToString("dd/MM/yyyy HH:mm");
    public string TotalTexto => Total.ToString("C0", CultureInfo.GetCultureInfo("es-CL"));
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
    public string PrecioTexto => Precio.ToString("C0", CultureInfo.GetCultureInfo("es-CL"));
}
