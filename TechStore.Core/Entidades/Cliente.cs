

namespace TechStore.Core;

public class Cliente
{
    public int IdCliente { get; set; }
    public string Cedula { get; set; } = "";
    public string Nombre { get; set; } = "";
    public string Email { get; set; } = "";

    // Navegación (EF Core)
    public List<Venta> Ventas { get; set; } = new();
}