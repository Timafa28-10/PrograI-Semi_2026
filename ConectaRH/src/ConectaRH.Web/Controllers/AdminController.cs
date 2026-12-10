using ConectaRH.Business.Models;
using ConectaRH.Business.Services;
using ConectaRH.Data.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConectaRH.Web.Controllers;

[Authorize(Roles = NombresRol.Administrador)]
public class AdminController : BaseController
{
    private readonly AdminService _admin;
    private readonly EmpresaService _empresas;
    private readonly OfertaService _ofertas;
    private readonly AuthService _auth;
    private readonly PostulacionService _postulaciones;
    private readonly ReportesService _reportes;
    private readonly IWebHostEnvironment _env;

    public AdminController(AdminService admin, EmpresaService empresas, OfertaService ofertas, AuthService auth, PostulacionService postulaciones, ReportesService reportes, IWebHostEnvironment env)
    {
        _reportes = reportes;
        _env = env;
        _admin = admin;
        _empresas = empresas;
        _ofertas = ofertas;
        _auth = auth;
        _postulaciones = postulaciones;
    }

    // Inicio
    public async Task<IActionResult> Inicio() => View(await _admin.ObtenerResumenAsync());

    // Reportes
    public async Task<IActionResult> Reportes(string? reporte, DateTime? desde, DateTime? hasta)
    {
        if (desde.HasValue && hasta.HasValue && desde > hasta) (desde, hasta) = (hasta, desde);
        ViewBag.Desde = desde;
        ViewBag.Hasta = hasta;
        ViewBag.Reporte = reporte;
        ViewBag.Tabla = await _reportes.GenerarAsync(reporte, desde, hasta);
        return View(await _admin.ObtenerResumenAsync(desde, hasta));
    }

