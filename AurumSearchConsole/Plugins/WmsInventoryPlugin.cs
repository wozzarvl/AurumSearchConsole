using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.SemanticKernel;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
/*
namespace AurumSearchConsole.Plugins
{
    public class WmsInventoryPlugin(string sqlConnectionString)
    {
        private readonly string _connectionString = sqlConnectionString;

        [KernelFunction("BuscarVencimiento")]
        [Description("Busca los artículos que están próximos a caducar en los próximos 'X' días.")]
        public async Task<string> BuscarVencimientoAsync(
            [Description("El número de días hacia el futuro para buscar caducidades (ej. 15, 30)")] int dias)
        {
            using var connection = new SqlConnection(_connectionString);

            // Asumiendo una tabla 'Lotes' en MSSQL
            const string query = @"
            select E.Clave as ArticuloId,Sum(U.Cantidad) as Cantidad  ,FechaCaducidad from INDAR_INACTIONWMS.dbo.Unitario U
            inner join INDAR_INACTIONWMS.dbo.Producto P on U.IdProducto=P.IdProducto
            inner join INDAR_INACTIONWMS.dbo.Estilo E on p.IdEstilo=E.IdEstilo
            WHERE U.IdEstatusUnitario=3 AND U.FechaCaducidad <= DATEADD(day, @Dias, GETDATE()) 
              AND U.FechaCaducidad >= GETDATE()
            group by E.Clave,FechaCaducidad";

            var resultados = await connection.QueryAsync(query, new { Dias = dias });

            if (!resultados.Any()) return $"No hay artículos próximos a caducar en los próximos {dias} días.";

            var lineas = resultados.Select(r => $"- Artículo: {r.ArticuloId}, Cantidad: {r.Cantidad}, Vence: {r.FechaCaducidad:yyyy-MM-dd}");
            return string.Join("\n", lineas);
        }

        [KernelFunction("BuscarUbicacion")]
        [Description("Obtiene el pasillo, rack y posición (ubicación) actual de un artículo específico en el almacén. NOTA: Si vienes de BuscarVencimiento puedes ligar Lote  tienen relacion directa  articulo y el lote ")]
        public async Task<string> BuscarUbicacionAsync(
        [Description("El código o nombre del artículo (ej. ART-001)")] string articuloId)
        {
            using var connection = new SqlConnection(_connectionString);

             string query = @"
            select L.Codigo as UbicacionFisica,U.Cantidad,U.idUnitario from INDAR_INACTIONWMS.dbo.Estilo E
            inner join INDAR_INACTIONWMS.dbo.Producto P on E.IdEstilo=P.IdEstilo
            inner join INDAR_INACTIONWMS.dbo.Unitario U on P.IdProducto=U.IdProducto
            inner join INDAR_INACTIONWMS.dbo.UnitarioLocalidad UL ON u.IdUnitario=UL.IdUnitario
            INNER JOIN INDAR_INACTIONWMS.dbo.Localidad L on ul.IdLocalidad=L.IdLocalidad
            INNER JOIN INDAR_INACTIONWMS.DBO.Area A on l.IdArea=a.IdArea
            where  a.IdTipoArea=2 and e.Clave= @ArticuloId";


            var resultados = await connection.QueryAsync(query, new { ArticuloId = articuloId });
           

            if (!resultados.Any()) return $"El artículo {articuloId} no se encuentra en ninguna ubicación.";

            var lineas = resultados.Select(r => $"Ubicación: {r.UbicacionFisica} Lote: {r.idUnitario}  (Cantidad: {r.Cantidad})");
            return string.Join("\n", lineas);
        }

        [KernelFunction("BuscarStock")]
        [Description("Obtiene la cantidad total de inventario (stock) disponible de un artículo.")]
        public async Task<string> BuscarStockAsync(
            [Description("El código del artículo")] string articuloId)
        {
            using var connection = new SqlConnection(_connectionString);

            const string query = "SELECT SUM(cantidad) FROM INDAR_INACTIONWMS.DBO.vExistenciasAlmacen where Articulo=@ArticuloId";
            var stockTotal = await connection.ExecuteScalarAsync<int?>(query, new { ArticuloId = articuloId }) ;

            return stockTotal.HasValue
                ? $"El stock total de {articuloId} es de {stockTotal.Value} unidades."
                : $"No se encontró stock para el artículo {articuloId}.";
        }
    }
}
*/
namespace AurumSearchConsole.Plugins
{
    public class WmsInventoryPlugin(string sqlConnectionString)
    {
        private readonly string _connectionString = sqlConnectionString;

