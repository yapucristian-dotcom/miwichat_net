--
-- PostgreSQL database dump
--


-- Dumped from database version 18.4
-- Dumped by pg_dump version 18.4

SET statement_timeout = 0;
SET lock_timeout = 0;
SET idle_in_transaction_session_timeout = 0;
SET transaction_timeout = 0;
SET client_encoding = 'UTF8';
SET standard_conforming_strings = on;
SELECT pg_catalog.set_config('search_path', '', false);
SET check_function_bodies = false;
SET xmloption = content;
SET client_min_messages = warning;
SET row_security = off;

--
-- Name: citext; Type: EXTENSION; Schema: -; Owner: -
--

CREATE EXTENSION IF NOT EXISTS citext WITH SCHEMA public;


--
-- Name: EXTENSION citext; Type: COMMENT; Schema: -; Owner: -
--

COMMENT ON EXTENSION citext IS 'data type for case-insensitive character strings';


--
-- Name: pg_trgm; Type: EXTENSION; Schema: -; Owner: -
--

CREATE EXTENSION IF NOT EXISTS pg_trgm WITH SCHEMA public;


--
-- Name: EXTENSION pg_trgm; Type: COMMENT; Schema: -; Owner: -
--

COMMENT ON EXTENSION pg_trgm IS 'text similarity measurement and index searching based on trigrams';


--
-- Name: postgis; Type: EXTENSION; Schema: -; Owner: -
--

CREATE EXTENSION IF NOT EXISTS postgis WITH SCHEMA public;


--
-- Name: EXTENSION postgis; Type: COMMENT; Schema: -; Owner: -
--

COMMENT ON EXTENSION postgis IS 'PostGIS geometry and geography spatial types and functions';


--
-- Name: continente_pais; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.continente_pais AS ENUM (
    'africa',
    'america',
    'asia',
    'europa',
    'oceania',
    'antartida'
);


--
-- Name: estado_amistad; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.estado_amistad AS ENUM (
    'pendiente',
    'aceptada',
    'rechazada',
    'bloqueada'
);


--
-- Name: estado_reporte; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.estado_reporte AS ENUM (
    'pendiente',
    'en_revision',
    'resuelto',
    'rechazado'
);


--
-- Name: estado_sala_crazycat; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.estado_sala_crazycat AS ENUM (
    'esperando',
    'en_juego',
    'terminada'
);


--
-- Name: estado_usuario; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.estado_usuario AS ENUM (
    'activo',
    'inactivo',
    'suspendido',
    'baneado',
    'pendiente_verificacion'
);


--
-- Name: genero_usuario; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.genero_usuario AS ENUM (
    'masculino',
    'femenino',
    'no_binario',
    'otro',
    'prefiero_no_decir'
);


--
-- Name: modo_privacidad; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.modo_privacidad AS ENUM (
    'publico',
    'amigos',
    'privado'
);


--
-- Name: nivel_idioma; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.nivel_idioma AS ENUM (
    'basico',
    'intermedio',
    'avanzado',
    'nativo'
);


--
-- Name: permiso_contenido; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.permiso_contenido AS ENUM (
    'todos',
    'solo_amigos',
    'conversacion_existente',
    'nadie'
);


--
-- Name: plataforma_dispositivo; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.plataforma_dispositivo AS ENUM (
    'android',
    'ios',
    'web'
);


--
-- Name: proveedor_autenticacion; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.proveedor_autenticacion AS ENUM (
    'local',
    'google',
    'apple'
);


--
-- Name: rol_miembro_sala; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.rol_miembro_sala AS ENUM (
    'creador',
    'administrador',
    'miembro'
);


--
-- Name: rol_participante; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.rol_participante AS ENUM (
    'miembro',
    'administrador',
    'creador'
);


--
-- Name: rol_usuario; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.rol_usuario AS ENUM (
    'usuario',
    'moderador',
    'administrador'
);


--
-- Name: tipo_conversacion; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.tipo_conversacion AS ENUM (
    'privada',
    'grupo',
    'sala'
);


--
-- Name: tipo_mensaje; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.tipo_mensaje AS ENUM (
    'texto',
    'imagen',
    'video',
    'audio',
    'archivo',
    'ubicacion',
    'sistema'
);


--
-- Name: tipo_notificacion; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.tipo_notificacion AS ENUM (
    'nuevo_mensaje',
    'solicitud_amistad',
    'solicitud_aceptada',
    'invitacion_sala',
    'usuario_nuevo',
    'sistema'
);


--
-- Name: tipo_reporte; Type: TYPE; Schema: public; Owner: -
--

CREATE TYPE public.tipo_reporte AS ENUM (
    'spam',
    'acoso',
    'contenido_inapropiado',
    'cuenta_falsa',
    'suplantacion',
    'fraude',
    'otro'
);


--
-- Name: fn_inicializar_usuario(); Type: FUNCTION; Schema: public; Owner: -
--

CREATE FUNCTION public.fn_inicializar_usuario() RETURNS trigger
    LANGUAGE plpgsql
    AS $$
BEGIN
    INSERT INTO perfiles_usuario (usuario_id, nombre_mostrar)
    VALUES (NEW.id, NEW.nombre_usuario);

    INSERT INTO preferencias_usuario (usuario_id)
    VALUES (NEW.id);

    RETURN NEW;
END;
$$;


--
-- Name: fn_set_actualizado_at(); Type: FUNCTION; Schema: public; Owner: -
--

CREATE FUNCTION public.fn_set_actualizado_at() RETURNS trigger
    LANGUAGE plpgsql
    AS $$
BEGIN
    NEW.actualizado_at = CURRENT_TIMESTAMP;
    RETURN NEW;
END;
$$;


--
-- Name: fn_sincronizar_punto_geografico(); Type: FUNCTION; Schema: public; Owner: -
--

CREATE FUNCTION public.fn_sincronizar_punto_geografico() RETURNS trigger
    LANGUAGE plpgsql
    AS $$
BEGIN
    IF NEW.latitud IS NOT NULL AND NEW.longitud IS NOT NULL THEN
        NEW.ubicacion := ST_SetSRID(
            ST_MakePoint(NEW.longitud, NEW.latitud),
            4326
        )::geography;
    ELSE
        NEW.ubicacion := NULL;
    END IF;
    RETURN NEW;
END;
$$;


--
-- Name: fn_validar_ciudad_de_pais(); Type: FUNCTION; Schema: public; Owner: -
--

CREATE FUNCTION public.fn_validar_ciudad_de_pais() RETURNS trigger
    LANGUAGE plpgsql
    AS $$
DECLARE
    v_pais_id BIGINT;
BEGIN
    IF NEW.ciudad_id IS NULL THEN
        RETURN NEW;
    END IF;

    IF NEW.pais_id IS NULL THEN
        RAISE EXCEPTION 'pais_id es obligatorio cuando se indica ciudad_id';
    END IF;

    SELECT c.pais_id INTO v_pais_id
    FROM ciudades c
    WHERE c.id = NEW.ciudad_id;

    IF v_pais_id IS NULL THEN
        RAISE EXCEPTION 'ciudad_id % no existe', NEW.ciudad_id;
    END IF;

    IF v_pais_id <> NEW.pais_id THEN
        RAISE EXCEPTION 'La ciudad % no pertenece al pais %', NEW.ciudad_id, NEW.pais_id;
    END IF;

    RETURN NEW;
END;
$$;


SET default_tablespace = '';

SET default_table_access_method = heap;

--
-- Name: amistades; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.amistades (
    id bigint NOT NULL,
    solicitante_id bigint NOT NULL,
    receptor_id bigint NOT NULL,
    estado public.estado_amistad DEFAULT 'pendiente'::public.estado_amistad NOT NULL,
    respondido_at timestamp with time zone,
    creado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    CONSTRAINT chk_amistades_distintos CHECK ((solicitante_id <> receptor_id))
);


--
-- Name: amistades_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.amistades ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.amistades_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: bloqueos; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.bloqueos (
    id bigint NOT NULL,
    bloqueador_id bigint NOT NULL,
    bloqueado_id bigint NOT NULL,
    motivo character varying(255),
    creado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    CONSTRAINT chk_bloqueos_distintos CHECK ((bloqueador_id <> bloqueado_id))
);


--
-- Name: bloqueos_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.bloqueos ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.bloqueos_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: ciudades; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.ciudades (
    id bigint NOT NULL,
    pais_id bigint NOT NULL,
    nombre character varying(120) NOT NULL,
    codigo character varying(32),
    latitud numeric(9,6),
    longitud numeric(9,6),
    ubicacion public.geography(Point,4326),
    activo boolean DEFAULT true NOT NULL,
    creado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    CONSTRAINT chk_ciudades_latitud CHECK (((latitud IS NULL) OR ((latitud >= ('-90'::integer)::numeric) AND (latitud <= (90)::numeric)))),
    CONSTRAINT chk_ciudades_longitud CHECK (((longitud IS NULL) OR ((longitud >= ('-180'::integer)::numeric) AND (longitud <= (180)::numeric))))
);


--
-- Name: ciudades_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.ciudades ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.ciudades_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: codigos_otp; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.codigos_otp (
    id bigint NOT NULL,
    correo_electronico character varying(255) NOT NULL,
    proposito character varying(40) NOT NULL,
    codigo_hash character varying(255) NOT NULL,
    expira_at timestamp(0) with time zone NOT NULL,
    usado_at timestamp(0) with time zone,
    creado_at timestamp(0) with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    CONSTRAINT chk_codigos_otp_proposito CHECK (((proposito)::text = ANY ((ARRAY['verificar_correo'::character varying, 'recuperar_contrasena'::character varying])::text[])))
);


--
-- Name: codigos_otp_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.codigos_otp_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: codigos_otp_id_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.codigos_otp_id_seq OWNED BY public.codigos_otp.id;


--
-- Name: conversaciones; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.conversaciones (
    id bigint NOT NULL,
    tipo public.tipo_conversacion NOT NULL,
    titulo character varying(120),
    imagen_url text,
    sala_id bigint,
    clave_privada character varying(64),
    ultimo_mensaje_id bigint,
    ultimo_mensaje_at timestamp with time zone,
    creado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    CONSTRAINT chk_conversaciones_tipo CHECK ((((tipo = 'privada'::public.tipo_conversacion) AND (clave_privada IS NOT NULL) AND (sala_id IS NULL)) OR ((tipo = 'grupo'::public.tipo_conversacion) AND (sala_id IS NULL)) OR ((tipo = 'sala'::public.tipo_conversacion) AND (sala_id IS NOT NULL))))
);


--
-- Name: conversaciones_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.conversaciones ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.conversaciones_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: dispositivos_usuario; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.dispositivos_usuario (
    id bigint NOT NULL,
    usuario_id bigint NOT NULL,
    token_notificacion text NOT NULL,
    plataforma public.plataforma_dispositivo NOT NULL,
    modelo character varying(120),
    version_app character varying(32),
    activo boolean DEFAULT true NOT NULL,
    ultimo_acceso_at timestamp with time zone,
    creado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);


