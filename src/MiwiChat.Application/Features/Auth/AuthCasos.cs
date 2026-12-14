using FluentValidation;
using MediatR;
using MiwiChat.Application.Abstractions;
using MiwiChat.Application.Common.Errors;
using MiwiChat.Application.Common.Exceptions;
using ValidationException = MiwiChat.Application.Common.Exceptions.ValidationException;
using MiwiChat.Application.Contratos;

namespace MiwiChat.Application.Features.Auth;

public sealed record RegistrarCommand(string NombreUsuario, string CorreoElectronico, string Contrasena, string NombreDispositivo) : IRequest<SesionDto>;

public sealed class RegistrarValidator : AbstractValidator<RegistrarCommand>
{
    public RegistrarValidator()
    {
        RuleFor(x => x.NombreUsuario).NotEmpty().MinimumLength(3).MaximumLength(40);
        RuleFor(x => x.CorreoElectronico).NotEmpty().EmailAddress();
        RuleFor(x => x.Contrasena).NotEmpty().MinimumLength(8);
    }
}

public sealed class RegistrarHandler : IRequestHandler<RegistrarCommand, SesionDto>
{
    private readonly ICuentaRepositorio _cuentas;
    private readonly IHashContrasena _hash;
    private readonly IEmisorTokens _tokens;
    private readonly IEmisorCorreo _correo;
    private readonly IPresencia _presencia;

    public RegistrarHandler(ICuentaRepositorio cuentas, IHashContrasena hash, IEmisorTokens tokens, IEmisorCorreo correo, IPresencia presencia)
    {
        _cuentas = cuentas;
        _hash = hash;
        _tokens = tokens;
        _correo = correo;
        _presencia = presencia;
    }

    public async Task<SesionDto> Handle(RegistrarCommand request, CancellationToken cancellationToken)
    {
        var correo = request.CorreoElectronico.Trim().ToLowerInvariant();
        var nombre = request.NombreUsuario.Trim();
        if (await _cuentas.BuscarPorCorreoAsync(correo, cancellationToken) is not null)
        {
            throw new ValidationException("correo_electronico", "Este correo ya está registrado.");
        }

        if (await _cuentas.ExisteNombreAsync(nombre, cancellationToken))
        {
            throw new ValidationException("nombre_usuario", "Este nombre de usuario ya está en uso.");
        }

        var id = await _cuentas.CrearAsync(nombre, correo, _hash.Generar(request.Contrasena), "local", null, cancellationToken);
        await EnviarOtpAsync(_cuentas, _hash, _correo, correo, "verificar_correo", cancellationToken);
        return await EmitirAsync(_cuentas, _tokens, _presencia, id, request.NombreDispositivo, cancellationToken);
    }

    internal static async Task EnviarOtpAsync(ICuentaRepositorio cuentas, IHashContrasena hash, IEmisorCorreo correo, string destino, string proposito, CancellationToken cancellationToken)
    {
        var codigo = Random.Shared.Next(0, 1_000_000).ToString("D6");
        await cuentas.GuardarOtpAsync(destino, proposito, hash.Generar(codigo), DateTimeOffset.UtcNow.AddMinutes(15), cancellationToken);
        await correo.EnviarCodigoAsync(destino, proposito, codigo, cancellationToken);
    }

    internal static async Task<SesionDto> EmitirAsync(ICuentaRepositorio cuentas, IEmisorTokens tokens, IPresencia presencia, long id, string dispositivo, CancellationToken cancellationToken)
    {
        var cuenta = await cuentas.BuscarPorIdAsync(id, cancellationToken)
            ?? throw new NotFoundException("El usuario no existe.");
        AsegurarActiva(cuenta);
        await cuentas.MarcarAccesoAsync(id, cancellationToken);
        await presencia.MarcarAsync(id, cancellationToken);
        var refresh = tokens.Refresh();
        await cuentas.GuardarRefreshAsync(id, tokens.HashRefresh(refresh), dispositivo, tokens.ExpiraRefresh(), cancellationToken);
        return new SesionDto
        {
            Token = tokens.Access(id, cuenta.Rol, cuenta.NombreUsuario),
            RefreshToken = refresh,
            Usuario = await cuentas.CargarAsync(id, id, cancellationToken)
        };
    }

