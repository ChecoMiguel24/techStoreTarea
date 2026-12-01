using System.Data;
using System.Text;
using Microsoft.Data.SqlClient;
using TechStore.Core;

namespace TechStore.AdoNet;

public class ProductoRepositorioAdo : IProductoRepositorio
{
    private readonly string _cadena;

    // La cadena de conexión llega desde la consola (no se escribe aquí)
    public ProductoRepositorioAdo(string cadenaConexion)
    {
        _cadena = cadenaConexion;
    }

    private const string Columnas = "IdProducto, Codigo, Nombre, Precio, Stock, IdCategoria, Marca";

    // Convierte la fila actual del lector en un objeto Producto
    private static Producto Mapear(SqlDataReader dr) => new Producto
    {
        IdProducto = dr.GetInt32(0),
        Codigo = dr.GetString(1),
        Nombre = dr.GetString(2),
        Precio = dr.GetDecimal(3),
        Stock = dr.GetInt32(4),
        IdCategoria = dr.GetInt32(5),
        Marca = dr.IsDBNull(6) ? null : dr.GetString(6)
    };

    // Ejecuta un SELECT y devuelve todas sus filas como lista
    private static List<Producto> LeerLista(SqlCommand cmd)
    {
        var lista = new List<Producto>();
        using var dr = cmd.ExecuteReader();
        while (dr.Read())
            lista.Add(Mapear(dr));
        return lista;
    }

    // ------------------------------------------------------------------
    public List<Producto> ObtenerTodos()
    {
        using var cn = new SqlConnection(_cadena);
        cn.Open();
        using var cmd = new SqlCommand($"SELECT {Columnas} FROM Producto ORDER BY IdProducto", cn);
        return LeerLista(cmd);
    }

    public List<Producto> ObtenerPrimeros(int cantidad)
    {
        using var cn = new SqlConnection(_cadena);
        cn.Open();
        using var cmd = new SqlCommand(
            $"SELECT TOP (@cantidad) {Columnas} FROM Producto ORDER BY IdProducto", cn);
        cmd.Parameters.Add("@cantidad", SqlDbType.Int).Value = cantidad;
        return LeerLista(cmd);
    }

    public Producto? ObtenerPorId(int id)
    {
        using var cn = new SqlConnection(_cadena);
        cn.Open();
        using var cmd = new SqlCommand(
            $"SELECT {Columnas} FROM Producto WHERE IdProducto = @id", cn);
        cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;

        using var dr = cmd.ExecuteReader();
        return dr.Read() ? Mapear(dr) : null;
    }

    // Filtro dinámico: solo se concatena texto FIJO escrito por nosotros.
    // Los valores del usuario van SIEMPRE como parámetros (sin inyección SQL).
    public List<Producto> Buscar(string texto, int? idCategoria)
    {
        using var cn = new SqlConnection(_cadena);
        cn.Open();
        using var cmd = new SqlCommand { Connection = cn };

        var sql = new StringBuilder($"SELECT {Columnas} FROM Producto WHERE 1 = 1");

        if (!string.IsNullOrWhiteSpace(texto))
        {
            sql.Append(" AND Nombre LIKE @texto");
            cmd.Parameters.Add("@texto", SqlDbType.NVarChar, 152).Value = $"%{texto}%";
        }

        if (idCategoria.HasValue)
        {
            sql.Append(" AND IdCategoria = @idCategoria");
            cmd.Parameters.Add("@idCategoria", SqlDbType.Int).Value = idCategoria.Value;
        }

        sql.Append(" ORDER BY IdProducto");
        cmd.CommandText = sql.ToString();
        return LeerLista(cmd);
    }

