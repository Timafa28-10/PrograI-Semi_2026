using ConectaRH.Business.Models;
using ConectaRH.Business.Services;
using ConectaRH.Data.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConectaRH.Web.Controllers;

[Authorize(Roles = NombresRol.Empresa)]
public class EmpresaController : BaseController
{
    private readonly EmpresaService _empresas;
    private readonly OfertaService _ofertas;
    private readonly PostulacionService _postulaciones;
    private readonly IWebHostEnvironment _env;

    public EmpresaController(EmpresaService empresas, OfertaService ofertas, PostulacionService postulaciones, IWebHostEnvironment env)
    {
        _empresas = empresas;
        _ofertas = ofertas;
        _postulaciones = postulaciones;
        _env = env;
    }

    private Task<Empresa?> Actual() => _empresas.ObtenerPorUsuarioAsync(UsuarioId);

    // Inicio: ofertas publicadas por la empresa
    public async Task<IActionResult> Inicio(string? q, string? estado)
    {
        var e = await Actual();
        if (e == null) return NotFound();
        ViewBag.Empresa = e;
        ViewBag.Q = q;
        ViewBag.Estado = estado;
        return View(await _ofertas.ListarPorEmpresaAsync(e.IdEmpresa, q, estado));
    }

    // Plantilla 5: Mi empresa (Información general | Contacto | Ubicación)
    public async Task<IActionResult> MiEmpresa(string tab = "general")
    {
        var e = await Actual();
        if (e == null) return NotFound();
        ViewBag.Tab = tab is "contacto" or "ubicacion" ? tab : "general";
        return View(e);
    }

    [HttpGet]
    public async Task<IActionResult> EditarPerfil()
    {
        var e = await Actual();
        if (e == null) return NotFound();
        return View(new DatosEmpresaModel
        {
            NombreEmpresa = e.NombreEmpresa,
            Sector = e.Sector,
            Direccion = e.Direccion,
            Telefono = e.Telefono,
            Descripcion = e.Descripcion
        });
    }

    [HttpPost]
    public async Task<IActionResult> EditarPerfil(DatosEmpresaModel m)
    {
        if (!ModelState.IsValid) return View(m);
        var e = await Actual();
        if (e == null) return NotFound();
        var r = await _empresas.ActualizarAsync(e.IdEmpresa, m);
        if (!r.Exito) { ModelState.AddModelError("", r.Error!); return View(m); }
        Mensaje("Información de la empresa actualizada.");
        return RedirectToAction(nameof(MiEmpresa));
    }

    // Publicar Ofertas
    [HttpGet]
    public IActionResult PublicarOferta() => View(new OfertaModel());

    [HttpPost]
    public async Task<IActionResult> PublicarOferta(OfertaModel m)
    {
        if (!ModelState.IsValid) return View(m);
        var e = await Actual();
        if (e == null) return NotFound();
        var r = await _ofertas.CrearAsync(e.IdEmpresa, m);
        if (!r.Exito) { ModelState.AddModelError("", r.Error!); return View(m); }
        Mensaje("Oferta publicada.");
        return RedirectToAction(nameof(Inicio));
    }

    [HttpGet]
    public async Task<IActionResult> EditarOferta(int id)
    {
        var e = await Actual();
        if (e == null) return NotFound();
        var o = await _ofertas.ObtenerParaGestionAsync(id, e.IdEmpresa); // solo ofertas propias
        if (o == null) return NotFound();
        ViewBag.IdOferta = id;
        return View(new OfertaModel { Titulo = o.Titulo, Descripcion = o.Descripcion, Requisitos = o.Requisitos, Ubicacion = o.Ubicacion, FechaCierre = o.FechaCierre });
    }

    [HttpPost]
    public async Task<IActionResult> EditarOferta(int id, OfertaModel m)
    {
        var e = await Actual();
        if (e == null) return NotFound();
        ViewBag.IdOferta = id;
        if (!ModelState.IsValid) return View(m);
        var r = await _ofertas.ActualizarAsync(id, e.IdEmpresa, m);
        if (!r.Exito) { ModelState.AddModelError("", r.Error!); return View(m); }
        Mensaje("Oferta actualizada.");
        return RedirectToAction(nameof(Inicio));
    }

    [HttpPost]
    public async Task<IActionResult> EliminarOferta(int id)
    {
        var e = await Actual();
        if (e == null) return NotFound();
        var r = await _ofertas.EliminarAsync(id, e.IdEmpresa);
        if (r.Exito) OfertasController.BorrarCvs(_env, r.IdsPostulaciones);
        Mensaje(r.Exito ? "Oferta eliminada junto con sus postulaciones." : r.Error!, !r.Exito);
        return RedirectToAction(nameof(Inicio));
    }

