using System.Data;
using Microsoft.Data.SqlClient;
using TechStore.Core;

namespace TechStore.AdoNet;

public class VentaRepositorioAdo : IVentaRepositorio
{
    private readonly string _cadena;

    public VentaRepositorioAdo(string cadenaConexion)
    {
        _cadena = cadenaConexion;
    }

    // TRANSACCIONAL: si un producto no tiene stock, se hace Rollback
    // y no queda guardado NADA (ni venta, ni detalles, ni descuentos de stock).
    public int RegistrarVenta(int idCliente, List<(int IdProducto, int Cantidad)> items)
    {
        if (items == null || items.Count == 0)
            throw new ArgumentException("La venta debe tener al menos un producto.");

        using var cn = new SqlConnection(_cadena);
        cn.Open();
        using var tx = cn.BeginTransaction();

        try
        {
            // 1. Insertar la venta con Total = 0 y obtener su Id
            int idVenta;
            using (var cmd = new SqlCommand(
                @"INSERT INTO Venta (IdCliente, Fecha, Total)
                  VALUES (@idCliente, GETDATE(), 0);
                  SELECT CAST(SCOPE_IDENTITY() AS INT);", cn, tx))      // <- tx en CADA comando
            {
                cmd.Parameters.Add("@idCliente", SqlDbType.Int).Value = idCliente;
                idVenta = (int)cmd.ExecuteScalar()!;
            }

            decimal total = 0;

            foreach (var (idProducto, cantidad) in items)
            {
                if (cantidad <= 0)
                    throw new InvalidOperationException($"Cantidad inválida para el producto {idProducto}.");

                // 2. Verificar y descontar stock en un solo paso.
                //    Si no hay stock suficiente, el UPDATE no afecta filas y no devuelve precio.
                decimal precio;
                using (var cmd = new SqlCommand(
                    @"UPDATE Producto
                      SET Stock = Stock - @cantidad
                      OUTPUT inserted.Precio
                      WHERE IdProducto = @idProducto AND Stock >= @cantidad;", cn, tx))
                {
                    cmd.Parameters.Add("@cantidad", SqlDbType.Int).Value = cantidad;
                    cmd.Parameters.Add("@idProducto", SqlDbType.Int).Value = idProducto;

                    object? resultado = cmd.ExecuteScalar();
                    if (resultado == null)
                        throw new InvalidOperationException(
                            $"Stock insuficiente (o no existe) para el producto {idProducto}.");

                    precio = (decimal)resultado;
                }

                // 3. Insertar el detalle con el precio actual del producto
                using (var cmd = new SqlCommand(
                    @"INSERT INTO DetalleVenta (IdVenta, IdProducto, Cantidad, PrecioUnitario)
                      VALUES (@idVenta, @idProducto, @cantidad, @precio);", cn, tx))
                {
                    cmd.Parameters.Add("@idVenta", SqlDbType.Int).Value = idVenta;
                    cmd.Parameters.Add("@idProducto", SqlDbType.Int).Value = idProducto;
                    cmd.Parameters.Add("@cantidad", SqlDbType.Int).Value = cantidad;
                    cmd.Parameters.Add(new SqlParameter("@precio", SqlDbType.Decimal)
                    {
                        Precision = 10,
                        Scale = 2,
                        Value = precio
                    });
                    cmd.ExecuteNonQuery();
                }

                total += precio * cantidad;
            }

            // 4. Guardar el total calculado
            using (var cmd = new SqlCommand(
                "UPDATE Venta SET Total = @total WHERE IdVenta = @idVenta;", cn, tx))
            {
                cmd.Parameters.Add(new SqlParameter("@total", SqlDbType.Decimal)
                {
                    Precision = 12,
                    Scale = 2,
                    Value = total
                });
                cmd.Parameters.Add("@idVenta", SqlDbType.Int).Value = idVenta;
                cmd.ExecuteNonQuery();
            }

            tx.Commit();       // todo salió bien: se guarda
            return idVenta;
        }
        catch
        {
            tx.Rollback();     // cualquier fallo: se deshace TODO
            throw;             // la consola mostrará el mensaje
        }
    }
}