    public int Agregar(Producto producto)
    {
        using var cn = new SqlConnection(_cadena);
        cn.Open();
        using var cmd = new SqlCommand(
            @"INSERT INTO Producto (Codigo, Nombre, Precio, Stock, IdCategoria, Marca)
              VALUES (@codigo, @nombre, @precio, @stock, @idCategoria, @marca);
              SELECT CAST(SCOPE_IDENTITY() AS INT);", cn);

        AgregarParametros(cmd, producto);

        int nuevoId = (int)cmd.ExecuteScalar()!;
        producto.IdProducto = nuevoId;
        return nuevoId;
    }

    public bool Actualizar(Producto producto)
    {
        using var cn = new SqlConnection(_cadena);
        cn.Open();
        using var cmd = new SqlCommand(
            @"UPDATE Producto
              SET Codigo = @codigo, Nombre = @nombre, Precio = @precio,
                  Stock = @stock, IdCategoria = @idCategoria, Marca = @marca
              WHERE IdProducto = @id", cn);

        AgregarParametros(cmd, producto);
        cmd.Parameters.Add("@id", SqlDbType.Int).Value = producto.IdProducto;

        return cmd.ExecuteNonQuery() > 0;
    }

    // Devuelve false si el producto tiene ventas (no deja que la FK cierre el programa)
    public bool Eliminar(int id)
    {
        using var cn = new SqlConnection(_cadena);
        cn.Open();

        using (var cmdVerificar = new SqlCommand(
            "SELECT COUNT(*) FROM DetalleVenta WHERE IdProducto = @id", cn))
        {
            cmdVerificar.Parameters.Add("@id", SqlDbType.Int).Value = id;
            if ((int)cmdVerificar.ExecuteScalar()! > 0)
                return false;
        }

        try
        {
            using var cmd = new SqlCommand("DELETE FROM Producto WHERE IdProducto = @id", cn);
            cmd.Parameters.Add("@id", SqlDbType.Int).Value = id;
            return cmd.ExecuteNonQuery() > 0;
        }
        catch (SqlException ex) when (ex.Number == 547)   // 547 = violación de FK
        {
            return false;
        }
    }

    // porcentaje: 10 = sube 10 %, -5 = baja 5 %
    public int AjustarPrecios(int idCategoria, decimal porcentaje)
    {
        if (porcentaje <= -100)
            throw new ArgumentException("El porcentaje debe ser mayor que -100 (el precio debe quedar > 0).");

        using var cn = new SqlConnection(_cadena);
        cn.Open();
        using var cmd = new SqlCommand(
            @"UPDATE Producto
              SET Precio = ROUND(Precio * (1 + @porcentaje / 100.0), 2)
              WHERE IdCategoria = @idCategoria", cn);

        cmd.Parameters.Add(new SqlParameter("@porcentaje", SqlDbType.Decimal)
        {
            Precision = 7,
            Scale = 2,
            Value = porcentaje
        });
        cmd.Parameters.Add("@idCategoria", SqlDbType.Int).Value = idCategoria;

        return cmd.ExecuteNonQuery();   // filas afectadas
    }

    // Todo el cálculo se hace en SQL con JOIN y GROUP BY
    public List<ReporteCategoria> ReporteVentasPorCategoria(DateTime desde, DateTime hasta)
    {
        using var cn = new SqlConnection(_cadena);
        cn.Open();
        using var cmd = new SqlCommand(
            @"SELECT c.Nombre,
                     SUM(d.Cantidad)                    AS UnidadesVendidas,
                     SUM(d.Cantidad * d.PrecioUnitario) AS TotalVendido
              FROM DetalleVenta d
              JOIN Venta v     ON v.IdVenta     = d.IdVenta
              JOIN Producto p  ON p.IdProducto  = d.IdProducto
              JOIN Categoria c ON c.IdCategoria = p.IdCategoria
              WHERE v.Fecha >= @desde AND v.Fecha < @hasta
              GROUP BY c.Nombre
              ORDER BY TotalVendido DESC", cn);

        cmd.Parameters.Add("@desde", SqlDbType.DateTime).Value = desde;
        cmd.Parameters.Add("@hasta", SqlDbType.DateTime).Value = hasta;

        var lista = new List<ReporteCategoria>();
        using var dr = cmd.ExecuteReader();
        while (dr.Read())
        {
            lista.Add(new ReporteCategoria
            {
                Categoria = dr.GetString(0),
                UnidadesVendidas = dr.GetInt32(1),
                TotalVendido = dr.GetDecimal(2)
            });
        }
        return lista;
    }

    // Inserción masiva con SqlBulkCopy (para la prueba "en bloque" de la Parte E)
    public int AgregarEnBloque(List<Producto> productos)
    {
        var tabla = new DataTable();
        tabla.Columns.Add("Codigo", typeof(string));
        tabla.Columns.Add("Nombre", typeof(string));
        tabla.Columns.Add("Precio", typeof(decimal));
        tabla.Columns.Add("Stock", typeof(int));
        tabla.Columns.Add("IdCategoria", typeof(int));
        tabla.Columns.Add("Marca", typeof(string));

        foreach (var p in productos)
            tabla.Rows.Add(p.Codigo, p.Nombre, p.Precio, p.Stock, p.IdCategoria, (object?)p.Marca ?? DBNull.Value);

        using var cn = new SqlConnection(_cadena);
        cn.Open();

        // CheckConstraints: SqlBulkCopy ignora los CHECK si no se lo pedimos
        using var bulk = new SqlBulkCopy(cn, SqlBulkCopyOptions.CheckConstraints, null)
        {
            DestinationTableName = "Producto"
        };
        foreach (DataColumn col in tabla.Columns)
            bulk.ColumnMappings.Add(col.ColumnName, col.ColumnName);

        bulk.WriteToServer(tabla);
        return productos.Count;
    }

    // Parámetros comunes de Agregar y Actualizar
    private static void AgregarParametros(SqlCommand cmd, Producto p)
    {
        cmd.Parameters.Add("@codigo", SqlDbType.VarChar, 20).Value = p.Codigo;
        cmd.Parameters.Add("@nombre", SqlDbType.NVarChar, 150).Value = p.Nombre;
        cmd.Parameters.Add(new SqlParameter("@precio", SqlDbType.Decimal)
        {
            Precision = 10,
            Scale = 2,
            Value = p.Precio
        });
        cmd.Parameters.Add("@stock", SqlDbType.Int).Value = p.Stock;
        cmd.Parameters.Add("@idCategoria", SqlDbType.Int).Value = p.IdCategoria;
        cmd.Parameters.Add("@marca", SqlDbType.NVarChar, 50).Value = (object?)p.Marca ?? DBNull.Value;
    }
}