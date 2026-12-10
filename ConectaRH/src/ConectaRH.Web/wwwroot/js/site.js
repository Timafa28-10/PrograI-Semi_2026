// Mostrar / ocultar contraseña (ojo en Plantillas 2 y 3)
document.querySelectorAll('[data-toggle-password]').forEach(function (btn) {
    btn.addEventListener('click', function () {
        var input = document.getElementById(btn.dataset.togglePassword);
        if (!input) return;
        var mostrar = input.type === 'password';
        input.type = mostrar ? 'text' : 'password';
        var icono = btn.querySelector('i');
        if (icono) icono.className = mostrar ? 'bi bi-eye-fill' : 'bi bi-eye-slash-fill';
    });
});

// Plantilla 8: arrastrar o seleccionar el CV
(function () {
    var drop = document.getElementById('po-drop');
    var file = document.getElementById('po-file');
    var nombre = document.getElementById('po-nombre');
    if (!drop || !file) return;

    file.addEventListener('change', function () {
        if (file.files.length && nombre) nombre.textContent = file.files[0].name;
    });
    ['dragenter', 'dragover'].forEach(function (ev) {
        drop.addEventListener(ev, function (e) { e.preventDefault(); drop.classList.add('over'); });
    });
    ['dragleave', 'drop'].forEach(function (ev) {
        drop.addEventListener(ev, function (e) { e.preventDefault(); drop.classList.remove('over'); });
    });
    drop.addEventListener('drop', function (e) {
        if (e.dataTransfer && e.dataTransfer.files.length) {
            file.files = e.dataTransfer.files;
            file.dispatchEvent(new Event('change'));
        }
    });
})();

// Formación académica y Experiencia laboral (alta y edición): validación cruzada de fechas
(function () {
    function aFecha(v) {
        if (!v) return null;
        var p = v.split('-');
        return new Date(+p[0], +p[1] - 1, +p[2]);
    }
    function texto(d) {
        return ('0' + d.getDate()).slice(-2) + '/' + ('0' + (d.getMonth() + 1)).slice(-2) + '/' + d.getFullYear();
    }

    document.querySelectorAll('form[data-fechas]').forEach(function (form) {
        var ini = form.elements['FechaInicio'];
        var fin = form.elements['FechaFin'];
        if (!ini || !fin) return;
        var nac = aFecha(form.dataset.nacimiento);
        var finFuturoOk = form.dataset.fechas === 'formacion'; // graduación prevista
        var ahora = new Date();
        var hoy = new Date(ahora.getFullYear(), ahora.getMonth(), ahora.getDate());

        function validar() {
            var i = aFecha(ini.value);
            var f = aFecha(fin.value);
            var mi = '', mf = '';

            if (i && f && f < i) mf = 'La fecha de fin no puede ser anterior a la de inicio.';
            if (i && nac && i < nac) mi = 'La fecha de inicio no puede ser anterior a tu fecha de nacimiento (' + texto(nac) + ').';
            if (!mf && f && nac && f < nac) mf = 'La fecha de fin no puede ser anterior a tu fecha de nacimiento (' + texto(nac) + ').';
            if (!mi && i && i > hoy) mi = 'La fecha de inicio no puede ser futura.';
            if (!mf && !finFuturoOk && f && f > hoy) mf = 'La fecha de fin no puede ser futura. Déjala vacía si es tu empleo actual.';

            ini.setCustomValidity(mi);
            fin.setCustomValidity(mf);
        }

        ['input', 'change'].forEach(function (ev) {
            ini.addEventListener(ev, validar);
            fin.addEventListener(ev, validar);
        });
        validar();
    });
})();

// Cerrar los menús desplegables (⋮ y usuario) al hacer clic fuera
document.addEventListener('click', function (e) {
    document.querySelectorAll('details.adm-actions[open], details.adm-userbox[open]').forEach(function (d) {
        if (!d.contains(e.target)) d.removeAttribute('open');
    });
});
