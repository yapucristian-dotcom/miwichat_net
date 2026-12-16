using MiwiChat.Application.Common.Errors;
using MiwiChat.Application.Common.Exceptions;
using MiwiChat.Application.Contratos;

namespace MiwiChat.Application.Common;

public enum UsoMedio
{
    Imagen,
    Audio,
    Video,
    Chat
}

public static class ValidadorArchivos
{
    private const int TopeImagen = 8 * 1024 * 1024;
    private const int TopeAudio = 8 * 1024 * 1024;
    private const int TopeVideo = 20 * 1024 * 1024;

    public static void Normalizar(ArchivoEntrante archivo, UsoMedio uso, int? maximoBytes = null)
    {
        var detectado = Detectar(archivo.Contenido) ?? throw Rechazo("El archivo no es una imagen, un audio ni un video permitido.");
        if (!Permitido(uso, detectado.Clase))
        {
            throw Rechazo("Ese tipo de archivo no está permitido aquí.");
        }

        var pedida = ExtensionPedida(archivo.Nombre);
        if (pedida is not null && pedida != detectado.Extension)
        {
            throw Rechazo("El contenido del archivo no coincide con su extensión.");
        }

        var tope = Math.Min(maximoBytes ?? int.MaxValue, detectado.Limite);
        if (archivo.Contenido.Length <= 0 || archivo.Contenido.Length > tope)
        {
            throw Rechazo("El archivo supera el tamaño permitido.");
        }

        archivo.Nombre = "archivo." + detectado.Extension;
        archivo.ContentType = detectado.Mime;
    }

    private static bool Permitido(UsoMedio uso, string clase) => uso switch
    {
        UsoMedio.Imagen => clase == "imagen",
        UsoMedio.Audio => clase == "audio",
        UsoMedio.Video => clase == "video",
        _ => clase is "imagen" or "audio" or "video"
    };

    private static string? ExtensionPedida(string nombre)
    {
        var extension = Path.GetExtension(nombre).TrimStart('.').ToLowerInvariant();
        if (extension is "jpeg")
        {
            return "jpg";
        }

        return extension is "jpg" or "png" or "webp" or "gif" or "wav" or "m4a" or "aac" or "mp3" or "ogg" or "mp4" or "mov"
            ? extension
            : extension.Length == 0 ? null : extension;
    }

    private static Detectado? Detectar(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
        {
            return new("imagen", "jpg", "image/jpeg", TopeImagen);
        }

        if (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47)
        {
            return new("imagen", "png", "image/png", TopeImagen);
        }

        if (bytes.Length >= 6 && bytes[0] == (byte)'G' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F')
        {
            return new("imagen", "gif", "image/gif", TopeImagen);
        }

        if (EsRiff(bytes, "WEBP"))
        {
            return new("imagen", "webp", "image/webp", TopeImagen);
        }

        if (EsRiff(bytes, "WAVE"))
        {
            return new("audio", "wav", "audio/wav", TopeAudio);
        }

        if (bytes.Length >= 4 && bytes[0] == (byte)'O' && bytes[1] == (byte)'g' && bytes[2] == (byte)'g' && bytes[3] == (byte)'S')
        {
            return new("audio", "ogg", "audio/ogg", TopeAudio);
        }

        if (bytes.Length >= 3 && bytes[0] == (byte)'I' && bytes[1] == (byte)'D' && bytes[2] == (byte)'3')
        {
            return new("audio", "mp3", "audio/mpeg", TopeAudio);
        }

        if (bytes.Length >= 2 && bytes[0] == 0xFF && (bytes[1] & 0xE0) == 0xE0)
        {
            var aac = (bytes[1] & 0xF6) == 0xF0;
            return aac
                ? new("audio", "aac", "audio/aac", TopeAudio)
                : new("audio", "mp3", "audio/mpeg", TopeAudio);
        }

        if (bytes.Length >= 12 && bytes[4] == (byte)'f' && bytes[5] == (byte)'t' && bytes[6] == (byte)'y' && bytes[7] == (byte)'p')
        {
            var marca = System.Text.Encoding.ASCII.GetString(bytes, 8, 4);
            if (marca is "M4A " or "M4B " or "mp4a")
            {
                return new("audio", "m4a", "audio/mp4", TopeAudio);
            }

            if (marca is "qt  ")
            {
                return new("video", "mov", "video/quicktime", TopeVideo);
            }

            return new("video", "mp4", "video/mp4", TopeVideo);
        }

        return null;
    }

    private static bool EsRiff(byte[] bytes, string tipo) =>
        bytes.Length >= 12
        && bytes[0] == (byte)'R' && bytes[1] == (byte)'I' && bytes[2] == (byte)'F' && bytes[3] == (byte)'F'
        && bytes[8] == (byte)tipo[0] && bytes[9] == (byte)tipo[1] && bytes[10] == (byte)tipo[2] && bytes[11] == (byte)tipo[3];

    private static AppException Rechazo(string mensaje) =>
        new(mensaje, ErrorCodes.ArchivoInvalido);

    private sealed record Detectado(string Clase, string Extension, string Mime, int Limite);
}
