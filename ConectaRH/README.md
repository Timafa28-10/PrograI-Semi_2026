# ConectaRH

Sistema de Gestión de Recursos Humanos para Reclutamiento y Selección de Personal.
Conecta a personas que buscan empleo con empresas que necesitan contratar personal.

## Tecnologías (según el primer avance)

| Capa | Tecnología |
|---|---|
| Presentación | HTML5, CSS3 y JavaScript (vistas Razor de ASP.NET Core MVC) |
| Lógica de negocio | C# (.NET 8 en VS 2022 / .NET 10 en VS 2026) – proyecto `ConectaRH.Business` |
| Datos | **SQL Server** – proyecto `ConectaRH.Data` (Entity Framework Core 8/9 + proveedor SqlServer) |

Arquitectura de tres capas: `Web → Business → Data`.

```
ConectaRH.sln
database/ConectaRH.sql          Script T-SQL de las 8 tablas en 3FN (opcional)
src/ConectaRH.Data/             Entidades + DbContext (tablas, claves, UNIQUE e índices)
src/ConectaRH.Business/         Servicios: registro/login, perfiles, ofertas, postulaciones, administración
src/ConectaRH.Web/              Controladores, vistas (Plantillas 1-12), CSS, JS e imágenes
```

## Cómo ejecutarlo

