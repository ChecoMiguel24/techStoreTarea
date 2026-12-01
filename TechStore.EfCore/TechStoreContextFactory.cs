using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace TechStore.EfCore;

// Solo lo usan las herramientas de EF (Add-Migration / Update-Database)
// para saber cómo crear el contexto en tiempo de diseño.
public class TechStoreContextFactory : IDesignTimeDbContextFactory<TechStoreContext>
{
    public TechStoreContext CreateDbContext(string[] args)
    {
        // Misma cadena que "TechStoreDB_EF" en appsettings.json
        const string cadena =
            "Server=.\\SQLEXPRESS;Database=TechStoreDB_EF;Trusted_Connection=True;TrustServerCertificate=True;";

        var options = new DbContextOptionsBuilder<TechStoreContext>()
            .UseSqlServer(cadena)
            .Options;

        return new TechStoreContext(options);
    }
}