using ConectaRH.Business.Models;
using ConectaRH.Business.Services;
using ConectaRH.Data.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ConectaRH.Web.Controllers;

[Authorize(Roles = NombresRol.Candidato)]
public class CandidatoController : BaseController
{
    private readonly CandidatoService _candidatos;
    private readonly OfertaService _ofertas;
    private readonly PostulacionService _postulaciones;

    public CandidatoController(CandidatoService candidatos, OfertaService ofertas, PostulacionService postulaciones)
    {
        _candidatos = candidatos;
        _ofertas = ofertas;
        _postulaciones = postulaciones;
    }

    private Task<Candidato?> Actual() => _candidatos.ObtenerPorUsuarioAsync(UsuarioId);

    // Inicio: resumen del candidato
    public async Task<IActionResult> Inicio()
    {
        var c = await Actual();
        if (c == null) return NotFound();
        ViewBag.Postulaciones = await _postulaciones.ListarPorCandidatoAsync(c.IdCandidato);
        ViewBag.Recientes = (await _ofertas.BuscarPublicadasAsync(null)).Take(5).ToList();
        return View(c);
    }

    // Plantilla 4: Mi perfil (Datos personales | Formación académica | Experiencia laboral)
    public async Task<IActionResult> Perfil(string tab = "datos")
    {
        var c = await Actual();
        if (c == null) return NotFound();
        ViewBag.Tab = tab is "formacion" or "experiencia" ? tab : "datos";
        return View(c);
    }

    [HttpGet]
    public async Task<IActionResult> EditarPerfil()
    {
        var c = await Actual();
        if (c == null) return NotFound();
        return View(new DatosCandidatoModel
        {
            NombreCompleto = c.NombreCompleto,
            FechaNacimiento = c.FechaNacimiento,
            Telefono = c.Telefono,
            Direccion = c.Direccion,
            ResumenProfesional = c.ResumenProfesional
        });
    }

    [HttpPost]
    public async Task<IActionResult> EditarPerfil(DatosCandidatoModel m)
    {
        if (!ModelState.IsValid) return View(m);
        var r = await _candidatos.ActualizarDatosAsync(UsuarioId, m);
        if (!r.Exito) { ModelState.AddModelError("", r.Error!); return View(m); }
        Mensaje("Perfil actualizado.");
        return RedirectToAction(nameof(Perfil));
    }

    [HttpPost]
    public async Task<IActionResult> AgregarFormacion(FormacionModel m)
    {
        var c = await Actual();
        if (c == null) return NotFound();
        if (!ModelState.IsValid) Mensaje(ErroresDeFormulario("Completa el nivel académico y la institución."), true);
        else
        {
            var r = await _candidatos.AgregarFormacionAsync(c.IdCandidato, m);
            Mensaje(r.Exito ? "Formación agregada." : r.Error!, !r.Exito);
        }
        return RedirectToAction(nameof(Perfil), new { tab = "formacion" });
    }

    [HttpGet]
    public async Task<IActionResult> EditarFormacion(int id)
    {
        var c = await Actual();
        if (c == null) return NotFound();
        var f = c.Formaciones.FirstOrDefault(x => x.IdFormacion == id);
        if (f == null)
        {
            Mensaje("Formación no encontrada.", true);
            return RedirectToAction(nameof(Perfil), new { tab = "formacion" });
        }
        PrepararEdicion(id, c);
        return View(new FormacionModel
        {
            NivelAcademico = f.NivelAcademico,
            Institucion = f.Institucion,
            FechaInicio = f.FechaInicio,
            FechaFin = f.FechaFin
        });
    }

    [HttpPost]
    public async Task<IActionResult> EditarFormacion(int id, FormacionModel m)
    {
        var c = await Actual();
        if (c == null) return NotFound();
        // Propiedad: el registro debe pertenecer al candidato autenticado.
        if (!c.Formaciones.Any(x => x.IdFormacion == id))
        {
            Mensaje("Formación no encontrada.", true);
            return RedirectToAction(nameof(Perfil), new { tab = "formacion" });
        }
        PrepararEdicion(id, c);
        if (!ModelState.IsValid) return View(m);
        var r = await _candidatos.ActualizarFormacionAsync(c.IdCandidato, id, m);
        if (!r.Exito) { ModelState.AddModelError("", r.Error!); return View(m); }
        Mensaje("Formación actualizada.");
        return RedirectToAction(nameof(Perfil), new { tab = "formacion" });
    }

