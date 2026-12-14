using System.ComponentModel.DataAnnotations.Schema;

namespace KerFix.Models;

[Table("devolucion_venta")]
public class DevolucionVenta
{
    [Column("id")]
    public int Id { get; set; }
    [Column("solicitud_id")]
    public Guid SolicitudId { get; set; }
    [Column("venta_id")]
    public int VentaId { get; set; }
    [Column("fecha", TypeName = "timestamp without time zone")]
    public DateTime Fecha { get; set; }
    [Column("motivo")]
    public string Motivo { get; set; } = "";
    [Column("producto_entregado")]
    public bool ProductoEntregado { get; set; }
    [Column("monto_devuelto", TypeName = "numeric(18,2)")]
    public decimal MontoDevuelto { get; set; }
    [Column("unidades_reintegradas")]
    public int UnidadesReintegradas { get; set; }
}