--
-- Name: dispositivos_usuario_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.dispositivos_usuario ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.dispositivos_usuario_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: failed_jobs; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.failed_jobs (
    id bigint NOT NULL,
    uuid uuid NOT NULL,
    connection text NOT NULL,
    queue text NOT NULL,
    payload text NOT NULL,
    exception text NOT NULL,
    failed_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);


--
-- Name: failed_jobs_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.failed_jobs ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.failed_jobs_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: fotos_usuario; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.fotos_usuario (
    id bigint NOT NULL,
    usuario_id bigint NOT NULL,
    url text NOT NULL,
    miniatura_url text,
    disco character varying(32) DEFAULT 'local'::character varying NOT NULL,
    ruta_almacenamiento text,
    mime_type character varying(120),
    tamano_bytes bigint,
    es_principal boolean DEFAULT false NOT NULL,
    orden smallint DEFAULT 0 NOT NULL,
    creado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    eliminado_at timestamp with time zone,
    CONSTRAINT chk_fotos_tamano CHECK (((tamano_bytes IS NULL) OR (tamano_bytes > 0)))
);


--
-- Name: fotos_usuario_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.fotos_usuario ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.fotos_usuario_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: idiomas; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.idiomas (
    id bigint NOT NULL,
    codigo character varying(8) NOT NULL,
    nombre character varying(80) NOT NULL,
    nombre_nativo character varying(80) NOT NULL,
    activo boolean DEFAULT true NOT NULL,
    creado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);


--
-- Name: idiomas_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.idiomas ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.idiomas_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: intereses; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.intereses (
    id bigint NOT NULL,
    codigo character varying(40) NOT NULL,
    nombre character varying(80) NOT NULL,
    emoji character varying(16),
    activo boolean DEFAULT true NOT NULL,
    creado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);


--
-- Name: intereses_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.intereses ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.intereses_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: lecturas_mensaje; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.lecturas_mensaje (
    id bigint NOT NULL,
    mensaje_id bigint NOT NULL,
    usuario_id bigint NOT NULL,
    leido_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);


--
-- Name: lecturas_mensaje_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.lecturas_mensaje ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.lecturas_mensaje_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: mensajes; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.mensajes (
    id bigint NOT NULL,
    conversacion_id bigint NOT NULL,
    usuario_id bigint,
    tipo public.tipo_mensaje DEFAULT 'texto'::public.tipo_mensaje NOT NULL,
    contenido text,
    archivo_url text,
    miniatura_url text,
    nombre_archivo character varying(255),
    mime_type character varying(120),
    tamano_bytes bigint,
    disco character varying(32) DEFAULT 'local'::character varying NOT NULL,
    ruta_almacenamiento text,
    duracion_segundos integer,
    ancho_px integer,
    alto_px integer,
    latitud numeric(9,6),
    longitud numeric(9,6),
    mensaje_responde_id bigint,
    metadatos jsonb DEFAULT '{}'::jsonb NOT NULL,
    editado boolean DEFAULT false NOT NULL,
    editado_at timestamp with time zone,
    eliminado boolean DEFAULT false NOT NULL,
    eliminado_at timestamp with time zone,
    creado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    CONSTRAINT chk_mensajes_autor CHECK (((tipo = 'sistema'::public.tipo_mensaje) OR (usuario_id IS NOT NULL))),
    CONSTRAINT chk_mensajes_contenido CHECK ((((tipo = 'texto'::public.tipo_mensaje) AND (contenido IS NOT NULL) AND (length(btrim(contenido)) > 0)) OR ((tipo = ANY (ARRAY['imagen'::public.tipo_mensaje, 'video'::public.tipo_mensaje, 'audio'::public.tipo_mensaje, 'archivo'::public.tipo_mensaje])) AND (archivo_url IS NOT NULL)) OR ((tipo = 'ubicacion'::public.tipo_mensaje) AND (latitud IS NOT NULL) AND (longitud IS NOT NULL)) OR ((tipo = 'sistema'::public.tipo_mensaje) AND (contenido IS NOT NULL)))),
    CONSTRAINT chk_mensajes_latitud CHECK (((latitud IS NULL) OR ((latitud >= ('-90'::integer)::numeric) AND (latitud <= (90)::numeric)))),
    CONSTRAINT chk_mensajes_longitud CHECK (((longitud IS NULL) OR ((longitud >= ('-180'::integer)::numeric) AND (longitud <= (180)::numeric)))),
    CONSTRAINT chk_mensajes_tamano CHECK (((tamano_bytes IS NULL) OR ((tamano_bytes > 0) AND (tamano_bytes <= 524288000))))
);


--
-- Name: mensajes_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.mensajes ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.mensajes_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: miembros_sala; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.miembros_sala (
    id bigint NOT NULL,
    sala_id bigint NOT NULL,
    usuario_id bigint NOT NULL,
    rol public.rol_miembro_sala DEFAULT 'miembro'::public.rol_miembro_sala NOT NULL,
    silenciado boolean DEFAULT false NOT NULL,
    unido_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    salido_at timestamp with time zone,
    creado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);


--
-- Name: miembros_sala_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.miembros_sala ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.miembros_sala_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: migrations; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.migrations (
    id integer NOT NULL,
    migration character varying(255) NOT NULL,
    batch integer NOT NULL
);


--
-- Name: migrations_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.migrations_id_seq
    AS integer
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: migrations_id_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.migrations_id_seq OWNED BY public.migrations.id;


--
-- Name: notificaciones; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.notificaciones (
    id bigint NOT NULL,
    usuario_id bigint NOT NULL,
    tipo public.tipo_notificacion NOT NULL,
    titulo character varying(120) NOT NULL,
    cuerpo character varying(500),
    datos jsonb DEFAULT '{}'::jsonb NOT NULL,
    leida_at timestamp with time zone,
    creado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);


--
-- Name: notificaciones_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.notificaciones ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.notificaciones_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: paises; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.paises (
    id bigint NOT NULL,
    codigo_iso character varying(2) NOT NULL,
    codigo_iso3 character varying(3) NOT NULL,
    nombre character varying(120) NOT NULL,
    nombre_local character varying(120) NOT NULL,
    prefijo_telefonico character varying(8) NOT NULL,
    continente public.continente_pais NOT NULL,
    emoji_bandera character varying(16),
    activo boolean DEFAULT true NOT NULL,
    creado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    CONSTRAINT chk_paises_codigo_iso CHECK (((codigo_iso)::text = upper((codigo_iso)::text))),
    CONSTRAINT chk_paises_codigo_iso3 CHECK (((codigo_iso3)::text = upper((codigo_iso3)::text)))
);


--
-- Name: paises_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.paises ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.paises_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: palabras_dibujo; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.palabras_dibujo (
    id bigint NOT NULL,
    palabra character varying(40) NOT NULL,
    creado_at timestamp(0) with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp(0) with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);


--
-- Name: palabras_dibujo_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.palabras_dibujo_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: palabras_dibujo_id_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.palabras_dibujo_id_seq OWNED BY public.palabras_dibujo.id;


--
-- Name: participantes_conversacion; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.participantes_conversacion (
    id bigint NOT NULL,
    conversacion_id bigint NOT NULL,
    usuario_id bigint NOT NULL,
    rol public.rol_participante DEFAULT 'miembro'::public.rol_participante NOT NULL,
    silenciado boolean DEFAULT false NOT NULL,
    archivado boolean DEFAULT false NOT NULL,
    oculto boolean DEFAULT false NOT NULL,
    ultimo_mensaje_leido_id bigint,
    unido_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    salido_at timestamp with time zone,
    creado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);


--
-- Name: participantes_conversacion_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.participantes_conversacion ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.participantes_conversacion_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: participantes_crazycat; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.participantes_crazycat (
    id bigint NOT NULL,
    sala_id bigint NOT NULL,
    usuario_id bigint NOT NULL,
    equipo smallint NOT NULL,
    slot smallint NOT NULL,
    creado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    CONSTRAINT chk_participantes_crazycat_equipo CHECK ((equipo = ANY (ARRAY[0, 1]))),
    CONSTRAINT chk_participantes_crazycat_slot CHECK (((slot >= 0) AND (slot <= 7)))
);


--
-- Name: participantes_crazycat_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.participantes_crazycat ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.participantes_crazycat_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: participantes_dibujo; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.participantes_dibujo (
    id bigint NOT NULL,
    sala_id bigint NOT NULL,
    usuario_id bigint NOT NULL,
    creado_at timestamp(0) with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp(0) with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);


--
-- Name: participantes_dibujo_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.participantes_dibujo_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: participantes_dibujo_id_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.participantes_dibujo_id_seq OWNED BY public.participantes_dibujo.id;


--
-- Name: participantes_relampago; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.participantes_relampago (
    id bigint NOT NULL,
    sala_id bigint NOT NULL,
    usuario_id bigint NOT NULL,
    creado_at timestamp(0) with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp(0) with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);


--
-- Name: participantes_relampago_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.participantes_relampago_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: participantes_relampago_id_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.participantes_relampago_id_seq OWNED BY public.participantes_relampago.id;


--
-- Name: password_reset_tokens; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.password_reset_tokens (
    email character varying(255) NOT NULL,
    token character varying(255) NOT NULL,
    created_at timestamp with time zone
);


--
-- Name: perfiles_usuario; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.perfiles_usuario (
    id bigint NOT NULL,
    usuario_id bigint NOT NULL,
    nombre_mostrar character varying(80) NOT NULL,
    fecha_nacimiento date,
    genero public.genero_usuario,
    biografia character varying(500),
    foto_perfil_url text,
    pais_id bigint,
    ciudad_id bigint,
    mostrar_edad boolean DEFAULT true NOT NULL,
    mostrar_ciudad boolean DEFAULT true NOT NULL,
    onboarding_completo boolean DEFAULT false NOT NULL,
    creado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    CONSTRAINT chk_perfiles_nacimiento CHECK (((fecha_nacimiento IS NULL) OR ((fecha_nacimiento > '1900-01-01'::date) AND (fecha_nacimiento < '2015-01-01'::date))))
);


--
-- Name: perfiles_usuario_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.perfiles_usuario ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.perfiles_usuario_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: personal_access_tokens; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.personal_access_tokens (
    id bigint NOT NULL,
    tokenable_type character varying(255) NOT NULL,
    tokenable_id bigint NOT NULL,
    name text NOT NULL,
    token character varying(64) NOT NULL,
    abilities text,
    last_used_at timestamp with time zone,
    expires_at timestamp with time zone,
    created_at timestamp with time zone,
    updated_at timestamp with time zone
);


