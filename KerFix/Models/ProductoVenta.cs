using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace KerFix.Models;

[Table("producto_venta")]
public class ProductoVenta
{
    [Column("id")]
    public int Id { get; set; }

    [Required, MaxLength(200), Column("nombre")]
    public string Nombre { get; set; } = "";

    [MaxLength(1000), Column("descripcion")]
    public string Descripcion { get; set; } = "";

    [Range(0, int.MaxValue), Column("cantidad")]
    public int Cantidad { get; set; }

    [Range(typeof(decimal), "0", "999999999.99", ParseLimitsInInvariantCulture = true)]
    [Column("precio", TypeName = "numeric(18,2)")]
    public decimal Precio { get; set; }

    [Required, Range(typeof(decimal), "0", "999999999.99", ParseLimitsInInvariantCulture = true)]
    [Column("precio_compra", TypeName = "numeric(18,2)")]
    public decimal? PrecioCompra { get; set; }

    [Column("activo")]
    public bool Activo { get; set; } = true;
}
