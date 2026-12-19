using StackExchange.Redis;
using MiwiChat.Application.Abstractions;

namespace MiwiChat.Infrastructure.Redis;

public sealed class PresenciaRedis : IPresencia
{
    private readonly IConnectionMultiplexer _redis;
    public PresenciaRedis(IConnectionMultiplexer redis) => _redis = redis;

    public async Task MarcarAsync(long usuarioId, CancellationToken cancellationToken)
    {
        var db = _redis.GetDatabase();
        await db.StringSetAsync($"presencia:usuario:{usuarioId}", "1", TimeSpan.FromSeconds(90));
        await db.SortedSetAddAsync("presencia:en_linea", usuarioId.ToString(), DateTimeOffset.UtcNow.ToUnixTimeSeconds());
    }

    public async Task<bool> EnLineaAsync(long usuarioId, CancellationToken cancellationToken)
    {
        if (usuarioId == 0) return _redis.IsConnected;
        return await _redis.GetDatabase().KeyExistsAsync($"presencia:usuario:{usuarioId}");
    }

    public async Task<IReadOnlySet<long>> EnLineaAsync(IEnumerable<long> ids, CancellationToken cancellationToken)
    {
        var db = _redis.GetDatabase();
        var lista = ids.ToArray();
        var resultado = new HashSet<long>();
        foreach (var id in lista)
        {
            if (await db.KeyExistsAsync($"presencia:usuario:{id}")) resultado.Add(id);
        }

        return resultado;
    }

    public async Task<long[]> IdsEnLineaAsync(CancellationToken cancellationToken)
    {
        var db = _redis.GetDatabase();
        var ahora = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var desde = ahora - 90;
        await db.SortedSetRemoveRangeByScoreAsync("presencia:en_linea", double.NegativeInfinity, desde - 1);
        var valores = await db.SortedSetRangeByScoreAsync("presencia:en_linea", desde, double.PositiveInfinity);
        return valores
            .Select(valor => long.TryParse(valor.ToString(), out var id) ? id : 0L)
            .Where(id => id > 0)
            .ToArray();
    }
}

public sealed class EstadoPartidaRedis : IEstadoPartida
{
    private readonly IConnectionMultiplexer _redis;
    public EstadoPartidaRedis(IConnectionMultiplexer redis) => _redis = redis;

    public async Task GuardarAsync(string juego, long salaId, string json, bool latido, CancellationToken cancellationToken)
    {
        var db = _redis.GetDatabase();
        var vida = juego is "crazycat" or "rabbit" ? TimeSpan.FromSeconds(120) : TimeSpan.FromMinutes(30);
        await db.StringSetAsync(Clave(juego, salaId, "estado"), json, vida);
        if (latido)
        {
            var ttl = juego is "crazycat" or "rabbit" ? TimeSpan.FromSeconds(60) : TimeSpan.FromSeconds(90);
            await db.StringSetAsync(Clave(juego, salaId, "latido"), "1", ttl);
        }
    }

    public async Task<string?> LeerAsync(string juego, long salaId, CancellationToken cancellationToken)
    {
        var valor = await _redis.GetDatabase().StringGetAsync(Clave(juego, salaId, "estado"));
        return valor.IsNullOrEmpty ? null : valor.ToString();
    }

    public Task<bool> TieneLatidoAsync(string juego, long salaId, CancellationToken cancellationToken) =>
        _redis.GetDatabase().KeyExistsAsync(Clave(juego, salaId, "latido"));

    public async Task<long> AgregarAccionAsync(string juego, long salaId, string json, CancellationToken cancellationToken)
    {
        var db = _redis.GetDatabase();
        var id = await db.StringIncrementAsync(Clave(juego, salaId, "accion-seq"));
        var envuelto = "{\"id\":" + id + ",\"cuerpo\":" + json + "}";
        await db.StringSetAsync(Clave(juego, salaId, $"accion:{id}"), envuelto, TimeSpan.FromMinutes(2));
        return id;
    }

