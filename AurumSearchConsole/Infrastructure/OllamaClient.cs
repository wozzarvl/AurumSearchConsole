using AurumSearchConsole.Models.Config;
using AurumSearchConsole.Models.Dto;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http.Json;
using System.Text;
using System.Threading.Tasks;

namespace AurumSearchConsole.Infrastructure
{
    public class OllamaClient(HttpClient httpClient, IOptions<OllamaSettings> options) : IOllamaClient
    {
        private readonly OllamaSettings _settings = options.Value;

        public async Task<string> GenerateKeywordsAsync(string userQuery)
        {
            var prompt = $@"Eres un asistente de búsqueda para una ferretería en México.
El usuario escribió una búsqueda en lenguaje natural. Tu tarea es convertirla en términos técnicos que coincidan con etiquetas de productos ferreteros.
Reglas estrictas:1. Responde ÚNICAMENTE con las palabras clave separadas por comas. Cero explicaciones.
2. Entre 4 y 10 palabras clave máximo.
3. Incluye: sinónimos del producto, materiales relacionados, acción que resuelve.
4. Usa términos comunes en México (ferretería, automotriz, industria).
5. No uses palabras genéricas como \""producto\"" o \""artículo\"".
Ejemplos:Entrada: \""pintar madera\""Salida: pintura, esmalte, barniz, laca, sellador, madera, acabado, proteger superficies
Entrada: \""algo para pegar cosas\""Salida: pegamento, adhesivo, silicón, soldadura en frío, epóxico, unir, fijar piezas
Entrada: \""tapar un hoyo en la pared\""Salida: masilla, yeso, mortero, resane, tapar grietas, reparar pared, concreto
Búsqueda del usuario:  {userQuery}";

            var request = new OllamaGenerateRequest
            {
                Model = _settings.GenerateModel,
                Prompt = prompt,
                Stream = false
            };

            var response = await httpClient.PostAsJsonAsync($"{_settings.BaseUrl}/api/generate", request);
            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<OllamaGenerateResponse>();
            return result?.Response?.Trim() ?? string.Empty;
        }

        public async Task<float[]> GenerateEmbeddingsAsync(string keywords)
        {
            var request = new OllamaEmbeddingRequest
            {
                Model = _settings.EmbeddingModel,
                Prompt = keywords
            };

            var response = await httpClient.PostAsJsonAsync($"{_settings.BaseUrl}/api/embeddings", request);
            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<OllamaEmbeddingResponse>();
            return result?.Embedding ?? [];
        }
    }
}
