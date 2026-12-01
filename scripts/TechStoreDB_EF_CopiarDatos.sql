/* =====================================================================
   Copia EXACTA de los datos de TechStoreDB a TechStoreDB_EF
   ---------------------------------------------------------------------
   Requisitos:
     1. TechStoreDB ya cargada (TechStoreDB.sql).
     2. TechStoreDB_EF creada con las migraciones (Update-Database)
        y con las tablas VACÍAS.
   Por qué copiar en vez de volver a correr la carga:
     la carga usa NEWID() (precios, stock, ventas aleatorias). Si se corre
     dos veces, cada base queda con datos distintos. Copiando, las dos
     tecnologías trabajan sobre exactamente los mismos registros e Ids.
   ===================================================================== */

USE TechStoreDB_EF;
GO
SET NOCOUNT ON;

BEGIN TRANSACTION;

-- IDENTITY_INSERT permite copiar los Id originales (solo una tabla a la vez)
SET IDENTITY_INSERT dbo.Categoria ON;
INSERT INTO dbo.Categoria (IdCategoria, Nombre)
SELECT IdCategoria, Nombre FROM TechStoreDB.dbo.Categoria;
SET IDENTITY_INSERT dbo.Categoria OFF;

SET IDENTITY_INSERT dbo.Cliente ON;
INSERT INTO dbo.Cliente (IdCliente, Cedula, Nombre, Email)
SELECT IdCliente, Cedula, Nombre, Email FROM TechStoreDB.dbo.Cliente;
SET IDENTITY_INSERT dbo.Cliente OFF;

SET IDENTITY_INSERT dbo.Producto ON;
INSERT INTO dbo.Producto (IdProducto, Codigo, Nombre, Precio, Stock, IdCategoria)
SELECT IdProducto, Codigo, Nombre, Precio, Stock, IdCategoria FROM TechStoreDB.dbo.Producto;
SET IDENTITY_INSERT dbo.Producto OFF;

SET IDENTITY_INSERT dbo.Venta ON;
INSERT INTO dbo.Venta (IdVenta, IdCliente, Fecha, Total)
SELECT IdVenta, IdCliente, Fecha, Total FROM TechStoreDB.dbo.Venta;
SET IDENTITY_INSERT dbo.Venta OFF;

SET IDENTITY_INSERT dbo.DetalleVenta ON;
INSERT INTO dbo.DetalleVenta (IdDetalle, IdVenta, IdProducto, Cantidad, PrecioUnitario)
SELECT IdDetalle, IdVenta, IdProducto, Cantidad, PrecioUnitario FROM TechStoreDB.dbo.DetalleVenta;
SET IDENTITY_INSERT dbo.DetalleVenta OFF;

COMMIT TRANSACTION;
GO

-- Verificación: las dos columnas deben coincidir
SELECT 'Categoria' AS Tabla,
       (SELECT COUNT(*) FROM TechStoreDB.dbo.Categoria)    AS ADO,
       (SELECT COUNT(*) FROM TechStoreDB_EF.dbo.Categoria) AS EF   UNION ALL
SELECT 'Cliente',
       (SELECT COUNT(*) FROM TechStoreDB.dbo.Cliente),
       (SELECT COUNT(*) FROM TechStoreDB_EF.dbo.Cliente)            UNION ALL
SELECT 'Producto',
       (SELECT COUNT(*) FROM TechStoreDB.dbo.Producto),
       (SELECT COUNT(*) FROM TechStoreDB_EF.dbo.Producto)           UNION ALL
SELECT 'Venta',
       (SELECT COUNT(*) FROM TechStoreDB.dbo.Venta),
       (SELECT COUNT(*) FROM TechStoreDB_EF.dbo.Venta)              UNION ALL
SELECT 'DetalleVenta',
       (SELECT COUNT(*) FROM TechStoreDB.dbo.DetalleVenta),
       (SELECT COUNT(*) FROM TechStoreDB_EF.dbo.DetalleVenta);
GO
