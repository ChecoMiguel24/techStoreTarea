CREATE DATABASE TechStoreDB;
GO

USE TechStoreDB;
GO

-- Categoria ------------------------------------------------------------
CREATE TABLE Categoria (
    IdCategoria  INT IDENTITY(1,1)  NOT NULL,
    Nombre       NVARCHAR(50)       NOT NULL,

    CONSTRAINT PK_Categoria        PRIMARY KEY (IdCategoria),
    CONSTRAINT UQ_Categoria_Nombre UNIQUE (Nombre)
);
GO

-- Cliente --------------------------------------------------------------
CREATE TABLE Cliente (
    IdCliente  INT IDENTITY(1,1)  NOT NULL,
    Cedula     VARCHAR(13)        NOT NULL,
    Nombre     NVARCHAR(100)      NOT NULL,
    Email      VARCHAR(100)       NOT NULL,

    CONSTRAINT PK_Cliente        PRIMARY KEY (IdCliente),
    CONSTRAINT UQ_Cliente_Cedula UNIQUE (Cedula),
    CONSTRAINT UQ_Cliente_Email  UNIQUE (Email)
);
GO

-- Producto -------------------------------------------------------------
CREATE TABLE Producto (
    IdProducto   INT IDENTITY(1,1)  NOT NULL,
    Codigo       VARCHAR(20)        NOT NULL,
    Nombre       NVARCHAR(150)      NOT NULL,
    Precio       DECIMAL(10,2)      NOT NULL,
    Stock        INT                NOT NULL,
    IdCategoria  INT                NOT NULL,
    Marca        NVARCHAR(50)       NULL,          -- Parte F: cambio de esquema

    CONSTRAINT PK_Producto           PRIMARY KEY (IdProducto),
    CONSTRAINT UQ_Producto_Codigo    UNIQUE (Codigo),
    CONSTRAINT CK_Producto_Precio    CHECK (Precio > 0),
    CONSTRAINT CK_Producto_Stock     CHECK (Stock >= 0),
    CONSTRAINT FK_Producto_Categoria FOREIGN KEY (IdCategoria)
        REFERENCES Categoria (IdCategoria)
);
GO

-- Venta ----------------------------------------------------------------
CREATE TABLE Venta (
    IdVenta    INT IDENTITY(1,1)  NOT NULL,
    IdCliente  INT                NOT NULL,
    Fecha      DATETIME           NOT NULL CONSTRAINT DF_Venta_Fecha DEFAULT (GETDATE()),
    Total      DECIMAL(12,2)      NOT NULL,

    CONSTRAINT PK_Venta         PRIMARY KEY (IdVenta),
    CONSTRAINT FK_Venta_Cliente FOREIGN KEY (IdCliente)
        REFERENCES Cliente (IdCliente)
);
GO

-- DetalleVenta ---------------------------------------------------------
CREATE TABLE DetalleVenta (
    IdDetalle       INT IDENTITY(1,1)  NOT NULL,
    IdVenta         INT                NOT NULL,
    IdProducto      INT                NOT NULL,
    Cantidad        INT                NOT NULL,
    PrecioUnitario  DECIMAL(10,2)      NOT NULL,

    CONSTRAINT PK_DetalleVenta          PRIMARY KEY (IdDetalle),
    CONSTRAINT CK_DetalleVenta_Cantidad CHECK (Cantidad > 0),
    CONSTRAINT FK_DetalleVenta_Venta    FOREIGN KEY (IdVenta)
        REFERENCES Venta (IdVenta),
    CONSTRAINT FK_DetalleVenta_Producto FOREIGN KEY (IdProducto)
        REFERENCES Producto (IdProducto)
);
GO

-- Índices en las FK (SQL Server no los crea solo; EF Core sí lo hace por convención)
CREATE NONCLUSTERED INDEX IX_Producto_IdCategoria    ON Producto (IdCategoria);
CREATE NONCLUSTERED INDEX IX_Venta_IdCliente         ON Venta (IdCliente);
CREATE NONCLUSTERED INDEX IX_DetalleVenta_IdVenta    ON DetalleVenta (IdVenta);
CREATE NONCLUSTERED INDEX IX_DetalleVenta_IdProducto ON DetalleVenta (IdProducto);
GO

USE TechStoreDB;

/* =====================================================================
   TechStoreDB - Carga masiva de datos de prueba
   Ejecutar DESPUÉS de TechStoreDB_Tablas.sql (tablas vacías).
   ---------------------------------------------------------------------
   5 categorías · 100 clientes · 50,000 productos · 1,000 ventas
   Técnica: tabla de números + INSERT...SELECT (sin WHILE)
   ===================================================================== */

USE TechStoreDB;   -- cambiar a TechStoreDB_EF para cargar la base de EF Core
GO

SET NOCOUNT ON;

DECLARE @Inicio DATETIME2 = SYSDATETIME();

