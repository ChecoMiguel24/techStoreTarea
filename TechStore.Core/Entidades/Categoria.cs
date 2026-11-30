

namespace TechStore.Core;

public class Categoria
{
    public int IdCategoria { get; set; }
    public string Nombre { get; set; } = "";

    // Navegación (EF Core)
    public List<Producto> Productos { get; set; } = new();
}