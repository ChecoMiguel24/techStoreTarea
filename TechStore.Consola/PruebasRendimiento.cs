using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.Data.SqlClient;
using TechStore.AdoNet;
using TechStore.Core;
using TechStore.EfCore.Repositorios;

namespace TechStore.Consola;

// Parte E: ejecuta los 7 escenarios con ADO.NET y EF Core y muestra la tabla de resultados.
// Reglas de la práctica: Stopwatch, modo Release, 5 repeticiones, se descarta la primera
// (calentamiento) y se reporta el promedio en milisegundos.
public static class PruebasRendimiento
{
    private const int Repeticiones = 5;

    private record Resultado(string Escenario, double? Ado, double? Ef);

    public static void Ejecutar(string cadenaAdo, string cadenaEf)
    {
        // Se usan los tipos CONCRETOS porque algunas variantes (tracking, carga de entidades)
        // son propias de EF y no forman parte de la interfaz.
        var ado = new ProductoRepositorioAdo(cadenaAdo);
        var adoVentas = new VentaRepositorioAdo(cadenaAdo);
        var ef = new ProductoRepositorioEf(cadenaEf);
        var efVentas = new VentaRepositorioEf(cadenaEf);
        var resultados = new List<Resultado>();

        MostrarEncabezado(cadenaAdo, cadenaEf);

        // Por si una ejecución anterior se interrumpió a medias
        LimpiarRestos(cadenaAdo);
        LimpiarRestos(cadenaEf);

        // ---------------------------------------------------------------
        // 1. Leer productos: 1,000 / 10,000 / 50,000 (EF con y sin AsNoTracking)
        // ---------------------------------------------------------------
        foreach (int n in new[] { 1_000, 10_000, 50_000 })
        {
            Progreso($"1. Leer {n:N0} productos");
            double tAdo = Medir(() => ado.ObtenerPrimeros(n));
            double tEf = Medir(() => ef.ObtenerPrimeros(n));                  // AsNoTracking
            double tEfTracking = Medir(() => ef.ObtenerPrimerosConTracking(n));
            resultados.Add(new($"1. Leer {n:N0} (EF AsNoTracking)", tAdo, tEf));
            resultados.Add(new($"   Leer {n:N0} (EF con tracking)", null, tEfTracking));
        }

        // ---------------------------------------------------------------
        // 2. 1,000 búsquedas por Id aleatorio (mismos Ids para ambas: semilla fija)
        // ---------------------------------------------------------------
        Progreso("2. Buscar por Id x1,000");
        var rnd = new Random(42);
        int[] ids = Enumerable.Range(0, 1_000).Select(_ => rnd.Next(1, 50_001)).ToArray();
        resultados.Add(new("2. Buscar por Id (1,000 veces)",
            Medir(() => { foreach (int id in ids) ado.ObtenerPorId(id); }),
            Medir(() => { foreach (int id in ids) ef.ObtenerPorId(id); })));

        // ---------------------------------------------------------------
        // 3. Texto + categoría combinados, 100 veces
        // ---------------------------------------------------------------
        Progreso("3. Buscar con filtros x100");
        string[] textos = { "Pro", "Max", "Lite", "Plus", "Ultra", "Mini" };
        var filtros = Enumerable.Range(0, 100)
            .Select(i => (Texto: textos[i % textos.Length], Categoria: 1 + i % 5))
            .ToArray();
        resultados.Add(new("3. Buscar con filtros (100 veces)",
            Medir(() => { foreach (var f in filtros) ado.Buscar(f.Texto, f.Categoria); }),
            Medir(() => { foreach (var f in filtros) ef.Buscar(f.Texto, f.Categoria); })));

        // ---------------------------------------------------------------
        // 4. Insertar 1,000 productos uno a uno y en bloque.
        //    Antes de cada repetición se crean productos nuevos (fuera del cronómetro)
        //    y después se borran, para que la base vuelva a tener 50,000.
        // ---------------------------------------------------------------
        Progreso("4. Insertar 1,000 productos");
        List<Producto> lote = new();
        Action preparar = () => lote = CrearProductosDePrueba(1_000);

        resultados.Add(new("4. Insertar 1,000 uno a uno",
            Medir(() => { foreach (var p in lote) ado.Agregar(p); }, preparar, () => BorrarProductosDePrueba(cadenaAdo)),
            Medir(() => { foreach (var p in lote) ef.Agregar(p); }, preparar, () => BorrarProductosDePrueba(cadenaEf))));

        resultados.Add(new("   Insertar 1,000 en bloque",
            Medir(() => ado.AgregarEnBloque(lote), preparar, () => BorrarProductosDePrueba(cadenaAdo)),   // SqlBulkCopy
            Medir(() => ef.AgregarEnBloque(lote), preparar, () => BorrarProductosDePrueba(cadenaEf))));   // AddRange + SaveChanges

        // ---------------------------------------------------------------
        // 5. AjustarPrecios sobre la categoría 1 completa (~10,000 productos).
        //    Se respaldan los precios antes y se restauran al final.
        // ---------------------------------------------------------------
        Progreso("5. Actualización masiva");
        const int categoria = 1;
        RespaldarPrecios(cadenaAdo, categoria);
        RespaldarPrecios(cadenaEf, categoria);

        double t5Ado = Medir(() => ado.AjustarPrecios(categoria, 1));
        double t5EfUpdate = Medir(() => ef.AjustarPrecios(categoria, 1));                     // ExecuteUpdate
        double t5EfEntidades = Medir(() => ef.AjustarPreciosCargandoEntidades(categoria, 1)); // carga + SaveChanges

        RestaurarPrecios(cadenaAdo);
        RestaurarPrecios(cadenaEf);
        resultados.Add(new("5. AjustarPrecios cat. 1 (EF ExecuteUpdate)", t5Ado, t5EfUpdate));
        resultados.Add(new("   AjustarPrecios cat. 1 (EF entidades)", null, t5EfEntidades));

        // ---------------------------------------------------------------
        // 6. Reporte de ventas por categoría (último año)
        // ---------------------------------------------------------------
        Progreso("6. Reporte");
        DateTime desde = DateTime.Today.AddYears(-1), hasta = DateTime.Today.AddDays(1);
        resultados.Add(new("6. Reporte ventas por categoría",
            Medir(() => ado.ReporteVentasPorCategoria(desde, hasta)),
            Medir(() => ef.ReporteVentasPorCategoria(desde, hasta))));

        // ---------------------------------------------------------------
        // 7. 100 ventas de 3 productos cada una (productos 1001-1300, 1 unidad).
        //    Al final se borran las ventas de prueba y se devuelve el stock.
        // ---------------------------------------------------------------
        Progreso("7. Venta transaccional x100");
        var ventas = Enumerable.Range(0, 100)
            .Select(k => (IdCliente: 1 + k % 100,
                          Items: new List<(int IdProducto, int Cantidad)>
                          {
                              (1_001 + k * 3, 1), (1_002 + k * 3, 1), (1_003 + k * 3, 1)
                          }))
            .ToList();

        int ultimaVentaAdo = UltimaVenta(cadenaAdo);
        int ultimaVentaEf = UltimaVenta(cadenaEf);
        double t7Ado = Medir(() => { foreach (var v in ventas) adoVentas.RegistrarVenta(v.IdCliente, v.Items); });
        double t7Ef = Medir(() => { foreach (var v in ventas) efVentas.RegistrarVenta(v.IdCliente, v.Items); });
        RevertirVentas(cadenaAdo, ultimaVentaAdo);
        RevertirVentas(cadenaEf, ultimaVentaEf);
        resultados.Add(new("7. 100 ventas de 3 productos", t7Ado, t7Ef));

        Console.WriteLine();
        MostrarTabla(resultados);
        GuardarCsv(resultados);
        VerificarVolumen(cadenaAdo, cadenaEf);
    }

