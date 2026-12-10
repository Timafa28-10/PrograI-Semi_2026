using ConectaRH.Business.Models;
using ConectaRH.Data;
using ConectaRH.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace ConectaRH.Business.Services;

/// <summary>
/// Los 10 reportes del administrador: 5 básicos (conteos agrupados) y 5 avanzados
/// (varias tablas relacionadas, rankings y porcentajes). Todos aceptan rango de fechas opcional.
/// </summary>
public class ReportesService
{
    private readonly ConectaRhContext _db;
    public ReportesService(ConectaRhContext db) => _db = db;

    public static readonly IReadOnlyList<ReporteInfo> Catalogo = new List<ReporteInfo>
    {
        new("usuarios-por-rol",        "Usuarios por rol",                 "Cantidad de usuarios por rol y cuántos están activos.", false),
        new("usuarios-por-mes",        "Registros por mes",                "Usuarios nuevos agrupados por mes de registro.", false),
        new("ofertas-por-estado",      "Ofertas por estado",               "Ofertas publicadas, pausadas y cerradas.", false),
        new("postulaciones-por-estado","Postulaciones por estado",         "Distribución de postulaciones con su porcentaje.", false),
        new("empresas-por-sector",     "Empresas por sector",              "Cantidad de empresas registradas en cada sector.", false),
        new("ofertas-mas-postuladas",  "Ofertas más postuladas",           "Top 10 de ofertas con más postulaciones y cuántas fueron aceptadas.", true),
        new("postulaciones-por-empresa","Desempeño por empresa",           "Postulaciones recibidas por empresa, aceptadas, rechazadas y tasa de aceptación.", true),
        new("candidatos-por-nivel",    "Candidatos por nivel académico",   "Candidatos distintos según el nivel académico que registraron.", true),
        new("candidatos-mas-activos",  "Candidatos más activos",           "Top 10 de candidatos con más postulaciones y su resultado.", true),
        new("ofertas-por-vencer",      "Ofertas por vencer (15 días)",     "Ofertas publicadas que cierran en los próximos 15 días.", true),
    };

