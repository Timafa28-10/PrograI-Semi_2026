-- =====================================================================
-- ConectaRH - Base de datos SQL Server (8 tablas, 3FN)
-- La aplicación también crea estas tablas automáticamente al iniciar
-- (EnsureCreated); este script sirve para crearlas manualmente en SSMS.
--
-- Normalización (3FN):
--  * 1FN: todos los atributos son atómicos; no hay grupos repetidos
--         (formación y experiencia están en tablas propias, no en columnas del candidato).
--  * 2FN: todas las tablas usan clave primaria simple (IDENTITY); ningún atributo
--         depende de una parte de la clave.
--  * 3FN: ningún atributo no clave depende de otro atributo no clave. El rol vive en
--         la tabla rol (no se repite su descripción en usuario); la empresa y el candidato
--         tienen sus datos propios en tablas separadas de usuario; la postulación solo
--         guarda claves (candidato, oferta) y datos propios del hecho (fecha, estado).
-- =====================================================================
IF DB_ID(N'ConectaRH') IS NULL CREATE DATABASE ConectaRH;
GO
USE ConectaRH;
GO

CREATE TABLE rol (
    id_rol               INT IDENTITY(1,1) CONSTRAINT pk_rol PRIMARY KEY,
    nombre_rol           NVARCHAR(30)  NOT NULL,
    descripcion_permisos NVARCHAR(500) NOT NULL,
    CONSTRAINT uq_rol_nombre UNIQUE (nombre_rol)
);

CREATE TABLE usuario (
    id_usuario      INT IDENTITY(1,1) CONSTRAINT pk_usuario PRIMARY KEY,
    id_rol          INT           NOT NULL,
    nombre_usuario  NVARCHAR(100) NOT NULL,
    correo          NVARCHAR(150) NOT NULL,
    contrasena_hash NVARCHAR(255) NOT NULL,
    fecha_registro  DATETIME2     NOT NULL,
    estado          NVARCHAR(20)  NOT NULL,           -- activo | inactivo
    CONSTRAINT uq_usuario_correo UNIQUE (correo),
    CONSTRAINT ck_usuario_estado CHECK (estado IN (N'activo', N'inactivo')),
    CONSTRAINT fk_usuario_rol FOREIGN KEY (id_rol) REFERENCES rol (id_rol)
);
CREATE INDEX ix_usuario_rol ON usuario (id_rol);

CREATE TABLE candidato (
    id_candidato        INT IDENTITY(1,1) CONSTRAINT pk_candidato PRIMARY KEY,
    id_usuario          INT           NOT NULL,
    nombre_completo     NVARCHAR(150) NOT NULL,
    fecha_nacimiento    DATE          NULL,
    telefono            NVARCHAR(20)  NULL,
    direccion           NVARCHAR(200) NULL,
    resumen_profesional NVARCHAR(MAX) NULL,
    CONSTRAINT uq_candidato_usuario UNIQUE (id_usuario),
    CONSTRAINT fk_candidato_usuario FOREIGN KEY (id_usuario) REFERENCES usuario (id_usuario) ON DELETE CASCADE
);

CREATE TABLE empresa (
    id_empresa      INT IDENTITY(1,1) CONSTRAINT pk_empresa PRIMARY KEY,
    id_usuario      INT           NOT NULL,
    nombre_empresa  NVARCHAR(150) NOT NULL,
    sector          NVARCHAR(100) NULL,
    direccion       NVARCHAR(200) NULL,
    telefono        NVARCHAR(20)  NULL,
    descripcion     NVARCHAR(MAX) NULL,
    CONSTRAINT uq_empresa_usuario UNIQUE (id_usuario),
    CONSTRAINT fk_empresa_usuario FOREIGN KEY (id_usuario) REFERENCES usuario (id_usuario) ON DELETE CASCADE
);

CREATE TABLE formacion_academica (
    id_formacion    INT IDENTITY(1,1) CONSTRAINT pk_formacion PRIMARY KEY,
    id_candidato    INT           NOT NULL,
    nivel_academico NVARCHAR(100) NOT NULL,
    institucion     NVARCHAR(150) NOT NULL,
    fecha_inicio    DATE          NULL,
    fecha_fin       DATE          NULL,
    CONSTRAINT fk_formacion_candidato FOREIGN KEY (id_candidato) REFERENCES candidato (id_candidato) ON DELETE CASCADE
);
CREATE INDEX ix_formacion_candidato ON formacion_academica (id_candidato);

