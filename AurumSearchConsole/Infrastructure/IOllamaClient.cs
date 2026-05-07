using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AurumSearchConsole.Infrastructure
{
    public interface IOllamaClient
    {
        Task<string> GenerateKeywordsAsync(string userQuery);
        Task<float[]> GenerateEmbeddingsAsync(string keywords);
    }
}
