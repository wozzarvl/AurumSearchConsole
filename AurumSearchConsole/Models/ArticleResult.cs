using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AurumSearchConsole.Models
{
    public class ArticleResult
    {
        public string Articulo { get; set; } = string.Empty;
        public string Descripcion { get; set; } = string.Empty;
        public string PalabrasClaveAi { get; set; } = string.Empty;
        public double Distancia { get; set; }
    }
}