CREATE TABLE experiencia_laboral (
    id_experiencia   INT IDENTITY(1,1) CONSTRAINT pk_experiencia PRIMARY KEY,
    id_candidato     INT           NOT NULL,
    puesto           NVARCHAR(120) NOT NULL,
    empresa_anterior NVARCHAR(150) NOT NULL,
    fecha_inicio     DATE          NULL,
    fecha_fin        DATE          NULL,
    descripcion      NVARCHAR(MAX) NULL,
    CONSTRAINT fk_experiencia_candidato FOREIGN KEY (id_candidato) REFERENCES candidato (id_candidato) ON DELETE CASCADE
);
CREATE INDEX ix_experiencia_candidato ON experiencia_laboral (id_candidato);

CREATE TABLE oferta_empleo (
    id_oferta         INT IDENTITY(1,1) CONSTRAINT pk_oferta PRIMARY KEY,
    id_empresa        INT           NOT NULL,
    titulo            NVARCHAR(150) NOT NULL,
    descripcion       NVARCHAR(MAX) NOT NULL,
    requisitos        NVARCHAR(MAX) NOT NULL,
    ubicacion         NVARCHAR(150) NULL,
    fecha_publicacion DATETIME2     NOT NULL,
    fecha_cierre      DATE          NULL,
    estado            NVARCHAR(20)  NOT NULL,         -- publicada | pausada | cerrada
    CONSTRAINT ck_oferta_estado CHECK (estado IN (N'publicada', N'pausada', N'cerrada')),
    CONSTRAINT fk_oferta_empresa FOREIGN KEY (id_empresa) REFERENCES empresa (id_empresa) ON DELETE CASCADE
);
CREATE INDEX ix_oferta_empresa           ON oferta_empleo (id_empresa);
CREATE INDEX ix_oferta_titulo            ON oferta_empleo (titulo);
CREATE INDEX ix_oferta_fecha_publicacion ON oferta_empleo (fecha_publicacion);
CREATE INDEX ix_oferta_estado            ON oferta_empleo (estado);

-- Nota: postulacion→candidato es NO ACTION (SQL Server no permite dos rutas de cascada
-- usuario→candidato→postulacion y usuario→empresa→oferta→postulacion). La aplicación
-- borra las postulaciones del candidato antes de borrar al candidato/usuario.
CREATE TABLE postulacion (
    id_postulacion    INT IDENTITY(1,1) CONSTRAINT pk_postulacion PRIMARY KEY,
    id_candidato      INT           NOT NULL,
    id_oferta         INT           NOT NULL,
    fecha_postulacion DATETIME2     NOT NULL,
    estado            NVARCHAR(20)  NOT NULL,         -- pendiente | en revisión | aceptada | rechazada
    observacion       NVARCHAR(500) NULL,
    CONSTRAINT uq_postulacion_candidato_oferta UNIQUE (id_candidato, id_oferta),
    CONSTRAINT ck_postulacion_estado CHECK (estado IN (N'pendiente', N'en revisión', N'aceptada', N'rechazada')),
    CONSTRAINT fk_postulacion_candidato FOREIGN KEY (id_candidato) REFERENCES candidato (id_candidato),
    CONSTRAINT fk_postulacion_oferta    FOREIGN KEY (id_oferta)    REFERENCES oferta_empleo (id_oferta) ON DELETE CASCADE
);
CREATE INDEX ix_postulacion_candidato ON postulacion (id_candidato);
CREATE INDEX ix_postulacion_oferta    ON postulacion (id_oferta);

-- Roles base (la aplicación también los crea al iniciar si no existen)
INSERT INTO rol (nombre_rol, descripcion_permisos) VALUES
(N'candidato',     N'Crear y editar su perfil, formación académica y experiencia laboral; consultar ofertas, postularse y consultar el estado de sus postulaciones.'),
(N'empresa',       N'Registrar su empresa, publicar y administrar ofertas de empleo, y revisar los perfiles de las personas postuladas.'),
(N'administrador', N'Acceso completo: gestionar usuarios, empresas, ofertas de empleo y roles de la plataforma.');
GO
