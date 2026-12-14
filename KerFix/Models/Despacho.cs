
namespace KerFix.Models
{
    public class Despacho
    {
        public int Id { get; set; }

        public int RegistroId { get; set; }

        public DateTime FechaTermino { get; set; }

        public string? ObsRecom { get; set; }

        public decimal ValorTotal { get; set; }
        public string DescuentoTipo { get; set; } = "Ninguno";
        public decimal DescuentoValor { get; set; }
        public decimal DescuentoMonto { get; set; }
        public string? MotivoDescuento { get; set; }
    }
}
