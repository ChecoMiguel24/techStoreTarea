using System.Text;
using Microsoft.Extensions.Configuration;
using TechStore.Core;
using TechStore.AdoNet;
using TechStore.EfCore.Repositorios;

Console.OutputEncoding = Encoding.UTF8;

// ---------- Configuración ----------
var config = new ConfigurationBuilder()
    .SetBasePath(AppContext.BaseDirectory)
    .AddJsonFile("appsettings.json", optional: false)
    .Build();

string cadenaAdo = config.GetConnectionString("TechStoreDB")!;
string cadenaEf = config.GetConnectionString("TechStoreDB_EF")!;

// La consola solo conoce las INTERFACES, no la tecnología concreta.
// La opción 11 cambia entre ADO.NET y EF Core sin tocar el resto del código.
IProductoRepositorio repoProductos = new ProductoRepositorioAdo(cadenaAdo);
IVentaRepositorio repoVentas = new VentaRepositorioAdo(cadenaAdo);
string tecnologia = "ADO.NET";

// ---------- Menú principal ----------
while (true)
{
    Console.WriteLine();
    Console.WriteLine("==============================================");
    Console.WriteLine($"   TECHSTORE  ·  Tecnología actual: {tecnologia}");
    Console.WriteLine("==============================================");
    Console.WriteLine(" 1. Listar primeros 20 productos");
    Console.WriteLine(" 2. Buscar producto por Id");
    Console.WriteLine(" 3. Buscar por nombre y categoría");
    Console.WriteLine(" 4. Agregar producto");
    Console.WriteLine(" 5. Actualizar producto");
    Console.WriteLine(" 6. Eliminar producto");
    Console.WriteLine(" 7. Ajustar precios de una categoría");
    Console.WriteLine(" 8. Reporte de ventas por categoría");
    Console.WriteLine(" 9. Registrar venta");
    Console.WriteLine("10. Probar venta con Rollback (falta de stock)");
    Console.WriteLine("11. Cambiar tecnología (ADO.NET <-> EF Core)");
    Console.WriteLine("12. Ver SQL que genera EF para el reporte");
    Console.WriteLine("13. Pruebas de rendimiento (ADO.NET vs EF Core)");
    Console.WriteLine(" 0. Salir");
    Console.Write("Opción: ");

    string? opcion = Console.ReadLine();
    Console.WriteLine();

    try
    {
        switch (opcion)
        {
            case "1": ListarProductos(); break;
            case "2": BuscarPorId(); break;
            case "3": BuscarConFiltros(); break;
            case "4": AgregarProducto(); break;
            case "5": ActualizarProducto(); break;
            case "6": EliminarProducto(); break;
            case "7": AjustarPrecios(); break;
            case "8": Reporte(); break;
            case "9": RegistrarVenta(); break;
            case "10": ProbarRollback(); break;
            case "11": CambiarTecnologia(); break;
            case "12": VerSqlReporteEf(); break;
            case "13": TechStore.Consola.PruebasRendimiento.Ejecutar(cadenaAdo, cadenaEf); break;
            case "0": return;
            default: Console.WriteLine("Opción no válida."); break;
        }
    }
    catch (Exception ex)
    {
        // Ningún error cierra el programa: se muestra y se vuelve al menú
        Console.WriteLine($"ERROR: {ex.Message}");
    }
}

// =====================================================================
// Opciones del menú
// =====================================================================

void ListarProductos()
{
    var lista = repoProductos.ObtenerPrimeros(20);
    MostrarTabla(lista);
}

void BuscarPorId()
{
    int id = LeerEntero("Id del producto: ");
    var p = repoProductos.ObtenerPorId(id);
    if (p == null)
        Console.WriteLine("No existe un producto con ese Id.");
    else
        MostrarTabla(new List<Producto> { p });
}