--
-- Name: personal_access_tokens_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.personal_access_tokens ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.personal_access_tokens_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: preferencias_usuario; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.preferencias_usuario (
    id bigint NOT NULL,
    usuario_id bigint NOT NULL,
    permitir_mensajes_desconocidos boolean DEFAULT true NOT NULL,
    permitir_imagenes boolean DEFAULT true NOT NULL,
    permitir_videos boolean DEFAULT true NOT NULL,
    permitir_audios boolean DEFAULT true NOT NULL,
    permitir_archivos boolean DEFAULT true NOT NULL,
    quien_puede_enviar_imagenes public.permiso_contenido DEFAULT 'todos'::public.permiso_contenido NOT NULL,
    quien_puede_enviar_videos public.permiso_contenido DEFAULT 'todos'::public.permiso_contenido NOT NULL,
    quien_puede_enviar_audios public.permiso_contenido DEFAULT 'todos'::public.permiso_contenido NOT NULL,
    quien_puede_enviar_archivos public.permiso_contenido DEFAULT 'todos'::public.permiso_contenido NOT NULL,
    mostrar_estado_online boolean DEFAULT true NOT NULL,
    mostrar_ultimo_visto boolean DEFAULT true NOT NULL,
    permitir_solicitudes_amistad boolean DEFAULT true NOT NULL,
    recibir_notificaciones boolean DEFAULT true NOT NULL,
    recibir_notificaciones_mensajes boolean DEFAULT true NOT NULL,
    recibir_notificaciones_amistades boolean DEFAULT true NOT NULL,
    modo_privacidad public.modo_privacidad DEFAULT 'publico'::public.modo_privacidad NOT NULL,
    mostrar_en_descubrimiento boolean DEFAULT true NOT NULL,
    mostrar_en_mapa boolean DEFAULT true NOT NULL,
    compartir_ubicacion boolean DEFAULT false NOT NULL,
    creado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);


--
-- Name: preferencias_usuario_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.preferencias_usuario ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.preferencias_usuario_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: preguntas_relampago; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.preguntas_relampago (
    id bigint NOT NULL,
    enunciado character varying(280) NOT NULL,
    opcion_a character varying(160) NOT NULL,
    opcion_b character varying(160) NOT NULL,
    opcion_c character varying(160) NOT NULL,
    opcion_d character varying(160) NOT NULL,
    correcta smallint DEFAULT '0'::smallint NOT NULL,
    ambito character varying(20) NOT NULL,
    idioma_codigo character varying(8),
    pais_codigo_iso character varying(2),
    creado_at timestamp(0) with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp(0) with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    CONSTRAINT chk_preguntas_relampago_ambito CHECK (((ambito)::text = ANY ((ARRAY['general'::character varying, 'idioma'::character varying, 'pais'::character varying])::text[]))),
    CONSTRAINT chk_preguntas_relampago_correcta CHECK (((correcta >= 0) AND (correcta <= 3)))
);


--
-- Name: preguntas_relampago_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.preguntas_relampago_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: preguntas_relampago_id_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.preguntas_relampago_id_seq OWNED BY public.preguntas_relampago.id;


--
-- Name: reportes; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.reportes (
    id bigint NOT NULL,
    reportante_id bigint NOT NULL,
    reportado_id bigint NOT NULL,
    mensaje_id bigint,
    sala_id bigint,
    tipo public.tipo_reporte NOT NULL,
    descripcion text,
    estado public.estado_reporte DEFAULT 'pendiente'::public.estado_reporte NOT NULL,
    revisor_id bigint,
    notas_revision text,
    resuelto_at timestamp with time zone,
    creado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    CONSTRAINT chk_reportes_distintos CHECK ((reportante_id <> reportado_id))
);


--
-- Name: reportes_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.reportes ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.reportes_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: salas; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.salas (
    id bigint NOT NULL,
    creador_id bigint NOT NULL,
    nombre character varying(80) NOT NULL,
    slug character varying(100) NOT NULL,
    descripcion character varying(500),
    imagen_url text,
    pais_id bigint,
    idioma_id bigint,
    interes_id bigint,
    limite_usuarios integer,
    es_publica boolean DEFAULT true NOT NULL,
    activa boolean DEFAULT true NOT NULL,
    creado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    CONSTRAINT chk_salas_limite CHECK (((limite_usuarios IS NULL) OR (limite_usuarios >= 2)))
);


--
-- Name: salas_crazycat; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.salas_crazycat (
    id bigint NOT NULL,
    anfitrion_id bigint NOT NULL,
    nombre character varying(80) NOT NULL,
    estado public.estado_sala_crazycat DEFAULT 'esperando'::public.estado_sala_crazycat NOT NULL,
    semilla bigint NOT NULL,
    iniciado_at timestamp with time zone,
    terminado_at timestamp with time zone,
    creado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);


--
-- Name: salas_crazycat_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.salas_crazycat ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.salas_crazycat_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: salas_dibujo; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.salas_dibujo (
    id bigint NOT NULL,
    anfitrion_id bigint NOT NULL,
    nombre character varying(80) NOT NULL,
    estado character varying(20) DEFAULT 'esperando'::character varying NOT NULL,
    rondas smallint DEFAULT '6'::smallint NOT NULL,
    iniciado_at timestamp(0) with time zone,
    terminado_at timestamp(0) with time zone,
    creado_at timestamp(0) with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp(0) with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    CONSTRAINT chk_salas_dibujo_estado CHECK (((estado)::text = ANY ((ARRAY['esperando'::character varying, 'en_juego'::character varying, 'terminada'::character varying])::text[]))),
    CONSTRAINT chk_salas_dibujo_rondas CHECK (((rondas >= 3) AND (rondas <= 12)))
);


--
-- Name: salas_dibujo_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.salas_dibujo_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: salas_dibujo_id_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.salas_dibujo_id_seq OWNED BY public.salas_dibujo.id;


--
-- Name: salas_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.salas ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.salas_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: salas_relampago; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.salas_relampago (
    id bigint NOT NULL,
    anfitrion_id bigint NOT NULL,
    nombre character varying(80) NOT NULL,
    estado character varying(20) DEFAULT 'esperando'::character varying NOT NULL,
    modo character varying(20) DEFAULT 'general'::character varying NOT NULL,
    idioma_id bigint,
    pais_id bigint,
    iniciado_at timestamp(0) with time zone,
    terminado_at timestamp(0) with time zone,
    creado_at timestamp(0) with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp(0) with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    CONSTRAINT chk_salas_relampago_estado CHECK (((estado)::text = ANY ((ARRAY['esperando'::character varying, 'en_juego'::character varying, 'terminada'::character varying])::text[]))),
    CONSTRAINT chk_salas_relampago_modo CHECK (((modo)::text = ANY ((ARRAY['general'::character varying, 'idioma'::character varying, 'pais'::character varying])::text[])))
);


--
-- Name: salas_relampago_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

CREATE SEQUENCE public.salas_relampago_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1;


--
-- Name: salas_relampago_id_seq; Type: SEQUENCE OWNED BY; Schema: public; Owner: -
--

ALTER SEQUENCE public.salas_relampago_id_seq OWNED BY public.salas_relampago.id;


--
-- Name: traducciones_mensaje; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.traducciones_mensaje (
    id bigint NOT NULL,
    mensaje_id bigint NOT NULL,
    idioma_id bigint NOT NULL,
    contenido text NOT NULL,
    proveedor character varying(40) DEFAULT 'pendiente'::character varying NOT NULL,
    creado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);


--
-- Name: traducciones_mensaje_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.traducciones_mensaje ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.traducciones_mensaje_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: ubicaciones_usuario; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.ubicaciones_usuario (
    id bigint NOT NULL,
    usuario_id bigint NOT NULL,
    pais_id bigint,
    ciudad_id bigint,
    latitud numeric(9,6),
    longitud numeric(9,6),
    ubicacion public.geography(Point,4326),
    precision_metros integer,
    visible boolean DEFAULT false NOT NULL,
    actualizada_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    creado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    CONSTRAINT chk_ubicaciones_latitud CHECK (((latitud IS NULL) OR ((latitud >= ('-90'::integer)::numeric) AND (latitud <= (90)::numeric)))),
    CONSTRAINT chk_ubicaciones_longitud CHECK (((longitud IS NULL) OR ((longitud >= ('-180'::integer)::numeric) AND (longitud <= (180)::numeric)))),
    CONSTRAINT chk_ubicaciones_precision CHECK (((precision_metros IS NULL) OR (precision_metros >= 0)))
);


--
-- Name: ubicaciones_usuario_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.ubicaciones_usuario ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.ubicaciones_usuario_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: usuarios; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.usuarios (
    id bigint NOT NULL,
    nombre_usuario public.citext NOT NULL,
    correo_electronico public.citext NOT NULL,
    contrasena character varying(255),
    proveedor_autenticacion public.proveedor_autenticacion DEFAULT 'local'::public.proveedor_autenticacion NOT NULL,
    identificador_proveedor character varying(191),
    rol public.rol_usuario DEFAULT 'usuario'::public.rol_usuario NOT NULL,
    estado public.estado_usuario DEFAULT 'activo'::public.estado_usuario NOT NULL,
    correo_verificado_at timestamp with time zone,
    ultimo_acceso_at timestamp with time zone,
    ultimo_visto_at timestamp with time zone,
    creado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    eliminado_at timestamp with time zone,
    CONSTRAINT chk_usuarios_contrasena_local CHECK (((proveedor_autenticacion <> 'local'::public.proveedor_autenticacion) OR (contrasena IS NOT NULL))),
    CONSTRAINT chk_usuarios_nombre CHECK ((nombre_usuario OPERATOR(public.~) '^[a-zA-Z0-9._]{3,30}$'::public.citext)),
    CONSTRAINT chk_usuarios_oauth CHECK (((proveedor_autenticacion = 'local'::public.proveedor_autenticacion) OR (identificador_proveedor IS NOT NULL)))
);


--
-- Name: usuarios_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.usuarios ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.usuarios_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: usuarios_idiomas; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.usuarios_idiomas (
    id bigint NOT NULL,
    usuario_id bigint NOT NULL,
    idioma_id bigint NOT NULL,
    nivel public.nivel_idioma DEFAULT 'basico'::public.nivel_idioma NOT NULL,
    es_principal boolean DEFAULT false NOT NULL,
    creado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL,
    actualizado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);


--
-- Name: usuarios_idiomas_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.usuarios_idiomas ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.usuarios_idiomas_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: usuarios_intereses; Type: TABLE; Schema: public; Owner: -
--

CREATE TABLE public.usuarios_intereses (
    id bigint NOT NULL,
    usuario_id bigint NOT NULL,
    interes_id bigint NOT NULL,
    creado_at timestamp with time zone DEFAULT CURRENT_TIMESTAMP NOT NULL
);


--
-- Name: usuarios_intereses_id_seq; Type: SEQUENCE; Schema: public; Owner: -
--

ALTER TABLE public.usuarios_intereses ALTER COLUMN id ADD GENERATED BY DEFAULT AS IDENTITY (
    SEQUENCE NAME public.usuarios_intereses_id_seq
    START WITH 1
    INCREMENT BY 1
    NO MINVALUE
    NO MAXVALUE
    CACHE 1
);


--
-- Name: vista_descubrimiento_usuarios; Type: VIEW; Schema: public; Owner: -
--