    internal static void AsegurarActiva(CuentaInterna cuenta)
    {
        if (cuenta.EliminadoAt is not null)
        {
            throw new NotFoundException("El usuario no existe.");
        }

        var mensaje = cuenta.Estado switch
        {
            "baneado" => "Esta cuenta ha sido baneada.",
            "suspendido" => "Esta cuenta esta suspendida temporalmente.",
            "inactivo" => "Esta cuenta no esta activa.",
            "pendiente_verificacion" => "Esta cuenta todavia no esta activa.",
            "activo" => null,
            _ => "Esta cuenta no esta activa."
        };

        if (mensaje is not null)
        {
            throw new AppException(mensaje, ErrorCodes.Forbidden);
        }
    }
}

public sealed record LoginCommand(string CorreoElectronico, string Contrasena, string NombreDispositivo) : IRequest<SesionDto>;

public sealed class LoginValidator : AbstractValidator<LoginCommand>
{
    public LoginValidator()
    {
        RuleFor(x => x.CorreoElectronico).NotEmpty().EmailAddress();
        RuleFor(x => x.Contrasena).NotEmpty();
    }
}

public sealed class LoginHandler : IRequestHandler<LoginCommand, SesionDto>
{
    private readonly ICuentaRepositorio _cuentas;
    private readonly IHashContrasena _hash;
    private readonly IEmisorTokens _tokens;
    private readonly IPresencia _presencia;

    public LoginHandler(ICuentaRepositorio cuentas, IHashContrasena hash, IEmisorTokens tokens, IPresencia presencia)
    {
        _cuentas = cuentas;
        _hash = hash;
        _tokens = tokens;
        _presencia = presencia;
    }

    public async Task<SesionDto> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var cuenta = await _cuentas.BuscarPorCorreoAsync(request.CorreoElectronico.Trim().ToLowerInvariant(), cancellationToken);
        if (cuenta is null || cuenta.ProveedorAutenticacion != "local" || cuenta.Contrasena is null || !_hash.Verificar(request.Contrasena, cuenta.Contrasena))
        {
            var campo = cuenta is not null && cuenta.ProveedorAutenticacion != "local"
                ? "Esta cuenta inicia sesion con Google u otro proveedor."
                : "Las credenciales no coinciden con nuestros registros.";
            throw new ValidationException("correo_electronico", campo);
        }

        return await RegistrarHandler.EmitirAsync(_cuentas, _tokens, _presencia, cuenta.Id, request.NombreDispositivo, cancellationToken);
    }
}

public sealed record RefreshCommand(string RefreshToken) : IRequest<SesionDto>;

public sealed class RefreshHandler : IRequestHandler<RefreshCommand, SesionDto>
{
    private readonly ICuentaRepositorio _cuentas;
    private readonly IEmisorTokens _tokens;
    private readonly IPresencia _presencia;

    public RefreshHandler(ICuentaRepositorio cuentas, IEmisorTokens tokens, IPresencia presencia)
    {
        _cuentas = cuentas;
        _tokens = tokens;
        _presencia = presencia;
    }

    public async Task<SesionDto> Handle(RefreshCommand request, CancellationToken cancellationToken)
    {
        var id = await _cuentas.ConsumirRefreshAsync(_tokens.HashRefresh(request.RefreshToken), cancellationToken)
            ?? throw new AppException("La sesión expiró.", ErrorCodes.Unauthorized);
        return await RegistrarHandler.EmitirAsync(_cuentas, _tokens, _presencia, id, "flutter", cancellationToken);
    }
}

public sealed record LogoutCommand(long UsuarioId) : IRequest;

public sealed class LogoutHandler : IRequestHandler<LogoutCommand>
{
    private readonly ICuentaRepositorio _cuentas;

    public LogoutHandler(ICuentaRepositorio cuentas) => _cuentas = cuentas;

    public async Task Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        await _cuentas.RevocarRefreshAsync(request.UsuarioId, cancellationToken);
    }
}