    // =====================================================================
    // Medición (la misma función que propone la práctica, con preparación
    // y limpieza opcionales que NO entran en el tiempo medido)
    // =====================================================================
    private static double Medir(Action accion, Action? antes = null, Action? despues = null)
    {
        var tiempos = new List<double>();
        for (int i = 0; i < Repeticiones; i++)
        {
            antes?.Invoke();

            var reloj = Stopwatch.StartNew();
            accion();
            reloj.Stop();

            despues?.Invoke();

            if (i > 0)                                   // descarta la primera (calentamiento)
                tiempos.Add(reloj.Elapsed.TotalMilliseconds);
        }
        return tiempos.Average();
    }

    // =====================================================================
    // Salida
    // =====================================================================
    private static void MostrarEncabezado(string cadenaAdo, string cadenaEf)
    {
        Console.WriteLine("================ PRUEBAS DE RENDIMIENTO ================");
#if DEBUG
        Console.WriteLine("ATENCIÓN: estás en modo DEBUG. La práctica exige Release.");
        Console.WriteLine("Cambia la lista de la barra superior a 'Release' y vuelve a ejecutar.");
        Console.WriteLine();
#else
        Console.WriteLine("Modo: Release");
#endif
        double ramGb = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 1024.0 / 1024 / 1024;
        Console.WriteLine($"Equipo: {Environment.ProcessorCount} núcleos lógicos · RAM {ramGb:N1} GB");
        Console.WriteLine($"Sistema: {RuntimeInformation.OSDescription} · {RuntimeInformation.FrameworkDescription}");
        Console.WriteLine($"SQL Server: {VersionSql(cadenaAdo)}");
        Console.WriteLine($"Productos -> ADO: {Contar(cadenaAdo):N0} · EF: {Contar(cadenaEf):N0}");
        Console.WriteLine($"Cada escenario: {Repeticiones} repeticiones, se descarta la 1.ª, promedio en ms.");
        Console.WriteLine();
    }

    private static void Progreso(string texto) => Console.WriteLine($"  ejecutando {texto}...");