    public async Task<ReporteTabla?> GenerarAsync(string? clave, DateTime? desde, DateTime? hasta)
    {
        var info = Catalogo.FirstOrDefault(r => r.Clave == clave);
        if (info == null) return null;

        var ini = desde?.Date;
        var fin = hasta?.Date.AddDays(1); // límite superior exclusivo
        var t = new ReporteTabla { Info = info };

        switch (info.Clave)
        {
            case "usuarios-por-rol":
            {
                var d = await _db.Usuarios
                    .Where(u => (ini == null || u.FechaRegistro >= ini) && (fin == null || u.FechaRegistro < fin))
                    .GroupBy(u => u.Rol.NombreRol)
                    .Select(g => new { Rol = g.Key, Total = g.Count(), Activos = g.Count(u => u.Estado == EstadosUsuario.Activo) })
                    .OrderByDescending(x => x.Total).ToListAsync();
                t.Columnas = new() { "Rol", "Usuarios", "Activos", "Inactivos" };
                t.Filas = d.Select(x => new[] { x.Rol, x.Total.ToString(), x.Activos.ToString(), (x.Total - x.Activos).ToString() }).ToList();
                break;
            }
            case "usuarios-por-mes":
            {
                var d = await _db.Usuarios
                    .Where(u => (ini == null || u.FechaRegistro >= ini) && (fin == null || u.FechaRegistro < fin))
                    .GroupBy(u => new { u.FechaRegistro.Year, u.FechaRegistro.Month })
                    .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Count() })
                    .OrderBy(x => x.Year).ThenBy(x => x.Month).ToListAsync();
                t.Columnas = new() { "Mes", "Usuarios registrados" };
                t.Filas = d.Select(x => new[] { $"{x.Year}-{x.Month:00}", x.Total.ToString() }).ToList();
                break;
            }
            case "ofertas-por-estado":
            {
                var d = await _db.Ofertas
                    .Where(o => (ini == null || o.FechaPublicacion >= ini) && (fin == null || o.FechaPublicacion < fin))
                    .GroupBy(o => o.Estado)
                    .Select(g => new { Estado = g.Key, Total = g.Count() })
                    .OrderByDescending(x => x.Total).ToListAsync();
                t.Columnas = new() { "Estado", "Ofertas" };
                t.Filas = d.Select(x => new[] { x.Estado, x.Total.ToString() }).ToList();
                break;
            }
            case "postulaciones-por-estado":
            {
                var d = await _db.Postulaciones
                    .Where(p => (ini == null || p.FechaPostulacion >= ini) && (fin == null || p.FechaPostulacion < fin))
                    .GroupBy(p => p.Estado)
                    .Select(g => new { Estado = g.Key, Total = g.Count() })
                    .OrderByDescending(x => x.Total).ToListAsync();
                var suma = d.Sum(x => x.Total);
                t.Columnas = new() { "Estado", "Postulaciones", "Porcentaje" };
                t.Filas = d.Select(x => new[] { x.Estado, x.Total.ToString(), Pct(x.Total, suma) }).ToList();
                break;
            }
            case "empresas-por-sector":
            {
                var d = await _db.Empresas
                    .GroupBy(e => e.Sector ?? "Sin sector")
                    .Select(g => new { Sector = g.Key, Total = g.Count() })
                    .OrderByDescending(x => x.Total).ToListAsync();
                t.Columnas = new() { "Sector", "Empresas" };
                t.Filas = d.Select(x => new[] { x.Sector, x.Total.ToString() }).ToList();
                break;
            }
            case "ofertas-mas-postuladas":
            {
                var d = await _db.Postulaciones
                    .Where(p => (ini == null || p.FechaPostulacion >= ini) && (fin == null || p.FechaPostulacion < fin))
                    .GroupBy(p => new { p.IdOferta, p.Oferta.Titulo, p.Oferta.Empresa.NombreEmpresa })
                    .Select(g => new
                    {
                        g.Key.Titulo, Empresa = g.Key.NombreEmpresa, Total = g.Count(),
                        Aceptadas = g.Count(p => p.Estado == EstadosPostulacion.Aceptada)
                    })
                    .OrderByDescending(x => x.Total).ThenBy(x => x.Titulo).Take(10).ToListAsync();
                t.Columnas = new() { "Oferta", "Empresa", "Postulaciones", "Aceptadas" };
                t.Filas = d.Select(x => new[] { x.Titulo, x.Empresa, x.Total.ToString(), x.Aceptadas.ToString() }).ToList();
                break;
            }
            case "postulaciones-por-empresa":
            {
                var d = await _db.Postulaciones
                    .Where(p => (ini == null || p.FechaPostulacion >= ini) && (fin == null || p.FechaPostulacion < fin))
                    .GroupBy(p => new { p.Oferta.IdEmpresa, p.Oferta.Empresa.NombreEmpresa })
                    .Select(g => new
                    {
                        Empresa = g.Key.NombreEmpresa,
                        Ofertas = g.Select(p => p.IdOferta).Distinct().Count(),
                        Total = g.Count(),
                        Aceptadas = g.Count(p => p.Estado == EstadosPostulacion.Aceptada),
                        Rechazadas = g.Count(p => p.Estado == EstadosPostulacion.Rechazada)
                    })
                    .OrderByDescending(x => x.Total).ToListAsync();
                t.Columnas = new() { "Empresa", "Ofertas con postulaciones", "Postulaciones", "Aceptadas", "Rechazadas", "Tasa de aceptación" };
                t.Filas = d.Select(x => new[] { x.Empresa, x.Ofertas.ToString(), x.Total.ToString(), x.Aceptadas.ToString(), x.Rechazadas.ToString(), Pct(x.Aceptadas, x.Total) }).ToList();
                break;
            }
            case "candidatos-por-nivel":
            {
                var d = await _db.Formaciones
                    .GroupBy(f => f.NivelAcademico)
                    .Select(g => new { Nivel = g.Key, Candidatos = g.Select(f => f.IdCandidato).Distinct().Count(), Registros = g.Count() })
                    .OrderByDescending(x => x.Candidatos).ToListAsync();
                t.Columnas = new() { "Nivel académico", "Candidatos", "Formaciones registradas" };
                t.Filas = d.Select(x => new[] { x.Nivel, x.Candidatos.ToString(), x.Registros.ToString() }).ToList();
                break;
            }
            case "candidatos-mas-activos":
            {
                var d = await _db.Postulaciones
                    .Where(p => (ini == null || p.FechaPostulacion >= ini) && (fin == null || p.FechaPostulacion < fin))
                    .GroupBy(p => new { p.IdCandidato, p.Candidato.NombreCompleto, p.Candidato.Usuario.Correo })
                    .Select(g => new
                    {
                        g.Key.NombreCompleto, g.Key.Correo, Total = g.Count(),
                        EnRevision = g.Count(p => p.Estado == EstadosPostulacion.EnRevision),
                        Aceptadas = g.Count(p => p.Estado == EstadosPostulacion.Aceptada),
                        Rechazadas = g.Count(p => p.Estado == EstadosPostulacion.Rechazada)
                    })
                    .OrderByDescending(x => x.Total).ThenBy(x => x.NombreCompleto).Take(10).ToListAsync();
                t.Columnas = new() { "Candidato", "Correo", "Postulaciones", "En revisión", "Aceptadas", "Rechazadas" };
                t.Filas = d.Select(x => new[] { x.NombreCompleto, x.Correo, x.Total.ToString(), x.EnRevision.ToString(), x.Aceptadas.ToString(), x.Rechazadas.ToString() }).ToList();
                break;
            }
            case "ofertas-por-vencer":
            {
                var hoy = DateTime.Today;
                var limite = hoy.AddDays(15);
                var d = await _db.Ofertas
                    .Where(o => o.Estado == EstadosOferta.Publicada && o.FechaCierre != null && o.FechaCierre >= hoy && o.FechaCierre <= limite)
                    .Select(o => new { o.Titulo, Empresa = o.Empresa.NombreEmpresa, Cierre = o.FechaCierre!.Value, Postulaciones = o.Postulaciones.Count() })
                    .OrderBy(x => x.Cierre).ToListAsync();
                t.Columnas = new() { "Oferta", "Empresa", "Fecha de cierre", "Días restantes", "Postulaciones" };
                t.Filas = d.Select(x => new[] { x.Titulo, x.Empresa, x.Cierre.ToString("dd/MM/yyyy"), (x.Cierre.Date - hoy).Days.ToString(), x.Postulaciones.ToString() }).ToList();
                break;
            }
        }
        return t;
    }

    private static string Pct(int parte, int total) =>
        total == 0 ? "0 %" : (parte * 100.0 / total).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " %";
}
