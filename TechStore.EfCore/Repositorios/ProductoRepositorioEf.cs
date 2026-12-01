using Microsoft.EntityFrameworkCore;
using TechStore.Core;

namespace TechStore.EfCore.Repositorios;

public class ProductoRepositorioEf : IProductoRepositorio
{
    private readonly DbContextOptions<TechStoreContext> _options;

    // La cadena de conexión llega desde la consola (igual que en ADO.NET)
    public ProductoRepositorioEf(string cadenaConexion)
    {
        _options = new DbContextOptionsBuilder<TechStoreContext>()
            .UseSqlServer(cadenaConexion)
            .Options;
    }

    // Un contexto nuevo por operación (equivale a abrir/cerrar SqlConnection en ADO.NET).
    // Así el ChangeTracker no acumula entidades entre una prueba y otra.
    private TechStoreContext CrearContexto() => new(_options);

    // ------------------------------------------------------------------
    // Lecturas
    // AsNoTracking = solo lectura: EF no guarda copias para detectar cambios (más rápido).
    // ------------------------------------------------------------------
    public List<Producto> ObtenerTodos()
    {
        using var ctx = CrearContexto();
        return ctx.Productos.AsNoTracking().OrderBy(p => p.IdProducto).ToList();
    }

    public List<Producto> ObtenerPrimeros(int cantidad)
    {
        using var ctx = CrearContexto();
        return ctx.Productos.AsNoTracking().OrderBy(p => p.IdProducto).Take(cantidad).ToList();
    }

    // Versiones CON tracking, para comparar en la Parte E (escenario 1)
    public List<Producto> ObtenerTodosConTracking()
    {
        using var ctx = CrearContexto();
        return ctx.Productos.OrderBy(p => p.IdProducto).ToList();
    }

    public List<Producto> ObtenerPrimerosConTracking(int cantidad)
    {
        using var ctx = CrearContexto();
        return ctx.Productos.OrderBy(p => p.IdProducto).Take(cantidad).ToList();
    }

    public Producto? ObtenerPorId(int id)
    {
        using var ctx = CrearContexto();
        return ctx.Productos.AsNoTracking().FirstOrDefault(p => p.IdProducto == id);
    }

    // Filtro dinámico: se encadenan Where sobre el IQueryable.
    // EF manda los valores como parámetros (@__texto_0 ...), así que no hay inyección SQL.
    public List<Producto> Buscar(string texto, int? idCategoria)
    {
        using var ctx = CrearContexto();
        IQueryable<Producto> consulta = ctx.Productos.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(texto))
            consulta = consulta.Where(p => p.Nombre.Contains(texto));      // -> LIKE '%' + @texto + '%'

        if (idCategoria.HasValue)
            consulta = consulta.Where(p => p.IdCategoria == idCategoria.Value);

        return consulta.OrderBy(p => p.IdProducto).ToList();
    }

    // ------------------------------------------------------------------
    // Escrituras
    // ------------------------------------------------------------------
    public int Agregar(Producto producto)
    {
        using var ctx = CrearContexto();
        ctx.Productos.Add(producto);
        ctx.SaveChanges();              // EF llena producto.IdProducto con el IDENTITY
        return producto.IdProducto;
    }

    // Inserción en bloque (Parte E, escenario 4): AddRange + un solo SaveChanges.
    // EF agrupa los INSERT en lotes (batching), pero no llega a ser SqlBulkCopy.
    public int AgregarEnBloque(List<Producto> productos)
    {
        using var ctx = CrearContexto();
        ctx.Productos.AddRange(productos);
        ctx.SaveChanges();
        return productos.Count;
    }

    public bool Actualizar(Producto producto)
    {
        using var ctx = CrearContexto();
        var existente = ctx.Productos.Find(producto.IdProducto);
        if (existente is null) return false;

        // Copia solo las columnas escalares (no toca las navegaciones)
        ctx.Entry(existente).CurrentValues.SetValues(producto);
        ctx.SaveChanges();
        return true;
    }

    // Devuelve false si el producto tiene ventas (no deja que la FK cierre el programa)
    public bool Eliminar(int id)
    {
        using var ctx = CrearContexto();

        if (ctx.DetallesVenta.Any(d => d.IdProducto == id))
            return false;

        try
        {
            return ctx.Productos.Where(p => p.IdProducto == id).ExecuteDelete() > 0;
        }
        catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 547)   // 547 = violación de FK
        {
            return false;
        }
    }

    // ------------------------------------------------------------------
    // Actualización masiva. porcentaje: 10 = sube 10 %, -5 = baja 5 %
    // ------------------------------------------------------------------

    // Versión 1 (la de la interfaz): ExecuteUpdate -> un solo UPDATE en SQL, no carga nada en memoria
    public int AjustarPrecios(int idCategoria, decimal porcentaje)
    {
        ValidarPorcentaje(porcentaje);
        decimal factor = 1 + porcentaje / 100m;

        using var ctx = CrearContexto();
        return ctx.Productos
            .Where(p => p.IdCategoria == idCategoria)
            .ExecuteUpdate(s => s.SetProperty(p => p.Precio, p => Math.Round(p.Precio * factor, 2)));
    }

    // Versión 2 (para comparar): carga las entidades, las modifica y SaveChanges
    // -> un SELECT grande + un UPDATE por cada producto (en lotes)
    public int AjustarPreciosCargandoEntidades(int idCategoria, decimal porcentaje)
    {
        ValidarPorcentaje(porcentaje);
        decimal factor = 1 + porcentaje / 100m;

        using var ctx = CrearContexto();
        var productos = ctx.Productos.Where(p => p.IdCategoria == idCategoria).ToList();
        foreach (var p in productos)
            p.Precio = Math.Round(p.Precio * factor, 2);

        ctx.SaveChanges();
        return productos.Count;
    }

    private static void ValidarPorcentaje(decimal porcentaje)
    {
        if (porcentaje <= -100)
            throw new ArgumentException("El porcentaje debe ser mayor que -100 (el precio debe quedar > 0).");
    }

    // ------------------------------------------------------------------
    // Reporte con LINQ (GroupBy)
    // ------------------------------------------------------------------
    public List<ReporteCategoria> ReporteVentasPorCategoria(DateTime desde, DateTime hasta)
    {
        using var ctx = CrearContexto();
        return ConsultaReporte(ctx, desde, hasta).ToList();
    }

    // Devuelve el SQL que EF genera para el reporte (va en el informe)
    public string ObtenerSqlDelReporte(DateTime desde, DateTime hasta)
    {
        using var ctx = CrearContexto();
        return ConsultaReporte(ctx, desde, hasta).ToQueryString();
    }

    private static IQueryable<ReporteCategoria> ConsultaReporte(
        TechStoreContext ctx, DateTime desde, DateTime hasta)
    {
        // Mismo criterio que ADO.NET: desde <= Fecha < hasta
        return ctx.DetallesVenta
            .AsNoTracking()
            .Where(d => d.Venta!.Fecha >= desde && d.Venta.Fecha < hasta)
            .GroupBy(d => d.Producto!.Categoria!.Nombre)
            .OrderByDescending(g => g.Sum(d => d.Cantidad * d.PrecioUnitario))
            .Select(g => new ReporteCategoria
            {
                Categoria = g.Key,
                UnidadesVendidas = g.Sum(d => d.Cantidad),
                TotalVendido = g.Sum(d => d.Cantidad * d.PrecioUnitario)
            });
    }
}
