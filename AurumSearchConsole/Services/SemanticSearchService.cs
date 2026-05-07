using AurumSearchConsole.Infrastructure;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AurumSearchConsole.Services
{
    public class SemanticSearchService(
     IOllamaClient ollamaClient,
     IArticleRepository articleRepository,
     ILogger<SemanticSearchService> logger)
    {
        public async Task ExecuteSearchFlowAsync(string userQuery)
        {
            try
            {
                logger.LogInformation("1. Generando palabras clave con el modelo local...");
                var keywords = await ollamaClient.GenerateKeywordsAsync(userQuery);
                logger.LogInformation("Palabras clave extraídas: {Keywords}", keywords);

                logger.LogInformation("2. Generando embeddings de las palabras clave...");
                var embedding = await ollamaClient.GenerateEmbeddingsAsync(keywords);
                logger.LogInformation("Vector generado con dimensión: {Dimension}", embedding.Length);

                logger.LogInformation("3. Consultando PostgreSQL mediante pgvector...");
                var results = await articleRepository.SearchSimilarArticlesAsync(embedding);

                Console.WriteLine("\n=== RESULTADOS DE BÚSQUEDA ===");
                foreach (var item in results)
                {
                    Console.ForegroundColor = ConsoleColor.Cyan;
                    Console.WriteLine($"- [{item.Articulo}] {item.Descripcion}");
                    Console.ResetColor();
                    Console.WriteLine($"  Distancia: {item.Distancia:F4} | Keywords AI: {item.PalabrasClaveAi}");
                }
                Console.WriteLine("==============================\n");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Ocurrió un error en el flujo de búsqueda semántica.");
            }
        }
    }
}
