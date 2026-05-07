using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Text.Json.Serialization;

namespace AurumSearchConsole.Models.Dto
{
    public class OllamaGenerateResponse
    {
        [JsonPropertyName("response")] public string Response { get; set; } = string.Empty;
    }

    public class OllamaEmbeddingResponse
    {
        [JsonPropertyName("embedding")] public float[] Embedding { get; set; } = [];
    }
}
