using ConectaRH.Business.Services;
using ConectaRH.Data.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConectaRH.Web.Controllers;

public class OfertasController : BaseController
{
    private const long MaxCvBytes = 3 * 1024 * 1024; // 3 MB
    private static readonly string[] ExtensionesCv = { ".pdf", ".doc", ".docx" };

    private readonly OfertaService _ofertas;
    private readonly CandidatoService _candidatos;
    private readonly PostulacionService _postulaciones;
    private readonly IWebHostEnvironment _env;

    public OfertasController(OfertaService ofertas, CandidatoService candidatos, PostulacionService postulaciones, IWebHostEnvironment env)
    {
        _ofertas = ofertas;
        _candidatos = candidatos;
        _postulaciones = postulaciones;
        _env = env;
    }

    public static string CarpetaCv(IWebHostEnvironment env) => Path.Combine(env.ContentRootPath, "App_Data", "cv");

    /// <summary>Borra los CV (App_Data/cv/{id}.ext) de postulaciones eliminadas. Es de mejor esfuerzo: un fallo de disco no deshace el borrado en la BD.</summary>
    public static void BorrarCvs(IWebHostEnvironment env, IEnumerable<int> idsPostulacion)
    {
        var carpeta = CarpetaCv(env);
        if (!Directory.Exists(carpeta)) return;
        foreach (var id in idsPostulacion)
            foreach (var f in Directory.GetFiles(carpeta, $"{id}.*"))
            {
                try { System.IO.File.Delete(f); } catch (IOException) { }
            }
    }

    // Plantilla 7: detalle de la oferta
    [Authorize(Roles = NombresRol.Candidato + "," + NombresRol.Empresa)]
    public async Task<IActionResult> Detalle(int id)
    {
        var o = await _ofertas.ObtenerAsync(id);
        if (o == null) return NotFound();

        var esCandidato = User.IsInRole(NombresRol.Candidato);
        ViewBag.EsCandidato = esCandidato;
        ViewBag.Disponible = OfertaService.EstaDisponible(o);
        ViewBag.YaPostulado = false;
        if (esCandidato)
        {
            var c = await _candidatos.ObtenerPorUsuarioAsync(UsuarioId);
            if (c != null) ViewBag.YaPostulado = await _postulaciones.YaPostuladoAsync(c.IdCandidato, id);
        }
        return View(o);
    }

    // Plantilla 8: postular a oferta
    [HttpGet, Authorize(Roles = NombresRol.Candidato)]
    public async Task<IActionResult> Postular(int id)
    {
        var o = await _ofertas.ObtenerAsync(id);
        if (o == null) return NotFound();
        var c = await _candidatos.ObtenerPorUsuarioAsync(UsuarioId);
        if (c != null && await _postulaciones.YaPostuladoAsync(c.IdCandidato, id))
        {
            Mensaje("Ya te postulaste a esta oferta.", true);
            return RedirectToAction("Postulaciones", "Candidato");
        }
        // No se muestra el formulario de una oferta pausada, cerrada o vencida
        if (!OfertaService.EstaDisponible(o))
        {
            Mensaje(o.Estado != EstadosOferta.Publicada
                ? $"Esta oferta está {o.Estado} y no recibe postulaciones."
                : $"Esta oferta cerró el {o.FechaCierre!.Value:dd/MM/yyyy} y ya no recibe postulaciones.", true);
            return RedirectToAction(nameof(Detalle), new { id });
        }
        return View(o);
    }

    [HttpPost, Authorize(Roles = NombresRol.Candidato)]
    public async Task<IActionResult> Postular(int id, IFormFile? cv, string? mensaje)
    {
        var o = await _ofertas.ObtenerAsync(id);
        if (o == null) return NotFound();
        var c = await _candidatos.ObtenerPorUsuarioAsync(UsuarioId);
        if (c == null) return NotFound();

        // Primero las reglas de la oferta (duplicado, estado, fecha de cierre); luego el archivo
        var valida = await _postulaciones.ValidarPostulacionAsync(c.IdCandidato, id);
        if (!valida.Exito)
        {
            Mensaje(valida.Error!, true);
            return RedirectToAction("Postulaciones", "Candidato");
        }

        string? ext = null;
        if (cv == null || cv.Length == 0)
            ModelState.AddModelError("", "Adjunta tu CV para enviar la postulación.");
        else
        {
            ext = Path.GetExtension(cv.FileName).ToLowerInvariant();
            if (!ExtensionesCv.Contains(ext)) ModelState.AddModelError("", "El CV debe ser PDF, DOC o DOCX.");
            else if (cv.Length > MaxCvBytes) ModelState.AddModelError("", "El CV no puede superar los 3 MB.");
            else if (!await FirmaCvValidaAsync(cv, ext)) ModelState.AddModelError("", "El archivo no parece un PDF, DOC o DOCX válido. Revisa tu CV e inténtalo de nuevo.");
        }
        if (!ModelState.IsValid) return View(o);

        var r = await _postulaciones.PostularAsync(c.IdCandidato, id, mensaje);
        if (!r.Exito)
        {
            Mensaje(r.Error!, true);
            return RedirectToAction("Postulaciones", "Candidato");
        }

        // El CV se guarda en App_Data/cv/{id_postulacion}.ext (fuera de wwwroot: no es público)
        var carpeta = CarpetaCv(_env);
        var ruta = Path.Combine(carpeta, $"{r.Id}{ext}");
        try
        {
            Directory.CreateDirectory(carpeta);
            await using var fs = System.IO.File.Create(ruta);
            await cv!.CopyToAsync(fs);
        }
        catch (IOException)
        {
            // Sin CV no hay postulación: se deshace para que el candidato pueda reintentar
            if (System.IO.File.Exists(ruta)) System.IO.File.Delete(ruta);
            await _postulaciones.EliminarAsync(r.Id!.Value);
            ModelState.AddModelError("", "No se pudo guardar tu CV. Inténtalo de nuevo.");
            return View(o);
        }

        Mensaje("¡Postulación enviada! Puedes consultar su estado aquí.");
        return RedirectToAction("Postulaciones", "Candidato");
    }

    // Comprueba que el contenido corresponda a la extensión (PDF, DOC o DOCX) y no solo el nombre del archivo.
    private static async Task<bool> FirmaCvValidaAsync(IFormFile cv, string ext)
    {
        var cabecera = new byte[4];
        await using var s = cv.OpenReadStream();
        var leidos = await s.ReadAsync(cabecera.AsMemory(0, 4));
        if (leidos < 4) return false;
        return ext switch
        {
            ".pdf" => cabecera[0] == 0x25 && cabecera[1] == 0x50 && cabecera[2] == 0x44 && cabecera[3] == 0x46,   // %PDF
            ".docx" => cabecera[0] == 0x50 && cabecera[1] == 0x4B,                                                  // ZIP (PK)
            ".doc" => cabecera[0] == 0xD0 && cabecera[1] == 0xCF && cabecera[2] == 0x11 && cabecera[3] == 0xE0,    // OLE2
            _ => false
        };
    }
}