    public async Task<IReadOnlyList<string>> AccionesDesdeAsync(string juego, long salaId, long despuesId, CancellationToken cancellationToken)
    {
        var db = _redis.GetDatabase();
        var ultimo = (long)await db.StringGetAsync(Clave(juego, salaId, "accion-seq"));
        var desdeValor = await db.StringGetAsync(Clave(juego, salaId, "accion-desde"));
        var desde = desdeValor.IsNullOrEmpty ? 1L : (long)desdeValor;
        var inicio = Math.Max(desde, despuesId + 1);
        var lista = new List<string>();
        if (ultimo < inicio)
        {
            return lista;
        }

        // Las acciones caducan y dejan huecos. Si el hueco es largo, saltamos
        // a la cola: recorrer cada id vacío en cada consulta es lo que
        // frenaba la partida siguiente.
        var n = inicio;
        var lecturas = 0;
        while (n <= ultimo && lista.Count < 100 && lecturas < 40)
        {
            lecturas++;
            var valor = await db.StringGetAsync(Clave(juego, salaId, $"accion:{n}"));
            if (valor.IsNullOrEmpty)
            {
                n = ultimo - n > 80 ? ultimo - 80 : n + 1;
                continue;
            }

            lista.Add(valor.ToString());
            n++;
        }

        return lista;
    }

    public async Task ReiniciarAccionesAsync(string juego, long salaId, CancellationToken cancellationToken)
    {
        var db = _redis.GetDatabase();
        var ultimo = (long)await db.StringGetAsync(Clave(juego, salaId, "accion-seq"));
        await db.StringSetAsync(Clave(juego, salaId, "accion-desde"), (ultimo + 1).ToString());
    }

    public async Task<long> AgregarTrazoAsync(string juego, long salaId, string json, CancellationToken cancellationToken)
    {
        var db = _redis.GetDatabase();
        var id = await db.StringIncrementAsync(Clave(juego, salaId, "trazo-seq"));
        var nodo = System.Text.Json.Nodes.JsonNode.Parse(json) as System.Text.Json.Nodes.JsonObject ?? new System.Text.Json.Nodes.JsonObject();
        nodo["id"] = id;
        await db.StringSetAsync(Clave(juego, salaId, $"trazo:{id}"), nodo.ToJsonString(), TimeSpan.FromMinutes(30));
        return id;
    }

    public async Task<TrazosPartida> TrazosDesdeAsync(string juego, long salaId, long despuesId, CancellationToken cancellationToken)
    {
        var db = _redis.GetDatabase();
        var ultimo = (int)(long)await db.StringGetAsync(Clave(juego, salaId, "trazo-seq"));
        var desdeValor = await db.StringGetAsync(Clave(juego, salaId, "trazo-desde"));
        var desde = desdeValor.IsNullOrEmpty ? 1 : (int)(long)desdeValor;
        if (despuesId > ultimo)
        {
            despuesId = 0;
        }

        var inicio = Math.Max(desde, (int)despuesId + 1);
        var lista = new List<string>();
        if (ultimo >= inicio)
        {
            for (var n = inicio; n <= ultimo && lista.Count < 120; n++)
            {
                var valor = await db.StringGetAsync(Clave(juego, salaId, $"trazo:{n}"));
                if (!valor.IsNullOrEmpty) lista.Add(valor.ToString());
            }
        }

        return new TrazosPartida(desde, ultimo, lista);
    }

    public async Task ReiniciarTrazosAsync(string juego, long salaId, CancellationToken cancellationToken)
    {
        var db = _redis.GetDatabase();
        var ultimo = (long)await db.StringGetAsync(Clave(juego, salaId, "trazo-seq"));
        await db.StringSetAsync(Clave(juego, salaId, "trazo-desde"), (ultimo + 1).ToString(), TimeSpan.FromMinutes(30));
    }

    public Task MarcarSinSocketAsync(string juego, long salaId, CancellationToken cancellationToken) =>
        _redis.GetDatabase().StringSetAsync(Clave(juego, salaId, "sin-socket"), "1", TimeSpan.FromSeconds(8));

    public Task<bool> HaySinSocketAsync(string juego, long salaId, CancellationToken cancellationToken) =>
        _redis.GetDatabase().KeyExistsAsync(Clave(juego, salaId, "sin-socket"));

    private static string Clave(string juego, long salaId, string parte) => $"miwichat:{juego}:{salaId}:{parte}";
}

public static class RedisRegistro
{
    public static IConnectionMultiplexer Conectar(string cadena)
    {
        var opciones = ConfigurationOptions.Parse(string.IsNullOrWhiteSpace(cadena) ? "127.0.0.1:6379" : cadena);
        opciones.AbortOnConnectFail = false;
        return ConnectionMultiplexer.Connect(opciones);
    }
}
