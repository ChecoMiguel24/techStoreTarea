using Microsoft.EntityFrameworkCore;
using TechStore.DbFirst.Modelos;

Console.OutputEncoding = System.Text.Encoding.UTF8;

// Database First: el contexto y las entidades los generó Scaffold-DbContext desde TechStoreDB
using var db = new TechStoreDbFirstContext();

Console.WriteLine("=== TechStore · Database First (modelo generado con Scaffold-DbContext) ===");
Console.WriteLine($"Productos en la base: {db.Productos.Count():N0}");
Console.WriteLine($"Clientes en la base:  {db.Clientes.Count():N0}");
Console.WriteLine();

// Consulta: los 10 productos más caros, con el nombre de su categoría
var masCaros = db.Productos
    .AsNoTracking()
    .Include(p => p.IdCategoriaNavigation)
    .OrderByDescending(p => p.Precio)
    .Take(10)
    .ToList();

Console.WriteLine("Los 10 productos más caros:");
Console.WriteLine($"{"Código",-9} {"Nombre",-30} {"Categoría",-13} {"Precio",10}");
Console.WriteLine(new string('-', 65));
foreach (var p in masCaros)
    Console.WriteLine($"{p.Codigo,-9} {p.Nombre,-30} {p.IdCategoriaNavigation.Nombre,-13} {p.Precio,10:N2}");