namespace MiwiChat.Application.Common;

public static class NotasDeVoz
{
    public static bool EsAudio(string? nombre, string? contentType)
    {
        if (contentType?.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) == true)
        {
            return true;
        }

        var extension = Path.GetExtension(nombre ?? "").TrimStart('.').ToLowerInvariant();
        return extension is "mp3" or "m4a" or "aac" or "ogg" or "wav" or "3gp" or "amr" or "caf";
    }

    public static int? Segundos(ReadOnlySpan<byte> binario)
    {
        if (binario.Length < 44
            || binario[0] != (byte)'R' || binario[1] != (byte)'I' || binario[2] != (byte)'F' || binario[3] != (byte)'F'
            || binario[8] != (byte)'W' || binario[9] != (byte)'A' || binario[10] != (byte)'V' || binario[11] != (byte)'E')
        {
            return null;
        }

        var desplazamiento = 12;
        int? byteRate = null;
        int? tamanoDatos = null;
        while (desplazamiento + 8 <= binario.Length)
        {
            var id = System.Text.Encoding.ASCII.GetString(binario.Slice(desplazamiento, 4));
            var tamano = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(binario.Slice(desplazamiento + 4, 4));
            if (tamano < 0)
            {
                return null;
            }

            var cuerpo = desplazamiento + 8;
            if (id == "fmt " && tamano >= 16 && cuerpo + 16 <= binario.Length)
            {
                byteRate = System.Buffers.Binary.BinaryPrimitives.ReadInt32LittleEndian(binario.Slice(cuerpo + 8, 4));
            }

            if (id == "data")
            {
                tamanoDatos = tamano;
                break;
            }

            desplazamiento = cuerpo + tamano + (tamano % 2);
        }

        if (byteRate is null or <= 0 || tamanoDatos is null or < 0)
        {
            return null;
        }

        var segundos = tamanoDatos.Value / byteRate.Value;
        return segundos < 1 ? (tamanoDatos > 0 ? 1 : 0) : segundos;
    }
}