void BuscarConFiltros()
{
    Console.Write("Texto en el nombre (Enter para omitir): ");
    string texto = Console.ReadLine() ?? "";

    Console.Write("Id de categoría 1-5 (Enter para todas): ");
    string? cat = Console.ReadLine();
    int? idCategoria = int.TryParse(cat, out int c) ? c : null;

    var lista = repoProductos.Buscar(texto, idCategoria);
    Console.WriteLine($"Se encontraron {lista.Count} productos. Mostrando los primeros 20:");
    MostrarTabla(lista.Take(20).ToList());
}

void AgregarProducto()
{
    var p = new Producto
    {
        Codigo = LeerTexto("Código (ej. N000001): "),
        Nombre = LeerTexto("Nombre: "),
        Precio = LeerDecimal("Precio: "),
        Stock = LeerEntero("Stock: "),
        IdCategoria = LeerEntero("Id de categoría (1-5): ")
    };

    int nuevoId = repoProductos.Agregar(p);
    Console.WriteLine($"Producto agregado con Id {nuevoId}.");
}

void ActualizarProducto()
{
    int id = LeerEntero("Id del producto a actualizar: ");
    var p = repoProductos.ObtenerPorId(id);
    if (p == null) { Console.WriteLine("No existe un producto con ese Id."); return; }

    MostrarTabla(new List<Producto> { p });
    Console.WriteLine("Escribe el nuevo valor o pulsa Enter para dejarlo igual.");

    Console.Write($"Nombre [{p.Nombre}]: ");
    string? nombre = Console.ReadLine();
    if (!string.IsNullOrWhiteSpace(nombre)) p.Nombre = nombre;

    Console.Write($"Precio [{p.Precio:N2}]: ");
    if (decimal.TryParse(Console.ReadLine(), out decimal precio)) p.Precio = precio;

    Console.Write($"Stock [{p.Stock}]: ");
    if (int.TryParse(Console.ReadLine(), out int stock)) p.Stock = stock;

    bool ok = repoProductos.Actualizar(p);
    Console.WriteLine(ok ? "Producto actualizado." : "No se pudo actualizar.");
}

void EliminarProducto()
{
    int id = LeerEntero("Id del producto a eliminar: ");
    bool ok = repoProductos.Eliminar(id);
    Console.WriteLine(ok
        ? "Producto eliminado."
        : "No se puede eliminar: el producto tiene ventas registradas o no existe.");
}

void AjustarPrecios()
{
    int idCategoria = LeerEntero("Id de categoría (1-5): ");
    decimal porcentaje = LeerDecimal("Porcentaje (10 = sube 10 %, -5 = baja 5 %): ");
    int filas = repoProductos.AjustarPrecios(idCategoria, porcentaje);
    Console.WriteLine($"Se actualizaron {filas} productos.");
}

void Reporte()
{
    DateTime desde = DateTime.Today.AddYears(-1);
    DateTime hasta = DateTime.Today.AddDays(1);
    Console.WriteLine($"Ventas desde {desde:dd/MM/yyyy} hasta {hasta:dd/MM/yyyy}:");
    Console.WriteLine();

    var reporte = repoProductos.ReporteVentasPorCategoria(desde, hasta);
    Console.WriteLine($"{"Categoría",-15} {"Unidades",10} {"Total vendido",16}");
    Console.WriteLine(new string('-', 43));
    foreach (var r in reporte)
        Console.WriteLine($"{r.Categoria,-15} {r.UnidadesVendidas,10} {r.TotalVendido,16:N2}");
}

void RegistrarVenta()
{
    int idCliente = LeerEntero("Id del cliente (1-100): ");
    var items = new List<(int IdProducto, int Cantidad)>();

    Console.WriteLine("Agrega productos (Id 0 para terminar).");
    while (true)
    {
        int idProducto = LeerEntero("  Id del producto: ");
        if (idProducto == 0) break;
        int cantidad = LeerEntero("  Cantidad: ");
        items.Add((idProducto, cantidad));
    }

    if (items.Count == 0) { Console.WriteLine("Venta cancelada: no hay productos."); return; }

    int idVenta = repoVentas.RegistrarVenta(idCliente, items);
    Console.WriteLine($"Venta registrada con Id {idVenta}.");
}

