using ConectaRH.Business.Models;
using ConectaRH.Data;
using ConectaRH.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace ConectaRH.Business.Services;

/// <summary>Funciones del administrador: gestionar usuarios, roles y reportes.</summary>
public class AdminService
{
    private readonly ConectaRhContext _db;
    public AdminService(ConectaRhContext db) => _db = db;

    public async Task<List<Usuario>> ListarUsuariosAsync(string? buscar, string? rol = null, string? estado = null)
    {
        var q = _db.Usuarios.Include(u => u.Rol).AsQueryable();
        if (!string.IsNullOrWhiteSpace(rol))
            q = q.Where(u => u.Rol.NombreRol == rol);
        if (!string.IsNullOrWhiteSpace(estado))
            q = q.Where(u => u.Estado == estado);
        if (!string.IsNullOrWhiteSpace(buscar))
        {
            var t = buscar.Trim();
            q = q.Where(u => u.NombreUsuario.Contains(t) || u.Correo.Contains(t));
        }
        return await q.OrderBy(u => u.NombreUsuario).ToListAsync();
    }

    public Task<Usuario?> ObtenerUsuarioAsync(int idUsuario) =>
        _db.Usuarios.Include(u => u.Rol).Include(u => u.Candidato).Include(u => u.Empresa)
            .FirstOrDefaultAsync(u => u.IdUsuario == idUsuario);

    public async Task<ResultadoOperacion> CambiarEstadoUsuarioAsync(int idUsuario, int idAdminActual)
    {
        if (idUsuario == idAdminActual) return ResultadoOperacion.Falla("No puedes desactivar tu propia cuenta.");
        var u = await _db.Usuarios.FirstOrDefaultAsync(x => x.IdUsuario == idUsuario);
        if (u == null) return ResultadoOperacion.Falla("Usuario no encontrado.");
        u.Estado = u.Estado == EstadosUsuario.Activo ? EstadosUsuario.Inactivo : EstadosUsuario.Activo;
        await _db.SaveChangesAsync();
        return ResultadoOperacion.Ok();
    }

    // ---------------------------------------------------------------- CRUD de usuarios
    public async Task<ResultadoOperacion> ActualizarUsuarioAsync(int idUsuario, UsuarioEdicionModel m)
    {
        var u = await _db.Usuarios.FirstOrDefaultAsync(x => x.IdUsuario == idUsuario);
        if (u == null) return ResultadoOperacion.Falla("Usuario no encontrado.");
        var correo = m.Correo.Trim().ToLowerInvariant();
        if (await _db.Usuarios.AnyAsync(x => x.Correo == correo && x.IdUsuario != idUsuario))
            return ResultadoOperacion.Falla("Ya existe otra cuenta con ese correo.");
        u.NombreUsuario = m.NombreUsuario.Trim();
        u.Correo = correo;
        if (!string.IsNullOrWhiteSpace(m.NuevaContrasena))
            u.ContrasenaHash = AuthService.GenerarHash(m.NuevaContrasena);
        await _db.SaveChangesAsync();
        return ResultadoOperacion.Ok(u.IdUsuario);
    }

    /// <summary>
    /// Elimina la cuenta con su perfil. Las postulaciones del candidato se borran explícitamente
    /// (SQL Server no admite dos rutas de cascada); las de una empresa caen por cascada con sus ofertas.
    /// </summary>
    public async Task<ResultadoEliminacion> EliminarUsuarioAsync(int idUsuario, int idAdminActual)
    {
        if (idUsuario == idAdminActual) return ResultadoEliminacion.Falla("No puedes eliminar tu propia cuenta.");
        var u = await _db.Usuarios.Include(x => x.Rol).Include(x => x.Candidato).Include(x => x.Empresa)
            .FirstOrDefaultAsync(x => x.IdUsuario == idUsuario);
        if (u == null) return ResultadoEliminacion.Falla("Usuario no encontrado.");
        if (u.Rol.NombreRol == NombresRol.Administrador &&
            await _db.Usuarios.CountAsync(x => x.Rol.NombreRol == NombresRol.Administrador) <= 1)
            return ResultadoEliminacion.Falla("No se puede eliminar al único administrador.");

        var ids = new List<int>();
        if (u.Candidato != null)
        {
            var posts = await _db.Postulaciones.Where(p => p.IdCandidato == u.Candidato.IdCandidato).ToListAsync();
            ids.AddRange(posts.Select(p => p.IdPostulacion));
            _db.Postulaciones.RemoveRange(posts);
        }
        if (u.Empresa != null)
        {
            ids.AddRange(await _db.Postulaciones.Where(p => p.Oferta.IdEmpresa == u.Empresa.IdEmpresa)
                .Select(p => p.IdPostulacion).ToListAsync());
        }
        _db.Usuarios.Remove(u);
        await _db.SaveChangesAsync();
        return ResultadoEliminacion.Borrado(ids);
    }

    // ---------------------------------------------------------------- CRUD de roles
    private static readonly string[] RolesBase = { NombresRol.Candidato, NombresRol.Empresa, NombresRol.Administrador };
    public static bool EsRolBase(string nombre) => RolesBase.Contains(nombre);

    public Task<Rol?> ObtenerRolAsync(int idRol) => _db.Roles.FirstOrDefaultAsync(r => r.IdRol == idRol);

