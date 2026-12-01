using Microsoft.EntityFrameworkCore;
using TechStore.Core;

namespace TechStore.EfCore.Repositorios;

public class VentaRepositorioEf : IVentaRepositorio
{
    private readonly DbContextOptions<TechStoreContext> _options;

    public VentaRepositorioEf(string cadenaConexion)
    {
        _options = new DbContextOptionsBuilder<TechStoreContext>()
            .UseSqlServer(cadenaConexion)
            .Options;
    }

    // TRANSACCIONAL: si un producto no tiene stock, se hace Rollback
    // y no queda guardado NADA (ni venta, ni detalles, ni descuentos de stock).
    public int RegistrarVenta(int idCliente, List<(int IdProducto, int Cantidad)> items)
    {
        if (items == null || items.Count == 0)
            throw new ArgumentException("La venta debe tener al menos un producto.");

        using var ctx = new TechStoreContext(_options);
        using var tx = ctx.Database.BeginTransaction();

        try
        {
            var venta = new Venta { IdCliente = idCliente, Fecha = DateTime.Now };
            decimal total = 0;

            foreach (var (idProducto, cantidad) in items)
            {
                if (cantidad <= 0)
                    throw new InvalidOperationException($"Cantidad inválida para el producto {idProducto}.");

                // Find devuelve la entidad rastreada; si el mismo producto viene dos veces,
                // el segundo descuento se aplica sobre el stock ya rebajado.
                var producto = ctx.Productos.Find(idProducto);

                // 1. Verificar stock
                if (producto == null || producto.Stock < cantidad)
                    throw new InvalidOperationException(
                        $"Stock insuficiente (o no existe) para el producto {idProducto}.");

                // 2. Descontar stock (el ChangeTracker detecta el cambio)
                producto.Stock -= cantidad;

                // 3. Detalle con el precio actual del producto
                venta.Detalles.Add(new DetalleVenta
                {
                    IdProducto = idProducto,
                    Cantidad = cantidad,
                    PrecioUnitario = producto.Precio
                });

                total += producto.Precio * cantidad;
            }

            // 4. Total calculado y guardar todo
            venta.Total = total;
            ctx.Ventas.Add(venta);
            ctx.SaveChanges();   // INSERT Venta + INSERT DetalleVenta x N + UPDATE Producto x N

            tx.Commit();         // todo salió bien: se guarda
            return venta.IdVenta;
        }
        catch
        {
            tx.Rollback();       // cualquier fallo: se deshace TODO
            throw;               // la consola mostrará el mensaje
        }
    }
}
