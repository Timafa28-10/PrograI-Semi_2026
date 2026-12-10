using System.Globalization;

namespace ConectaRH.Business.Models;

/// <summary>
/// Reglas cruzadas de fechas de Formación académica y Experiencia laboral.
/// Una sola fuente de verdad: la usan los modelos (IValidatableObject) y CandidatoService.
/// </summary>
public static class ValidacionFechas
{
    public const string FinAnteriorAInicio = "La fecha de fin no puede ser anterior a la de inicio.";

    /// <param name="nacimiento">Fecha de nacimiento del candidato; null si no está registrada (se omite esa regla).</param>
    /// <param name="permitirFinFuturo">true en formación (graduación prevista); false en experiencia (el empleo actual se deja sin fecha de fin).</param>
    public static List<(string Campo, string Mensaje)> Validar(
        DateTime? inicio, DateTime? fin, DateTime? nacimiento, bool permitirFinFuturo)
    {
        var errores = new List<(string, string)>();
        var hoy = DateTime.Today;
        var i = inicio?.Date;
        var f = fin?.Date;
        var n = nacimiento?.Date;

        // Inicio no puede ser posterior al fin (si no hay fin, el registro se considera actual/en curso).
        var finAntesDeInicio = i.HasValue && f.HasValue && f < i;
        if (finAntesDeInicio)
            errores.Add(("FechaFin", FinAnteriorAInicio));

        // Coherencia con la fecha de nacimiento.
        if (n.HasValue)
        {
            var txt = n.Value.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);
            if (i.HasValue && i < n)
                errores.Add(("FechaInicio", $"La fecha de inicio no puede ser anterior a tu fecha de nacimiento ({txt})."));
            if (!finAntesDeInicio && f.HasValue && f < n)
                errores.Add(("FechaFin", $"La fecha de fin no puede ser anterior a tu fecha de nacimiento ({txt})."));
        }

        // Fechas futuras donde no corresponden.
        if (i.HasValue && i > hoy)
            errores.Add(("FechaInicio", "La fecha de inicio no puede ser futura."));
        if (!permitirFinFuturo && f.HasValue && f > hoy)
            errores.Add(("FechaFin", "La fecha de fin no puede ser futura. Déjala vacía si es tu empleo actual."));

        return errores;
    }
}
