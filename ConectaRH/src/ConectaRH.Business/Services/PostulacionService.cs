using ConectaRH.Business.Models;
using ConectaRH.Data;
using ConectaRH.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace ConectaRH.Business.Services;

public class PostulacionService
{
    private readonly ConectaRhContext _db;
    public PostulacionService(ConectaRhContext db) => _db = db;

    public Task<bool> YaPostuladoAsync(int idCandidato, int idOferta) =>
        _db.Postulaciones.AnyAsync(p => p.IdCandidato == idCandidato && p.IdOferta == idOferta);

    /// <summary>Comprueba que el candidato pueda postularse: la oferta existe, está disponible y no hay postulación previa.</summary>
    public async Task<ResultadoOperacion> ValidarPostulacionAsync(int idCandidato, int idOferta)
    {
        var oferta = await _db.Ofertas.AsNoTracking().FirstOrDefaultAsync(o => o.IdOferta == idOferta);
        if (oferta == null) return ResultadoOperacion.Falla("La oferta no existe.");
        if (await YaPostuladoAsync(idCandidato, idOferta))
            return ResultadoOperacion.Falla("Ya te postulaste a esta oferta.");
        if (oferta.Estado != EstadosOferta.Publicada)
            return ResultadoOperacion.Falla($"Esta oferta está {oferta.Estado} y no recibe postulaciones.");
        if (!OfertaService.EstaDisponible(oferta))
            return ResultadoOperacion.Falla($"Esta oferta cerró el {oferta.FechaCierre!.Value:dd/MM/yyyy} y ya no recibe postulaciones.");
        return ResultadoOperacion.Ok();
    }

    /// <summary>Crea la postulación. El mensaje adicional del candidato se guarda en "observacion".</summary>
    public async Task<ResultadoOperacion> PostularAsync(int idCandidato, int idOferta, string? mensaje)
    {
        var valida = await ValidarPostulacionAsync(idCandidato, idOferta);
        if (!valida.Exito) return valida;

        var texto = string.IsNullOrWhiteSpace(mensaje) ? null : mensaje.Trim();
        if (texto != null && texto.Length > 500) texto = texto[..500];

        var p = new Postulacion
        {
            IdCandidato = idCandidato,
            IdOferta = idOferta,
            FechaPostulacion = DateTime.Now,
            Estado = EstadosPostulacion.Pendiente,
            Observacion = texto
        };
        _db.Postulaciones.Add(p);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // La restricción UNIQUE (id_candidato, id_oferta) protege contra doble envío simultáneo
            return ResultadoOperacion.Falla("Ya te postulaste a esta oferta.");
        }
        return ResultadoOperacion.Ok(p.IdPostulacion);
    }

    /// <summary>Deshace una postulación recién creada (p. ej. si no se pudo guardar el CV).</summary>
    public async Task EliminarAsync(int idPostulacion)
    {
        var p = await _db.Postulaciones.FirstOrDefaultAsync(x => x.IdPostulacion == idPostulacion);
        if (p == null) return;
        _db.Postulaciones.Remove(p);
        await _db.SaveChangesAsync();
    }

    public async Task<List<Postulacion>> ListarPorCandidatoAsync(int idCandidato, string? buscar = null, string? estado = null)
    {
        var q = _db.Postulaciones.Include(p => p.Oferta).ThenInclude(o => o.Empresa)
            .Where(p => p.IdCandidato == idCandidato);
        if (!string.IsNullOrWhiteSpace(estado))
            q = q.Where(p => p.Estado == estado);
        if (!string.IsNullOrWhiteSpace(buscar))
        {
            var t = buscar.Trim();
            q = q.Where(p => p.Oferta.Titulo.Contains(t) || p.Oferta.Empresa.NombreEmpresa.Contains(t));
        }
        return await q.OrderByDescending(p => p.FechaPostulacion).ToListAsync();
    }

    public async Task<List<Postulacion>> ListarPorEmpresaAsync(int idEmpresa, int? idOferta, string? buscar = null, string? estado = null)
    {
        var q = _db.Postulaciones
            .Include(p => p.Candidato).ThenInclude(c => c.Usuario)
            .Include(p => p.Candidato).ThenInclude(c => c.Formaciones)
            .Include(p => p.Candidato).ThenInclude(c => c.Experiencias)
            .Include(p => p.Oferta)
            .AsSplitQuery()
            .Where(p => p.Oferta.IdEmpresa == idEmpresa);
        if (idOferta.HasValue) q = q.Where(p => p.IdOferta == idOferta.Value);
        if (!string.IsNullOrWhiteSpace(estado))
            q = q.Where(p => p.Estado == estado);
        if (!string.IsNullOrWhiteSpace(buscar))
        {
            var t = buscar.Trim();
            q = q.Where(p => p.Candidato.NombreCompleto.Contains(t) || p.Candidato.Usuario.Correo.Contains(t) || p.Oferta.Titulo.Contains(t));
        }
        return await q.OrderByDescending(p => p.FechaPostulacion).ToListAsync();
    }

    /// <summary>La empresa solo puede revisar postulaciones de sus propias ofertas.</summary>
    public Task<Postulacion?> ObtenerDeEmpresaAsync(int idPostulacion, int idEmpresa) =>
        _db.Postulaciones.Include(p => p.Oferta)
            .FirstOrDefaultAsync(p => p.IdPostulacion == idPostulacion && p.Oferta.IdEmpresa == idEmpresa);

    /// <summary>Postulación con el perfil completo del candidato (contacto, formación y experiencia) para la revisión de la empresa.</summary>
    public Task<Postulacion?> ObtenerDetalleDeEmpresaAsync(int idPostulacion, int idEmpresa) =>
        _db.Postulaciones
            .Include(p => p.Candidato).ThenInclude(c => c.Usuario)
            .Include(p => p.Candidato).ThenInclude(c => c.Formaciones)
            .Include(p => p.Candidato).ThenInclude(c => c.Experiencias)
            .Include(p => p.Oferta)
            .AsSplitQuery()
            .FirstOrDefaultAsync(p => p.IdPostulacion == idPostulacion && p.Oferta.IdEmpresa == idEmpresa);

    public Task<Postulacion?> ObtenerDeCandidatoAsync(int idPostulacion, int idCandidato) =>
        _db.Postulaciones.FirstOrDefaultAsync(p => p.IdPostulacion == idPostulacion && p.IdCandidato == idCandidato);

    public async Task<ResultadoOperacion> CambiarEstadoAsync(int idPostulacion, int idEmpresa, string estado, string? observacion)
    {
        if (!EstadosPostulacion.Todos.Contains(estado)) return ResultadoOperacion.Falla("Estado no válido.");
        var p = await ObtenerDeEmpresaAsync(idPostulacion, idEmpresa);
        if (p == null) return ResultadoOperacion.Falla("Postulación no encontrada.");

        var nota = string.IsNullOrWhiteSpace(observacion) ? null : observacion.Trim();
        // Flujo coherente: Pendiente → En revisión → Aceptada / Rechazada (sin volver a Pendiente)
        if (estado == EstadosPostulacion.Pendiente && p.Estado != EstadosPostulacion.Pendiente)
            return ResultadoOperacion.Falla("Una postulación que ya fue revisada no puede volver a Pendiente.");
        if (estado == p.Estado && nota == null)
            return ResultadoOperacion.Falla($"La postulación ya está {p.Estado}. Elige otro estado o escribe una observación.");

        p.Estado = estado;
        if (nota != null)
            p.Observacion = nota.Length > 500 ? nota[..500] : nota;
        await _db.SaveChangesAsync();
        return ResultadoOperacion.Ok();
    }
}
