using Microsoft.EntityFrameworkCore;
using TechStore.Core;

namespace TechStore.EfCore;

public class TechStoreContext : DbContext
{
    public TechStoreContext(DbContextOptions<TechStoreContext> options) : base(options) { }

    public DbSet<Categoria> Categorias => Set<Categoria>();
    public DbSet<Producto> Productos => Set<Producto>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<Venta> Ventas => Set<Venta>();
    public DbSet<DetalleVenta> DetallesVenta => Set<DetalleVenta>();

    // Fluent API: las entidades de TechStore.Core quedan limpias (sin atributos de EF)
    // y toda la configuración de la base de datos vive aquí.
    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.Entity<Categoria>(e =>
        {
            e.ToTable("Categoria");
            e.HasKey(c => c.IdCategoria);
            e.Property(c => c.Nombre).HasMaxLength(50).IsRequired();
            e.HasIndex(c => c.Nombre).IsUnique();
        });

        mb.Entity<Producto>(e =>
        {
            e.ToTable("Producto", t =>
            {
                t.HasCheckConstraint("CK_Producto_Precio", "[Precio] > 0");
                t.HasCheckConstraint("CK_Producto_Stock", "[Stock] >= 0");
            });
            e.HasKey(p => p.IdProducto);
            e.Property(p => p.Codigo).HasMaxLength(20).IsUnicode(false).IsRequired();   // VARCHAR(20)
            e.HasIndex(p => p.Codigo).IsUnique();
            e.Property(p => p.Nombre).HasMaxLength(150).IsRequired();
            e.Property(p => p.Precio).HasPrecision(10, 2);
            e.Property(p => p.Marca).HasMaxLength(50);          // Parte F: NVARCHAR(50) NULL

            e.HasOne(p => p.Categoria)
             .WithMany(c => c.Productos)
             .HasForeignKey(p => p.IdCategoria)
             .OnDelete(DeleteBehavior.Restrict);
        });

        mb.Entity<Cliente>(e =>
        {
            e.ToTable("Cliente");
            e.HasKey(c => c.IdCliente);
            e.Property(c => c.Cedula).HasMaxLength(13).IsUnicode(false).IsRequired();   // VARCHAR(13)
            e.HasIndex(c => c.Cedula).IsUnique();
            e.Property(c => c.Nombre).HasMaxLength(100).IsRequired();
            e.Property(c => c.Email).HasMaxLength(100).IsUnicode(false).IsRequired();   // VARCHAR(100)
            e.HasIndex(c => c.Email).IsUnique();
        });

        mb.Entity<Venta>(e =>
        {
            e.ToTable("Venta");
            e.HasKey(v => v.IdVenta);
            e.Property(v => v.Fecha).HasColumnType("datetime").HasDefaultValueSql("GETDATE()");   // DATETIME, no datetime2
            e.Property(v => v.Total).HasPrecision(12, 2);

            e.HasOne(v => v.Cliente)
             .WithMany(c => c.Ventas)
             .HasForeignKey(v => v.IdCliente)
             .OnDelete(DeleteBehavior.Restrict);
        });

        mb.Entity<DetalleVenta>(e =>
        {
            e.ToTable("DetalleVenta", t =>
                t.HasCheckConstraint("CK_DetalleVenta_Cantidad", "[Cantidad] > 0"));
            e.HasKey(d => d.IdDetalle);
            e.Property(d => d.PrecioUnitario).HasPrecision(10, 2);

            e.HasOne(d => d.Venta)
             .WithMany(v => v.Detalles)
             .HasForeignKey(d => d.IdVenta)
             .OnDelete(DeleteBehavior.Restrict);   // igual que el script: sin cascada

            // Restrict: un producto con ventas NO se puede borrar (igual que en ADO.NET)
            e.HasOne(d => d.Producto)
             .WithMany(p => p.Detalles)
             .HasForeignKey(d => d.IdProducto)
             .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