CREATE VIEW public.vista_descubrimiento_usuarios AS
 SELECT u.id AS usuario_id,
    u.nombre_usuario,
    u.ultimo_visto_at,
    pu.nombre_mostrar,
    pu.foto_perfil_url,
    pu.genero,
    pu.biografia,
    pu.pais_id,
    pu.ciudad_id,
    p.codigo_iso AS pais_codigo,
    p.nombre AS pais_nombre,
    c.nombre AS ciudad_nombre,
        CASE
            WHEN (pu.fecha_nacimiento IS NOT NULL) THEN (EXTRACT(year FROM age((CURRENT_DATE)::timestamp with time zone, (pu.fecha_nacimiento)::timestamp with time zone)))::integer
            ELSE NULL::integer
        END AS edad,
    uu.ubicacion
   FROM (((((public.usuarios u
     JOIN public.perfiles_usuario pu ON ((pu.usuario_id = u.id)))
     JOIN public.preferencias_usuario pref ON ((pref.usuario_id = u.id)))
     LEFT JOIN public.paises p ON ((p.id = pu.pais_id)))
     LEFT JOIN public.ciudades c ON ((c.id = pu.ciudad_id)))
     LEFT JOIN public.ubicaciones_usuario uu ON (((uu.usuario_id = u.id) AND (uu.visible = true))))
  WHERE ((u.eliminado_at IS NULL) AND (u.estado = 'activo'::public.estado_usuario) AND (pref.mostrar_en_descubrimiento = true) AND (pu.onboarding_completo = true));


--
-- Name: vista_estadisticas_pais; Type: VIEW; Schema: public; Owner: -
--

CREATE VIEW public.vista_estadisticas_pais AS
SELECT
    NULL::bigint AS pais_id,
    NULL::character varying(2) AS codigo_iso,
    NULL::character varying(3) AS codigo_iso3,
    NULL::character varying(120) AS nombre,
    NULL::character varying(120) AS nombre_local,
    NULL::public.continente_pais AS continente,
    NULL::character varying(16) AS emoji_bandera,
    NULL::bigint AS total_usuarios,
    NULL::bigint AS usuarios_recientes;


--
-- Name: vista_perfiles_publicos; Type: VIEW; Schema: public; Owner: -
--

CREATE VIEW public.vista_perfiles_publicos AS
 SELECT u.id AS usuario_id,
    u.nombre_usuario,
    u.estado,
    u.ultimo_visto_at,
    pu.nombre_mostrar,
    pu.biografia,
    pu.foto_perfil_url,
    pu.genero,
    pu.mostrar_edad,
    pu.mostrar_ciudad,
        CASE
            WHEN (pu.mostrar_edad AND (pu.fecha_nacimiento IS NOT NULL)) THEN (EXTRACT(year FROM age((CURRENT_DATE)::timestamp with time zone, (pu.fecha_nacimiento)::timestamp with time zone)))::integer
            ELSE NULL::integer
        END AS edad,
    pu.pais_id,
    p.codigo_iso AS pais_codigo,
    p.nombre AS pais_nombre,
    p.emoji_bandera,
        CASE
            WHEN pu.mostrar_ciudad THEN pu.ciudad_id
            ELSE NULL::bigint
        END AS ciudad_id,
        CASE
            WHEN pu.mostrar_ciudad THEN c.nombre
            ELSE NULL::character varying
        END AS ciudad_nombre,
    pref.mostrar_estado_online,
    pref.mostrar_ultimo_visto,
    pref.modo_privacidad,
    pref.mostrar_en_descubrimiento,
    pref.mostrar_en_mapa
   FROM ((((public.usuarios u
     JOIN public.perfiles_usuario pu ON ((pu.usuario_id = u.id)))
     JOIN public.preferencias_usuario pref ON ((pref.usuario_id = u.id)))
     LEFT JOIN public.paises p ON ((p.id = pu.pais_id)))
     LEFT JOIN public.ciudades c ON ((c.id = pu.ciudad_id)))
  WHERE ((u.eliminado_at IS NULL) AND (u.estado = 'activo'::public.estado_usuario));


--
-- Name: codigos_otp id; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.codigos_otp ALTER COLUMN id SET DEFAULT nextval('public.codigos_otp_id_seq'::regclass);


--
-- Name: migrations id; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.migrations ALTER COLUMN id SET DEFAULT nextval('public.migrations_id_seq'::regclass);


--
-- Name: palabras_dibujo id; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.palabras_dibujo ALTER COLUMN id SET DEFAULT nextval('public.palabras_dibujo_id_seq'::regclass);


--
-- Name: participantes_dibujo id; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.participantes_dibujo ALTER COLUMN id SET DEFAULT nextval('public.participantes_dibujo_id_seq'::regclass);


--
-- Name: participantes_relampago id; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.participantes_relampago ALTER COLUMN id SET DEFAULT nextval('public.participantes_relampago_id_seq'::regclass);


--
-- Name: preguntas_relampago id; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.preguntas_relampago ALTER COLUMN id SET DEFAULT nextval('public.preguntas_relampago_id_seq'::regclass);


--
-- Name: salas_dibujo id; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.salas_dibujo ALTER COLUMN id SET DEFAULT nextval('public.salas_dibujo_id_seq'::regclass);


--
-- Name: salas_relampago id; Type: DEFAULT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.salas_relampago ALTER COLUMN id SET DEFAULT nextval('public.salas_relampago_id_seq'::regclass);


--
-- Name: amistades amistades_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.amistades
    ADD CONSTRAINT amistades_pkey PRIMARY KEY (id);


--
-- Name: bloqueos bloqueos_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.bloqueos
    ADD CONSTRAINT bloqueos_pkey PRIMARY KEY (id);


--
-- Name: ciudades ciudades_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.ciudades
    ADD CONSTRAINT ciudades_pkey PRIMARY KEY (id);


--
-- Name: codigos_otp codigos_otp_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.codigos_otp
    ADD CONSTRAINT codigos_otp_pkey PRIMARY KEY (id);


--
-- Name: conversaciones conversaciones_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.conversaciones
    ADD CONSTRAINT conversaciones_pkey PRIMARY KEY (id);


--
-- Name: dispositivos_usuario dispositivos_usuario_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.dispositivos_usuario
    ADD CONSTRAINT dispositivos_usuario_pkey PRIMARY KEY (id);


--
-- Name: failed_jobs failed_jobs_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.failed_jobs
    ADD CONSTRAINT failed_jobs_pkey PRIMARY KEY (id);


--
-- Name: fotos_usuario fotos_usuario_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.fotos_usuario
    ADD CONSTRAINT fotos_usuario_pkey PRIMARY KEY (id);


--
-- Name: idiomas idiomas_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.idiomas
    ADD CONSTRAINT idiomas_pkey PRIMARY KEY (id);


--
-- Name: intereses intereses_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.intereses
    ADD CONSTRAINT intereses_pkey PRIMARY KEY (id);


--
-- Name: lecturas_mensaje lecturas_mensaje_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.lecturas_mensaje
    ADD CONSTRAINT lecturas_mensaje_pkey PRIMARY KEY (id);


--
-- Name: mensajes mensajes_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.mensajes
    ADD CONSTRAINT mensajes_pkey PRIMARY KEY (id);


--
-- Name: miembros_sala miembros_sala_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.miembros_sala
    ADD CONSTRAINT miembros_sala_pkey PRIMARY KEY (id);


--
-- Name: migrations migrations_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.migrations
    ADD CONSTRAINT migrations_pkey PRIMARY KEY (id);


--
-- Name: notificaciones notificaciones_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.notificaciones
    ADD CONSTRAINT notificaciones_pkey PRIMARY KEY (id);


--
-- Name: paises paises_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.paises
    ADD CONSTRAINT paises_pkey PRIMARY KEY (id);


--
-- Name: palabras_dibujo palabras_dibujo_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.palabras_dibujo
    ADD CONSTRAINT palabras_dibujo_pkey PRIMARY KEY (id);


--
-- Name: participantes_conversacion participantes_conversacion_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.participantes_conversacion
    ADD CONSTRAINT participantes_conversacion_pkey PRIMARY KEY (id);


--
-- Name: participantes_crazycat participantes_crazycat_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.participantes_crazycat
    ADD CONSTRAINT participantes_crazycat_pkey PRIMARY KEY (id);


--
-- Name: participantes_dibujo participantes_dibujo_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.participantes_dibujo
    ADD CONSTRAINT participantes_dibujo_pkey PRIMARY KEY (id);


--
-- Name: participantes_relampago participantes_relampago_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.participantes_relampago
    ADD CONSTRAINT participantes_relampago_pkey PRIMARY KEY (id);


--
-- Name: password_reset_tokens password_reset_tokens_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.password_reset_tokens
    ADD CONSTRAINT password_reset_tokens_pkey PRIMARY KEY (email);


--
-- Name: perfiles_usuario perfiles_usuario_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.perfiles_usuario
    ADD CONSTRAINT perfiles_usuario_pkey PRIMARY KEY (id);


--
-- Name: personal_access_tokens personal_access_tokens_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.personal_access_tokens
    ADD CONSTRAINT personal_access_tokens_pkey PRIMARY KEY (id);


--
-- Name: preferencias_usuario preferencias_usuario_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.preferencias_usuario
    ADD CONSTRAINT preferencias_usuario_pkey PRIMARY KEY (id);


--
-- Name: preguntas_relampago preguntas_relampago_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.preguntas_relampago
    ADD CONSTRAINT preguntas_relampago_pkey PRIMARY KEY (id);


--
-- Name: reportes reportes_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.reportes
    ADD CONSTRAINT reportes_pkey PRIMARY KEY (id);


--
-- Name: salas_crazycat salas_crazycat_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.salas_crazycat
    ADD CONSTRAINT salas_crazycat_pkey PRIMARY KEY (id);


--
-- Name: salas_dibujo salas_dibujo_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.salas_dibujo
    ADD CONSTRAINT salas_dibujo_pkey PRIMARY KEY (id);


--
-- Name: salas salas_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.salas
    ADD CONSTRAINT salas_pkey PRIMARY KEY (id);


--
-- Name: salas_relampago salas_relampago_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.salas_relampago
    ADD CONSTRAINT salas_relampago_pkey PRIMARY KEY (id);


--
-- Name: traducciones_mensaje traducciones_mensaje_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.traducciones_mensaje
    ADD CONSTRAINT traducciones_mensaje_pkey PRIMARY KEY (id);


--
-- Name: ubicaciones_usuario ubicaciones_usuario_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.ubicaciones_usuario
    ADD CONSTRAINT ubicaciones_usuario_pkey PRIMARY KEY (id);


--
-- Name: bloqueos uq_bloqueos_pareja; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.bloqueos
    ADD CONSTRAINT uq_bloqueos_pareja UNIQUE (bloqueador_id, bloqueado_id);


--
-- Name: ciudades uq_ciudades_pais_nombre; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.ciudades
    ADD CONSTRAINT uq_ciudades_pais_nombre UNIQUE (pais_id, nombre);


--
-- Name: conversaciones uq_conversaciones_clave_privada; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.conversaciones
    ADD CONSTRAINT uq_conversaciones_clave_privada UNIQUE (clave_privada);