// Demostración para la Parte H: la venta falla y NO se guarda nada
void ProbarRollback()
{
    var p1 = repoProductos.ObtenerPorId(1)!;
    var p2 = repoProductos.ObtenerPorId(2)!;

    Console.WriteLine("ANTES:");
    Console.WriteLine($"  Producto 2 -> stock {p2.Stock}");
    Console.WriteLine($"  Producto 1 -> stock {p1.Stock}");
    Console.WriteLine();
    Console.WriteLine($"Intento de venta: 1 unidad del producto 2 (sí hay)");
    Console.WriteLine($"                  {p1.Stock + 1} unidades del producto 1 (NO hay suficiente)");
    Console.WriteLine();

    try
    {
        repoVentas.RegistrarVenta(1, new List<(int IdProducto, int Cantidad)>
        {
            (2, 1),                 // este sí se descuenta primero...
            (1, p1.Stock + 1)       // ...pero este falla y provoca el Rollback
        });
        Console.WriteLine("La venta se registró (NO debería haber pasado).");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Venta rechazada: {ex.Message}");
    }

    var p2Despues = repoProductos.ObtenerPorId(2)!;
    Console.WriteLine();
    Console.WriteLine("DESPUÉS:");
    Console.WriteLine($"  Producto 2 -> stock {p2Despues.Stock}");
    Console.WriteLine(p2Despues.Stock == p2.Stock
        ? "Rollback correcto: el stock del producto 2 NO cambió, no se guardó nada."
        : "Algo falló: el stock del producto 2 cambió.");
}

// Cambia la implementación detrás de las interfaces.
// Las demás opciones siguen usando repoProductos/repoVentas sin saber cuál es.
void CambiarTecnologia()
{
    if (tecnologia == "ADO.NET")
    {
        repoProductos = new ProductoRepositorioEf(cadenaEf);
        repoVentas = new VentaRepositorioEf(cadenaEf);
        tecnologia = "EF Core";
    }
    else
    {
        repoProductos = new ProductoRepositorioAdo(cadenaAdo);
        repoVentas = new VentaRepositorioAdo(cadenaAdo);
        tecnologia = "ADO.NET";
    }
    Console.WriteLine($"Ahora se usa {tecnologia}.");
}

// Para el informe: SQL generado por LINQ con ToQueryString()
void VerSqlReporteEf()
{
    var repoEf = new ProductoRepositorioEf(cadenaEf);
    Console.WriteLine(repoEf.ObtenerSqlDelReporte(DateTime.Today.AddYears(-1), DateTime.Today.AddDays(1)));
}

// =====================================================================
// Utilidades
// =====================================================================

void MostrarTabla(List<Producto> lista)
{
    Console.WriteLine($"{"Id",6} {"Código",-9} {"Nombre",-30} {"Precio",10} {"Stock",6} {"Cat",4}");
    Console.WriteLine(new string('-', 70));
    foreach (var p in lista)
    {
        string nombre = p.Nombre.Length > 30 ? p.Nombre[..27] + "..." : p.Nombre;
        Console.WriteLine($"{p.IdProducto,6} {p.Codigo,-9} {nombre,-30} {p.Precio,10:N2} {p.Stock,6} {p.IdCategoria,4}");
    }
}

int LeerEntero(string mensaje)
{
    while (true)
    {
        Console.Write(mensaje);
        if (int.TryParse(Console.ReadLine(), out int valor)) return valor;
        Console.WriteLine("  Escribe un número entero.");
    }
}

decimal LeerDecimal(string mensaje)
{
    while (true)
    {
        Console.Write(mensaje);
        if (decimal.TryParse(Console.ReadLine(), out decimal valor)) return valor;
        Console.WriteLine("  Escribe un número válido.");
    }
}

string LeerTexto(string mensaje)
{
    while (true)
    {
        Console.Write(mensaje);
        string? valor = Console.ReadLine();
        if (!string.IsNullOrWhiteSpace(valor)) return valor.Trim();
        Console.WriteLine("  Este campo es obligatorio.");
    }
}