    [HttpPost]
    public async Task<IActionResult> EliminarFormacion(int id)
    {
        var c = await Actual();
        if (c == null) return NotFound();
        await _candidatos.EliminarFormacionAsync(c.IdCandidato, id);
        return RedirectToAction(nameof(Perfil), new { tab = "formacion" });
    }

    [HttpPost]
    public async Task<IActionResult> AgregarExperiencia(ExperienciaModel m)
    {
        var c = await Actual();
        if (c == null) return NotFound();
        if (!ModelState.IsValid) Mensaje(ErroresDeFormulario("Completa el puesto y la empresa."), true);
        else
        {
            var r = await _candidatos.AgregarExperienciaAsync(c.IdCandidato, m);
            Mensaje(r.Exito ? "Experiencia agregada." : r.Error!, !r.Exito);
        }
        return RedirectToAction(nameof(Perfil), new { tab = "experiencia" });
    }

    [HttpGet]
    public async Task<IActionResult> EditarExperiencia(int id)
    {
        var c = await Actual();
        if (c == null) return NotFound();
        var x = c.Experiencias.FirstOrDefault(e => e.IdExperiencia == id);
        if (x == null)
        {
            Mensaje("Experiencia no encontrada.", true);
            return RedirectToAction(nameof(Perfil), new { tab = "experiencia" });
        }
        PrepararEdicion(id, c);
        return View(new ExperienciaModel
        {
            Puesto = x.Puesto,
            EmpresaAnterior = x.EmpresaAnterior,
            FechaInicio = x.FechaInicio,
            FechaFin = x.FechaFin,
            Descripcion = x.Descripcion
        });
    }

    [HttpPost]
    public async Task<IActionResult> EditarExperiencia(int id, ExperienciaModel m)
    {
        var c = await Actual();
        if (c == null) return NotFound();
        // Propiedad: el registro debe pertenecer al candidato autenticado.
        if (!c.Experiencias.Any(e => e.IdExperiencia == id))
        {
            Mensaje("Experiencia no encontrada.", true);
            return RedirectToAction(nameof(Perfil), new { tab = "experiencia" });
        }
        PrepararEdicion(id, c);
        if (!ModelState.IsValid) return View(m);
        var r = await _candidatos.ActualizarExperienciaAsync(c.IdCandidato, id, m);
        if (!r.Exito) { ModelState.AddModelError("", r.Error!); return View(m); }
        Mensaje("Experiencia actualizada.");
        return RedirectToAction(nameof(Perfil), new { tab = "experiencia" });
    }

    // Datos que necesitan las vistas de edición (id del registro y nacimiento para la validación en el navegador).
    private void PrepararEdicion(int id, Candidato c)
    {
        ViewData["Id"] = id;
        ViewData["Nacimiento"] = c.FechaNacimiento?.ToString("yyyy-MM-dd");
    }

    // Mensaje de las altas: el texto actual para campos obligatorios, más los errores de fechas si los hay.
    private string ErroresDeFormulario(string generico)
    {
        var entradas = ModelState.Where(kv => kv.Value != null && kv.Value.Errors.Count > 0).ToList();
        var otros = entradas.Any(kv => kv.Key is not ("FechaInicio" or "FechaFin"));
        var fechas = entradas
            .Where(kv => kv.Key is "FechaInicio" or "FechaFin")
            .SelectMany(kv => kv.Value!.Errors.Select(e => e.ErrorMessage))
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct()
            .ToList();
        if (fechas.Count == 0) return generico;
        return otros ? generico + " " + string.Join(" ", fechas) : string.Join(" ", fechas);
    }

    [HttpPost]
    public async Task<IActionResult> EliminarExperiencia(int id)
    {
        var c = await Actual();
        if (c == null) return NotFound();
        await _candidatos.EliminarExperienciaAsync(c.IdCandidato, id);
        return RedirectToAction(nameof(Perfil), new { tab = "experiencia" });
    }

    // Buscar Empleos
    public async Task<IActionResult> Ofertas(string? q)
    {
        ViewBag.Q = q;
        ViewBag.Candidato = await Actual(); // perfil para calcular la afinidad con cada oferta
        return View(await _ofertas.BuscarPublicadasAsync(q));
    }

    // Consultar Estado
    public async Task<IActionResult> Postulaciones(string? q, string? estado)
    {
        var c = await Actual();
        if (c == null) return NotFound();
        ViewBag.Q = q;
        ViewBag.Estado = estado;
        return View(await _postulaciones.ListarPorCandidatoAsync(c.IdCandidato, q, estado));
    }
}
