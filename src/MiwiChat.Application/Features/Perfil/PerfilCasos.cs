using FluentValidation;
using MediatR;
using MiwiChat.Application.Abstractions;
using MiwiChat.Application.Common.Exceptions;
using ValidationException = MiwiChat.Application.Common.Exceptions.ValidationException;
using MiwiChat.Application.Contratos;

namespace MiwiChat.Application.Features.Catalogo {

public sealed record PaisesQuery : IRequest<ListaDto<CatalogoDto>>;
public sealed class PaisesHandler : IRequestHandler<PaisesQuery, ListaDto<CatalogoDto>>
{
    private readonly ICatalogoRepositorio _catalogo;
    public PaisesHandler(ICatalogoRepositorio catalogo) => _catalogo = catalogo;
    public async Task<ListaDto<CatalogoDto>> Handle(PaisesQuery request, CancellationToken cancellationToken) =>
        new() { Data = await _catalogo.PaisesAsync(cancellationToken) };
}

public sealed record CiudadesQuery(long? PaisId) : IRequest<ListaDto<CatalogoDto>>;
public sealed class CiudadesHandler : IRequestHandler<CiudadesQuery, ListaDto<CatalogoDto>>
{
    private readonly ICatalogoRepositorio _catalogo;
    public CiudadesHandler(ICatalogoRepositorio catalogo) => _catalogo = catalogo;
    public async Task<ListaDto<CatalogoDto>> Handle(CiudadesQuery request, CancellationToken cancellationToken) =>
        new() { Data = await _catalogo.CiudadesAsync(request.PaisId, cancellationToken) };
}

public sealed record IdiomasQuery : IRequest<ListaDto<CatalogoDto>>;
public sealed class IdiomasHandler : IRequestHandler<IdiomasQuery, ListaDto<CatalogoDto>>
{
    private readonly ICatalogoRepositorio _catalogo;
    public IdiomasHandler(ICatalogoRepositorio catalogo) => _catalogo = catalogo;
    public async Task<ListaDto<CatalogoDto>> Handle(IdiomasQuery request, CancellationToken cancellationToken) =>
        new() { Data = await _catalogo.IdiomasAsync(cancellationToken) };
}

public sealed record InteresesQuery : IRequest<ListaDto<CatalogoDto>>;
public sealed class InteresesHandler : IRequestHandler<InteresesQuery, ListaDto<CatalogoDto>>
{
    private readonly ICatalogoRepositorio _catalogo;
    public InteresesHandler(ICatalogoRepositorio catalogo) => _catalogo = catalogo;
    public async Task<ListaDto<CatalogoDto>> Handle(InteresesQuery request, CancellationToken cancellationToken) =>
        new() { Data = await _catalogo.InteresesAsync(cancellationToken) };
}

}
namespace MiwiChat.Application.Features.Perfil {

public sealed record ActualizarPerfilCommand(long UsuarioId, string? NombreMostrar, DateOnly? FechaNacimiento, string? Genero, string? Biografia, long? PaisId, long? CiudadId, bool? MostrarEdad, bool? MostrarCiudad) : IRequest<UsuarioDto>;

public sealed class ActualizarPerfilValidator : AbstractValidator<ActualizarPerfilCommand>
{
    public ActualizarPerfilValidator()
    {
        RuleFor(x => x.NombreMostrar).MaximumLength(80);
        RuleFor(x => x.Biografia).MaximumLength(500);
        RuleFor(x => x.FechaNacimiento).Must(fecha => fecha is null || fecha.Value <= DateOnly.FromDateTime(DateTime.UtcNow.AddYears(-18)))
            .WithMessage("Debes tener al menos 18 años.");
    }
}

public sealed class ActualizarPerfilHandler : IRequestHandler<ActualizarPerfilCommand, UsuarioDto>
{
    private readonly IPerfilRepositorio _perfil;
    private readonly ICuentaRepositorio _cuentas;
    public ActualizarPerfilHandler(IPerfilRepositorio perfil, ICuentaRepositorio cuentas)
    {
        _perfil = perfil;
        _cuentas = cuentas;
    }