    private static void MostrarTabla(List<Resultado> resultados)
    {
        Console.WriteLine($"{"Escenario",-44} {"ADO.NET",11} {"EF Core",11}  {"Más rápido",-14}");
        Console.WriteLine(new string('-', 84));
        foreach (var r in resultados)
        {
            string ganador = "";
            if (r.Ado is double a && r.Ef is double e && a > 0 && e > 0)
                ganador = a <= e ? $"ADO x{e / a:0.0}" : $"EF x{a / e:0.0}";

            Console.WriteLine($"{r.Escenario,-44} {Formato(r.Ado),11} {Formato(r.Ef),11}  {ganador,-14}");
        }
        Console.WriteLine("(tiempos en milisegundos; 'x2.0' = dos veces más rápido)");
    }

    private static string Formato(double? ms) => ms is double v ? v.ToString("N2") : "-";

    // CSV para hacer el gráfico del informe en Excel
    private static void GuardarCsv(List<Resultado> resultados)
    {
        string ruta = Path.Combine(AppContext.BaseDirectory, "resultados_rendimiento.csv");
        var inv = CultureInfo.InvariantCulture;
        var lineas = new List<string> { "Escenario;ADO.NET (ms);EF Core (ms)" };
        lineas.AddRange(resultados.Select(r =>
            $"{r.Escenario.Trim()};{r.Ado?.ToString("0.00", inv)};{r.Ef?.ToString("0.00", inv)}"));
        File.WriteAllLines(ruta, lineas);
        Console.WriteLine();
        Console.WriteLine($"Resultados guardados en: {ruta}");
    }

    private static void VerificarVolumen(string cadenaAdo, string cadenaEf)
    {
        Console.WriteLine($"Verificación final -> productos ADO: {Contar(cadenaAdo):N0} · EF: {Contar(cadenaEf):N0}");
    }

    // =====================================================================
    // Preparación y limpieza de datos (SQL fijo: no hay datos del usuario)
    // =====================================================================
    private static List<Producto> CrearProductosDePrueba(int cantidad) =>
        Enumerable.Range(1, cantidad).Select(i => new Producto
        {
            Codigo = $"PERF{i:000000}",          // prefijo único para poder borrarlos después
            Nombre = $"Producto de prueba {i}",
            Precio = 99.99m,
            Stock = 10,
            IdCategoria = 1 + i % 5
        }).ToList();

    private static void BorrarProductosDePrueba(string cadena) =>
        EjecutarSql(cadena, "DELETE FROM Producto WHERE Codigo LIKE 'PERF%';");

    private static void RespaldarPrecios(string cadena, int idCategoria) =>
        EjecutarSql(cadena, @"
            IF OBJECT_ID('dbo.PerfRespaldoPrecios') IS NOT NULL DROP TABLE dbo.PerfRespaldoPrecios;
            SELECT IdProducto, Precio INTO dbo.PerfRespaldoPrecios FROM Producto WHERE IdCategoria = @p;",
            idCategoria);

    private static void RestaurarPrecios(string cadena) =>
        EjecutarSql(cadena, @"
            IF OBJECT_ID('dbo.PerfRespaldoPrecios') IS NOT NULL
            BEGIN
                UPDATE p SET p.Precio = r.Precio
                FROM Producto p JOIN dbo.PerfRespaldoPrecios r ON r.IdProducto = p.IdProducto;
                DROP TABLE dbo.PerfRespaldoPrecios;
            END");

    private static int UltimaVenta(string cadena) =>
        Escalar(cadena, "SELECT ISNULL(MAX(IdVenta), 0) FROM Venta;");

    private static void RevertirVentas(string cadena, int ultimaVentaOriginal) =>
        EjecutarSql(cadena, @"
            UPDATE p SET p.Stock = p.Stock + d.Cant
            FROM Producto p
            JOIN (SELECT IdProducto, SUM(Cantidad) AS Cant
                  FROM DetalleVenta WHERE IdVenta > @p GROUP BY IdProducto) d
              ON d.IdProducto = p.IdProducto;
            DELETE FROM DetalleVenta WHERE IdVenta > @p;
            DELETE FROM Venta WHERE IdVenta > @p;",
            ultimaVentaOriginal);

    private static void LimpiarRestos(string cadena)
    {
        BorrarProductosDePrueba(cadena);
        RestaurarPrecios(cadena);
    }

    private static int Contar(string cadena) => Escalar(cadena, "SELECT COUNT(*) FROM Producto;");

    private static string VersionSql(string cadena)
    {
        using var cn = new SqlConnection(cadena);
        cn.Open();
        using var cmd = new SqlCommand("SELECT @@VERSION;", cn);
        string version = (string)cmd.ExecuteScalar()!;
        return version.Split('\n')[0].Trim();
    }

    private static void EjecutarSql(string cadena, string sql, int? parametro = null)
    {
        using var cn = new SqlConnection(cadena);
        cn.Open();
        using var cmd = new SqlCommand(sql, cn) { CommandTimeout = 120 };
        if (parametro.HasValue)
            cmd.Parameters.Add("@p", SqlDbType.Int).Value = parametro.Value;
        cmd.ExecuteNonQuery();
    }

    private static int Escalar(string cadena, string sql)
    {
        using var cn = new SqlConnection(cadena);
        cn.Open();
        using var cmd = new SqlCommand(sql, cn);
        return (int)cmd.ExecuteScalar()!;
    }
}
