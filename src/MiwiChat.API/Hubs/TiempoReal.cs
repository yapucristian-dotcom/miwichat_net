using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using MiwiChat.API.Authentication;
using MiwiChat.Application.Abstractions;

namespace MiwiChat.API.Hubs;

[Authorize(Policy = AuthorizationPolicies.Usuario)]
public sealed class ChatHub : Hub
{
    private readonly IChatRepositorio _chat;

    public ChatHub(IChatRepositorio chat) => _chat = chat;

    public override async Task OnConnectedAsync()
    {
        var id = Usuario();
        if (id is not null) await Groups.AddToGroupAsync(Context.ConnectionId, $"usuario:{id}");
        await base.OnConnectedAsync();
    }

    public async Task UnirseConversacion(long conversacionId)
    {
        if (!long.TryParse(Usuario(), out var usuarioId)) return;
        await _chat.ObtenerAsync(usuarioId, conversacionId, Context.ConnectionAborted);
        await Groups.AddToGroupAsync(Context.ConnectionId, $"conversacion:{conversacionId}");
    }

    private string? Usuario() =>
        Context.User?.FindFirstValue(ClaimTypes.NameIdentifier) ?? Context.User?.FindFirstValue("sub");
}

[Authorize(Policy = AuthorizationPolicies.Usuario)]
public sealed class JuegosHub : Hub
{
    private readonly IJuegoRepositorio _juegos;

    public JuegosHub(IJuegoRepositorio juegos) => _juegos = juegos;

    public async Task Unirse(string canal)
    {
        var grupo = Grupo(canal);
        if (grupo is null || !await Permitido(grupo)) return;
        await Groups.AddToGroupAsync(Context.ConnectionId, grupo);
        Context.Items["grupo"] = grupo;
    }

    private async Task<bool> Permitido(string grupo)
    {
        var partes = grupo.Split(':');
        if (partes.Length != 2) return false;
        if (partes[1] == "salas") return true;
        if (!long.TryParse(partes[1], out var salaId)) return false;
        var raw = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier) ?? Context.User?.FindFirstValue("sub");
        if (!long.TryParse(raw, out var usuarioId)) return false;
        try
        {
            var sala = await _juegos.ObtenerAsync(partes[0], usuarioId, salaId, Context.ConnectionAborted);
            return sala.Estado == "esperando" || sala.EstoyDentro;
        }
        catch
        {
            return false;
        }
    }

    public async Task Emitir(string evento, JsonElement datos)
    {
        if (Context.Items["grupo"] is not string grupo) return;
        await Clients.OthersInGroup(grupo).SendAsync("client-" + evento, datos);
    }

    public static string? Grupo(string canal)
    {
        var limpio = canal.StartsWith("private-") ? canal[8..] : canal;
        var punto = limpio.LastIndexOf('.');
        if (punto <= 0) return null;
        return limpio[..punto] + ":" + limpio[(punto + 1)..];
    }
}

public sealed class EmisorSignalR : IEmisorTiempoReal
{
    private readonly IHubContext<ChatHub> _chat;
    private readonly IHubContext<JuegosHub> _juegos;

    public EmisorSignalR(IHubContext<ChatHub> chat, IHubContext<JuegosHub> juegos)
    {
        _chat = chat;
        _juegos = juegos;
    }

    public Task PublicarAsync(string grupo, string evento, object payload, CancellationToken cancellationToken)
    {
        var chat = grupo.StartsWith("usuario:") || grupo.StartsWith("conversacion:");
        return chat
            ? _chat.Clients.Group(grupo).SendAsync(evento, payload, cancellationToken)
            : _juegos.Clients.Group(grupo).SendAsync(evento, payload, cancellationToken);
    }
}