--
-- Name: conversaciones uq_conversaciones_sala; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.conversaciones
    ADD CONSTRAINT uq_conversaciones_sala UNIQUE (sala_id);


--
-- Name: dispositivos_usuario uq_dispositivos_token; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.dispositivos_usuario
    ADD CONSTRAINT uq_dispositivos_token UNIQUE (token_notificacion);


--
-- Name: failed_jobs uq_failed_jobs_uuid; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.failed_jobs
    ADD CONSTRAINT uq_failed_jobs_uuid UNIQUE (uuid);


--
-- Name: idiomas uq_idiomas_codigo; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.idiomas
    ADD CONSTRAINT uq_idiomas_codigo UNIQUE (codigo);


--
-- Name: intereses uq_intereses_codigo; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.intereses
    ADD CONSTRAINT uq_intereses_codigo UNIQUE (codigo);


--
-- Name: lecturas_mensaje uq_lecturas_mensaje; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.lecturas_mensaje
    ADD CONSTRAINT uq_lecturas_mensaje UNIQUE (mensaje_id, usuario_id);


--
-- Name: miembros_sala uq_miembros_sala; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.miembros_sala
    ADD CONSTRAINT uq_miembros_sala UNIQUE (sala_id, usuario_id);


--
-- Name: paises uq_paises_codigo_iso; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.paises
    ADD CONSTRAINT uq_paises_codigo_iso UNIQUE (codigo_iso);


--
-- Name: paises uq_paises_codigo_iso3; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.paises
    ADD CONSTRAINT uq_paises_codigo_iso3 UNIQUE (codigo_iso3);


--
-- Name: palabras_dibujo uq_palabras_dibujo_palabra; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.palabras_dibujo
    ADD CONSTRAINT uq_palabras_dibujo_palabra UNIQUE (palabra);


--
-- Name: participantes_conversacion uq_participantes_conversacion; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.participantes_conversacion
    ADD CONSTRAINT uq_participantes_conversacion UNIQUE (conversacion_id, usuario_id);


--
-- Name: participantes_crazycat uq_participantes_crazycat_slot; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.participantes_crazycat
    ADD CONSTRAINT uq_participantes_crazycat_slot UNIQUE (sala_id, slot);


--
-- Name: participantes_crazycat uq_participantes_crazycat_usuario; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.participantes_crazycat
    ADD CONSTRAINT uq_participantes_crazycat_usuario UNIQUE (sala_id, usuario_id);


--
-- Name: participantes_dibujo uq_participantes_dibujo_usuario; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.participantes_dibujo
    ADD CONSTRAINT uq_participantes_dibujo_usuario UNIQUE (sala_id, usuario_id);


--
-- Name: participantes_relampago uq_participantes_relampago_usuario; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.participantes_relampago
    ADD CONSTRAINT uq_participantes_relampago_usuario UNIQUE (sala_id, usuario_id);


--
-- Name: perfiles_usuario uq_perfiles_usuario; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.perfiles_usuario
    ADD CONSTRAINT uq_perfiles_usuario UNIQUE (usuario_id);


--
-- Name: personal_access_tokens uq_personal_access_tokens_token; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.personal_access_tokens
    ADD CONSTRAINT uq_personal_access_tokens_token UNIQUE (token);


--
-- Name: preferencias_usuario uq_preferencias_usuario; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.preferencias_usuario
    ADD CONSTRAINT uq_preferencias_usuario UNIQUE (usuario_id);


--
-- Name: salas uq_salas_slug; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.salas
    ADD CONSTRAINT uq_salas_slug UNIQUE (slug);


--
-- Name: traducciones_mensaje uq_traducciones_mensaje; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.traducciones_mensaje
    ADD CONSTRAINT uq_traducciones_mensaje UNIQUE (mensaje_id, idioma_id);


--
-- Name: ubicaciones_usuario uq_ubicaciones_usuario; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.ubicaciones_usuario
    ADD CONSTRAINT uq_ubicaciones_usuario UNIQUE (usuario_id);


--
-- Name: usuarios_idiomas uq_usuarios_idiomas; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.usuarios_idiomas
    ADD CONSTRAINT uq_usuarios_idiomas UNIQUE (usuario_id, idioma_id);


--
-- Name: usuarios_intereses uq_usuarios_intereses; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.usuarios_intereses
    ADD CONSTRAINT uq_usuarios_intereses UNIQUE (usuario_id, interes_id);


--
-- Name: usuarios_idiomas usuarios_idiomas_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.usuarios_idiomas
    ADD CONSTRAINT usuarios_idiomas_pkey PRIMARY KEY (id);


--
-- Name: usuarios_intereses usuarios_intereses_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.usuarios_intereses
    ADD CONSTRAINT usuarios_intereses_pkey PRIMARY KEY (id);


--
-- Name: usuarios usuarios_pkey; Type: CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.usuarios
    ADD CONSTRAINT usuarios_pkey PRIMARY KEY (id);


--
-- Name: idx_amistades_receptor; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_amistades_receptor ON public.amistades USING btree (receptor_id, estado);


--
-- Name: idx_amistades_solicitante; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_amistades_solicitante ON public.amistades USING btree (solicitante_id, estado);


--
-- Name: idx_bloqueos_bloqueado; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_bloqueos_bloqueado ON public.bloqueos USING btree (bloqueado_id);


--
-- Name: idx_ciudades_nombre_trgm; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_ciudades_nombre_trgm ON public.ciudades USING gin (nombre public.gin_trgm_ops);


--
-- Name: idx_ciudades_pais; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_ciudades_pais ON public.ciudades USING btree (pais_id);


--
-- Name: idx_ciudades_ubicacion; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_ciudades_ubicacion ON public.ciudades USING gist (ubicacion);


--
-- Name: idx_codigos_otp_correo_proposito; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_codigos_otp_correo_proposito ON public.codigos_otp USING btree (correo_electronico, proposito);


--
-- Name: idx_conversaciones_tipo; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_conversaciones_tipo ON public.conversaciones USING btree (tipo);


--
-- Name: idx_conversaciones_ultimo_at; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_conversaciones_ultimo_at ON public.conversaciones USING btree (ultimo_mensaje_at DESC NULLS LAST);


--
-- Name: idx_dispositivos_usuario_activos; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_dispositivos_usuario_activos ON public.dispositivos_usuario USING btree (usuario_id) WHERE (activo = true);


--
-- Name: idx_fotos_usuario; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_fotos_usuario ON public.fotos_usuario USING btree (usuario_id, orden) WHERE (eliminado_at IS NULL);


--
-- Name: idx_lecturas_mensaje_usuario; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_lecturas_mensaje_usuario ON public.lecturas_mensaje USING btree (usuario_id, leido_at DESC);


--
-- Name: idx_mensajes_conversacion_activos; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_mensajes_conversacion_activos ON public.mensajes USING btree (conversacion_id, id DESC) WHERE (eliminado = false);


--
-- Name: idx_mensajes_conversacion_creado; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_mensajes_conversacion_creado ON public.mensajes USING btree (conversacion_id, creado_at DESC, id DESC);


--
-- Name: idx_mensajes_responde; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_mensajes_responde ON public.mensajes USING btree (mensaje_responde_id) WHERE (mensaje_responde_id IS NOT NULL);


--
-- Name: idx_mensajes_usuario; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_mensajes_usuario ON public.mensajes USING btree (usuario_id, creado_at DESC);


--
-- Name: idx_miembros_sala_usuario; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_miembros_sala_usuario ON public.miembros_sala USING btree (usuario_id);


--
-- Name: idx_notificaciones_no_leidas; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_notificaciones_no_leidas ON public.notificaciones USING btree (usuario_id) WHERE (leida_at IS NULL);


--
-- Name: idx_notificaciones_usuario; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_notificaciones_usuario ON public.notificaciones USING btree (usuario_id, creado_at DESC);


--
-- Name: idx_participantes_crazycat_usuario; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_participantes_crazycat_usuario ON public.participantes_crazycat USING btree (usuario_id);


--
-- Name: idx_participantes_dibujo_usuario; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_participantes_dibujo_usuario ON public.participantes_dibujo USING btree (usuario_id);


--
-- Name: idx_participantes_relampago_usuario; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_participantes_relampago_usuario ON public.participantes_relampago USING btree (usuario_id);


--
-- Name: idx_participantes_usuario; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_participantes_usuario ON public.participantes_conversacion USING btree (usuario_id) WHERE (salido_at IS NULL);


--
-- Name: idx_perfiles_ciudad; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_perfiles_ciudad ON public.perfiles_usuario USING btree (ciudad_id);


--
-- Name: idx_perfiles_nacimiento; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_perfiles_nacimiento ON public.perfiles_usuario USING btree (fecha_nacimiento);


--
-- Name: idx_perfiles_nombre_trgm; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_perfiles_nombre_trgm ON public.perfiles_usuario USING gin (nombre_mostrar public.gin_trgm_ops);


--
-- Name: idx_perfiles_pais; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_perfiles_pais ON public.perfiles_usuario USING btree (pais_id);


--
-- Name: idx_perfiles_pais_ciudad; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_perfiles_pais_ciudad ON public.perfiles_usuario USING btree (pais_id, ciudad_id);


--
-- Name: idx_personal_access_tokens_morph; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_personal_access_tokens_morph ON public.personal_access_tokens USING btree (tokenable_type, tokenable_id);


--
-- Name: idx_preguntas_relampago_idioma; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_preguntas_relampago_idioma ON public.preguntas_relampago USING btree (ambito, idioma_codigo);


--
-- Name: idx_preguntas_relampago_pais; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_preguntas_relampago_pais ON public.preguntas_relampago USING btree (ambito, pais_codigo_iso);


--
-- Name: idx_reportes_estado; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_reportes_estado ON public.reportes USING btree (estado, creado_at DESC);


--
-- Name: idx_reportes_reportado; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_reportes_reportado ON public.reportes USING btree (reportado_id);


--
-- Name: idx_salas_crazycat_anfitrion; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_salas_crazycat_anfitrion ON public.salas_crazycat USING btree (anfitrion_id);


--
-- Name: idx_salas_crazycat_estado; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_salas_crazycat_estado ON public.salas_crazycat USING btree (estado, creado_at DESC);


--
-- Name: idx_salas_dibujo_anfitrion; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_salas_dibujo_anfitrion ON public.salas_dibujo USING btree (anfitrion_id);


--
-- Name: idx_salas_dibujo_estado; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_salas_dibujo_estado ON public.salas_dibujo USING btree (estado, creado_at);


--
-- Name: idx_salas_idioma; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_salas_idioma ON public.salas USING btree (idioma_id);


--
-- Name: idx_salas_pais; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_salas_pais ON public.salas USING btree (pais_id);


--
-- Name: idx_salas_publicas; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_salas_publicas ON public.salas USING btree (activa, es_publica) WHERE (activa = true);


--
-- Name: idx_salas_relampago_anfitrion; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_salas_relampago_anfitrion ON public.salas_relampago USING btree (anfitrion_id);


--
-- Name: idx_salas_relampago_estado; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_salas_relampago_estado ON public.salas_relampago USING btree (estado, creado_at);


