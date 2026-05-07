/*
// Program.cs
using AurumSearchConsole.Infrastructure;
using AurumSearchConsole.Models.Config;
using AurumSearchConsole.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

var builder = Host.CreateApplicationBuilder(args);

// Configuración
builder.Services.Configure<OllamaSettings>(builder.Configuration.GetSection("Ollama"));

// Registro de Servicios de Infraestructura y Negocio
builder.Services.AddHttpClient<IOllamaClient, OllamaClient>();
builder.Services.AddTransient<IArticleRepository, ArticleRepository>();
builder.Services.AddTransient<SemanticSearchService>();

// Desactivar logs de sistema en consola para mantenerla limpia
builder.Logging.ClearProviders();
builder.Logging.AddConsole();

var host = builder.Build();

var searchService = host.Services.GetRequiredService<SemanticSearchService>();

Console.WriteLine("Iniciando Buscador Semántico WMS. Escribe 'salir' para terminar.\n");

while (true)
{
    Console.Write("Ingresa tu búsqueda: ");
    var query = Console.ReadLine();

    if (string.IsNullOrWhiteSpace(query)) continue;
    if (query.Equals("salir", StringComparison.OrdinalIgnoreCase)) break;

    await searchService.ExecuteSearchFlowAsync(query);
}
----ESTE CODIGO DE ARRIBA ES PARA BUSCADOR POR VECTORES
*/

// Program.cs
using AurumSearchConsole.Services;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

var builder = Host.CreateApplicationBuilder(args);

// Leer configuraciones
var ollamaUrl = builder.Configuration["Ollama:BaseUrl"] ?? "http://localhost:11434/v1/";
var modelId = builder.Configuration["Ollama:GenerateModel"] ?? "qwen2.5:7b";
var sqlConnection = builder.Configuration.GetConnectionString("WmsSqlServer")!;

// Registrar el Agente de Semantic Kernel
builder.Services.AddSingleton(new WmsAgentService(ollamaUrl, modelId, sqlConnection));

var host = builder.Build();

var agentService = host.Services.GetRequiredService<WmsAgentService>();

// Ejecutar el chat interactivo
await agentService.ChatAsync();