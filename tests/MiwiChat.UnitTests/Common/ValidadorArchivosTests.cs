using MiwiChat.Application.Common;
using MiwiChat.Application.Common.Errors;
using MiwiChat.Application.Common.Exceptions;
using MiwiChat.Application.Contratos;

namespace MiwiChat.UnitTests.Common;

public sealed class ValidadorArchivosTests
{
    [Fact]
    public void RechazaHtmlRenombradoAJpg()
    {
        var archivo = new ArchivoEntrante
        {
            Nombre = "nota.jpg",
            ContentType = "image/jpeg",
            Contenido = "<html></html>"u8.ToArray()
        };

        var error = Assert.Throws<AppException>(() => ValidadorArchivos.Normalizar(archivo, UsoMedio.Imagen));
        Assert.Equal(ErrorCodes.ArchivoInvalido, error.Code);
    }

    [Fact]
    public void AceptaUnaFotoJpegReal()
    {
        var archivo = new ArchivoEntrante
        {
            Nombre = "foto.jpeg",
            Contenido = [0xFF, 0xD8, 0xFF, 0x00]
        };

        ValidadorArchivos.Normalizar(archivo, UsoMedio.Imagen);

        Assert.Equal("archivo.jpg", archivo.Nombre);
        Assert.Equal("image/jpeg", archivo.ContentType);
    }

    [Fact]
    public void AceptaUnaNotaWav()
    {
        var bytes = new byte[12];
        bytes[0] = (byte)'R';
        bytes[1] = (byte)'I';
        bytes[2] = (byte)'F';
        bytes[3] = (byte)'F';
        bytes[8] = (byte)'W';
        bytes[9] = (byte)'A';
        bytes[10] = (byte)'V';
        bytes[11] = (byte)'E';
        var archivo = new ArchivoEntrante { Nombre = "nota.wav", Contenido = bytes };

        ValidadorArchivos.Normalizar(archivo, UsoMedio.Audio);

        Assert.Equal("archivo.wav", archivo.Nombre);
    }
}
