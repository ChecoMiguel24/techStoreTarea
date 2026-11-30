

namespace TechStore.Core;

public class Venta
{
    public int IdVenta { get; set; }
    public int IdCliente { get; set; }
    public DateTime Fecha { get; set; }
    public decimal Total { get; set; }

    // Navegación (EF Core)
    public Cliente? Cliente { get; set; }
    public List<DetalleVenta> Detalles { get; set; } = new();
}