    public async Task<ResultadoOperacion> CrearRolAsync(RolModel m)
    {
        var nombre = m.NombreRol.Trim().ToLowerInvariant();
        if (await _db.Roles.AnyAsync(r => r.NombreRol == nombre))
            return ResultadoOperacion.Falla("Ya existe un rol con ese nombre.");
        var r = new Rol { NombreRol = nombre, DescripcionPermisos = m.DescripcionPermisos.Trim() };
        _db.Roles.Add(r);
        await _db.SaveChangesAsync();
        return ResultadoOperacion.Ok(r.IdRol);
    }

    public async Task<ResultadoOperacion> ActualizarRolAsync(int idRol, RolModel m)
    {
        var r = await _db.Roles.FirstOrDefaultAsync(x => x.IdRol == idRol);
        if (r == null) return ResultadoOperacion.Falla("Rol no encontrado.");
        var nombre = m.NombreRol.Trim().ToLowerInvariant();
        if (EsRolBase(r.NombreRol))
        {
            if (nombre != r.NombreRol) return ResultadoOperacion.Falla("Los roles del sistema no se pueden renombrar; solo puedes editar su descripción.");
        }
        else if (await _db.Roles.AnyAsync(x => x.NombreRol == nombre && x.IdRol != idRol))
            return ResultadoOperacion.Falla("Ya existe un rol con ese nombre.");
        r.NombreRol = nombre;
        r.DescripcionPermisos = m.DescripcionPermisos.Trim();
        await _db.SaveChangesAsync();
        return ResultadoOperacion.Ok(r.IdRol);
    }

    public async Task<ResultadoOperacion> EliminarRolAsync(int idRol)
    {
        var r = await _db.Roles.FirstOrDefaultAsync(x => x.IdRol == idRol);
        if (r == null) return ResultadoOperacion.Falla("Rol no encontrado.");
        if (EsRolBase(r.NombreRol)) return ResultadoOperacion.Falla("Los roles del sistema no se pueden eliminar.");
        if (await _db.Usuarios.AnyAsync(u => u.IdRol == idRol))
            return ResultadoOperacion.Falla("El rol tiene usuarios asignados; reasígnalos antes de eliminarlo.");
        _db.Roles.Remove(r);
        await _db.SaveChangesAsync();
        return ResultadoOperacion.Ok();
    }

    /// <summary>Roles con la cantidad de usuarios que los tienen asignados.</summary>
    public async Task<List<(Rol Rol, int Usuarios)>> ListarRolesAsync(string? buscar)
    {
        var q = _db.Roles.AsQueryable();
        if (!string.IsNullOrWhiteSpace(buscar))
        {
            var t = buscar.Trim();
            q = q.Where(r => r.NombreRol.Contains(t) || r.DescripcionPermisos.Contains(t));
        }
        var roles = await q.OrderBy(r => r.IdRol).ToListAsync();
        var conteo = await _db.Usuarios.GroupBy(u => u.IdRol).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        return roles.Select(r => (r, conteo.TryGetValue(r.IdRol, out var n) ? n : 0)).ToList();
    }

    /// <summary>
    /// Resumen de reportes. Con desde/hasta (ambos inclusive y opcionales) se limita a ese periodo:
    /// usuarios por fecha de registro, ofertas por fecha de publicación y postulaciones por fecha de postulación.
    /// </summary>
    public async Task<ResumenReportes> ObtenerResumenAsync(DateTime? desde = null, DateTime? hasta = null)
    {
        var ini = desde?.Date;
        var fin = hasta?.Date.AddDays(1); // límite superior exclusivo

        var usuarios = _db.Usuarios.AsQueryable();
        var ofertas = _db.Ofertas.AsQueryable();
        var postulaciones = _db.Postulaciones.AsQueryable();
        if (ini.HasValue)
        {
            usuarios = usuarios.Where(u => u.FechaRegistro >= ini.Value);
            ofertas = ofertas.Where(o => o.FechaPublicacion >= ini.Value);
            postulaciones = postulaciones.Where(p => p.FechaPostulacion >= ini.Value);
        }
        if (fin.HasValue)
        {
            usuarios = usuarios.Where(u => u.FechaRegistro < fin.Value);
            ofertas = ofertas.Where(o => o.FechaPublicacion < fin.Value);
            postulaciones = postulaciones.Where(p => p.FechaPostulacion < fin.Value);
        }

        var roles = await usuarios.GroupBy(u => u.Rol.NombreRol).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N);
        int R(string k) => roles.TryGetValue(k, out var n) ? n : 0;
        return new ResumenReportes
        {
            TotalUsuarios = roles.Values.Sum(),
            Candidatos = R(NombresRol.Candidato),
            Empresas = R(NombresRol.Empresa),
            Administradores = R(NombresRol.Administrador),
            OfertasPublicadas = await ofertas.CountAsync(o => o.Estado == EstadosOferta.Publicada),
            OfertasPausadas = await ofertas.CountAsync(o => o.Estado == EstadosOferta.Pausada),
            OfertasCerradas = await ofertas.CountAsync(o => o.Estado == EstadosOferta.Cerrada),
            Postulaciones = await postulaciones.CountAsync(),
            PostulacionesPendientes = await postulaciones.CountAsync(p => p.Estado == EstadosPostulacion.Pendiente),
            PostulacionesAceptadas = await postulaciones.CountAsync(p => p.Estado == EstadosPostulacion.Aceptada)
        };
    }
}
