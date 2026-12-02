# TechStore: ADO.NET vs. Entity Framework Core

Práctica de acceso a datos en .NET. Se implementa el mismo módulo de inventario y ventas
dos veces, una con **ADO.NET** y otra con **EF Core**, detrás de las mismas interfaces.
Después se comparan el rendimiento y el esfuerzo de desarrollo.

## Requisitos

- Visual Studio 2022/2026 con la carga de trabajo **Desarrollo de escritorio de .NET**
- **.NET 10 SDK**
- **SQL Server** (probado con SQL Server 2025 Express, instancia `.\SQLEXPRESS`) y SSMS
- Paquetes NuGet (se restauran solos al compilar): `Microsoft.Data.SqlClient`,
  `Microsoft.EntityFrameworkCore.SqlServer`, `.Design` y `.Tools` 10.0.15

## Estructura de la solución

| Proyecto | Contenido |
|---|---|
| `TechStore.Core` | Entidades (`Producto`, `Categoria`, `Cliente`, `Venta`, `DetalleVenta`, `ReporteCategoria`) e interfaces `IProductoRepositorio` e `IVentaRepositorio` |
| `TechStore.AdoNet` | `ProductoRepositorioAdo` y `VentaRepositorioAdo` (SqlConnection, SqlCommand con parámetros, SqlTransaction, SqlBulkCopy) |
| `TechStore.EfCore` | **Code First**: `TechStoreContext` (Fluent API), migraciones, `ProductoRepositorioEf` y `VentaRepositorioEf` (LINQ, BeginTransaction, ExecuteUpdate) |
| `TechStore.Consola` | Menú principal, cambio de tecnología en caliente y pruebas de rendimiento (`PruebasRendimiento.cs`) |
| `TechStore.DbFirst` | **Database First**: modelo generado con `Scaffold-DbContext` desde `TechStoreDB` y una consulta de ejemplo |
| `scripts/` | Scripts SQL (creación, carga, copia de datos e índices) |
| `docs/` | Resultados de las pruebas de rendimiento (`resultados_rendimiento.csv`) |

## Cómo ejecutar

### 1. Crear la base de datos de ADO.NET (`TechStoreDB`)

En SSMS, abrir y ejecutar (F5) **`scripts/TechStoreDB.sql`**. El script:

- Crea la base de datos y las 5 tablas con PK, FK, `IDENTITY`, `UNIQUE`, `CHECK`, `DEFAULT` y los índices de las FK.
- Carga 5 categorías, 100 clientes, **50,000 productos** y 1,000 ventas con sus detalles.
  Usa una tabla de números con `INSERT...SELECT` (sin ciclos `WHILE`) y termina en pocos segundos.
- Al final muestra cuántas filas quedaron en cada tabla.

### 2. Configurar la cadena de conexión

Editar `TechStore.Consola/appsettings.json` con el nombre de tu servidor:

```json
{
  "ConnectionStrings": {
    "TechStoreDB": "Server=.\\SQLEXPRESS;Database=TechStoreDB;Trusted_Connection=True;TrustServerCertificate=True;",
    "TechStoreDB_EF": "Server=.\\SQLEXPRESS;Database=TechStoreDB_EF;Trusted_Connection=True;TrustServerCertificate=True;"
  }
}
```

Si el servidor no es `.\SQLEXPRESS`, cámbialo también en
`TechStore.EfCore/TechStoreContextFactory.cs` (la usan las herramientas de migraciones) y en
`TechStore.DbFirst/Modelos/TechStoreDbFirstContext.cs`.

### 3. Crear la base de datos de EF Core (`TechStoreDB_EF`) con migraciones

En Visual Studio: **Herramientas → Administrador de paquetes NuGet → Consola del Administrador de paquetes**,
con *Proyecto predeterminado* = `TechStore.EfCore`:

```
Update-Database -Project TechStore.EfCore -StartupProject TechStore.Consola
```

Aplica las migraciones `Inicial` y `AgregarMarca` y crea las tablas vacías.

### 4. Copiar los mismos datos a `TechStoreDB_EF`

En SSMS, ejecutar **`scripts/TechStoreDB_EF_CopiarDatos.sql`**. Copia los registros de `TechStoreDB`
con los mismos Id (`IDENTITY_INSERT`), así las dos tecnologías trabajan sobre datos idénticos.
Al final muestra los conteos de las dos bases lado a lado para comprobarlo.

### 5. Ejecutar la aplicación

Establecer `TechStore.Consola` como proyecto de inicio y presionar **Ctrl+F5**.

| Opción | Función |
|---|---|
| 1 a 9 | CRUD de productos, búsqueda con filtros, ajuste de precios, reporte y registro de ventas |
| 10 | Demostración de **Rollback**: una venta con un producto sin stock no guarda nada |
| 11 | Cambia entre **ADO.NET** y **EF Core** (el resto del menú solo usa las interfaces) |
| 12 | Muestra el SQL que genera EF para el reporte (`ToQueryString()`) |
| 13 | **Pruebas de rendimiento** de los 7 escenarios con ambas tecnologías |

### 6. Pruebas de rendimiento (opción 13)

1. Cambiar la configuración de **Debug** a **Release** en la barra de herramientas.
2. Ejecutar sin depurador (**Ctrl+F5**) y elegir la opción **13**.

Cada escenario se repite 5 veces; se descarta la primera (calentamiento) y se reporta el promedio en ms.
Los datos de prueba se limpian solos: los productos insertados se borran, los precios se restauran y
las ventas de prueba se revierten. Las dos bases terminan igual que al inicio.
Los resultados se guardan en `bin/Release/net10.0/resultados_rendimiento.csv`.

### 7. Database First (opcional)

`TechStore.DbFirst` ya incluye el modelo generado. Para regenerarlo, con *Proyecto predeterminado* = `TechStore.DbFirst`:

```
Scaffold-DbContext "Server=.\SQLEXPRESS;Database=TechStoreDB;Trusted_Connection=True;TrustServerCertificate=True;" Microsoft.EntityFrameworkCore.SqlServer -OutputDir Modelos -Context TechStoreDbFirstContext -Project TechStore.DbFirst -StartupProject TechStore.DbFirst -Force
```

Para ejecutarlo: clic derecho en `TechStore.DbFirst` → **Depurar → Iniciar nueva instancia**.

## Notas

- Todas las consultas de ADO.NET usan parámetros (`@...`). El filtro dinámico de `Buscar` solo concatena
  texto fijo del programa; los valores del usuario siempre van como parámetros.
- `RegistrarVenta` es transaccional en ambas tecnologías (`SqlTransaction` / `Database.BeginTransaction()`).
- Las migraciones usan `TechStore.Consola` como proyecto de inicio porque `TechStore.EfCore` es una biblioteca de clases.
