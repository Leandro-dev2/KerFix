
namespace KerFix.Models
{
    public class InventarioRepuesto
    {
        public int Id { get; set; }

        public string TipoRepuesto { get; set; } = string.Empty;

        public string Especificacion { get; set; } = string.Empty;

        public string Capacidad { get; set; } = string.Empty;

        public decimal Precio { get; set; }
        [System.ComponentModel.DataAnnotations.Range(typeof(decimal), "0", "999999999.99", ParseLimitsInInvariantCulture = true)]
        public decimal? PrecioCompra { get; set; }

        public int Cantidad { get; set; }
    }
}
