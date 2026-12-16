using MiwiChat.Application.Abstractions;
using MiwiChat.Application.Contratos;

namespace MiwiChat.Infrastructure.Archivos;

public sealed class AlmacenLocal : IAlmacenArchivos
{
    private readonly MediosOptions _opciones;

    public AlmacenLocal(Microsoft.Extensions.Options.IOptions<MediosOptions> opciones) => _opciones = opciones.Value;

    public async Task<ArchivoGuardado> GuardarAsync(string carpeta, ArchivoEntrante archivo, CancellationToken cancellationToken)
    {
        var raiz = Path.IsPathRooted(_opciones.Directorio)
            ? _opciones.Directorio
            : Path.Combine(Directory.GetCurrentDirectory(), _opciones.Directorio);
        var destino = Path.Combine(raiz, carpeta.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(destino);
        var extension = Path.GetExtension(archivo.Nombre).ToLowerInvariant();
        if (extension.Length is < 2 or > 5)
        {
            extension = "";
        }

        var nombre = $"{Guid.NewGuid():N}{extension}";
        await File.WriteAllBytesAsync(Path.Combine(destino, nombre), archivo.Contenido, cancellationToken);
        var relativa = $"{carpeta}/{nombre}".Replace('\\', '/');
        var rutaHttp = $"{_opciones.UrlBase.TrimEnd('/')}/{relativa}";
        var publica = _opciones.UrlPublica?.Trim().TrimEnd('/');
        return new ArchivoGuardado
        {
            Url = string.IsNullOrEmpty(publica) ? rutaHttp : publica + rutaHttp,
            Ruta = relativa,
            Disco = "medios",
            MimeType = archivo.ContentType,
            TamanoBytes = archivo.Contenido.Length,
            NombreArchivo = archivo.Nombre
        };
    }
}
