using System.Globalization;
using System.Text;
using ConectaRH.Data.Entities;

namespace ConectaRH.Business.Services;

/// <summary>
/// Afinidad perfil–oferta (elemento diferenciador de ConectaRH): compara las palabras clave de los
/// requisitos de la oferta con el perfil del candidato (resumen, formación y experiencia) y devuelve
/// el porcentaje de coincidencia y qué requisitos cubre o le faltan. Es una guía, no una decisión.
/// </summary>
public static class Afinidad
{
    public record Resultado(int Porcentaje, List<string> Coincidencias, List<string> Faltantes)
    {
        public bool Calculable => Coincidencias.Count + Faltantes.Count > 0;
    }

    private static readonly HashSet<string> Vacias = new()
    {
        "para","con","los","las","del","una","uno","unos","unas","por","que","como","sus","mas","muy","sin","sobre",
        "entre","desde","hasta","este","esta","esto","ese","esa","tener","tiene","contar","experiencia","minimo",
        "minima","anos","ano","conocimientos","conocimiento","manejo","nivel","capacidad","persona","deseable",
        "excluyente","buen","buena","buenos","buenas","trabajo","area","afines","afin","and","the","with","from"
    };

    public static Resultado Calcular(Candidato c, OfertaEmpleo o)
    {
        var claves = Palabras($"{o.Titulo} {o.Requisitos}");
        var perfil = new StringBuilder();
        perfil.Append(c.ResumenProfesional).Append(' ');
        foreach (var f in c.Formaciones) perfil.Append(f.NivelAcademico).Append(' ').Append(f.Institucion).Append(' ');
        foreach (var x in c.Experiencias) perfil.Append(x.Puesto).Append(' ').Append(x.EmpresaAnterior).Append(' ').Append(x.Descripcion).Append(' ');
        var tengo = Palabras(perfil.ToString());

        var coinciden = claves.Where(k => tengo.Contains(k)).ToList();
        var faltan = claves.Where(k => !tengo.Contains(k)).ToList();
        var pct = claves.Count == 0 ? 0 : (int)Math.Round(coinciden.Count * 100.0 / claves.Count);
        return new Resultado(pct, coinciden, faltan);
    }

    // Minúsculas, sin tildes, sin palabras vacías y con plural simplificado
    private static HashSet<string> Palabras(string? texto)
    {
        var set = new HashSet<string>();
        if (string.IsNullOrWhiteSpace(texto)) return set;
        var sb = new StringBuilder();
        foreach (var ch in texto.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(char.IsLetterOrDigit(ch) || ch == '#' || ch == '+' ? char.ToLowerInvariant(ch) : ' ');
        }
        foreach (var w in sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var p = w.Length > 4 && w.EndsWith('s') ? w[..^1] : w;
            if ((p.Length >= 3 || p.Contains('#')) && !Vacias.Contains(p)) set.Add(p);
        }
        return set;
    }
}
