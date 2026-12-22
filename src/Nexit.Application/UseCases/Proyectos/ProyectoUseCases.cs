using Nexit.Application.UseCases.SolicitudesEliminacion;
using Nexit.Application.DTOs.Proyectos;
using Nexit.Application.UseCases.Clientes;
using Nexit.Application.UseCases.Historial;
using Nexit.Core.Constants;
using Nexit.Core.Entities;
using Nexit.Core.Exceptions;
using Nexit.Core.Interfaces;
using Nexit.Core.Utils;

namespace Nexit.Application.UseCases.Proyectos;

public class CrearProyectoUseCase(IProyectoRepository repository, IClienteRepository clientes, IProveedorRepository proveedores, ICatalogosRepository catalogos, IHistorialCambioRepository historial, IUnitOfWork unitOfWork) : ICrearProyectoUseCase
{
    public async Task<ProyectoResponseDto> ExecuteAsync(CrearProyectoDto input, Guid usuarioId, string? usuarioRol, CancellationToken ct = default)
    {
        await ProyectoRules.ValidarReferencias(input, clientes, proveedores, catalogos, ct);
        var proyecto = ProyectoMapper.ToEntity(input); proyecto.CreatedBy = usuarioId;
        // Solo un administrador (o superior) puede asignar explícitamente el gerente responsable al
        // crear. Si quien crea el proyecto ya es gerente y no se especificó uno, se asigna a sí mismo
        // como dueño; en cualquier otro caso, el proyecto queda sin gerente hasta que se asigne.
        // Antes un miembro que mandaba gerenteId no recibía error y el valor se descartaba en silencio
        // (auditoría 2026-12-15): ahora se le dice, igual que al editar. Un director puede mandarse a sí mismo.
        if (input.GerenteId.HasValue && !ProyectoRules.EsAdminOAbove(usuarioRol) && !(usuarioRol == Roles.Manager && input.GerenteId == usuarioId))
            throw new ForbiddenOperationException("Solo un administrador puede asignar el gerente responsable de un proyecto.");
        proyecto.GerenteId = ProyectoRules.EsAdminOAbove(usuarioRol) ? input.GerenteId
            : usuarioRol == Roles.Manager ? usuarioId
            : null;
        await repository.AddAsync(proyecto, ct);
        await HistorialRegistrador.RegistrarCreacionAsync(historial, "proyecto", proyecto.Id, usuarioId, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return ProyectoMapper.ToResponse(proyecto);
    }
}

public class ActualizarProyectoUseCase(IProyectoRepository repository, IClienteRepository clientes, IProveedorRepository proveedores, ICatalogosRepository catalogos, IHistorialCambioRepository historial, IUnitOfWork unitOfWork) : IActualizarProyectoUseCase
{
    public async Task<ProyectoResponseDto> ExecuteAsync(ActualizarProyectoDto input, Guid usuarioId, string? usuarioRol, CancellationToken ct = default)
    {
        var proyecto = await repository.GetByIdAsync(input.Id, ct) ?? throw new EntityNotFoundException("Proyecto", input.Id);
        if (input.Version.HasValue && input.Version.Value != proyecto.Version) throw new ConflictoEdicionException(); // edición simultánea, ver ActualizarClienteUseCase
        var antes = CambioDetector.Snapshot(proyecto);
        await ProyectoRules.ValidarReferencias(input, clientes, proveedores, catalogos, ct);
        var cambianFechas = input.FechaSolicitud?.Date != proyecto.FechaSolicitud?.Date || input.FechaEvento?.Date != proyecto.FechaEvento?.Date;
        if (cambianFechas && !Validators.Proyectos.CrearProyectoValidator.FechasEnOrden(input.FechaSolicitud, input.FechaEvento))
            throw new DatosInvalidosException("La fecha del evento no puede ser anterior a la fecha de solicitud.");
        if (input.GerenteId != proyecto.GerenteId && !ProyectoRules.EsAdminOAbove(usuarioRol))
            throw new ForbiddenOperationException("Solo un administrador puede reasignar el gerente responsable de un proyecto.");
        ProyectoMapper.Apply(input, proyecto); proyecto.UpdatedAt = DateTime.UtcNow; proyecto.UpdatedBy = usuarioId;
        repository.Update(proyecto);
        await HistorialRegistrador.RegistrarEdicionAsync(historial, "proyecto", proyecto.Id, usuarioId, antes, proyecto, ct);
        await unitOfWork.SaveChangesAsync(ct);
        return ProyectoMapper.ToResponse(proyecto);
    }
}

public class ConsultarProyectosUseCase(IProyectoRepository repository) : IConsultarProyectosUseCase
{
    public async Task<IReadOnlyList<ProyectoResponseDto>> ListAsync(CancellationToken ct = default) => (await repository.GetAllAsync(ct)).Select(ProyectoMapper.ToResponse).ToList();
    public async Task<ProyectosPaginaDto> PaginaAsync(FiltroProyectos filtro, CancellationToken ct = default)
    {
        var (items, total) = await repository.BuscarPaginaAsync(filtro, ct);
        var r = await repository.ResumenAsync(DateTime.UtcNow, ct);
        return new ProyectosPaginaDto
        {
            Items = items.Select(ProyectoMapper.ToResponse).ToList(), Total = total,
            Pagina = Math.Max(1, filtro.Pagina), TamanoPagina = Math.Clamp(filtro.TamanoPagina, 1, 200),
            Resumen = new ProyectosResumenDto { Total = r.Total, EnCurso = r.EnCurso, Proximos30Dias = r.Proximos30Dias, SinProveedor = r.SinProveedor, SinGerente = r.SinGerente, Proximos7Dias = r.Proximos7Dias },
        };
    }
    public async Task<ProyectoResponseDto> GetByIdAsync(Guid id, CancellationToken ct = default) => ProyectoMapper.ToResponse(await repository.GetByIdAsync(id, ct) ?? throw new EntityNotFoundException("Proyecto", id));
}

/// <summary>
/// "A qué proyecto atender primero" (docs/21, docs/22) -- Nivel 1 de la propuesta: puntúa con
/// <see cref="PrioridadProyectoCalculador"/> todos los proyectos que no estén ya en un estado
/// terminal (no tiene sentido priorizar algo que ya se finalizó, canceló, no se ejecutó o ya se
/// facturó), y los devuelve ordenados de mayor a menor puntaje.
/// </summary>
public class ConsultarPrioridadProyectosUseCase(IProyectoRepository repository, ICatalogosRepository catalogos) : IConsultarPrioridadProyectosUseCase
{
    public async Task<IReadOnlyList<ProyectoPrioridadResponseDto>> ExecuteAsync(CancellationToken ct = default)
    {
        var estados = await catalogos.GetEstadosAsync(null, ct);
        // Set de nombres centralizado en EstadosProyectoTerminales.Nombres (docs/24) -- lo comparte
        // con ConsultarPrioridadClientesUseCase, antes estaba duplicado acá.
        var idsTerminales = estados.Where(e => EstadosProyectoTerminales.Nombres.Contains(e.Nombre)).Select(e => e.Id).ToHashSet();

        var ahora = DateTime.UtcNow;
        return (await repository.GetAllConSeguimientoAsync(ct))
            .Where(p => !idsTerminales.Contains(p.EstadoId))
            .Select(p =>
            {
                // La entrada más reciente de la bitácora de seguimiento es la señal de "última
                // actividad" (docs/21) -- si todavía no tiene ninguna, se usa la fecha de creación,
                // así un proyecto recién creado también puede puntuarse (no queda sin actividad = null).
                var ultimaActividad = p.Seguimiento.Count > 0 ? p.Seguimiento.Max(s => s.Fecha) : p.CreatedAt;
                var resultado = PrioridadProyectoCalculador.Calcular(p, ultimaActividad, ahora);
                return new ProyectoPrioridadResponseDto { ProyectoId = p.Id, Nombre = p.Nombre, Puntaje = resultado.Puntaje, Razones = resultado.Razones.ToList() };
            })
            .OrderByDescending(x => x.Puntaje).ThenBy(x => x.Nombre)
            .ToList();
    }
}

public class EliminarProyectoUseCase(
    IProyectoRepository repository, IHistorialCambioRepository historial,
    IUsuarioRepository usuarios, INotificacionRepository notificaciones, IUnitOfWork unitOfWork,
    ISolicitudEliminacionRepository solicitudes) : IEliminarProyectoUseCase
{
    public async Task ExecuteAsync(Guid id, Guid usuarioId, string? rol, CancellationToken ct = default)
    {
        if (await repository.GetByIdAsync(id, ct) is null) throw new EntityNotFoundException("Proyecto", id);
        await repository.DeleteAsync(id, ct);
        await HistorialRegistrador.RegistrarEliminacionAsync(historial, "proyecto", id, usuarioId, ct);
        await CierreSolicitudesEliminacion.CerrarPorBorradoDirectoAsync(solicitudes, notificaciones, TiposEntidadEliminable.Proyecto, id, usuarioId, ct);
        // Eliminar aca es SuperAdminOnly (Alicia 2026-09-18, corrigio la decision anterior:
        // antes tambien podian manager/admin/director) -- ya no hace falta notificar a nadie
        // aparte, porque solo hay un rol que puede llegar a este punto.
        await unitOfWork.SaveChangesAsync(ct);
    }
}

public class CalificarProveedorProyectoUseCase(IProyectoRepository repository, IProveedorRepository proveedores, IHistorialCambioRepository historial, IUnitOfWork unitOfWork) : ICalificarProveedorProyectoUseCase
{
    public async Task<CalificacionProveedorDto> ExecuteAsync(Guid proyectoId, Guid proveedorId, int? calificacion, Guid usuarioId, string? usuarioRol, CancellationToken ct = default)
    {
        if (calificacion is < 1 or > 5) throw new DatosInvalidosException("La calificación debe estar entre 1 y 5 estrellas.");
        var proyecto = await repository.GetByIdAsync(proyectoId, ct) ?? throw new EntityNotFoundException("Proyecto", proyectoId);
        if (proyecto.GerenteId != usuarioId && !ProyectoRules.EsAdminOAbove(usuarioRol))
            throw new ForbiddenOperationException("Solo el Project Manager de este proyecto o un administrador puede calificar a sus proveedores.");
        var asignado = proyecto.Proveedores.FirstOrDefault(x => x.ProveedorId == proveedorId)
            ?? throw new DatosInvalidosException("Ese proveedor no está asignado a este proyecto.");
        if (asignado.Calificacion == calificacion) return ProyectoMapper.ToCalificacion(asignado);

        var anterior = asignado.Calificacion;
        asignado.Calificacion = calificacion;
        asignado.CalificadoPor = calificacion.HasValue ? usuarioId : null;
        asignado.CalificadoEn = calificacion.HasValue ? DateTime.UtcNow : null;

        // Queda en el historial de los dos: en el del proyecto con el nombre del proveedor y al revés.
        var proveedor = await proveedores.GetByIdAsync(proveedorId, ct);
        HistorialCambio Cambio(string tipo, Guid id, string campo, string? otro) => new()
        {
            TipoEntidad = tipo, EntidadId = id, UsuarioId = usuarioId, Accion = "edicion", Campo = campo,
            ValorAnterior = Texto(anterior, otro), ValorNuevo = Texto(calificacion, otro)
        };
        await historial.AddRangeAsync([
            Cambio("proyecto", proyectoId, "calificación de proveedor", proveedor?.Nombre),
            Cambio("proveedor", proveedorId, "calificación por proyecto", proyecto.Nombre)], ct);
        await unitOfWork.SaveChangesAsync(ct);
        return ProyectoMapper.ToCalificacion(asignado);
    }

