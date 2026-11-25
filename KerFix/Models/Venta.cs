using System.ComponentModel.DataAnnotations.Schema;

namespace KerFix.Models;

[Table("venta")]
public class Venta
{
    [Column("id")]
    public int Id { get; set; }
    [Column("solicitud_id")]
    public Guid SolicitudId { get; set; }
    [Column("fecha", TypeName = "timestamp without time zone")]
    public DateTime Fecha { get; set; }
    [Column("tipo")]
    public string Tipo { get; set; } = "";
    [Column("producto_venta_id")]
    public int? ProductoVentaId { get; set; }
    [Column("inventario_repuesto_id")]
    public int? InventarioRepuestoId { get; set; }
    [Column("articulo")]
    public string Articulo { get; set; } = "";
    [Column("cantidad")]
    public int Cantidad { get; set; }
    [Column("precio_unitario", TypeName = "numeric(18,2)")]
    public decimal PrecioUnitario { get; set; }
    [Column("total", TypeName = "numeric(18,2)")]
    public decimal Total { get; set; }
}