        // ----------------------------------------------------------
        // FUNCIÓN 1: Vencimientos
        // Devuelve JSON con articuloId, cantidad y fechaCaducidad.
        // El LLM puede leer articuloId de esta salida y pasarlo a
        // BuscarUbicacion o BuscarStock sin ambigüedad.
        // ----------------------------------------------------------
        [KernelFunction("BuscarVencimiento")]
        [Description(
            "Busca artículos próximos a caducar dentro de los próximos N días. " +
    "Devuelve JSON con: articuloId, cantidad, fechaCaducidad e IdUnitario. " +
    "OBLIGATORIO: Por cada 'IdUnitario' que devuelva esta lista, DEBES llamar INMEDIATAMENTE a la herramienta 'BuscarUbicacionPorIdUnitario' para saber dónde están físicamente, antes de darle la respuesta final al usuario.")]
        public async Task<string> BuscarVencimientoAsync(
            [Description("Número de días hacia el futuro (ej. 15 para 'en las próximas dos semanas', 30 para 'en el próximo mes')")]
            int dias)
        {
            using var connection = new SqlConnection(_connectionString);

            const string query = @"
                SELECT 
                    E.Clave        AS articuloId,
                    SUM(U.Cantidad) AS cantidad,
                    U.FechaCaducidad AS fechaCaducidad,
                    U.IdUnitario
                FROM INDAR_INACTIONWMS.dbo.Unitario U
                INNER JOIN INDAR_INACTIONWMS.dbo.Producto P   ON U.IdProducto = P.IdProducto
                INNER JOIN INDAR_INACTIONWMS.dbo.Estilo E     ON P.IdEstilo   = E.IdEstilo
                WHERE U.IdEstatusUnitario = 3
                  AND U.FechaCaducidad <= DATEADD(day, @Dias, GETDATE())
                  AND U.FechaCaducidad >= GETDATE()
                GROUP BY E.Clave, U.FechaCaducidad,IdUnitario
                ORDER BY U.FechaCaducidad";

            var resultados = await connection.QueryAsync(query, new { Dias = dias });

            if (!resultados.Any())
                return JsonSerializer.Serialize(new { encontrados = 0, articulos = Array.Empty<object>() });

            var articulos = resultados.Select(r => new
            {
                articuloId = (string)r.articuloId,
                cantidad = (int)r.cantidad,
                fechaCaducidad = ((DateTime)r.fechaCaducidad).ToString("yyyy-MM-dd"),
                IdUnitario=(int)r.IdUnitario,
            }).ToList();

            // Devolver JSON limpio para que el LLM pueda extraer articuloId
            // y pasarlo directamente a BuscarUbicacion o BuscarStock
            return JsonSerializer.Serialize(new
            {
                encontrados = articulos.Count,
                articulos
            });
        }