public sealed record UsuarioActualQuery(long UsuarioId) : IRequest<UsuarioDto>;

public sealed class UsuarioActualHandler : IRequestHandler<UsuarioActualQuery, UsuarioDto>
{
    private readonly ICuentaRepositorio _cuentas;

    public UsuarioActualHandler(ICuentaRepositorio cuentas) => _cuentas = cuentas;

    public Task<UsuarioDto> Handle(UsuarioActualQuery request, CancellationToken cancellationToken) =>
        _cuentas.CargarAsync(request.UsuarioId, request.UsuarioId, cancellationToken);
}

public sealed record SocialCommand(string Proveedor, string IdToken, string NombreDispositivo) : IRequest<SesionDto>;

public sealed class SocialHandler : IRequestHandler<SocialCommand, SesionDto>
{
    private readonly IVerificadorIdentidad _identidad;
    private readonly ICuentaRepositorio _cuentas;
    private readonly IEmisorTokens _tokens;
    private readonly IPresencia _presencia;

    public SocialHandler(IVerificadorIdentidad identidad, ICuentaRepositorio cuentas, IEmisorTokens tokens, IPresencia presencia)
    {
        _identidad = identidad;
        _cuentas = cuentas;
        _tokens = tokens;
        _presencia = presencia;
    }

    public async Task<SesionDto> Handle(SocialCommand request, CancellationToken cancellationToken)
    {
        var perfil = request.Proveedor == "apple"
            ? await _identidad.AppleAsync(request.IdToken, cancellationToken)
            : await _identidad.GoogleAsync(request.IdToken, cancellationToken);
        var cuenta = await _cuentas.BuscarPorProveedorAsync(perfil.Proveedor, perfil.Identificador, cancellationToken)
            ?? await _cuentas.BuscarPorCorreoAsync(perfil.Correo, cancellationToken);
        long id;
        if (cuenta is null)
        {
            var baseNombre = string.IsNullOrWhiteSpace(perfil.Nombre) ? perfil.Correo.Split('@')[0] : perfil.Nombre.Trim();
            var nombre = baseNombre.Length > 40 ? baseNombre[..40] : baseNombre;
            var sufijo = 0;
            while (await _cuentas.ExisteNombreAsync(nombre, cancellationToken))
            {
                sufijo++;
                var extra = sufijo.ToString();
                nombre = (baseNombre.Length + extra.Length > 40 ? baseNombre[..(40 - extra.Length)] : baseNombre) + extra;
            }

            id = await _cuentas.CrearAsync(nombre, perfil.Correo, null, perfil.Proveedor, perfil.Identificador, cancellationToken);
            await _cuentas.MarcarVerificadoAsync(id, cancellationToken);
        }
        else
        {
            id = cuenta.Id;
        }

        return await RegistrarHandler.EmitirAsync(_cuentas, _tokens, _presencia, id, request.NombreDispositivo, cancellationToken);
    }
}

public sealed record RecuperarCommand(string CorreoElectronico) : IRequest;

public sealed class RecuperarHandler : IRequestHandler<RecuperarCommand>
{
    private readonly ICuentaRepositorio _cuentas;
    private readonly IHashContrasena _hash;
    private readonly IEmisorCorreo _correo;

    public RecuperarHandler(ICuentaRepositorio cuentas, IHashContrasena hash, IEmisorCorreo correo)
    {
        _cuentas = cuentas;
        _hash = hash;
        _correo = correo;
    }

    public async Task Handle(RecuperarCommand request, CancellationToken cancellationToken)
    {
        var correo = request.CorreoElectronico.Trim().ToLowerInvariant();
        var cuenta = await _cuentas.BuscarPorCorreoAsync(correo, cancellationToken);
        if (cuenta is null || cuenta.ProveedorAutenticacion != "local")
        {
            return;
        }

        await RegistrarHandler.EnviarOtpAsync(_cuentas, _hash, _correo, correo, "recuperar_contrasena", cancellationToken);
    }
}

public sealed record RestablecerCommand(string CorreoElectronico, string Codigo, string Contrasena) : IRequest;