    public async Task<UsuarioDto> Handle(ActualizarPerfilCommand request, CancellationToken cancellationToken)
    {
        var actual = await _cuentas.CargarAsync(request.UsuarioId, request.UsuarioId, cancellationToken);
        var perfil = actual.Perfil ?? new PerfilDto();
        perfil.NombreMostrar = request.NombreMostrar ?? perfil.NombreMostrar;
        perfil.FechaNacimiento = request.FechaNacimiento ?? perfil.FechaNacimiento;
        perfil.Genero = request.Genero ?? perfil.Genero;
        perfil.Biografia = request.Biografia ?? perfil.Biografia;
        perfil.MostrarEdad = request.MostrarEdad ?? perfil.MostrarEdad;
        perfil.MostrarCiudad = request.MostrarCiudad ?? perfil.MostrarCiudad;
        if (request.PaisId is not null) perfil.Pais = new PaisDto { Id = request.PaisId.Value };
        if (request.CiudadId is not null) perfil.Ciudad = new CiudadDto { Id = request.CiudadId.Value };
        await _perfil.ActualizarAsync(request.UsuarioId, perfil, cancellationToken);
        await _perfil.RecalcularOnboardingAsync(request.UsuarioId, cancellationToken);
        return await _cuentas.CargarAsync(request.UsuarioId, request.UsuarioId, cancellationToken);
    }
}

public sealed record SincronizarIdiomasCommand(long UsuarioId, IReadOnlyList<IdiomaEntrada> Idiomas) : IRequest<UsuarioDto>;
public sealed record IdiomaEntrada(long IdiomaId, string Nivel, bool EsPrincipal);
public sealed class SincronizarIdiomasHandler : IRequestHandler<SincronizarIdiomasCommand, UsuarioDto>
{
    private readonly IPerfilRepositorio _perfil;
    private readonly ICuentaRepositorio _cuentas;
    public SincronizarIdiomasHandler(IPerfilRepositorio perfil, ICuentaRepositorio cuentas)
    {
        _perfil = perfil;
        _cuentas = cuentas;
    }

    public async Task<UsuarioDto> Handle(SincronizarIdiomasCommand request, CancellationToken cancellationToken)
    {
        if (request.Idiomas.Count > 8) throw new ValidationException("idiomas", "Puedes elegir hasta 8 idiomas.");
        await _perfil.SincronizarIdiomasAsync(request.UsuarioId, request.Idiomas.Select(i => (i.IdiomaId, i.Nivel, i.EsPrincipal)).ToArray(), cancellationToken);
        await _perfil.RecalcularOnboardingAsync(request.UsuarioId, cancellationToken);
        return await _cuentas.CargarAsync(request.UsuarioId, request.UsuarioId, cancellationToken);
    }
}

public sealed record SincronizarInteresesCommand(long UsuarioId, IReadOnlyList<long> Ids) : IRequest<UsuarioDto>;
public sealed class SincronizarInteresesHandler : IRequestHandler<SincronizarInteresesCommand, UsuarioDto>
{
    private readonly IPerfilRepositorio _perfil;
    private readonly ICuentaRepositorio _cuentas;
    public SincronizarInteresesHandler(IPerfilRepositorio perfil, ICuentaRepositorio cuentas)
    {
        _perfil = perfil;
        _cuentas = cuentas;
    }

    public async Task<UsuarioDto> Handle(SincronizarInteresesCommand request, CancellationToken cancellationToken)
    {
        if (request.Ids.Count > 12) throw new ValidationException("interes_ids", "Puedes elegir hasta 12 intereses.");
        await _perfil.SincronizarInteresesAsync(request.UsuarioId, request.Ids, cancellationToken);
        await _perfil.RecalcularOnboardingAsync(request.UsuarioId, cancellationToken);
        return await _cuentas.CargarAsync(request.UsuarioId, request.UsuarioId, cancellationToken);
    }
}

public sealed record SubirFotoCommand(long UsuarioId, ArchivoEntrante Archivo) : IRequest<UsuarioDto>;
public sealed class SubirFotoHandler : IRequestHandler<SubirFotoCommand, UsuarioDto>
{
    private readonly IAlmacenArchivos _archivos;
    private readonly IPerfilRepositorio _perfil;
    private readonly ICuentaRepositorio _cuentas;
    public SubirFotoHandler(IAlmacenArchivos archivos, IPerfilRepositorio perfil, ICuentaRepositorio cuentas)
    {
        _archivos = archivos;
        _perfil = perfil;
        _cuentas = cuentas;
    }