        // ----------------------------------------------------------
        // FUNCIÓN 2: Ubicación física de un artículo
        // Recibe articuloId (igual que el campo que devuelve BuscarVencimiento),
        // así el LLM puede encadenar sin fricción.
        // ----------------------------------------------------------
        [KernelFunction("BuscarUbicacion")]
        [Description(
            "Obtiene las ubicaciones físicas (pasillo/rack/posición) de un artículo en el almacén. " +
            "Devuelve JSON con: articuloId, ubicacionFisica, IdUnitario y cantidad IdUnitario. " +
            "Usa articuloId exactamente como aparece en el campo 'articuloId' de BuscarVencimiento o BuscarStock. " +
            "Úsala cuando el usuario pregunte dónde está un artículo, o como segundo paso tras BuscarVencimiento " +
            "para saber la ubicación de artículos próximos a caducar.")]
        public async Task<string> BuscarUbicacionAsync(
            [Description("Clave exacta del artículo (campo articuloId devuelto por BuscarVencimiento o BuscarStock, ej. 'ART-001')")]
            string articuloId)
        {
            using var connection = new SqlConnection(_connectionString);

            const string query = @"
                SELECT 
                    E.Clave         AS articuloId,
                    L.Codigo        AS ubicacionFisica,
                    U.idUnitario    AS IdUnitario,
                    U.Cantidad      AS cantidad
                FROM INDAR_INACTIONWMS.dbo.Estilo E
                INNER JOIN INDAR_INACTIONWMS.dbo.Producto P       ON E.IdEstilo  = P.IdEstilo
                INNER JOIN INDAR_INACTIONWMS.dbo.Unitario U       ON P.IdProducto = U.IdProducto
                INNER JOIN INDAR_INACTIONWMS.dbo.UnitarioLocalidad UL ON U.IdUnitario = UL.IdUnitario
                INNER JOIN INDAR_INACTIONWMS.dbo.Localidad L      ON UL.IdLocalidad = L.IdLocalidad
                INNER JOIN INDAR_INACTIONWMS.dbo.Area A           ON L.IdArea = A.IdArea
                WHERE A.IdTipoArea = 2
                  AND E.Clave = @ArticuloId";

            var resultados = await connection.QueryAsync(query, new { ArticuloId = articuloId });

            if (!resultados.Any())
                return JsonSerializer.Serialize(new
                {
                    articuloId,
                    encontrado = false,
                    mensaje = $"El artículo {articuloId} no tiene ubicación registrada."
                });

            var ubicaciones = resultados.Select(r => new
            {
                ubicacionFisica = (string)r.ubicacionFisica,
                IdUnitario = (int)r.IdUnitario,
                cantidad = (int)r.cantidad
            }).ToList();

            return JsonSerializer.Serialize(new
            {
                articuloId,
                encontrado = true,
                ubicaciones
            });
        }



        [KernelFunction("BuscarUbicacionPorIdUnitario")]
        [Description(
            "Obtiene las ubicaciones físicas (pasillo/rack/posición) de un artículo en el almacén. " +
            "Devuelve JSON con:  ubicacionFisica y IdUnitario  " +
            "Usa IdUnitario exactamente como aparece en el campo 'IdUnitario' de BuscarVencimiento o BuscarStock. " +
            "Úsala cuando el usuario pregunte dónde está un artículo, o como segundo paso tras BuscarVencimiento " +
            "para saber la ubicación de artículos próximos a caducar. Regla al usuario nunca le muestres el IdUnitario y la ubicacionFisica no modificar ni interpretarla mostrarlo tal como es. Solamente usa esta busqueda cuando hayas pasado por BuscarVencimiento")]
        public async Task<string> BuscarUbicacionIdUnitarioAsync(
            [Description("Clave exacta del IdUnitario (campo IdUnitario devuelto por BuscarVencimiento o BuscarStock, ej. 'ART-001')")]
            int IdUnitario)
        {
            using var connection = new SqlConnection(_connectionString);

            const string query = @"
                SELECT 
                    E.Clave         AS articuloId,
                    L.Codigo        AS ubicacionFisica,
                    U.idUnitario    AS IdUnitario,
                    U.Cantidad      AS cantidad
                FROM INDAR_INACTIONWMS.dbo.Estilo E
                INNER JOIN INDAR_INACTIONWMS.dbo.Producto P       ON E.IdEstilo  = P.IdEstilo
                INNER JOIN INDAR_INACTIONWMS.dbo.Unitario U       ON P.IdProducto = U.IdProducto
                INNER JOIN INDAR_INACTIONWMS.dbo.UnitarioLocalidad UL ON U.IdUnitario = UL.IdUnitario
                INNER JOIN INDAR_INACTIONWMS.dbo.Localidad L      ON UL.IdLocalidad = L.IdLocalidad
                INNER JOIN INDAR_INACTIONWMS.dbo.Area A           ON L.IdArea = A.IdArea
                WHERE A.IdTipoArea = 2
                  AND U.IdUnitario = @IdUnitario";

            var resultados = await connection.QueryAsync(query, new { IdUnitario = IdUnitario });

            if (!resultados.Any())
                return JsonSerializer.Serialize(new
                {
                    IdUnitario,
                    encontrado = false,
                    mensaje = $"El IdUnitario {IdUnitario} no tiene ubicación registrada."
                });

            var ubicaciones = resultados.Select(r => new
            {
                ubicacionFisica = (string)r.ubicacionFisica,
                IdUnitario = (int)r.IdUnitario
               // cantidad = (int)r.cantidad
            }).ToList();

            return JsonSerializer.Serialize(new
            {
                IdUnitario,
                encontrado = true,
                ubicaciones
            });
        }

