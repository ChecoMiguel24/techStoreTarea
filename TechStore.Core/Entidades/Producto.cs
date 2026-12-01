namespace TechStore.Core;

public class Producto
{
    public int IdProducto { get; set; }
    public string Codigo { get; set; } = "";
    public string Nombre { get; set; } = "";
    public decimal Precio { get; set; }
    public int Stock { get; set; }
    public int IdCategoria { get; set; }
    public string? Marca { get; set; }          // Parte F: cambio de esquema

    // Navegación (EF Core)
    public Categoria? Categoria { get; set; }
    public List<DetalleVenta> Detalles { get; set; } = new();
}