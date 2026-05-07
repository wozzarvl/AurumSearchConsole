using AurumSearchConsole.Models;
using Microsoft.Extensions.Configuration;
using Npgsql;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using Pgvector;
using Microsoft.Extensions.Configuration;

namespace AurumSearchConsole.Infrastructure
{
    public class ArticleRepository(IConfiguration configuration) : IArticleRepository
    {
        private readonly string _connectionString = configuration.GetConnectionString("WmsDatabase")!;

        public async Task<IEnumerable<ArticleResult>> SearchSimilarArticlesAsync(float[] embeddingVector)
        {
            var results = new List<ArticleResult>();

            // Es vital registrar Pgvector en la conexión para el mapeo correcto
            var dataSourceBuilder = new NpgsqlDataSourceBuilder(_connectionString);
            dataSourceBuilder.UseVector();
            await using var dataSource = dataSourceBuilder.Build();
            await using var connection = await dataSource.OpenConnectionAsync();

            const string sql = @"
            WITH query AS (
                SELECT @embedding::vector AS embedding
            )
            SELECT a.articulo, a.descripcion, a.palabras_clave_ai, (a.embedding <=> q.embedding) AS distancia
            FROM articulos a, query q
            ORDER BY a.embedding <=> q.embedding ASC
            LIMIT 10;";

            await using var command = new NpgsqlCommand(sql, connection);
            // Usamos el tipo Vector de la librería Pgvector para Npgsql
            command.Parameters.AddWithValue("@embedding", new Vector(embeddingVector));

            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                results.Add(new ArticleResult
                {
                    Articulo = reader.GetString(0),
                    Descripcion = reader.GetString(1),
                    PalabrasClaveAi = reader.IsDBNull(2) ? string.Empty : reader.GetString(2),
                    Distancia = reader.GetDouble(3)
                });
            }

            return results;
        }
    }
}