public sealed class RestablecerValidator : AbstractValidator<RestablecerCommand>
{
    public RestablecerValidator()
    {
        RuleFor(x => x.CorreoElectronico).NotEmpty().EmailAddress();
        RuleFor(x => x.Codigo).NotEmpty().Length(6);
        RuleFor(x => x.Contrasena).MinimumLength(8);
    }
}

public sealed class RestablecerHandler : IRequestHandler<RestablecerCommand>
{
    private readonly ICuentaRepositorio _cuentas;
    private readonly IHashContrasena _hash;

    public RestablecerHandler(ICuentaRepositorio cuentas, IHashContrasena hash)
    {
        _cuentas = cuentas;
        _hash = hash;
    }

    public async Task Handle(RestablecerCommand request, CancellationToken cancellationToken)
    {
        var correo = request.CorreoElectronico.Trim().ToLowerInvariant();
        var hashes = await _cuentas.OtpsVigentesAsync(correo, "recuperar_contrasena", cancellationToken);
        var coincide = hashes.FirstOrDefault(hash => _hash.Verificar(request.Codigo, hash))
            ?? throw new ValidationException("codigo", "El codigo no es valido o ha expirado.");
        var cuenta = await _cuentas.BuscarPorCorreoAsync(correo, cancellationToken)
            ?? throw new NotFoundException("El usuario no existe.");
        await _cuentas.ActualizarContrasenaAsync(cuenta.Id, _hash.Generar(request.Contrasena), cancellationToken);
        await _cuentas.MarcarOtpUsadoAsync(correo, "recuperar_contrasena", coincide, cancellationToken);
        await _cuentas.RevocarRefreshAsync(cuenta.Id, cancellationToken);
    }
}

public sealed record ReenviarCorreoCommand(long UsuarioId) : IRequest;

public sealed class ReenviarCorreoHandler : IRequestHandler<ReenviarCorreoCommand>
{
    private readonly ICuentaRepositorio _cuentas;
    private readonly IHashContrasena _hash;
    private readonly IEmisorCorreo _correo;

    public ReenviarCorreoHandler(ICuentaRepositorio cuentas, IHashContrasena hash, IEmisorCorreo correo)
    {
        _cuentas = cuentas;
        _hash = hash;
        _correo = correo;
    }

    public async Task Handle(ReenviarCorreoCommand request, CancellationToken cancellationToken)
    {
        var cuenta = await _cuentas.BuscarPorIdAsync(request.UsuarioId, cancellationToken)
            ?? throw new NotFoundException("El usuario no existe.");
        await RegistrarHandler.EnviarOtpAsync(_cuentas, _hash, _correo, cuenta.CorreoElectronico, "verificar_correo", cancellationToken);
    }
}

public sealed record VerificarCorreoCommand(long UsuarioId, string Codigo) : IRequest<UsuarioDto>;

public sealed class VerificarCorreoHandler : IRequestHandler<VerificarCorreoCommand, UsuarioDto>
{
    private readonly ICuentaRepositorio _cuentas;
    private readonly IHashContrasena _hash;

    public VerificarCorreoHandler(ICuentaRepositorio cuentas, IHashContrasena hash)
    {
        _cuentas = cuentas;
        _hash = hash;
    }

    public async Task<UsuarioDto> Handle(VerificarCorreoCommand request, CancellationToken cancellationToken)
    {
        var cuenta = await _cuentas.BuscarPorIdAsync(request.UsuarioId, cancellationToken)
            ?? throw new NotFoundException("El usuario no existe.");
        var hashes = await _cuentas.OtpsVigentesAsync(cuenta.CorreoElectronico, "verificar_correo", cancellationToken);
        var coincide = hashes.FirstOrDefault(hash => _hash.Verificar(request.Codigo, hash))
            ?? throw new ValidationException("codigo", "El codigo no es valido o ha expirado.");
        await _cuentas.MarcarVerificadoAsync(cuenta.Id, cancellationToken);
        await _cuentas.MarcarOtpUsadoAsync(cuenta.CorreoElectronico, "verificar_correo", coincide, cancellationToken);
        return await _cuentas.CargarAsync(cuenta.Id, cuenta.Id, cancellationToken);
    }
}
