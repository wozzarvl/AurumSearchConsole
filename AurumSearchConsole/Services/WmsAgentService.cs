/*using AurumSearchConsole.Plugins;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AurumSearchConsole.Services
{
    public class WmsAgentService
    {
        private readonly Kernel _kernel;
        private readonly IChatCompletionService _chatCompletionService;

        public WmsAgentService(string baseUrl, string modelId, string sqlConnectionString)
        {
            // 1. Crear el builder del Kernel
            var builder = Kernel.CreateBuilder();
            var httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromMinutes(10) // Le damos hasta 10 minutos al modelo local para pensar
            };

            // 2. Usar el conector de OpenAI apuntando a Ollama (Ollama soporta la API de OpenAI en el puerto 11434/v1)
            // Pasamos una API Key ficticia porque Ollama no la requiere, pero el SDK de OpenAI sí exige un valor.
            builder.AddOpenAIChatCompletion(
                modelId: modelId,
                apiKey: "apikey-falsa-para-ollama",
                endpoint: new Uri(baseUrl),
                httpClient: httpClient
            );

            // 3. Registrar nuestros plugins de MSSQL en el Kernel
            builder.Plugins.AddFromObject(new WmsInventoryPlugin(sqlConnectionString), pluginName: "WmsInventory");

            _kernel = builder.Build();
            _chatCompletionService = _kernel.GetRequiredService<IChatCompletionService>();
        }

        public async Task ChatAsync()
        {
            var chatHistory = new ChatHistory("Eres un asistente inteligente de un sistema WMS. Tu tarea es ayudar a los operadores del almacén usando las herramientas que tienes a tu disposición. Responde de forma clara y concisa.");

            // HABILITAR LA MAGIA: Permitir al modelo llamar a los plugins automáticamente
            var executionSettings = new OpenAIPromptExecutionSettings
            {
                ToolCallBehavior = ToolCallBehavior.AutoInvokeKernelFunctions,
                Temperature = 0.1, // Baja temperatura para que sea analítico y no invente datos
                MaxTokens = 4096
            };

            Console.WriteLine("\n[Agente WMS Inicializado con Semantic Kernel]");
            Console.WriteLine("Puedes preguntar por vencimientos, ubicaciones o stock. Escribe 'salir' para terminar.");

            while (true)
            {
                Console.Write("\nUsuario: ");
                var userInput = Console.ReadLine();

                if (string.IsNullOrWhiteSpace(userInput)) continue;
                if (userInput.Equals("salir", StringComparison.OrdinalIgnoreCase)) break;

                chatHistory.AddUserMessage(userInput);

                try
                {
                    // El LLM analiza la pregunta, decide qué plugin(s) usar, los ejecuta en MSSQL,
                    // lee los resultados de SQL y genera una respuesta natural.
                    var result = await _chatCompletionService.GetChatMessageContentAsync(
                        chatHistory,
                        executionSettings,
                        _kernel);

                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"\nAgente WMS: {result.Content}");
                    Console.ResetColor();

                    chatHistory.AddAssistantMessage(result.Content!);
                }
                catch (Exception ex)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"Error de ejecución: {ex.Message}");
                    Console.ResetColor();
                }
            }
        }
    }
}
*/

// ============================================================
// WmsAgentService.cs — Versión corregida
//
// CAMBIOS CLAVE:
// 1. System prompt mejorado: le explica al LLM que DEBE encadenar
//    funciones cuando una pregunta requiere múltiples pasos.
// 2. Se agrega manejo del historial de chat para contexto.
// 3. Se loguea qué funciones invocó el kernel (útil para debug).
// ============================================================

using AurumSearchConsole.Plugins;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.SemanticKernel;
using Microsoft.SemanticKernel.ChatCompletion;
using Microsoft.SemanticKernel.Connectors.OpenAI;

namespace AurumSearchConsole.Services
{
    public class WmsAgentService
    {
        private readonly Kernel _kernel;
        private readonly IChatCompletionService _chatCompletionService;

        public WmsAgentService(string baseUrl, string modelId, string sqlConnectionString)
        {
            var builder = Kernel.CreateBuilder();
            var httpClient = new HttpClient
            {
                Timeout = TimeSpan.FromMinutes(10)
            };

            builder.AddOpenAIChatCompletion(
                modelId: modelId,
                apiKey: "apikey-falsa-para-ollama",
                endpoint: new Uri(baseUrl),
                httpClient: httpClient
            );

            builder.Plugins.AddFromObject(
                new WmsInventoryPlugin(sqlConnectionString),
                pluginName: "WmsInventory"
            );

            // Agregar filtro para ver qué funciones invoca el kernel (SOLO EN DEBUG)
            // Quita esto en producción si no lo necesitas
            builder.Services.AddSingleton<IFunctionInvocationFilter, FunctionCallLogger>();

            _kernel = builder.Build();
            _chatCompletionService = _kernel.GetRequiredService<IChatCompletionService>();
        }