--
-- Name: idx_ubicaciones_usuario_geo; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_ubicaciones_usuario_geo ON public.ubicaciones_usuario USING gist (ubicacion);


--
-- Name: idx_ubicaciones_usuario_visible; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_ubicaciones_usuario_visible ON public.ubicaciones_usuario USING gist (ubicacion) WHERE ((visible = true) AND (ubicacion IS NOT NULL));


--
-- Name: idx_usuarios_estado; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_usuarios_estado ON public.usuarios USING btree (estado) WHERE (eliminado_at IS NULL);


--
-- Name: idx_usuarios_idiomas_idioma; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_usuarios_idiomas_idioma ON public.usuarios_idiomas USING btree (idioma_id, usuario_id);


--
-- Name: idx_usuarios_intereses_interes; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_usuarios_intereses_interes ON public.usuarios_intereses USING btree (interes_id, usuario_id);


--
-- Name: idx_usuarios_ultimo_visto; Type: INDEX; Schema: public; Owner: -
--

CREATE INDEX idx_usuarios_ultimo_visto ON public.usuarios USING btree (ultimo_visto_at DESC) WHERE ((eliminado_at IS NULL) AND (estado = 'activo'::public.estado_usuario));


--
-- Name: uq_amistades_pareja; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX uq_amistades_pareja ON public.amistades USING btree (LEAST(solicitante_id, receptor_id), GREATEST(solicitante_id, receptor_id));


--
-- Name: uq_fotos_usuario_principal; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX uq_fotos_usuario_principal ON public.fotos_usuario USING btree (usuario_id) WHERE ((es_principal = true) AND (eliminado_at IS NULL));


--
-- Name: uq_usuarios_correo_activo; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX uq_usuarios_correo_activo ON public.usuarios USING btree (correo_electronico) WHERE (eliminado_at IS NULL);


--
-- Name: uq_usuarios_idioma_principal; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX uq_usuarios_idioma_principal ON public.usuarios_idiomas USING btree (usuario_id) WHERE (es_principal = true);


--
-- Name: uq_usuarios_nombre_activo; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX uq_usuarios_nombre_activo ON public.usuarios USING btree (nombre_usuario) WHERE (eliminado_at IS NULL);


--
-- Name: uq_usuarios_proveedor; Type: INDEX; Schema: public; Owner: -
--

CREATE UNIQUE INDEX uq_usuarios_proveedor ON public.usuarios USING btree (proveedor_autenticacion, identificador_proveedor) WHERE ((identificador_proveedor IS NOT NULL) AND (eliminado_at IS NULL));


--
-- Name: vista_estadisticas_pais _RETURN; Type: RULE; Schema: public; Owner: -
--

CREATE OR REPLACE VIEW public.vista_estadisticas_pais AS
 SELECT p.id AS pais_id,
    p.codigo_iso,
    p.codigo_iso3,
    p.nombre,
    p.nombre_local,
    p.continente,
    p.emoji_bandera,
    count(pu.usuario_id) FILTER (WHERE ((u.eliminado_at IS NULL) AND (u.estado = 'activo'::public.estado_usuario))) AS total_usuarios,
    count(pu.usuario_id) FILTER (WHERE ((u.eliminado_at IS NULL) AND (u.estado = 'activo'::public.estado_usuario) AND (u.ultimo_visto_at >= (CURRENT_TIMESTAMP - '00:05:00'::interval)))) AS usuarios_recientes
   FROM ((public.paises p
     LEFT JOIN public.perfiles_usuario pu ON ((pu.pais_id = p.id)))
     LEFT JOIN public.usuarios u ON ((u.id = pu.usuario_id)))
  WHERE (p.activo = true)
  GROUP BY p.id;


--
-- Name: amistades trg_amistades_actualizado; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_amistades_actualizado BEFORE UPDATE ON public.amistades FOR EACH ROW EXECUTE FUNCTION public.fn_set_actualizado_at();


--
-- Name: bloqueos trg_bloqueos_actualizado; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_bloqueos_actualizado BEFORE UPDATE ON public.bloqueos FOR EACH ROW EXECUTE FUNCTION public.fn_set_actualizado_at();


--
-- Name: ciudades trg_ciudades_actualizado; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_ciudades_actualizado BEFORE UPDATE ON public.ciudades FOR EACH ROW EXECUTE FUNCTION public.fn_set_actualizado_at();


--
-- Name: ciudades trg_ciudades_ubicacion; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_ciudades_ubicacion BEFORE INSERT OR UPDATE OF latitud, longitud ON public.ciudades FOR EACH ROW EXECUTE FUNCTION public.fn_sincronizar_punto_geografico();


--
-- Name: conversaciones trg_conversaciones_actualizado; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_conversaciones_actualizado BEFORE UPDATE ON public.conversaciones FOR EACH ROW EXECUTE FUNCTION public.fn_set_actualizado_at();


--
-- Name: dispositivos_usuario trg_dispositivos_actualizado; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_dispositivos_actualizado BEFORE UPDATE ON public.dispositivos_usuario FOR EACH ROW EXECUTE FUNCTION public.fn_set_actualizado_at();


--
-- Name: fotos_usuario trg_fotos_actualizado; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_fotos_actualizado BEFORE UPDATE ON public.fotos_usuario FOR EACH ROW EXECUTE FUNCTION public.fn_set_actualizado_at();


--
-- Name: idiomas trg_idiomas_actualizado; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_idiomas_actualizado BEFORE UPDATE ON public.idiomas FOR EACH ROW EXECUTE FUNCTION public.fn_set_actualizado_at();


--
-- Name: intereses trg_intereses_actualizado; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_intereses_actualizado BEFORE UPDATE ON public.intereses FOR EACH ROW EXECUTE FUNCTION public.fn_set_actualizado_at();


--
-- Name: mensajes trg_mensajes_actualizado; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_mensajes_actualizado BEFORE UPDATE ON public.mensajes FOR EACH ROW EXECUTE FUNCTION public.fn_set_actualizado_at();


--
-- Name: miembros_sala trg_miembros_sala_actualizado; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_miembros_sala_actualizado BEFORE UPDATE ON public.miembros_sala FOR EACH ROW EXECUTE FUNCTION public.fn_set_actualizado_at();


--
-- Name: notificaciones trg_notificaciones_actualizado; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_notificaciones_actualizado BEFORE UPDATE ON public.notificaciones FOR EACH ROW EXECUTE FUNCTION public.fn_set_actualizado_at();


--
-- Name: paises trg_paises_actualizado; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_paises_actualizado BEFORE UPDATE ON public.paises FOR EACH ROW EXECUTE FUNCTION public.fn_set_actualizado_at();


--
-- Name: participantes_conversacion trg_participantes_actualizado; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_participantes_actualizado BEFORE UPDATE ON public.participantes_conversacion FOR EACH ROW EXECUTE FUNCTION public.fn_set_actualizado_at();


--
-- Name: perfiles_usuario trg_perfiles_actualizado; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_perfiles_actualizado BEFORE UPDATE ON public.perfiles_usuario FOR EACH ROW EXECUTE FUNCTION public.fn_set_actualizado_at();


--
-- Name: perfiles_usuario trg_perfiles_ciudad_pais; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_perfiles_ciudad_pais BEFORE INSERT OR UPDATE OF pais_id, ciudad_id ON public.perfiles_usuario FOR EACH ROW EXECUTE FUNCTION public.fn_validar_ciudad_de_pais();


--
-- Name: preferencias_usuario trg_preferencias_actualizado; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_preferencias_actualizado BEFORE UPDATE ON public.preferencias_usuario FOR EACH ROW EXECUTE FUNCTION public.fn_set_actualizado_at();


--
-- Name: reportes trg_reportes_actualizado; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_reportes_actualizado BEFORE UPDATE ON public.reportes FOR EACH ROW EXECUTE FUNCTION public.fn_set_actualizado_at();


--
-- Name: salas trg_salas_actualizado; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_salas_actualizado BEFORE UPDATE ON public.salas FOR EACH ROW EXECUTE FUNCTION public.fn_set_actualizado_at();


--
-- Name: traducciones_mensaje trg_traducciones_actualizado; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_traducciones_actualizado BEFORE UPDATE ON public.traducciones_mensaje FOR EACH ROW EXECUTE FUNCTION public.fn_set_actualizado_at();


--
-- Name: ubicaciones_usuario trg_ubicaciones_actualizado; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_ubicaciones_actualizado BEFORE UPDATE ON public.ubicaciones_usuario FOR EACH ROW EXECUTE FUNCTION public.fn_set_actualizado_at();


--
-- Name: ubicaciones_usuario trg_ubicaciones_ciudad_pais; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_ubicaciones_ciudad_pais BEFORE INSERT OR UPDATE OF pais_id, ciudad_id ON public.ubicaciones_usuario FOR EACH ROW EXECUTE FUNCTION public.fn_validar_ciudad_de_pais();


--
-- Name: ubicaciones_usuario trg_ubicaciones_usuario_geo; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_ubicaciones_usuario_geo BEFORE INSERT OR UPDATE OF latitud, longitud ON public.ubicaciones_usuario FOR EACH ROW EXECUTE FUNCTION public.fn_sincronizar_punto_geografico();


--
-- Name: usuarios trg_usuarios_actualizado; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_usuarios_actualizado BEFORE UPDATE ON public.usuarios FOR EACH ROW EXECUTE FUNCTION public.fn_set_actualizado_at();


--
-- Name: usuarios_idiomas trg_usuarios_idiomas_actualizado; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_usuarios_idiomas_actualizado BEFORE UPDATE ON public.usuarios_idiomas FOR EACH ROW EXECUTE FUNCTION public.fn_set_actualizado_at();


--
-- Name: usuarios trg_usuarios_inicializar; Type: TRIGGER; Schema: public; Owner: -
--

CREATE TRIGGER trg_usuarios_inicializar AFTER INSERT ON public.usuarios FOR EACH ROW EXECUTE FUNCTION public.fn_inicializar_usuario();


--
-- Name: amistades amistades_receptor_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.amistades
    ADD CONSTRAINT amistades_receptor_id_fkey FOREIGN KEY (receptor_id) REFERENCES public.usuarios(id) ON DELETE CASCADE;


--
-- Name: amistades amistades_solicitante_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.amistades
    ADD CONSTRAINT amistades_solicitante_id_fkey FOREIGN KEY (solicitante_id) REFERENCES public.usuarios(id) ON DELETE CASCADE;


--
-- Name: bloqueos bloqueos_bloqueado_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.bloqueos
    ADD CONSTRAINT bloqueos_bloqueado_id_fkey FOREIGN KEY (bloqueado_id) REFERENCES public.usuarios(id) ON DELETE CASCADE;


--
-- Name: bloqueos bloqueos_bloqueador_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.bloqueos
    ADD CONSTRAINT bloqueos_bloqueador_id_fkey FOREIGN KEY (bloqueador_id) REFERENCES public.usuarios(id) ON DELETE CASCADE;


