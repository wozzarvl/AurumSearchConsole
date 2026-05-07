using AurumSearchConsole.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AurumSearchConsole.Infrastructure
{
    public interface IArticleRepository
    {
        Task<IEnumerable<ArticleResult>> SearchSimilarArticlesAsync(float[] embeddingVector);
    }
}