BEGIN TRANSACTION;

-- 1. Categorías (5) ----------------------------------------------------
INSERT INTO Categoria (Nombre)
VALUES (N'Laptops'),
       (N'Smartphones'),
       (N'Accesorios'),
       (N'Componentes'),
       (N'Audio');

-- 2. Clientes (100) ----------------------------------------------------
;WITH Numeros AS (
    SELECT TOP (100) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
    FROM sys.all_objects
)
INSERT INTO Cliente (Cedula, Nombre, Email)
SELECT CONCAT('001-', RIGHT('0000000' + CAST(n AS VARCHAR(7)), 7), '-', n % 10),
       CONCAT(
           CHOOSE(1 + n % 10, N'Ana', N'Luis', N'María', N'Carlos', N'Sofía',
                              N'Pedro', N'Laura', N'José', N'Elena', N'Miguel'),
           N' ',
           CHOOSE(1 + (n / 10) % 10, N'Pérez', N'Gómez', N'Rodríguez', N'Martínez', N'Díaz',
                                     N'Fernández', N'Santos', N'Reyes', N'Castillo', N'Núñez')),
       CONCAT('cliente', n, '@techstore.com')
FROM Numeros;

-- 3. Productos (50,000) ------------------------------------------------
;WITH Numeros AS (
    SELECT TOP (50000) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
    FROM sys.all_objects a
    CROSS JOIN sys.all_objects b
)
INSERT INTO Producto (Codigo, Nombre, Precio, Stock, IdCategoria)
SELECT CONCAT('P', RIGHT('000000' + CAST(n AS VARCHAR(6)), 6)),
       CONCAT(
           CHOOSE(1 + n % 5, N'Laptop', N'Smartphone', N'Accesorio', N'Componente', N'Audífono'),
           N' ',
           CHOOSE(1 + (n / 5) % 6, N'Pro', N'Max', N'Lite', N'Plus', N'Ultra', N'Mini'),
           N' ', n),
       CAST(10 + (ABS(CHECKSUM(NEWID())) % 200000) / 100.0 AS DECIMAL(10,2)),  -- 10.00 a 2,009.99
       50 + ABS(CHECKSUM(NEWID())) % 451,                                     -- 50 a 500 unidades
       1 + n % 5                                                              -- categoría 1 a 5
FROM Numeros;

-- 4. Ventas (1,000) ----------------------------------------------------
;WITH Numeros AS (
    SELECT TOP (1000) ROW_NUMBER() OVER (ORDER BY (SELECT NULL)) AS n
    FROM sys.all_objects
)
INSERT INTO Venta (IdCliente, Fecha, Total)
SELECT 1 + n % 100,                                                      -- cliente 1 a 100
       DATEADD(MINUTE, -(ABS(CHECKSUM(NEWID())) % 525600), GETDATE()),  -- último año
       0                                                                 -- se calcula en el paso 6
FROM Numeros;

-- 5. Detalles (1 a 3 por venta) ----------------------------------------
IF OBJECT_ID('tempdb..#Items') IS NOT NULL DROP TABLE #Items;

SELECT v.IdVenta,
       1 + ABS(CHECKSUM(NEWID())) % 50000 AS IdProducto,
       1 + ABS(CHECKSUM(NEWID())) % 5     AS Cantidad
INTO #Items
FROM (SELECT IdVenta, 1 + ABS(CHECKSUM(NEWID())) % 3 AS NumItems FROM Venta) v
CROSS JOIN (VALUES (1), (2), (3)) AS x(k)
WHERE x.k <= v.NumItems;

INSERT INTO DetalleVenta (IdVenta, IdProducto, Cantidad, PrecioUnitario)
SELECT i.IdVenta, p.IdProducto, i.Cantidad, p.Precio
FROM #Items i
JOIN Producto p ON p.IdProducto = i.IdProducto;

DROP TABLE #Items;

-- 6. Total de cada venta -----------------------------------------------
UPDATE v
SET    Total = d.Suma
FROM   Venta v
JOIN  (SELECT IdVenta, SUM(Cantidad * PrecioUnitario) AS Suma
       FROM DetalleVenta
       GROUP BY IdVenta) d ON d.IdVenta = v.IdVenta;

COMMIT TRANSACTION;

PRINT CONCAT('Carga completada en ', DATEDIFF(MILLISECOND, @Inicio, SYSDATETIME()), ' ms');
GO

-- Verificación ---------------------------------------------------------
SELECT 'Categoria'    AS Tabla, COUNT(*) AS Filas FROM Categoria    UNION ALL
SELECT 'Cliente',               COUNT(*)          FROM Cliente      UNION ALL
SELECT 'Producto',              COUNT(*)          FROM Producto     UNION ALL
SELECT 'Venta',                 COUNT(*)          FROM Venta        UNION ALL
SELECT 'DetalleVenta',          COUNT(*)          FROM DetalleVenta;
GO