    [HttpPost]
    public async Task<IActionResult> CambiarEstadoOferta(int id, string estado, string? q, string? filtroEstado)
    {
        var e = await Actual();
        if (e == null) return NotFound();
        var r = await _ofertas.CambiarEstadoAsync(id, estado, e.IdEmpresa);
        Mensaje(r.Exito ? "Estado de la oferta actualizado." : r.Error!, !r.Exito);
        return RedirectToAction(nameof(Inicio), new { q, estado = filtroEstado });
    }

    // Revisar Candidatos
    public async Task<IActionResult> Postulaciones(int? idOferta, string? q, string? estado)
    {
        var e = await Actual();
        if (e == null) return NotFound();
        ViewBag.IdOferta = idOferta;
        ViewBag.Q = q;
        ViewBag.Estado = estado;
        ViewBag.Ofertas = await _ofertas.ListarPorEmpresaAsync(e.IdEmpresa);
        ViewBag.ConCv = IdsConCv();
        return View(await _postulaciones.ListarPorEmpresaAsync(e.IdEmpresa, idOferta, q, estado));
    }

    // Perfil completo del candidato (contacto, formación, experiencia y CV) para revisar una postulación
    public async Task<IActionResult> VerPostulacion(int id, int? idOferta, string? q, string? estado)
    {
        var e = await Actual();
        if (e == null) return NotFound();
        var p = await _postulaciones.ObtenerDetalleDeEmpresaAsync(id, e.IdEmpresa); // solo ofertas propias
        if (p == null)
        {
            Mensaje("Postulación no encontrada.", true);
            return RedirectToAction(nameof(Postulaciones));
        }
        ViewBag.IdOferta = idOferta;
        ViewBag.Q = q;
        ViewBag.Estado = estado;
        ViewBag.TieneCv = RutaCv(id) != null;
        return View(p);
    }

    [HttpPost]
    public async Task<IActionResult> RevisarPostulacion(int id, string estado, string? observacion, int? idOferta, string? q, string? filtroEstado, string? volver)
    {
        var e = await Actual();
        if (e == null) return NotFound();
        var r = await _postulaciones.CambiarEstadoAsync(id, e.IdEmpresa, estado, observacion);
        Mensaje(r.Exito ? "Postulación actualizada." : r.Error!, !r.Exito);
        if (volver == "detalle")
            return RedirectToAction(nameof(VerPostulacion), new { id, idOferta, q, estado = filtroEstado });
        return RedirectToAction(nameof(Postulaciones), new { idOferta, q, estado = filtroEstado });
    }

    // Ruta del CV de una postulación en App_Data/cv, o null si no existe.
    private string? RutaCv(int idPostulacion)
    {
        var carpeta = OfertasController.CarpetaCv(_env);
        return Directory.Exists(carpeta) ? Directory.GetFiles(carpeta, $"{idPostulacion}.*").FirstOrDefault() : null;
    }

    // Ids de postulación que tienen un CV guardado (nombre de archivo: {id}.ext)
    private HashSet<int> IdsConCv()
    {
        var carpeta = OfertasController.CarpetaCv(_env);
        if (!Directory.Exists(carpeta)) return new HashSet<int>();
        return Directory.GetFiles(carpeta)
            .Select(f => int.TryParse(Path.GetFileNameWithoutExtension(f), out var n) ? n : 0)
            .Where(n => n > 0)
            .ToHashSet();
    }

    public async Task<IActionResult> DescargarCv(int id, bool verPerfil = false)
    {
        var e = await Actual();
        if (e == null) return NotFound();
        var p = await _postulaciones.ObtenerDeEmpresaAsync(id, e.IdEmpresa); // solo ofertas propias
        if (p == null) return NotFound();

        var archivo = RutaCv(id);
        if (archivo == null)
        {
            Mensaje("El CV de esta postulación no está disponible.", true);
            return verPerfil
                ? RedirectToAction(nameof(VerPostulacion), new { id })
                : RedirectToAction(nameof(Postulaciones));
        }

        var tipo = Path.GetExtension(archivo).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".doc" => "application/msword",
            _ => "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
        };
        return PhysicalFile(archivo, tipo, $"CV-postulacion-{id}{Path.GetExtension(archivo)}");
    }
}