    // Exporta el reporte seleccionado a CSV (UTF-8 con BOM para que Excel respete las tildes)
    public async Task<IActionResult> ExportarReporte(string reporte, DateTime? desde, DateTime? hasta)
    {
        var t = await _reportes.GenerarAsync(reporte, desde, hasta);
        if (t == null) return NotFound();
        static string Csv(string v) => "\"" + v.Replace("\"", "\"\"") + "\"";
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(string.Join(",", t.Columnas.Select(Csv)));
        foreach (var f in t.Filas) sb.AppendLine(string.Join(",", f.Select(Csv)));
        var bytes = new System.Text.UTF8Encoding(true).GetPreamble().Concat(System.Text.Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
        return File(bytes, "text/csv", $"{t.Info.Clave}-{DateTime.Now:yyyyMMdd}.csv");
    }

    // Plantilla 10: lista de usuarios (Gestionar Usuarios)
    public async Task<IActionResult> Usuarios(string? q, string? rol, string? estado)
    {
        ViewBag.Q = q;
        ViewBag.Rol = rol;
        ViewBag.Estado = estado;
        return View(await _admin.ListarUsuariosAsync(q, rol, estado));
    }

    // Plantilla 9: perfil de usuario
    public async Task<IActionResult> PerfilUsuario(int id, string tab = "general")
    {
        var u = await _admin.ObtenerUsuarioAsync(id);
        if (u == null) return NotFound();
        ViewBag.Tab = tab is "actividad" or "configuracion" ? tab : "general";
        if (u.Candidato != null)
            ViewBag.Postulaciones = await _postulaciones.ListarPorCandidatoAsync(u.Candidato.IdCandidato);
        if (u.Empresa != null)
            ViewBag.Ofertas = await _ofertas.ListarPorEmpresaAsync(u.Empresa.IdEmpresa);
        return View(u);
    }

    [HttpPost]
    public async Task<IActionResult> CambiarEstadoUsuario(int id, string? volver, string? q, string? rol, string? filtroEstado)
    {
        var r = await _admin.CambiarEstadoUsuarioAsync(id, UsuarioId);
        Mensaje(r.Exito ? "Estado de la cuenta actualizado." : r.Error!, !r.Exito);
        // Se conservan los filtros de la lista al volver
        if (volver == "usuarios") return RedirectToAction(nameof(Usuarios), new { q, rol, estado = filtroEstado });
        return RedirectToAction(nameof(PerfilUsuario), new { id, tab = "configuracion" });
    }

    [HttpGet]
    public IActionResult NuevoUsuario(string? tipo) =>
        View(new RegistroModel { TipoUsuario = tipo is NombresRol.Empresa or NombresRol.Administrador ? tipo : NombresRol.Candidato });

    [HttpPost]
    public async Task<IActionResult> NuevoUsuario(RegistroModel m)
    {
        if (!ModelState.IsValid) return View(m);
        var r = await _auth.RegistrarAsync(m, permitirAdmin: true);
        if (!r.Exito) { ModelState.AddModelError("", r.Error!); return View(m); }
        Mensaje("Usuario creado.");
        return RedirectToAction(nameof(PerfilUsuario), new { id = r.Id });
    }

    // Plantilla 11: roles y permisos
    public async Task<IActionResult> Roles(string? q)
    {
        ViewBag.Q = q;
        return View(await _admin.ListarRolesAsync(q));
    }

    // Plantilla 6: gestión de clientes (empresas)
    public async Task<IActionResult> Clientes(string? q, string? estado)
    {
        ViewBag.Q = q;
        ViewBag.Estado = estado;
        return View(await _empresas.ListarAsync(q, estado));
    }

    // Gestionar Ofertas
    public async Task<IActionResult> Ofertas(string? q, string? estado)
    {
        ViewBag.Q = q;
        ViewBag.Estado = estado;
        return View(await _ofertas.ListarTodasAsync(q, estado));
    }

    [HttpPost]
    public async Task<IActionResult> CambiarEstadoOferta(int id, string estado, string? q, string? filtroEstado)
    {
        var r = await _ofertas.CambiarEstadoAsync(id, estado, null);
        Mensaje(r.Exito ? "Estado de la oferta actualizado." : r.Error!, !r.Exito);
        return RedirectToAction(nameof(Ofertas), new { q, estado = filtroEstado });
    }

    // ---------------- CRUD de usuarios (editar / eliminar) ----------------
    [HttpGet]
    public async Task<IActionResult> EditarUsuario(int id)
    {
        var u = await _admin.ObtenerUsuarioAsync(id);
        if (u == null) return NotFound();
        ViewBag.IdUsuario = id;
        return View(new UsuarioEdicionModel { NombreUsuario = u.NombreUsuario, Correo = u.Correo });
    }

    [HttpPost]
    public async Task<IActionResult> EditarUsuario(int id, UsuarioEdicionModel m)
    {
        ViewBag.IdUsuario = id;
        if (!ModelState.IsValid) return View(m);
        var r = await _admin.ActualizarUsuarioAsync(id, m);
        if (!r.Exito) { ModelState.AddModelError("", r.Error!); return View(m); }
        Mensaje("Usuario actualizado.");
        return RedirectToAction(nameof(PerfilUsuario), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> EliminarUsuario(int id)
    {
        var r = await _admin.EliminarUsuarioAsync(id, UsuarioId);
        if (r.Exito) OfertasController.BorrarCvs(_env, r.IdsPostulaciones);
        Mensaje(r.Exito ? "Usuario eliminado con su perfil y su actividad." : r.Error!, !r.Exito);
        return r.Exito ? RedirectToAction(nameof(Usuarios)) : RedirectToAction(nameof(PerfilUsuario), new { id });
    }

    // ---------------- CRUD de roles ----------------
    [HttpGet]
    public IActionResult CrearRol() => View("FormularioRol", new RolModel());

    [HttpPost]
    public async Task<IActionResult> CrearRol(RolModel m)
    {
        if (!ModelState.IsValid) return View("FormularioRol", m);
        var r = await _admin.CrearRolAsync(m);
        if (!r.Exito) { ModelState.AddModelError("", r.Error!); return View("FormularioRol", m); }
        Mensaje("Rol creado.");
        return RedirectToAction(nameof(Roles));
    }

    [HttpGet]
    public async Task<IActionResult> EditarRol(int id)
    {
        var r = await _admin.ObtenerRolAsync(id);
        if (r == null) return NotFound();
        ViewBag.IdRol = id;
        ViewBag.EsBase = AdminService.EsRolBase(r.NombreRol);
        return View("FormularioRol", new RolModel { NombreRol = r.NombreRol, DescripcionPermisos = r.DescripcionPermisos });
    }

    [HttpPost]
    public async Task<IActionResult> EditarRol(int id, RolModel m)
    {
        var actual = await _admin.ObtenerRolAsync(id);
        if (actual == null) return NotFound();
        ViewBag.IdRol = id;
        ViewBag.EsBase = AdminService.EsRolBase(actual.NombreRol);
        if (!ModelState.IsValid) return View("FormularioRol", m);
        var r = await _admin.ActualizarRolAsync(id, m);
        if (!r.Exito) { ModelState.AddModelError("", r.Error!); return View("FormularioRol", m); }
        Mensaje("Rol actualizado.");
        return RedirectToAction(nameof(Roles));
    }

    [HttpPost]
    public async Task<IActionResult> EliminarRol(int id)
    {
        var r = await _admin.EliminarRolAsync(id);
        Mensaje(r.Exito ? "Rol eliminado." : r.Error!, !r.Exito);
        return RedirectToAction(nameof(Roles));
    }

    [HttpPost]
    public async Task<IActionResult> EliminarOferta(int id, string? q, string? filtroEstado)
    {
        var r = await _ofertas.EliminarAsync(id, null);
        if (r.Exito) OfertasController.BorrarCvs(_env, r.IdsPostulaciones);
        Mensaje(r.Exito ? "Oferta eliminada junto con sus postulaciones." : r.Error!, !r.Exito);
        return RedirectToAction(nameof(Ofertas), new { q, estado = filtroEstado });
    }

    // Plantilla 12: configuración de la empresa
    [HttpGet]
    public async Task<IActionResult> Configuracion(int? id, string tab = "general", bool editar = false)
    {
        var lista = await _empresas.ListarAsync(null);
        var e = id.HasValue ? await _empresas.ObtenerAsync(id.Value) : lista.FirstOrDefault();
        ViewBag.Tab = tab is "contacto" or "ubicacion" or "notificaciones" or "seguridad" ? tab : "general";
        ViewBag.Editar = editar;
        ViewBag.Empresas = lista;
        return View(e);
    }

    [HttpPost]
    public async Task<IActionResult> Configuracion(int id, DatosEmpresaModel m)
    {
        if (!ModelState.IsValid)
        {
            Mensaje("Revisa los datos: el nombre de la empresa es obligatorio.", true);
            return RedirectToAction(nameof(Configuracion), new { id, editar = true });
        }
        var r = await _empresas.ActualizarAsync(id, m);
        Mensaje(r.Exito ? "Información actualizada." : r.Error!, !r.Exito);
        return RedirectToAction(nameof(Configuracion), new { id });
    }
}