Requisitos: **Visual Studio 2022 (17.8 o superior) o Visual Studio 2026** con la carga de trabajo "ASP.NET y desarrollo web", y **SQL Server** (LocalDB incluido con Visual Studio, SQL Server Express o Developer).
Visual Studio 2019 **no** es compatible (solo llega a .NET 5 / C# 9).

1. Revisa la cadena de conexión en `src/ConectaRH.Web/appsettings.json` (`ConnectionStrings:ConectaRH`). Por defecto usa LocalDB (`(localdb)\MSSQLLocalDB`); para otro servidor, p. ej. `Server=localhost\SQLEXPRESS;Database=ConectaRH;Trusted_Connection=True;TrustServerCertificate=True`.
2. Desde la carpeta del proyecto:
   ```
   dotnet restore
   dotnet run --project src/ConectaRH.Web
   ```
3. Al iniciar, la aplicación **crea la base de datos y las 8 tablas**, inserta los 3 roles y una cuenta de administrador.
   (Si prefieres crearlas a mano, ejecuta `database/ConectaRH.sql` en SSMS.)
4. Abre `https://localhost:7080`.

**Administrador inicial** (cámbialo en `appsettings.json`, sección `AdministradorInicial`):
`admin@conectarh.com` / `Admin12345`

### Visual Studio 2022 y 2026

`Directory.Build.props` (en la raíz) elige automáticamente framework y paquetes según el Visual Studio que abra la solución:

| IDE | Framework | EF Core (SQL Server) |
|---|---|---|
| Visual Studio 2022 | net8.0 | 8.0.10 |
| Visual Studio 2026 | net10.0 | 9.0.10 |

- Abre `ConectaRH.sln`, deja que VS restaure los paquetes (necesita nuget.org) y ejecuta el perfil `ConectaRH` (F5).
- Si el navegador advierte del certificado HTTPS: `dotnet dev-certs https --trust`.
- La versión de EF Core está en `Directory.Build.props` (propiedad `EfCoreVersion`). Para actualizarlas, edita ese archivo,
  no el administrador de NuGet. Todos los paquetes de EF deben tener la misma versión o NuGet mostrará el error NU1608.
- Las herramientas de EF (`Microsoft.EntityFrameworkCore.Tools` y `.Design`) ya están en `ConectaRH.Web`. En la Consola del Administrador de paquetes
  (proyecto predeterminado `ConectaRH.Data`): `Add-Migration Inicial` / `Update-Database`. Por CLI: `dotnet tool install --global dotnet-ef`.
- Para forzar un framework: `dotnet build -p:ConectaTfm=net8.0` (o `net10.0`).
- La aplicación usa `EnsureCreated()`; si más adelante usas migraciones, cambia esa línea de `Program.cs` por `db.Database.MigrateAsync()`.
- Si se trabaja en equipo con ambos IDE, los archivos `bin/` y `obj/` son distintos por framework (ya están en `.gitignore`).

## Base de datos (8 tablas, SQL Server, 3FN)

`rol`, `usuario`, `candidato`, `empresa`, `formacion_academica`, `experiencia_laboral`, `oferta_empleo`, `postulacion`,
con los tipos, claves foráneas, índices y restricciones UNIQUE del documento corregido
(correo único, un perfil por usuario, una postulación por candidato y oferta).
El administrador es un usuario con rol `administrador` (no hay tabla propia). Las contraseñas se guardan con hash BCrypt.

**Normalización a 3FN:** atributos atómicos (1FN); claves primarias simples `IDENTITY` (2FN); sin dependencias entre atributos no clave (3FN): el rol vive en `rol`, los datos de candidato y empresa en tablas propias, la formación y la experiencia en tablas hijas (sin grupos repetidos) y `postulacion` solo guarda claves más sus datos propios. El script documenta cada forma normal y agrega `CHECK` en los estados.
**Nota SQL Server:** `postulacion → candidato` es *NO ACTION* (SQL Server no admite dos rutas de cascada hacia `postulacion`); la aplicación borra las postulaciones del candidato antes de eliminarlo.

## Lógica de funcionamiento

Inicio → Iniciar sesión / Registro → según el rol:

- **Candidato:** Buscar empleos → Postularse (adjunta CV) → Consultar estado. Edita datos personales, formación y experiencia.
- **Empresa:** Publicar ofertas → Revisar candidatos (cambiar estado, observaciones, descargar CV).
- **Administrador:** Gestionar usuarios (activar/desactivar, crear), clientes, ofertas, roles y reportes.

## Pantallas ↔ plantillas

| Plantilla | Ruta |
|---|---|
| 1 Inicio | `/` |
| 2 Iniciar sesión | `/Cuenta/Login` |
| 3 Crear cuenta | `/Cuenta/Registro` |
| 4 Mi perfil (candidato) | `/Candidato/Perfil` |
| 5 Mi empresa | `/Empresa/MiEmpresa` |
| 6 Gestión de clientes | `/Admin/Clientes` |
| 7 Detalle de oferta | `/Ofertas/Detalle/{id}` |
| 8 Postular a oferta | `/Ofertas/Postular/{id}` |
| 9 Perfil de usuario | `/Admin/PerfilUsuario/{id}` |
| 10 Lista de usuarios | `/Admin/Usuarios` |
| 11 Roles y permisos | `/Admin/Roles` |
| 12 Configuración de la empresa | `/Admin/Configuracion` |

## Decisiones donde la plantilla y la base de datos no coinciden

- Se respetó la estructura de BD del documento, por eso **no** se agregaron columnas. Datos que aparecen en las plantillas pero no existen en la BD
  (tamaño de la empresa, sitio web, tipo de contrato, modalidad, salario) se sustituyeron por datos que sí existen (sector, teléfono, estado, fecha de cierre, publicación).
- El **mensaje adicional** de la postulación se guarda en `postulacion.observacion`; el **CV** se guarda como archivo en `App_Data/cv/{id_postulacion}.ext` (no es público).
- Plantilla 11: los roles son los tres de la BD; "Permisos" muestra la cantidad de usuarios y "Crear rol" está deshabilitado porque los permisos se aplican en código.
- Plantillas 9–12: el círculo con el número de plantilla se reemplazó por un icono.
- Los textos de las plantillas se copiaron tal cual (incluidos "Datod adicionales", "Registrase", "Correro Electrónico", "olvidastes", "3HD"); se pueden corregir en las vistas.
- En Plantilla 3 el botón dice "Crear cuenta" (la plantilla decía "Iniciar sesión") y el enlace inferior lleva a iniciar sesión.

## Cumplimiento de la rúbrica

| Criterio | Cómo se cumple |
|---|---|
| BD en SQL Server, 3FN | `database/ConectaRH.sql` (T-SQL) y `ConectaRhContext` con `UseSqlServer`. |
| 5 CRUD básicos | Formación académica y experiencia laboral (`/Candidato/Perfil`), oferta de empleo (`/Empresa/Inicio`, `/Admin/Ofertas`), usuario (`/Admin/Usuarios`) y rol (`/Admin/Roles`). Cada uno con crear, listar, editar y eliminar. |
| 3 formularios intermedios (2-3 tablas) | Postular a oferta (candidato + oferta + postulación + CV), publicar/editar oferta (empresa + oferta) y agregar/editar usuario (usuario + rol + perfil). |
| 3 formularios avanzados (4+ tablas) | Revisar postulación (postulación, candidato, usuario, formación, experiencia, oferta; cambia estado y observación), Mi perfil de candidato (candidato, usuario, formación, experiencia, postulaciones) y Perfil de usuario del administrador (usuario, rol, candidato/empresa, postulaciones u ofertas con editar y eliminar). |
| 10 reportes | `/Admin/Reportes`: 5 básicos y 5 avanzados, con filtro de fechas y exportación a CSV. |
| UI/UX | Plantillas 1-12, diseño por rol, iconos, filtros y confirmaciones de borrado. |
| Innovación | **Afinidad perfil–oferta**: porcentaje de coincidencia entre los requisitos de la oferta y el perfil del candidato, visible para el candidato al buscar empleo y para la empresa al revisar postulaciones (con los requisitos cubiertos y los faltantes). |
| MVP | Flujo completo: registro → perfil → buscar y postular con CV → revisión y estados → administración y reportes. |

### Los 10 reportes

Básicos: usuarios por rol, registros por mes, ofertas por estado, postulaciones por estado, empresas por sector.
Avanzados: ofertas más postuladas, desempeño por empresa (tasa de aceptación), candidatos por nivel académico, candidatos más activos, ofertas por vencer en 15 días.

### Reglas de borrado

Eliminar una oferta elimina sus postulaciones y los CV guardados. Eliminar un usuario elimina su perfil y su actividad; no se puede eliminar la propia cuenta ni al único administrador. Los roles del sistema (candidato, empresa, administrador) no se pueden renombrar ni eliminar, y un rol con usuarios asignados no se puede eliminar.
