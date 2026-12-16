using MediatR;
using MiwiChat.Application.Abstractions;
using MiwiChat.Application.Common;
using MiwiChat.Application.Common.Exceptions;
using MiwiChat.Application.Contratos;

namespace MiwiChat.Application.Features.Chat;

public sealed record ListarConversacionesQuery(long UsuarioId) : IRequest<ListaDto<ConversacionDto>>;
public sealed class ListarConversacionesHandler : IRequestHandler<ListarConversacionesQuery, ListaDto<ConversacionDto>>
{
    private readonly IChatRepositorio _chat;
    public ListarConversacionesHandler(IChatRepositorio chat) => _chat = chat;
    public async Task<ListaDto<ConversacionDto>> Handle(ListarConversacionesQuery request, CancellationToken cancellationToken) =>
        new() { Data = await _chat.ListarAsync(request.UsuarioId, cancellationToken) };
}

public sealed record AbrirConversacionCommand(long UsuarioId, long OtroId) : IRequest<ConversacionDto>;
public sealed class AbrirConversacionHandler : IRequestHandler<AbrirConversacionCommand, ConversacionDto>
{
    private readonly IChatRepositorio _chat;
    public AbrirConversacionHandler(IChatRepositorio chat) => _chat = chat;
    public Task<ConversacionDto> Handle(AbrirConversacionCommand request, CancellationToken cancellationToken)
    {
        if (request.UsuarioId == request.OtroId) throw new AppException("No puedes chatear contigo mismo.", Common.Errors.ErrorCodes.Forbidden);
        return _chat.AbrirPrivadaAsync(request.UsuarioId, request.OtroId, cancellationToken);
    }
}

public sealed record VerConversacionQuery(long UsuarioId, long ConversacionId) : IRequest<ConversacionDto>;
public sealed class VerConversacionHandler : IRequestHandler<VerConversacionQuery, ConversacionDto>
{
    private readonly IChatRepositorio _chat;
    public VerConversacionHandler(IChatRepositorio chat) => _chat = chat;
    public Task<ConversacionDto> Handle(VerConversacionQuery request, CancellationToken cancellationToken) =>
        _chat.ObtenerAsync(request.UsuarioId, request.ConversacionId, cancellationToken);
}

public sealed record MensajesQuery(long UsuarioId, long ConversacionId, long? AntesId) : IRequest<MensajesPaginaDto>;
public sealed class MensajesHandler : IRequestHandler<MensajesQuery, MensajesPaginaDto>
{
    private readonly IChatRepositorio _chat;
    public MensajesHandler(IChatRepositorio chat) => _chat = chat;
    public Task<MensajesPaginaDto> Handle(MensajesQuery request, CancellationToken cancellationToken) =>
        _chat.MensajesAsync(request.UsuarioId, request.ConversacionId, request.AntesId, cancellationToken);
}

public sealed record EnviarMensajeCommand(long UsuarioId, long ConversacionId, string? Contenido, ArchivoEntrante? Archivo, long? RespondeId) : IRequest<EnvioMensajeDto>;
public sealed class EnviarMensajeHandler : IRequestHandler<EnviarMensajeCommand, EnvioMensajeDto>
{
    private readonly IChatRepositorio _chat;
    private readonly IAlmacenArchivos _archivos;
    private readonly IEmisorTiempoReal _tiempo;
    private readonly INotificacionRepositorio _notificaciones;
    private readonly IEmisorPush _push;

    public EnviarMensajeHandler(IChatRepositorio chat, IAlmacenArchivos archivos, IEmisorTiempoReal tiempo, INotificacionRepositorio notificaciones, IEmisorPush push)
    {
        _chat = chat;
        _archivos = archivos;
        _tiempo = tiempo;
        _notificaciones = notificaciones;
        _push = push;
    }