--
-- Name: ciudades ciudades_pais_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.ciudades
    ADD CONSTRAINT ciudades_pais_id_fkey FOREIGN KEY (pais_id) REFERENCES public.paises(id) ON DELETE RESTRICT;


--
-- Name: conversaciones conversaciones_sala_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.conversaciones
    ADD CONSTRAINT conversaciones_sala_id_fkey FOREIGN KEY (sala_id) REFERENCES public.salas(id) ON DELETE SET NULL;


--
-- Name: dispositivos_usuario dispositivos_usuario_usuario_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.dispositivos_usuario
    ADD CONSTRAINT dispositivos_usuario_usuario_id_fkey FOREIGN KEY (usuario_id) REFERENCES public.usuarios(id) ON DELETE CASCADE;


--
-- Name: conversaciones fk_conversaciones_ultimo_mensaje; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.conversaciones
    ADD CONSTRAINT fk_conversaciones_ultimo_mensaje FOREIGN KEY (ultimo_mensaje_id) REFERENCES public.mensajes(id) ON DELETE SET NULL;


--
-- Name: participantes_conversacion fk_participantes_ultimo_leido; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.participantes_conversacion
    ADD CONSTRAINT fk_participantes_ultimo_leido FOREIGN KEY (ultimo_mensaje_leido_id) REFERENCES public.mensajes(id) ON DELETE SET NULL;


--
-- Name: fotos_usuario fotos_usuario_usuario_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.fotos_usuario
    ADD CONSTRAINT fotos_usuario_usuario_id_fkey FOREIGN KEY (usuario_id) REFERENCES public.usuarios(id) ON DELETE CASCADE;


--
-- Name: lecturas_mensaje lecturas_mensaje_mensaje_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.lecturas_mensaje
    ADD CONSTRAINT lecturas_mensaje_mensaje_id_fkey FOREIGN KEY (mensaje_id) REFERENCES public.mensajes(id) ON DELETE CASCADE;


--
-- Name: lecturas_mensaje lecturas_mensaje_usuario_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.lecturas_mensaje
    ADD CONSTRAINT lecturas_mensaje_usuario_id_fkey FOREIGN KEY (usuario_id) REFERENCES public.usuarios(id) ON DELETE CASCADE;


--
-- Name: mensajes mensajes_conversacion_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.mensajes
    ADD CONSTRAINT mensajes_conversacion_id_fkey FOREIGN KEY (conversacion_id) REFERENCES public.conversaciones(id) ON DELETE CASCADE;


--
-- Name: mensajes mensajes_mensaje_responde_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.mensajes
    ADD CONSTRAINT mensajes_mensaje_responde_id_fkey FOREIGN KEY (mensaje_responde_id) REFERENCES public.mensajes(id) ON DELETE SET NULL;


--
-- Name: mensajes mensajes_usuario_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.mensajes
    ADD CONSTRAINT mensajes_usuario_id_fkey FOREIGN KEY (usuario_id) REFERENCES public.usuarios(id) ON DELETE SET NULL;


--
-- Name: miembros_sala miembros_sala_sala_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.miembros_sala
    ADD CONSTRAINT miembros_sala_sala_id_fkey FOREIGN KEY (sala_id) REFERENCES public.salas(id) ON DELETE CASCADE;


--
-- Name: miembros_sala miembros_sala_usuario_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.miembros_sala
    ADD CONSTRAINT miembros_sala_usuario_id_fkey FOREIGN KEY (usuario_id) REFERENCES public.usuarios(id) ON DELETE CASCADE;


--
-- Name: notificaciones notificaciones_usuario_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.notificaciones
    ADD CONSTRAINT notificaciones_usuario_id_fkey FOREIGN KEY (usuario_id) REFERENCES public.usuarios(id) ON DELETE CASCADE;


--
-- Name: participantes_conversacion participantes_conversacion_conversacion_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.participantes_conversacion
    ADD CONSTRAINT participantes_conversacion_conversacion_id_fkey FOREIGN KEY (conversacion_id) REFERENCES public.conversaciones(id) ON DELETE CASCADE;


--
-- Name: participantes_conversacion participantes_conversacion_usuario_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.participantes_conversacion
    ADD CONSTRAINT participantes_conversacion_usuario_id_fkey FOREIGN KEY (usuario_id) REFERENCES public.usuarios(id) ON DELETE CASCADE;


--
-- Name: participantes_crazycat participantes_crazycat_sala_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.participantes_crazycat
    ADD CONSTRAINT participantes_crazycat_sala_id_fkey FOREIGN KEY (sala_id) REFERENCES public.salas_crazycat(id) ON DELETE CASCADE;


--
-- Name: participantes_crazycat participantes_crazycat_usuario_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.participantes_crazycat
    ADD CONSTRAINT participantes_crazycat_usuario_id_fkey FOREIGN KEY (usuario_id) REFERENCES public.usuarios(id) ON DELETE CASCADE;


--
-- Name: participantes_dibujo participantes_dibujo_sala_id_foreign; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.participantes_dibujo
    ADD CONSTRAINT participantes_dibujo_sala_id_foreign FOREIGN KEY (sala_id) REFERENCES public.salas_dibujo(id) ON DELETE CASCADE;


--
-- Name: participantes_dibujo participantes_dibujo_usuario_id_foreign; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.participantes_dibujo
    ADD CONSTRAINT participantes_dibujo_usuario_id_foreign FOREIGN KEY (usuario_id) REFERENCES public.usuarios(id) ON DELETE CASCADE;


--
-- Name: participantes_relampago participantes_relampago_sala_id_foreign; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.participantes_relampago
    ADD CONSTRAINT participantes_relampago_sala_id_foreign FOREIGN KEY (sala_id) REFERENCES public.salas_relampago(id) ON DELETE CASCADE;


--
-- Name: participantes_relampago participantes_relampago_usuario_id_foreign; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.participantes_relampago
    ADD CONSTRAINT participantes_relampago_usuario_id_foreign FOREIGN KEY (usuario_id) REFERENCES public.usuarios(id) ON DELETE CASCADE;


--
-- Name: perfiles_usuario perfiles_usuario_ciudad_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.perfiles_usuario
    ADD CONSTRAINT perfiles_usuario_ciudad_id_fkey FOREIGN KEY (ciudad_id) REFERENCES public.ciudades(id) ON DELETE SET NULL;


--
-- Name: perfiles_usuario perfiles_usuario_pais_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.perfiles_usuario
    ADD CONSTRAINT perfiles_usuario_pais_id_fkey FOREIGN KEY (pais_id) REFERENCES public.paises(id) ON DELETE SET NULL;


--
-- Name: perfiles_usuario perfiles_usuario_usuario_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.perfiles_usuario
    ADD CONSTRAINT perfiles_usuario_usuario_id_fkey FOREIGN KEY (usuario_id) REFERENCES public.usuarios(id) ON DELETE CASCADE;


--
-- Name: preferencias_usuario preferencias_usuario_usuario_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.preferencias_usuario
    ADD CONSTRAINT preferencias_usuario_usuario_id_fkey FOREIGN KEY (usuario_id) REFERENCES public.usuarios(id) ON DELETE CASCADE;


--
-- Name: reportes reportes_mensaje_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.reportes
    ADD CONSTRAINT reportes_mensaje_id_fkey FOREIGN KEY (mensaje_id) REFERENCES public.mensajes(id) ON DELETE SET NULL;


--
-- Name: reportes reportes_reportado_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.reportes
    ADD CONSTRAINT reportes_reportado_id_fkey FOREIGN KEY (reportado_id) REFERENCES public.usuarios(id) ON DELETE CASCADE;


--
-- Name: reportes reportes_reportante_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.reportes
    ADD CONSTRAINT reportes_reportante_id_fkey FOREIGN KEY (reportante_id) REFERENCES public.usuarios(id) ON DELETE CASCADE;


--
-- Name: reportes reportes_revisor_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.reportes
    ADD CONSTRAINT reportes_revisor_id_fkey FOREIGN KEY (revisor_id) REFERENCES public.usuarios(id) ON DELETE SET NULL;


--
-- Name: reportes reportes_sala_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.reportes
    ADD CONSTRAINT reportes_sala_id_fkey FOREIGN KEY (sala_id) REFERENCES public.salas(id) ON DELETE SET NULL;


--
-- Name: salas_crazycat salas_crazycat_anfitrion_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.salas_crazycat
    ADD CONSTRAINT salas_crazycat_anfitrion_id_fkey FOREIGN KEY (anfitrion_id) REFERENCES public.usuarios(id) ON DELETE CASCADE;


--
-- Name: salas salas_creador_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.salas
    ADD CONSTRAINT salas_creador_id_fkey FOREIGN KEY (creador_id) REFERENCES public.usuarios(id) ON DELETE RESTRICT;


--
-- Name: salas_dibujo salas_dibujo_anfitrion_id_foreign; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.salas_dibujo
    ADD CONSTRAINT salas_dibujo_anfitrion_id_foreign FOREIGN KEY (anfitrion_id) REFERENCES public.usuarios(id) ON DELETE CASCADE;


--
-- Name: salas salas_idioma_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.salas
    ADD CONSTRAINT salas_idioma_id_fkey FOREIGN KEY (idioma_id) REFERENCES public.idiomas(id) ON DELETE SET NULL;


--
-- Name: salas salas_interes_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.salas
    ADD CONSTRAINT salas_interes_id_fkey FOREIGN KEY (interes_id) REFERENCES public.intereses(id) ON DELETE SET NULL;


--
-- Name: salas salas_pais_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.salas
    ADD CONSTRAINT salas_pais_id_fkey FOREIGN KEY (pais_id) REFERENCES public.paises(id) ON DELETE SET NULL;


--
-- Name: salas_relampago salas_relampago_anfitrion_id_foreign; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.salas_relampago
    ADD CONSTRAINT salas_relampago_anfitrion_id_foreign FOREIGN KEY (anfitrion_id) REFERENCES public.usuarios(id) ON DELETE CASCADE;


--
-- Name: salas_relampago salas_relampago_idioma_id_foreign; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.salas_relampago
    ADD CONSTRAINT salas_relampago_idioma_id_foreign FOREIGN KEY (idioma_id) REFERENCES public.idiomas(id) ON DELETE SET NULL;


--
-- Name: salas_relampago salas_relampago_pais_id_foreign; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.salas_relampago
    ADD CONSTRAINT salas_relampago_pais_id_foreign FOREIGN KEY (pais_id) REFERENCES public.paises(id) ON DELETE SET NULL;


--
-- Name: traducciones_mensaje traducciones_mensaje_idioma_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.traducciones_mensaje
    ADD CONSTRAINT traducciones_mensaje_idioma_id_fkey FOREIGN KEY (idioma_id) REFERENCES public.idiomas(id) ON DELETE CASCADE;


--
-- Name: traducciones_mensaje traducciones_mensaje_mensaje_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.traducciones_mensaje
    ADD CONSTRAINT traducciones_mensaje_mensaje_id_fkey FOREIGN KEY (mensaje_id) REFERENCES public.mensajes(id) ON DELETE CASCADE;