        // ----------------------------------------------------------
        // FUNCIÓN 3: Stock total de un artículo
        // ----------------------------------------------------------
        [KernelFunction("BuscarStock")]
        [Description(
            "Obtiene la cantidad total disponible (stock) de un artículo en el almacén. " +
            "Devuelve JSON con articuloId y stockTotal. " +
            "Úsala cuando el usuario pregunte cuánto hay de un artículo, o para validar disponibilidad. " +
            "Para saber DÓNDE está ese stock, combínala con BuscarUbicacion.")]
        public async Task<string> BuscarStockAsync(
            [Description("Clave exacta del artículo (ej. 'ART-001')")]
            string articuloId)
        {
            using var connection = new SqlConnection(_connectionString);

            const string query = @"
                SELECT COALESCE(SUM(cantidad), 0)
                FROM INDAR_INACTIONWMS.DBO.vExistenciasAlmacen
                WHERE Articulo = @ArticuloId";

            var stockTotal = await connection.ExecuteScalarAsync<int>(query, new { ArticuloId = articuloId });

            return JsonSerializer.Serialize(new
            {
                articuloId,
                stockTotal,
                encontrado = stockTotal > 0
            });
        }

        // ----------------------------------------------------------
        // FUNCIÓN 4 (NUEVA): Buscar artículos por nombre parcial
        //
        // Este es el campo "conector" que te faltaba.
        // Si el usuario escribe "donde está el jugo de naranja", el LLM
        // no tiene articuloId aún. Esta función resuelve el nombre
        // a una clave, y LUEGO el kernel puede llamar BuscarUbicacion.
        // ----------------------------------------------------------
        [KernelFunction("BuscarArticuloPorNombre")]
        [Description(
            "Busca artículos cuyo nombre o descripción contenga el texto dado. " +
            "Devuelve JSON con articuloId y descripcion de cada coincidencia. " +
            "ÚSALA PRIMERO cuando el usuario mencione un nombre de producto en lenguaje natural " +
            "(ej. 'jugo de naranja', 'leche entera') y no tengas aún el código exacto del artículo. " +
            "Con el articuloId resultante puedes llamar a BuscarUbicacion, BuscarStock o BuscarVencimiento.")]
        public async Task<string> BuscarArticuloPorNombreAsync(
            [Description("Texto a buscar en el nombre o descripción del artículo (ej. 'naranja', 'leche')")]
            string nombreParcial)
        {
            using var connection = new SqlConnection(_connectionString);

            const string query = @"
                SELECT TOP 10
                    E.Clave       AS articuloId,
                    E.Descripcion AS descripcion
                FROM INDAR_INACTIONWMS.dbo.Estilo E
                WHERE E.Descripcion LIKE '%' + @Nombre + '%'
                   OR E.Clave      LIKE '%' + @Nombre + '%'
                ORDER BY E.Clave";

            var resultados = await connection.QueryAsync(query, new { Nombre = nombreParcial });

            if (!resultados.Any())
                return JsonSerializer.Serialize(new
                {
                    encontrados = 0,
                    mensaje = $"No se encontraron artículos con el nombre '{nombreParcial}'.",
                    articulos = Array.Empty<object>()
                });

            var articulos = resultados.Select(r => new
            {
                articuloId = (string)r.articuloId,
                descripcion = (string)r.descripcion
            }).ToList();

            return JsonSerializer.Serialize(new { encontrados = articulos.Count, articulos });
        }
    }
}