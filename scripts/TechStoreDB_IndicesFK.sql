/* =====================================================================
   Índices en las claves foráneas de TechStoreDB
   ---------------------------------------------------------------------
   EF Core (Code First) crea por convención un índice en cada FK.
   SQL Server NO los crea solo, así que TechStoreDB (la de ADO.NET)
   no los tenía y TechStoreDB_EF sí. Para que la comparación de
   rendimiento sea justa, las dos bases deben tener los mismos índices.
   Se usan los mismos nombres que generó la migración de EF.
   ===================================================================== */

USE TechStoreDB;
GO

CREATE NONCLUSTERED INDEX IX_Producto_IdCategoria    ON Producto (IdCategoria);
CREATE NONCLUSTERED INDEX IX_Venta_IdCliente         ON Venta (IdCliente);
CREATE NONCLUSTERED INDEX IX_DetalleVenta_IdVenta    ON DetalleVenta (IdVenta);
CREATE NONCLUSTERED INDEX IX_DetalleVenta_IdProducto ON DetalleVenta (IdProducto);
GO

-- Verificación: índices de las dos bases, lado a lado
SELECT 'TechStoreDB' AS Base, t.name AS Tabla, i.name AS Indice
FROM TechStoreDB.sys.indexes i
JOIN TechStoreDB.sys.tables t ON t.object_id = i.object_id
WHERE i.name LIKE 'IX[_]%'
UNION ALL
SELECT 'TechStoreDB_EF', t.name, i.name
FROM TechStoreDB_EF.sys.indexes i
JOIN TechStoreDB_EF.sys.tables t ON t.object_id = i.object_id
WHERE i.name LIKE 'IX[_]%'
ORDER BY Tabla, Indice, Base;
GO