--
-- Name: ubicaciones_usuario ubicaciones_usuario_ciudad_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.ubicaciones_usuario
    ADD CONSTRAINT ubicaciones_usuario_ciudad_id_fkey FOREIGN KEY (ciudad_id) REFERENCES public.ciudades(id) ON DELETE SET NULL;


--
-- Name: ubicaciones_usuario ubicaciones_usuario_pais_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.ubicaciones_usuario
    ADD CONSTRAINT ubicaciones_usuario_pais_id_fkey FOREIGN KEY (pais_id) REFERENCES public.paises(id) ON DELETE SET NULL;


--
-- Name: ubicaciones_usuario ubicaciones_usuario_usuario_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.ubicaciones_usuario
    ADD CONSTRAINT ubicaciones_usuario_usuario_id_fkey FOREIGN KEY (usuario_id) REFERENCES public.usuarios(id) ON DELETE CASCADE;


--
-- Name: usuarios_idiomas usuarios_idiomas_idioma_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.usuarios_idiomas
    ADD CONSTRAINT usuarios_idiomas_idioma_id_fkey FOREIGN KEY (idioma_id) REFERENCES public.idiomas(id) ON DELETE CASCADE;


--
-- Name: usuarios_idiomas usuarios_idiomas_usuario_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.usuarios_idiomas
    ADD CONSTRAINT usuarios_idiomas_usuario_id_fkey FOREIGN KEY (usuario_id) REFERENCES public.usuarios(id) ON DELETE CASCADE;


--
-- Name: usuarios_intereses usuarios_intereses_interes_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.usuarios_intereses
    ADD CONSTRAINT usuarios_intereses_interes_id_fkey FOREIGN KEY (interes_id) REFERENCES public.intereses(id) ON DELETE CASCADE;


--
-- Name: usuarios_intereses usuarios_intereses_usuario_id_fkey; Type: FK CONSTRAINT; Schema: public; Owner: -
--

ALTER TABLE ONLY public.usuarios_intereses
    ADD CONSTRAINT usuarios_intereses_usuario_id_fkey FOREIGN KEY (usuario_id) REFERENCES public.usuarios(id) ON DELETE CASCADE;


--
-- PostgreSQL database dump complete
--



-- Tabla nueva de la API .NET. No existia en Laravel.
CREATE TABLE IF NOT EXISTS public.tokens_refresco (
    id bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    usuario_id bigint NOT NULL REFERENCES public.usuarios(id) ON DELETE CASCADE,
    token_hash character(64) NOT NULL UNIQUE,
    dispositivo character varying(80) NOT NULL DEFAULT 'flutter',
    expira_at timestamp with time zone NOT NULL,
    revocado_at timestamp with time zone,
    creado_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP
);

CREATE INDEX IF NOT EXISTS idx_tokens_refresco_usuario ON public.tokens_refresco (usuario_id);

-- Partidas terminadas por jugador y por juego. La insignia de la sala sale de este conteo.
CREATE TABLE IF NOT EXISTS public.insignias_juego (
    usuario_id bigint NOT NULL REFERENCES public.usuarios(id) ON DELETE CASCADE,
    juego text NOT NULL,
    partidas integer NOT NULL DEFAULT 0,
    PRIMARY KEY (usuario_id, juego)
);

-- Verdad o Reto. El banco vive en la base; la partida no repite cartas.
CREATE TABLE IF NOT EXISTS public.categorias_verdad (
    id bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    codigo text NOT NULL UNIQUE,
    nombre text NOT NULL,
    es_adulta boolean NOT NULL DEFAULT false,
    activa boolean NOT NULL DEFAULT true
);

CREATE TABLE IF NOT EXISTS public.preguntas_verdad (
    id bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    categoria_id bigint NOT NULL REFERENCES public.categorias_verdad(id),
    texto text NOT NULL,
    intensidad smallint NOT NULL DEFAULT 1,
    activa boolean NOT NULL DEFAULT true
);

CREATE TABLE IF NOT EXISTS public.retos_verdad (
    id bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    categoria_id bigint NOT NULL REFERENCES public.categorias_verdad(id),
    descripcion text NOT NULL,
    tipo_respuesta text NOT NULL,
    duracion_max_segundos integer,
    intensidad smallint NOT NULL DEFAULT 1,
    activa boolean NOT NULL DEFAULT true,
    CONSTRAINT chk_retos_verdad_tipo CHECK (tipo_respuesta IN ('texto', 'audio', 'foto', 'video'))
);

CREATE TABLE IF NOT EXISTS public.salas_verdad (
    id bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    anfitrion_id bigint NOT NULL REFERENCES public.usuarios(id),
    nombre character varying(80) NOT NULL,
    estado character varying(20) NOT NULL DEFAULT 'esperando',
    rondas smallint NOT NULL DEFAULT 1,
    vuelta smallint NOT NULL DEFAULT 0,
    turno_usuario_id bigint,
    fase character varying(20),
    vence_at timestamp with time zone,
    iniciado_at timestamp with time zone,
    terminado_at timestamp with time zone,
    creado_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    actualizado_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT chk_salas_verdad_estado CHECK (estado IN ('esperando', 'en_juego', 'terminada')),
    CONSTRAINT chk_salas_verdad_rondas CHECK (rondas BETWEEN 1 AND 3)
);

CREATE TABLE IF NOT EXISTS public.participantes_verdad (
    id bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    sala_id bigint NOT NULL REFERENCES public.salas_verdad(id) ON DELETE CASCADE,
    usuario_id bigint NOT NULL REFERENCES public.usuarios(id),
    pases_usados smallint NOT NULL DEFAULT 0,
    consentimiento_adulto boolean NOT NULL DEFAULT false,
    creado_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE (sala_id, usuario_id)
);

CREATE TABLE IF NOT EXISTS public.sala_verdad_categorias (
    sala_id bigint NOT NULL REFERENCES public.salas_verdad(id) ON DELETE CASCADE,
    categoria_id bigint NOT NULL REFERENCES public.categorias_verdad(id),
    PRIMARY KEY (sala_id, categoria_id)
);

CREATE TABLE IF NOT EXISTS public.turnos_verdad (
    id bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    sala_id bigint NOT NULL REFERENCES public.salas_verdad(id) ON DELETE CASCADE,
    usuario_id bigint NOT NULL REFERENCES public.usuarios(id),
    numero integer NOT NULL,
    modalidad text NOT NULL,
    pregunta_id bigint,
    reto_id bigint,
    estado text NOT NULL,
    texto text,
    url text,
    mime text,
    creado_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    respondido_at timestamp with time zone
);

CREATE INDEX IF NOT EXISTS idx_turnos_verdad_sala ON public.turnos_verdad (sala_id, id);

ALTER TABLE public.participantes_crazycat ADD COLUMN IF NOT EXISTS mobile text;
ALTER TABLE public.participantes_crazycat ADD COLUMN IF NOT EXISTS coraza boolean NOT NULL DEFAULT false;
ALTER TABLE public.participantes_crazycat ADD COLUMN IF NOT EXISTS listo boolean NOT NULL DEFAULT false;
ALTER TABLE public.salas_crazycat ADD COLUMN IF NOT EXISTS mapa text NOT NULL DEFAULT 'crazy';
ALTER TABLE public.salas_crazycat ALTER COLUMN mapa SET DEFAULT 'crazy';
ALTER TABLE public.salas_crazycat ADD COLUMN IF NOT EXISTS segundos_turno integer NOT NULL DEFAULT 50;
ALTER TABLE public.salas_crazycat ADD COLUMN IF NOT EXISTS version_reglas integer NOT NULL DEFAULT 1;
ALTER TABLE public.salas_crazycat ADD COLUMN IF NOT EXISTS partida integer NOT NULL DEFAULT 0;
ALTER TABLE public.salas_crazycat ADD COLUMN IF NOT EXISTS ss_siempre boolean NOT NULL DEFAULT false;
ALTER TABLE public.salas_crazycat ADD COLUMN IF NOT EXISTS modo text NOT NULL DEFAULT '4v4';

-- Resultado de una partida. La clave incluye el número de partida de la sala,
-- así un "volver a jugar" no pisa ni duplica el oro y la XP.
CREATE TABLE IF NOT EXISTS public.resultados_crazycat (
    sala_id bigint NOT NULL REFERENCES public.salas_crazycat(id) ON DELETE CASCADE,
    partida integer NOT NULL,
    usuario_id bigint NOT NULL REFERENCES public.usuarios(id) ON DELETE CASCADE,
    dano integer NOT NULL DEFAULT 0,
    disparos integer NOT NULL DEFAULT 0,
    aciertos integer NOT NULL DEFAULT 0,
    oro integer NOT NULL DEFAULT 0,
    xp integer NOT NULL DEFAULT 0,
    creado_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (sala_id, partida, usuario_id)
);

CREATE TABLE IF NOT EXISTS public.recompensas_crazycat (
    usuario_id bigint PRIMARY KEY REFERENCES public.usuarios(id) ON DELETE CASCADE,
    dano_total bigint NOT NULL DEFAULT 0,
    disparos_total integer NOT NULL DEFAULT 0,
    aciertos_total integer NOT NULL DEFAULT 0,
    oro integer NOT NULL DEFAULT 0,
    xp integer NOT NULL DEFAULT 0
);

CREATE TABLE IF NOT EXISTS public.salas_rabbit (
    id bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    anfitrion_id bigint NOT NULL REFERENCES public.usuarios(id),
    nombre character varying(80) NOT NULL,
    estado character varying(20) NOT NULL DEFAULT 'esperando',
    modo character varying(20) NOT NULL DEFAULT 'cooperativo',
    semilla integer NOT NULL DEFAULT 1,
    iniciado_at timestamp with time zone,
    terminado_at timestamp with time zone,
    creado_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    actualizado_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    CONSTRAINT chk_salas_rabbit_estado CHECK (estado IN ('esperando', 'en_juego', 'terminada')),
    CONSTRAINT chk_salas_rabbit_modo CHECK (modo IN ('cooperativo', 'competitivo'))
);

CREATE TABLE IF NOT EXISTS public.participantes_rabbit (
    id bigint GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY,
    sala_id bigint NOT NULL REFERENCES public.salas_rabbit(id) ON DELETE CASCADE,
    usuario_id bigint NOT NULL REFERENCES public.usuarios(id),
    slot smallint NOT NULL,
    creado_at timestamp with time zone NOT NULL DEFAULT CURRENT_TIMESTAMP,
    UNIQUE (sala_id, usuario_id),
    UNIQUE (sala_id, slot),
    CONSTRAINT chk_participantes_rabbit_slot CHECK (slot BETWEEN 0 AND 3)
);

CREATE INDEX IF NOT EXISTS idx_salas_rabbit_anfitrion ON public.salas_rabbit (anfitrion_id);
CREATE INDEX IF NOT EXISTS idx_salas_rabbit_estado ON public.salas_rabbit (estado, creado_at);
CREATE INDEX IF NOT EXISTS idx_participantes_rabbit_sala ON public.participantes_rabbit (sala_id, slot);