        public async Task ChatAsync()
        {
            // -------------------------------------------------------
            // SYSTEM PROMPT MEJORADO
            // Le decimos explícitamente al LLM que puede y DEBE llamar
            // múltiples funciones en secuencia cuando la pregunta lo requiera.
            // -------------------------------------------------------
            var systemPrompt = """
                Eres un asistente inteligente de un sistema WMS (Warehouse Management System).
                Tu misión es ayudar a los operadores del almacén respondiendo con datos reales
                de la base de datos usando las herramientas disponibles.

                REGLAS IMPORTANTES:
                1. Cuando el usuario mencione un producto por nombre (ej. "jugo de naranja"),
                   SIEMPRE llama primero a BuscarArticuloPorNombre para obtener el articuloId exacto.
                   Nunca inventes o asumas códigos de artículos.

                2. Si una pregunta requiere información de múltiples fuentes, encadena las funciones
                   en el orden lógico. Por ejemplo:
                   - "¿Dónde están los artículos que caducan en 30 días?"
                     → Llama BuscarVencimiento(30) → para cada articuloId, llama BuscarUbicacionPorIdUnitario.
                   - "¿Cuánto stock hay de leche entera y dónde está?"
                     → Llama BuscarArticuloPorNombre("leche entera") → BuscarStock → BuscarUbicacion.

                3. Las funciones devuelven JSON. Usa el campo "articuloId" de una respuesta
                   como parámetro para la siguiente llamada. Nunca reformatees el articuloId.

                4. Responde en español, de forma clara y organizada.
                   Si obtuviste datos de múltiples artículos, presenta cada uno por separado.

                5. Si no encuentras datos, dilo claramente. Nunca inventes información.

                6. El campo IdUnitario es la liga entre articulos y su ubicacion, pero IdUnitario no es una ubicacion
                """;

            var chatHistory = new ChatHistory(systemPrompt);

            var executionSettings = new OpenAIPromptExecutionSettings
            {
                // AutoInvokeKernelFunctions: el kernel llama funciones automáticamente
                // y puede hacer MÚLTIPLES llamadas en cadena hasta tener la respuesta final.
                ToolCallBehavior = ToolCallBehavior.AutoInvokeKernelFunctions,
                Temperature = 0.1,   // Bajo = más determinista, menos "creativo"
                MaxTokens = 4096
            };

            Console.WriteLine("\n[Agente WMS Inicializado — Semantic Kernel]");
            Console.WriteLine("Puedes preguntar por vencimientos, ubicaciones, stock o buscar productos por nombre.");
            Console.WriteLine("Escribe 'salir' para terminar.\n");

            while (true)
            {
                Console.ForegroundColor = ConsoleColor.Cyan;
                Console.Write("Usuario: ");
                Console.ResetColor();

                var userInput = Console.ReadLine();

                if (string.IsNullOrWhiteSpace(userInput)) continue;
                if (userInput.Equals("salir", StringComparison.OrdinalIgnoreCase)) break;

                chatHistory.AddUserMessage(userInput);

                try
                {
                    Console.ForegroundColor = ConsoleColor.DarkGray;
                    Console.WriteLine("[Procesando — el agente puede llamar varias funciones...]");
                    Console.ResetColor();

                    var result = await _chatCompletionService.GetChatMessageContentAsync(
                        chatHistory,
                        executionSettings,
                        _kernel);

                    Console.ForegroundColor = ConsoleColor.Green;
                    Console.WriteLine($"\nAgente WMS: {result.Content}");
                    Console.ResetColor();

                    chatHistory.AddAssistantMessage(result.Content!);
                }
                catch (Exception ex)
                {
                    Console.ForegroundColor = ConsoleColor.Red;
                    Console.WriteLine($"Error: {ex.Message}");
                    Console.ResetColor();
                }
            }
        }
    }

    // -------------------------------------------------------
    // Logger de llamadas a funciones (solo para desarrollo)
    // Imprime en consola qué función invocó el kernel y con qué args.
    // -------------------------------------------------------
    public class FunctionCallLogger : IFunctionInvocationFilter
    {
        public async Task OnFunctionInvocationAsync(FunctionInvocationContext context, Func<FunctionInvocationContext, Task> next)
        {
            Console.ForegroundColor = ConsoleColor.DarkYellow;
            Console.WriteLine($"  → Kernel llama: {context.Function.PluginName}.{context.Function.Name}");

            // Imprimir argumentos para debug
            foreach (var arg in context.Arguments)
                Console.WriteLine($"     Arg: {arg.Key} = {arg.Value}");

            Console.ResetColor();

            await next(context); // Ejecutar la función real

            Console.ForegroundColor = ConsoleColor.DarkGray;
            Console.WriteLine($"  ← Respuesta de {context.Function.Name}: {context.Result?.ToString()?[..Math.Min(120, context.Result?.ToString()?.Length ?? 0)]}...");
            Console.ResetColor();
        }
    }
}