    public async Task<EnvioMensajeDto> Handle(EnviarMensajeCommand request, CancellationToken cancellationToken)
    {
        string tipo = "texto";
        ArchivoGuardado? guardado = null;
        if (request.Archivo is not null)
        {
            ValidadorArchivos.Normalizar(request.Archivo, UsoMedio.Chat);
            tipo = TipoDeArchivo(request.Archivo);
            guardado = await _archivos.GuardarAsync($"chat/{request.ConversacionId}", request.Archivo, cancellationToken);
            if (tipo == "audio")
            {
                var segundos = NotasDeVoz.Segundos(request.Archivo.Contenido) ?? 1;
                if (segundos > 60)
                {
                    throw new ValidationException("archivo", "La nota de voz no puede durar mas de 60 segundos.");
                }

                guardado.DuracionSegundos = Math.Max(1, segundos);
            }
        }
        else if (string.IsNullOrWhiteSpace(request.Contenido))
        {
            throw new ValidationException("contenido", "Escribe un mensaje o adjunta un archivo.");
        }

        var mensaje = await _chat.EnviarAsync(request.UsuarioId, request.ConversacionId, request.Contenido, tipo, guardado, request.RespondeId, cancellationToken);
        var payload = new { mensaje };
        await _tiempo.PublicarAsync($"conversacion:{request.ConversacionId}", "mensaje.enviado", payload, cancellationToken);
        foreach (var destino in await _chat.DestinatariosAsync(request.ConversacionId, cancellationToken))
        {
            if (destino == request.UsuarioId) continue;
            await _tiempo.PublicarAsync($"usuario:{destino}", "mensaje.enviado", payload, cancellationToken);
            var aviso = await _notificaciones.CrearAsync(destino, "nuevo_mensaje", mensaje.Autor?.NombreUsuario ?? "Nuevo mensaje", mensaje.Contenido, new { conversacion_id = request.ConversacionId, mensaje_id = mensaje.Id, usuario_id = request.UsuarioId }, cancellationToken);
            await _tiempo.PublicarAsync($"usuario:{destino}", "notificacion.creada", new { notificacion = aviso }, cancellationToken);
            await _push.EnviarAsync(destino, aviso.Titulo, aviso.Cuerpo ?? "", new Dictionary<string, string> { ["tipo"] = "nuevo_mensaje" }, cancellationToken);
        }

        return new EnvioMensajeDto { Data = mensaje };
    }

    private static string TipoDeArchivo(ArchivoEntrante archivo)
    {
        var mime = archivo.ContentType ?? "";
        var extension = Path.GetExtension(archivo.Nombre).TrimStart('.').ToLowerInvariant();
        if (mime.StartsWith("image/", StringComparison.OrdinalIgnoreCase) || extension is "jpg" or "jpeg" or "png" or "webp" or "gif")
        {
            return "imagen";
        }

        if (mime.StartsWith("video/", StringComparison.OrdinalIgnoreCase) || extension is "mp4" or "mov" || (extension == "webm" && !mime.StartsWith("audio/", StringComparison.OrdinalIgnoreCase)))
        {
            return "video";
        }

        return NotasDeVoz.EsAudio(archivo.Nombre, archivo.ContentType) ? "audio" : "archivo";
    }
}

public sealed record MarcarLeidoCommand(long UsuarioId, long MensajeId) : IRequest<MensajeDto>;
public sealed class MarcarLeidoHandler : IRequestHandler<MarcarLeidoCommand, MensajeDto>
{
    private readonly IChatRepositorio _chat;
    private readonly IEmisorTiempoReal _tiempo;
    public MarcarLeidoHandler(IChatRepositorio chat, IEmisorTiempoReal tiempo)
    {
        _chat = chat;
        _tiempo = tiempo;
    }

    public async Task<MensajeDto> Handle(MarcarLeidoCommand request, CancellationToken cancellationToken)
    {
        var mensaje = await _chat.MarcarLeidoAsync(request.UsuarioId, request.MensajeId, cancellationToken);
        await _tiempo.PublicarAsync($"conversacion:{mensaje.ConversacionId}", "mensaje.leido", new { mensaje_id = mensaje.Id, usuario_id = request.UsuarioId }, cancellationToken);
        return mensaje;
    }
}

public sealed record TraducirMensajeCommand(long UsuarioId, long MensajeId, long IdiomaId) : IRequest<TraduccionDto>;
public sealed class TraducirMensajeHandler : IRequestHandler<TraducirMensajeCommand, TraduccionDto>
{
    private readonly IChatRepositorio _chat;
    public TraducirMensajeHandler(IChatRepositorio chat) => _chat = chat;
    public async Task<TraduccionDto> Handle(TraducirMensajeCommand request, CancellationToken cancellationToken) =>
        new(await _chat.TraducirAsync(request.UsuarioId, request.MensajeId, request.IdiomaId, cancellationToken));
}

public sealed record TraduccionDto(string Contenido);