    private static string Texto(int? calificacion, string? nombre) => $"{nombre}: {(calificacion.HasValue ? $"{calificacion} de 5" : "sin calificar")}";
}

public class AgregarSeguimientoProyectoUseCase(IProyectoRepository repository, IUnitOfWork unitOfWork) : IAgregarSeguimientoProyectoUseCase
{
    public async Task<SeguimientoProyectoDto> ExecuteAsync(Guid proyectoId, CrearSeguimientoProyectoDto input, Guid usuarioId, CancellationToken ct = default)
    {
        var proyecto = await repository.GetByIdAsync(proyectoId, ct) ?? throw new EntityNotFoundException("Proyecto", proyectoId);
        // Id = Guid.Empty a propósito: se agrega por la navegación de un proyecto ya rastreado, y con un
        // Guid ya asignado EF lo toma como fila existente y manda un UPDATE que falla (409 de
        // concurrencia) -- mismo caso que los teléfonos en ActualizarClienteUseCase (auditoría 2026-12-15).
        var seguimiento = new ProyectoSeguimiento { Id = Guid.Empty, ProyectoId = proyecto.Id, AutorId = usuarioId, Area = input.Area, Fecha = input.Fecha ?? DateTime.UtcNow, Nota = input.Nota };
        proyecto.Seguimiento.Add(seguimiento); await unitOfWork.SaveChangesAsync(ct);
        return ProyectoMapper.ToResponse(seguimiento);
    }
}

/// <summary>Lista la bitácora completa de un proyecto (docs/29 -- gap encontrado al conectar el frontend: antes solo existía el POST para agregar, sin GET para listar lo que ya había).</summary>
public class ConsultarSeguimientoProyectoUseCase(IProyectoRepository repository) : IConsultarSeguimientoProyectoUseCase
{
    public async Task<IReadOnlyList<SeguimientoProyectoDto>> ExecuteAsync(Guid proyectoId, CancellationToken ct = default)
    {
        var proyecto = await repository.GetByIdAsync(proyectoId, ct) ?? throw new EntityNotFoundException("Proyecto", proyectoId);
        return proyecto.Seguimiento.OrderByDescending(s => s.Fecha).Select(ProyectoMapper.ToResponse).ToList();
    }
}

internal static class ProyectoMapper
{
    public static Proyecto ToEntity(CrearProyectoDto dto) { var entity = new Proyecto(); Apply(dto, entity); return entity; }
    public static void Apply(CrearProyectoDto dto, Proyecto entity)
    {
        entity.Nombre = dto.Nombre; entity.ClienteId = dto.ClienteId; entity.ContactoProyecto = dto.ContactoProyecto; entity.TipoProyecto = dto.TipoProyecto; entity.Prioridad = dto.Prioridad; entity.Ciudad = dto.Ciudad; entity.SedeNext = dto.SedeNext; entity.FechaSolicitud = dto.FechaSolicitud; entity.FechaEvento = dto.FechaEvento; entity.EstadoId = dto.EstadoId; entity.PorcentajeAvance = dto.PorcentajeAvance; entity.PropuestaEstado = dto.PropuestaEstado; entity.NumeroFactura = dto.NumeroFactura; entity.Pagado = dto.Pagado; entity.FechaPago = dto.FechaPago; entity.Notas = dto.Notas; entity.Valor = dto.Valor; entity.Moneda = dto.Moneda; entity.GerenteId = dto.GerenteId;
        // Guid.Empty (no Guid.NewGuid()) para los miembros de equipo nuevos -- ver el comentario detallado
        // en ActualizarClienteUseCase (ClienteUseCases.cs) sobre por qué un Id ya asignado hace que EF Core
        // confunda un ProyectoEquipo nuevo con uno existente cuando el proyecto padre ya está rastreado.
        entity.Equipo.Clear(); foreach (var miembro in dto.Equipo) entity.Equipo.Add(new ProyectoEquipo { Id = miembro.Id ?? Guid.Empty, ProyectoId = entity.Id, Rol = miembro.Rol, Nombre = miembro.Nombre });
        // Solo se quitan los que salieron y se agregan los nuevos: vaciar y recrear la lista borraría la
        // calificación de los proveedores que siguen en el proyecto cada vez que alguien lo edita.
        var idsProveedores = dto.ProveedorIds.ToHashSet();
        foreach (var fuera in entity.Proveedores.Where(x => !idsProveedores.Contains(x.ProveedorId)).ToList()) entity.Proveedores.Remove(fuera);
        foreach (var proveedorId in idsProveedores.Except(entity.Proveedores.Select(x => x.ProveedorId)).ToList()) entity.Proveedores.Add(new ProyectoProveedor { ProyectoId = entity.Id, ProveedorId = proveedorId });
    }
    public static ProyectoResponseDto ToResponse(Proyecto entity) => new()
    {
        Id = entity.Id, Nombre = entity.Nombre, ClienteId = entity.ClienteId, ContactoProyecto = entity.ContactoProyecto, TipoProyecto = entity.TipoProyecto, Prioridad = entity.Prioridad, Ciudad = entity.Ciudad, SedeNext = entity.SedeNext, FechaSolicitud = entity.FechaSolicitud, FechaEvento = entity.FechaEvento, EstadoId = entity.EstadoId, PorcentajeAvance = entity.PorcentajeAvance, PropuestaEstado = entity.PropuestaEstado, NumeroFactura = entity.NumeroFactura, Pagado = entity.Pagado, FechaPago = entity.FechaPago, Notas = entity.Notas, Valor = entity.Valor, Moneda = entity.Moneda, GerenteId = entity.GerenteId, CreatedAt = entity.CreatedAt, UpdatedAt = entity.UpdatedAt, Version = entity.Version,
        Equipo = entity.Equipo.Select(x => new ProyectoEquipoDto { Id = x.Id, Rol = x.Rol, Nombre = x.Nombre }).ToList(), ProveedorIds = entity.Proveedores.Select(x => x.ProveedorId).ToList(),
        CalificacionesProveedores = entity.Proveedores.Where(x => x.Calificacion.HasValue).Select(ToCalificacion).ToList()
    };
    public static CalificacionProveedorDto ToCalificacion(ProyectoProveedor x) => new() { ProveedorId = x.ProveedorId, Calificacion = x.Calificacion, CalificadoEn = x.CalificadoEn };
    public static SeguimientoProyectoDto ToResponse(ProyectoSeguimiento entity) => new() { Id = entity.Id, AutorId = entity.AutorId, Area = entity.Area, Fecha = entity.Fecha, Nota = entity.Nota, CreatedAt = entity.CreatedAt };
}

internal static class ProyectoRules
{
    public static bool EsAdminOAbove(string? rol) => rol is Roles.Admin or Roles.SuperAdmin;

    public static async Task ValidarReferencias(CrearProyectoDto dto, IClienteRepository clientes, IProveedorRepository proveedores, ICatalogosRepository catalogos, CancellationToken ct)
    {
        if (dto.ClienteId.HasValue && await clientes.GetByIdAsync(dto.ClienteId.Value, ct) is null) throw new DatosInvalidosException("El cliente indicado no existe.");
        if (await catalogos.GetEstadoAsync(dto.EstadoId, ct) is null) throw new DatosInvalidosException("El estado indicado no existe.");
        foreach (var proveedorId in dto.ProveedorIds.Distinct())
            if (await proveedores.GetByIdAsync(proveedorId, ct) is null) throw new DatosInvalidosException("Uno de los proveedores indicados no existe.");
    }
}
