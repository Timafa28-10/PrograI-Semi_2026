using ConectaRH.Business.Models;
using ConectaRH.Data;
using ConectaRH.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace ConectaRH.Business.Services;

/// <summary>Perfil del candidato: datos personales, formación académica y experiencia laboral.</summary>
public class CandidatoService
{
    private readonly ConectaRhContext _db;
    public CandidatoService(ConectaRhContext db) => _db = db;

    public Task<Candidato?> ObtenerPorUsuarioAsync(int idUsuario) =>
        _db.Candidatos
            .Include(c => c.Usuario)
            .Include(c => c.Formaciones)
            .Include(c => c.Experiencias)
            .AsSplitQuery()
            .FirstOrDefaultAsync(c => c.IdUsuario == idUsuario);

    public Task<Candidato?> ObtenerAsync(int idCandidato) =>
        _db.Candidatos
            .Include(c => c.Usuario)
            .Include(c => c.Formaciones)
            .Include(c => c.Experiencias)
            .AsSplitQuery()
            .FirstOrDefaultAsync(c => c.IdCandidato == idCandidato);

    public async Task<ResultadoOperacion> ActualizarDatosAsync(int idUsuario, DatosCandidatoModel m)
    {
        var c = await _db.Candidatos.Include(x => x.Usuario).FirstOrDefaultAsync(x => x.IdUsuario == idUsuario);
        if (c == null) return ResultadoOperacion.Falla("Perfil no encontrado.");
        c.NombreCompleto = m.NombreCompleto.Trim();
        c.Usuario.NombreUsuario = c.NombreCompleto;
        c.FechaNacimiento = m.FechaNacimiento;
        c.Telefono = Limpiar(m.Telefono);
        c.Direccion = Limpiar(m.Direccion);
        c.ResumenProfesional = Limpiar(m.ResumenProfesional);
        await _db.SaveChangesAsync();
        return ResultadoOperacion.Ok();
    }

    /// <summary>
    /// Validación cruzada de fechas contra el perfil (fecha de nacimiento) y la fecha actual.
    /// Devuelve el primer error o null si todo es coherente.
    /// </summary>
    private async Task<string?> ErrorFechasAsync(int idCandidato, DateTime? inicio, DateTime? fin, bool permitirFinFuturo)
    {
        var nacimiento = await _db.Candidatos.AsNoTracking()
            .Where(c => c.IdCandidato == idCandidato)
            .Select(c => c.FechaNacimiento)
            .FirstOrDefaultAsync();
        var errores = ValidacionFechas.Validar(inicio, fin, nacimiento, permitirFinFuturo);
        return errores.Count == 0 ? null : errores[0].Mensaje;
    }

    public async Task<ResultadoOperacion> AgregarFormacionAsync(int idCandidato, FormacionModel m)
    {
        var error = await ErrorFechasAsync(idCandidato, m.FechaInicio, m.FechaFin, permitirFinFuturo: true);
        if (error != null) return ResultadoOperacion.Falla(error);
        _db.Formaciones.Add(new FormacionAcademica
        {
            IdCandidato = idCandidato,
            NivelAcademico = m.NivelAcademico.Trim(),
            Institucion = m.Institucion.Trim(),
            FechaInicio = m.FechaInicio,
            FechaFin = m.FechaFin
        });
        await _db.SaveChangesAsync();
        return ResultadoOperacion.Ok();
    }

    public async Task<ResultadoOperacion> ActualizarFormacionAsync(int idCandidato, int idFormacion, FormacionModel m)
    {
        // Propiedad: solo se edita un registro que pertenezca al candidato.
        var f = await _db.Formaciones.FirstOrDefaultAsync(x => x.IdFormacion == idFormacion && x.IdCandidato == idCandidato);
        if (f == null) return ResultadoOperacion.Falla("Formación no encontrada.");
        var error = await ErrorFechasAsync(idCandidato, m.FechaInicio, m.FechaFin, permitirFinFuturo: true);
        if (error != null) return ResultadoOperacion.Falla(error);
        f.NivelAcademico = m.NivelAcademico.Trim();
        f.Institucion = m.Institucion.Trim();
        f.FechaInicio = m.FechaInicio;
        f.FechaFin = m.FechaFin;
        await _db.SaveChangesAsync();
        return ResultadoOperacion.Ok();
    }

    public async Task EliminarFormacionAsync(int idCandidato, int idFormacion)
    {
        var f = await _db.Formaciones.FirstOrDefaultAsync(x => x.IdFormacion == idFormacion && x.IdCandidato == idCandidato);
        if (f == null) return;
        _db.Formaciones.Remove(f);
        await _db.SaveChangesAsync();
    }

    public async Task<ResultadoOperacion> AgregarExperienciaAsync(int idCandidato, ExperienciaModel m)
    {
        var error = await ErrorFechasAsync(idCandidato, m.FechaInicio, m.FechaFin, permitirFinFuturo: false);
        if (error != null) return ResultadoOperacion.Falla(error);
        _db.Experiencias.Add(new ExperienciaLaboral
        {
            IdCandidato = idCandidato,
            Puesto = m.Puesto.Trim(),
            EmpresaAnterior = m.EmpresaAnterior.Trim(),
            FechaInicio = m.FechaInicio,
            FechaFin = m.FechaFin,
            Descripcion = Limpiar(m.Descripcion)
        });
        await _db.SaveChangesAsync();
        return ResultadoOperacion.Ok();
    }

    public async Task<ResultadoOperacion> ActualizarExperienciaAsync(int idCandidato, int idExperiencia, ExperienciaModel m)
    {
        // Propiedad: solo se edita un registro que pertenezca al candidato.
        var x = await _db.Experiencias.FirstOrDefaultAsync(e => e.IdExperiencia == idExperiencia && e.IdCandidato == idCandidato);
        if (x == null) return ResultadoOperacion.Falla("Experiencia no encontrada.");
        var error = await ErrorFechasAsync(idCandidato, m.FechaInicio, m.FechaFin, permitirFinFuturo: false);
        if (error != null) return ResultadoOperacion.Falla(error);
        x.Puesto = m.Puesto.Trim();
        x.EmpresaAnterior = m.EmpresaAnterior.Trim();
        x.FechaInicio = m.FechaInicio;
        x.FechaFin = m.FechaFin;
        x.Descripcion = Limpiar(m.Descripcion);
        await _db.SaveChangesAsync();
        return ResultadoOperacion.Ok();
    }

    public async Task EliminarExperienciaAsync(int idCandidato, int idExperiencia)
    {
        var x = await _db.Experiencias.FirstOrDefaultAsync(e => e.IdExperiencia == idExperiencia && e.IdCandidato == idCandidato);
        if (x == null) return;
        _db.Experiencias.Remove(x);
        await _db.SaveChangesAsync();
    }

    private static string? Limpiar(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
