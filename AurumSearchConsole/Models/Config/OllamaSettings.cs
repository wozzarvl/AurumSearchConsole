using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AurumSearchConsole.Models.Config
{
    // Models/Config/OllamaSettings.cs
    public class OllamaSettings
    {
        public string BaseUrl { get; set; } = string.Empty;
        public string GenerateModel { get; set; } = string.Empty;
        public string EmbeddingModel { get; set; } = string.Empty;
    }
}