    public async Task<UsuarioDto> Handle(SubirFotoCommand request, CancellationToken cancellationToken)
    {
        if (request.Archivo.Contenido.Length > 5 * 1024 * 1024)
        {
            throw new ValidationException("foto", "La foto supera 5 MB.");
        }

        var guardado = await _archivos.GuardarAsync($"fotos/{request.UsuarioId}", request.Archivo, cancellationToken);
        await _perfil.AgregarFotoAsync(request.UsuarioId, guardado, cancellationToken);
        await _perfil.RecalcularOnboardingAsync(request.UsuarioId, cancellationToken);
        return await _cuentas.CargarAsync(request.UsuarioId, request.UsuarioId, cancellationToken);
    }
}

public sealed record FotoPrincipalCommand(long UsuarioId, long FotoId) : IRequest<UsuarioDto>;
public sealed class FotoPrincipalHandler : IRequestHandler<FotoPrincipalCommand, UsuarioDto>
{
    private readonly IPerfilRepositorio _perfil;
    private readonly ICuentaRepositorio _cuentas;
    public FotoPrincipalHandler(IPerfilRepositorio perfil, ICuentaRepositorio cuentas)
    {
        _perfil = perfil;
        _cuentas = cuentas;
    }

    public async Task<UsuarioDto> Handle(FotoPrincipalCommand request, CancellationToken cancellationToken)
    {
        await _perfil.MarcarFotoPrincipalAsync(request.UsuarioId, request.FotoId, cancellationToken);
        return await _cuentas.CargarAsync(request.UsuarioId, request.UsuarioId, cancellationToken);
    }
}

public sealed record EliminarFotoCommand(long UsuarioId, long FotoId) : IRequest<UsuarioDto>;
public sealed class EliminarFotoHandler : IRequestHandler<EliminarFotoCommand, UsuarioDto>
{
    private readonly IPerfilRepositorio _perfil;
    private readonly ICuentaRepositorio _cuentas;
    public EliminarFotoHandler(IPerfilRepositorio perfil, ICuentaRepositorio cuentas)
    {
        _perfil = perfil;
        _cuentas = cuentas;
    }

    public async Task<UsuarioDto> Handle(EliminarFotoCommand request, CancellationToken cancellationToken)
    {
        await _perfil.EliminarFotoAsync(request.UsuarioId, request.FotoId, cancellationToken);
        await _perfil.RecalcularOnboardingAsync(request.UsuarioId, cancellationToken);
        return await _cuentas.CargarAsync(request.UsuarioId, request.UsuarioId, cancellationToken);
    }
}

public sealed record VerPreferenciasQuery(long UsuarioId) : IRequest<PreferenciasDto>;
public sealed class VerPreferenciasHandler : IRequestHandler<VerPreferenciasQuery, PreferenciasDto>
{
    private readonly IPerfilRepositorio _perfil;
    public VerPreferenciasHandler(IPerfilRepositorio perfil) => _perfil = perfil;
    public Task<PreferenciasDto> Handle(VerPreferenciasQuery request, CancellationToken cancellationToken) =>
        _perfil.ObtenerPreferenciasAsync(request.UsuarioId, cancellationToken);
}

public sealed record ActualizarPreferenciasCommand(long UsuarioId, PreferenciasDto Datos) : IRequest<PreferenciasDto>;
public sealed class ActualizarPreferenciasHandler : IRequestHandler<ActualizarPreferenciasCommand, PreferenciasDto>
{
    private readonly IPerfilRepositorio _perfil;
    public ActualizarPreferenciasHandler(IPerfilRepositorio perfil) => _perfil = perfil;
    public async Task<PreferenciasDto> Handle(ActualizarPreferenciasCommand request, CancellationToken cancellationToken)
    {
        await _perfil.ActualizarPreferenciasAsync(request.UsuarioId, request.Datos, cancellationToken);
        return request.Datos;
    }
}
}
