using Microsoft.EntityFrameworkCore;
using Nexit.Core.Entities;

namespace Nexit.Infrastructure.Data;

public class NexitDbContext(DbContextOptions<NexitDbContext> options) : DbContext(options)
{
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<Pais> Paises => Set<Pais>();
    public DbSet<Region> Regiones => Set<Region>();
    public DbSet<Ciudad> Ciudades => Set<Ciudad>();
    public DbSet<CategoriaProveedor> CategoriasProveedor => Set<CategoriaProveedor>();
    public DbSet<EstadoProveedor> EstadosProveedor => Set<EstadoProveedor>();
    public DbSet<FaseProyecto> FasesProyecto => Set<FaseProyecto>();
    public DbSet<EstadoProyecto> EstadosProyecto => Set<EstadoProyecto>();
    public DbSet<EtapaCliente> EtapasCliente => Set<EtapaCliente>();
    public DbSet<Cliente> Clientes => Set<Cliente>();
    public DbSet<ClienteTelefono> ClienteTelefonos => Set<ClienteTelefono>();
    public DbSet<ClienteEmail> ClienteEmails => Set<ClienteEmail>();
    public DbSet<ClienteAdjunto> ClienteAdjuntos => Set<ClienteAdjunto>();
    public DbSet<ClienteNota> ClienteNotas => Set<ClienteNota>();
    public DbSet<Proveedor> Proveedores => Set<Proveedor>();
    public DbSet<ProveedorTelefono> ProveedorTelefonos => Set<ProveedorTelefono>();
    public DbSet<ProveedorEmail> ProveedorEmails => Set<ProveedorEmail>();
    public DbSet<ProveedorAdjunto> ProveedorAdjuntos => Set<ProveedorAdjunto>();
    public DbSet<DominioCorreoPermitido> DominiosCorreoPermitidos => Set<DominioCorreoPermitido>();
    public DbSet<Servicio> Servicios => Set<Servicio>();
    public DbSet<ProveedorServicio> ProveedorServicios => Set<ProveedorServicio>();
    public DbSet<Proyecto> Proyectos => Set<Proyecto>();
    public DbSet<ProyectoEquipo> ProyectoEquipo => Set<ProyectoEquipo>();
    public DbSet<ProyectoProveedor> ProyectoProveedores => Set<ProyectoProveedor>();
    public DbSet<ProyectoSeguimiento> ProyectoSeguimientos => Set<ProyectoSeguimiento>();
    public DbSet<ProyectoAdjunto> ProyectoAdjuntos => Set<ProyectoAdjunto>();
    public DbSet<InformeSnapshot> InformesSnapshot => Set<InformeSnapshot>();
    public DbSet<SolicitudEliminacion> SolicitudesEliminacion => Set<SolicitudEliminacion>();
    public DbSet<UsuarioEliminado> UsuariosEliminados => Set<UsuarioEliminado>();
    public DbSet<Notificacion> Notificaciones => Set<Notificacion>();
    public DbSet<HistorialCambio> HistorialCambios => Set<HistorialCambio>();
    public DbSet<ProveedorColaborador> ProveedorColaboradores => Set<ProveedorColaborador>();
    public DbSet<InvitacionEquipo> InvitacionesEquipo => Set<InvitacionEquipo>();
    public DbSet<RolConfig> RolesConfig => Set<RolConfig>();
    public DbSet<OpcionConfig> OpcionesConfig => Set<OpcionConfig>();

    /// <summary>
    /// Todas las columnas de fecha son <c>timestamp with time zone</c>, y Npgsql solo acepta
    /// DateTime con Kind=Utc para ese tipo. El front manda las fechas de los formularios como
    /// "2026-12-25" (input type="date"), que System.Text.Json deserializa con Kind=Unspecified, y
    /// cualquier fecha con desfase ("...-05:00") llega como Kind=Local -- las dos hacían fallar el
    /// guardado con un 409 genérico ("restricción de datos"), así que no se podía crear ni editar un
    /// proyecto con fecha (auditoría 2026-12-15). Se normaliza aquí, en un solo lugar, para que
    /// cubra API, importaciones y cualquier caso de uso futuro: Unspecified se toma como UTC (igual
    /// que como el front la vuelve a leer, con slice(0, 10)) y Local se convierte a UTC.
    /// </summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<UtcNullableDateTimeConverter>();
    }

    private static DateTime AUtc(DateTime valor) => valor.Kind switch
    {
        DateTimeKind.Utc => valor,
        DateTimeKind.Local => valor.ToUniversalTime(),
        _ => DateTime.SpecifyKind(valor, DateTimeKind.Utc),
    };

    private sealed class UtcDateTimeConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(
        v => AUtc(v), v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    private sealed class UtcNullableDateTimeConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime?, DateTime?>(
        v => v.HasValue ? AUtc(v.Value) : v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.Entity<Usuario>(entity =>
        {
            entity.ToTable("usuarios");
            entity.HasKey(x => x.Id);
            entity.Ignore(x => x.CreatedBy);
            entity.Ignore(x => x.UpdatedBy);
            entity.ToTable(t => t.HasCheckConstraint("ck_usuarios_rol", "rol IN ('super_admin', 'admin', 'manager', 'miembro')"));
            entity.HasIndex(x => x.Email).IsUnique();
            entity.Property(x => x.Email).HasMaxLength(255);
            entity.Property(x => x.Rol).HasDefaultValue("miembro"); entity.Property(x => x.Activo).HasDefaultValue(true); entity.Property(x => x.CreatedAt).HasDefaultValueSql("now()"); entity.Property(x => x.UpdatedAt).HasDefaultValueSql("now()");
            entity.Property(x => x.ContrasenaConfigurada).HasColumnName("contrasena_configurada").HasDefaultValue(false);
        });
        modelBuilder.Entity<UsuarioEliminado>(entity =>
        {
            entity.ToTable("usuarios_eliminados");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(x => x.Nombre).HasMaxLength(255).IsRequired();
            entity.Property(x => x.Apellido).HasMaxLength(255).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(255).IsRequired();
            entity.Property(x => x.Rol).HasMaxLength(20).IsRequired();
            entity.Property(x => x.FechaEliminacion).HasDefaultValueSql("now()");
            entity.HasIndex(x => x.UsuarioIdOriginal);
        });
        modelBuilder.Entity<Pais>(entity =>
        {
            entity.ToTable("paises"); entity.HasKey(x => x.Id); entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()"); entity.HasIndex(x => x.Nombre).IsUnique();
            entity.Property(x => x.Nombre).HasMaxLength(255).IsRequired(); entity.Property(x => x.EtiquetaRegion).HasColumnName("etiqueta_region").HasMaxLength(100).IsRequired();
            entity.HasMany(x => x.Regiones).WithOne(x => x.Pais).HasForeignKey(x => x.PaisId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<Region>(entity =>
        {
            entity.ToTable("regiones"); entity.HasKey(x => x.Id); entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()"); entity.HasIndex(x => new { x.PaisId, x.Nombre }).IsUnique();
            entity.Property(x => x.Nombre).HasMaxLength(255).IsRequired(); entity.HasMany(x => x.Ciudades).WithOne(x => x.Region).HasForeignKey(x => x.RegionId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<Ciudad>(entity => { entity.ToTable("ciudades"); entity.HasKey(x => x.Id); entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()"); entity.HasIndex(x => new { x.RegionId, x.Nombre }).IsUnique(); entity.Property(x => x.Nombre).HasMaxLength(255).IsRequired(); });
        modelBuilder.Entity<CategoriaProveedor>(entity => { entity.ToTable("categorias_proveedor"); entity.HasKey(x => x.Id); entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()"); entity.HasIndex(x => x.Nombre).IsUnique(); entity.Property(x => x.Nombre).HasMaxLength(255).IsRequired(); });
        // Catálogo editable de "Estados de gestión de proveedores" (2026-09-10, a pedido de Alicia) -- ver EstadoProveedor.cs.
        modelBuilder.Entity<EstadoProveedor>(entity => { entity.ToTable("estados_proveedor"); entity.HasKey(x => x.Id); entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()"); entity.HasIndex(x => x.Nombre).IsUnique(); entity.Property(x => x.Nombre).HasMaxLength(255).IsRequired(); });
        modelBuilder.Entity<FaseProyecto>(entity =>
        {
            entity.ToTable("fases_proyecto"); entity.HasKey(x => x.Fase); entity.HasIndex(x => x.Nombre).IsUnique(); entity.Property(x => x.Fase).HasColumnName("fase").ValueGeneratedNever(); entity.Property(x => x.Nombre).HasMaxLength(255).IsRequired();
            entity.HasMany(x => x.Estados).WithOne(x => x.FaseProyecto).HasForeignKey(x => x.Fase).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<EstadoProyecto>(entity => { entity.ToTable("estados_proyecto"); entity.HasKey(x => x.Id); entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()"); entity.HasIndex(x => x.Nombre).IsUnique(); entity.HasIndex(x => x.Orden).IsUnique(); entity.Property(x => x.Nombre).HasMaxLength(255).IsRequired(); });
        modelBuilder.Entity<EtapaCliente>(entity =>
        {
            entity.ToTable("etapas_cliente", t => t.HasCheckConstraint("ck_etapas_cliente_porcentaje", "porcentaje_proceso BETWEEN 0 AND 100"));
            entity.HasKey(x => x.Id); entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
            entity.HasIndex(x => x.Nombre).IsUnique(); entity.HasIndex(x => x.Orden).IsUnique();
            entity.Property(x => x.Nombre).HasMaxLength(255).IsRequired(); entity.Property(x => x.PorcentajeProceso).HasDefaultValue((short)0);
        });
        modelBuilder.Entity<Cliente>(entity =>
        {
            entity.ToTable("clientes", t =>
            {
                t.HasCheckConstraint("ck_clientes_estado", "estado IN ('Activo', 'Prospecto', 'Inactivo')");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
            entity.HasIndex(x => x.Nombre); entity.HasIndex(x => x.Ciudad);
            entity.Property(x => x.Nombre).HasMaxLength(255).IsRequired();
            entity.Property(x => x.Estado).HasDefaultValue("Activo");
            entity.HasIndex(x => x.Estado);
            entity.HasIndex(x => x.EtapaId);
            entity.Property(x => x.ValorReferenciaMonto).HasColumnType("numeric(18,2)");
            entity.Property(x => x.Moneda).HasMaxLength(3).HasDefaultValue("COP").IsRequired();
            entity.HasOne<Pais>().WithMany().HasForeignKey(x => x.PaisId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Region>().WithMany().HasForeignKey(x => x.RegionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Ciudad>().WithMany().HasForeignKey(x => x.CiudadId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<EtapaCliente>().WithMany().HasForeignKey(x => x.EtapaId).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(x => x.Telefonos).WithOne(x => x.Cliente).HasForeignKey(x => x.ClienteId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(x => x.Emails).WithOne(x => x.Cliente).HasForeignKey(x => x.ClienteId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(x => x.Proyectos).WithOne(x => x.Cliente).HasForeignKey(x => x.ClienteId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne<Usuario>().WithMany(x => x.ClientesCreados).HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.SetNull);
            entity.Property(x => x.Version).HasColumnName("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
        });
        modelBuilder.Entity<ClienteTelefono>(entity =>
        {
            entity.ToTable("cliente_telefonos");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
            entity.Ignore(x => x.CreatedAt); entity.Ignore(x => x.UpdatedAt); entity.Ignore(x => x.CreatedBy); entity.Ignore(x => x.UpdatedBy);
            entity.Property(x => x.Telefono).HasMaxLength(50).IsRequired();
        });
        modelBuilder.Entity<ClienteEmail>(entity =>
        {
            // Lista simple de correos (2026-09-06, ver Cliente.Emails) -- reemplaza la columna
            // `clientes.email` de antes. La unicidad SÍ sigue siendo una restricción real de base de
            // datos (a diferencia de Proveedor, ver ProveedorEmail más abajo), igual que lo era el
            // índice único de la columna vieja -- solo que ahora es "ningún correo repetido en toda la
            // tabla", no "ningún cliente con el mismo correo".
            entity.ToTable("cliente_emails");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
            entity.Ignore(x => x.CreatedAt); entity.Ignore(x => x.UpdatedAt); entity.Ignore(x => x.CreatedBy); entity.Ignore(x => x.UpdatedBy);
            entity.Property(x => x.Email).HasMaxLength(255).IsRequired();
            entity.HasIndex(x => x.Email).IsUnique();
        });
        modelBuilder.Entity<Proveedor>(entity =>
        {
            entity.ToTable("proveedores", t =>
            {
                t.HasCheckConstraint("ck_proveedores_score", "score IS NULL OR score BETWEEN 1 AND 5");
                t.HasCheckConstraint("ck_proveedores_presupuesto", "presupuesto IS NULL OR presupuesto IN ('$ Bajo (<20k)', '$$ Medio (20k–100k)', '$$$ Alto (100k–500k)', '$$$$ Premium (>500k)')");
                t.HasCheckConstraint("ck_proveedores_cobertura", "cobertura IS NULL OR cobertura IN ('Solo ciudad', 'Regional', 'Nacional', 'Internacional')");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(x => x.Nombre).HasMaxLength(255).IsRequired();
            entity.Property(x => x.Estado).HasDefaultValue("Activo"); entity.Property(x => x.CreatedAt).HasDefaultValueSql("now()"); entity.Property(x => x.UpdatedAt).HasDefaultValueSql("now()");
            entity.HasIndex(x => x.Estado);
            entity.Property(x => x.CostoReferenciaValor).HasColumnType("numeric(18,2)");
            entity.Property(x => x.Moneda).HasMaxLength(3).HasDefaultValue("COP").IsRequired();
            entity.HasOne<Pais>().WithMany().HasForeignKey(x => x.PaisId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Region>().WithMany().HasForeignKey(x => x.RegionId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<Ciudad>().WithMany().HasForeignKey(x => x.CiudadId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<CategoriaProveedor>().WithMany().HasForeignKey(x => x.CategoriaId).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(x => x.Telefonos).WithOne(x => x.Proveedor).HasForeignKey(x => x.ProveedorId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(x => x.Emails).WithOne(x => x.Proveedor).HasForeignKey(x => x.ProveedorId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(x => x.Servicios).WithOne(x => x.Proveedor).HasForeignKey(x => x.ProveedorId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(x => x.Adjuntos).WithOne(x => x.Proveedor).HasForeignKey(x => x.ProveedorId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(x => x.Proyectos).WithOne(x => x.Proveedor).HasForeignKey(x => x.ProveedorId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Usuario>().WithMany(x => x.ProveedoresCreados).HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.SetNull);
            entity.Property(x => x.Version).HasColumnName("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
        });
        modelBuilder.Entity<ProveedorTelefono>(entity => { entity.ToTable("proveedor_telefonos"); entity.HasKey(x => x.Id); entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()"); entity.Ignore(x => x.CreatedAt); entity.Ignore(x => x.UpdatedAt); entity.Ignore(x => x.CreatedBy); entity.Ignore(x => x.UpdatedBy); entity.Property(x => x.Telefono).HasMaxLength(50).IsRequired(); });
        // Lista simple de correos (2026-09-06, ver Proveedor.Emails) -- reemplaza la columna
        // `proveedores.email` de antes. A diferencia de ClienteEmail, NO hay índice único acá: la
        // columna vieja `proveedores.email` tampoco lo tenía (inconsistencia ya existente, no se
        // corrige de paso para no ampliar el alcance de este cambio).
        modelBuilder.Entity<ProveedorEmail>(entity => { entity.ToTable("proveedor_emails"); entity.HasKey(x => x.Id); entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()"); entity.Ignore(x => x.CreatedAt); entity.Ignore(x => x.UpdatedAt); entity.Ignore(x => x.CreatedBy); entity.Ignore(x => x.UpdatedBy); entity.Property(x => x.Email).HasMaxLength(255).IsRequired(); });
        modelBuilder.Entity<ProveedorAdjunto>(entity => { entity.ToTable("proveedor_adjuntos", t => t.HasCheckConstraint("ck_proveedor_adjuntos_tipo", "tipo IN ('link', 'file')")); entity.HasKey(x => x.Id); entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()"); entity.Property(x => x.Tipo).HasMaxLength(10).IsRequired(); entity.Property(x => x.Nombre).HasMaxLength(255).IsRequired(); entity.Property(x => x.ContentType).HasMaxLength(255); entity.Property(x => x.Fecha).HasDefaultValueSql("CURRENT_DATE"); entity.Property(x => x.CreatedAt).HasDefaultValueSql("now()"); });
modelBuilder.Entity<ClienteAdjunto>(entity => { entity.ToTable("cliente_adjuntos", t => t.HasCheckConstraint("ck_cliente_adjuntos_tipo", "tipo IN ('link', 'file')")); entity.HasKey(x => x.Id); entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()"); entity.Property(x => x.Tipo).HasMaxLength(10).IsRequired(); entity.Property(x => x.Nombre).HasMaxLength(255).IsRequired(); entity.Property(x => x.ContentType).HasMaxLength(255); entity.Property(x => x.Fecha).HasDefaultValueSql("CURRENT_DATE"); entity.Property(x => x.CreatedAt).HasDefaultValueSql("now()"); });
modelBuilder.Entity<ProyectoAdjunto>(entity => { entity.ToTable("proyecto_adjuntos", t => t.HasCheckConstraint("ck_proyecto_adjuntos_tipo", "tipo IN ('link', 'file')")); entity.HasKey(x => x.Id); entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()"); entity.Property(x => x.Tipo).HasMaxLength(10).IsRequired(); entity.Property(x => x.Nombre).HasMaxLength(255).IsRequired(); entity.Property(x => x.ContentType).HasMaxLength(255); entity.Property(x => x.Fecha).HasDefaultValueSql("CURRENT_DATE"); entity.Property(x => x.CreatedAt).HasDefaultValueSql("now()"); });
        modelBuilder.Entity<ClienteNota>(entity =>
        {
            entity.ToTable("cliente_notas");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
            entity.Ignore(x => x.UpdatedAt); entity.Ignore(x => x.CreatedBy); entity.Ignore(x => x.UpdatedBy);
            entity.Property(x => x.Area).HasMaxLength(100).HasDefaultValue("General"); entity.Property(x => x.Nota).IsRequired();
            entity.Property(x => x.Fecha).HasDefaultValueSql("now()"); entity.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
            entity.HasIndex(x => new { x.ClienteId, x.Fecha });
            entity.HasOne(x => x.Cliente).WithMany().HasForeignKey(x => x.ClienteId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Autor).WithMany().HasForeignKey(x => x.AutorId).OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity<DominioCorreoPermitido>(entity => { entity.ToTable("dominios_correo_permitidos"); entity.HasKey(x => x.Id); entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()"); entity.HasIndex(x => x.Dominio).IsUnique(); entity.Property(x => x.Dominio).HasMaxLength(255).IsRequired(); });
        modelBuilder.Entity<Servicio>(entity => { entity.ToTable("servicios"); entity.HasKey(x => x.Id); entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()"); entity.HasIndex(x => x.Nombre).IsUnique(); entity.Ignore(x => x.UpdatedBy); });
        modelBuilder.Entity<ProveedorServicio>(entity =>
        {
            entity.ToTable("proveedor_servicios");
            entity.HasKey(x => new { x.ProveedorId, x.ServicioId });
            entity.HasOne(x => x.Servicio).WithMany(x => x.Proveedores).HasForeignKey(x => x.ServicioId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<Proyecto>(entity =>
        {
            entity.ToTable("proyectos", t =>
            {
                t.HasCheckConstraint("ck_proyectos_porcentaje", "porcentaje_avance BETWEEN 0 AND 100");
                t.HasCheckConstraint("ck_proyectos_pago", "NOT pagado OR fecha_pago IS NOT NULL");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(x => x.Nombre).HasMaxLength(255).IsRequired();
            entity.Property(x => x.PorcentajeAvance).HasDefaultValue(0); entity.Property(x => x.PropuestaEstado).HasDefaultValue("No enviada"); entity.Property(x => x.Pagado).HasDefaultValue(false); entity.Property(x => x.CreatedAt).HasDefaultValueSql("now()"); entity.Property(x => x.UpdatedAt).HasDefaultValueSql("now()");
            entity.HasIndex(x => x.FechaEvento); entity.HasIndex(x => x.EstadoId); entity.HasIndex(x => x.Prioridad); entity.HasIndex(x => x.GerenteId);
            entity.Property(x => x.Valor).HasColumnType("numeric(18,2)");
            entity.Property(x => x.Moneda).HasMaxLength(3).HasDefaultValue("COP").IsRequired();
            entity.HasOne<EstadoProyecto>().WithMany().HasForeignKey(x => x.EstadoId).OnDelete(DeleteBehavior.Restrict);
            entity.HasMany(x => x.Equipo).WithOne(x => x.Proyecto).HasForeignKey(x => x.ProyectoId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(x => x.Proveedores).WithOne(x => x.Proyecto).HasForeignKey(x => x.ProyectoId).OnDelete(DeleteBehavior.Cascade);
            entity.HasMany(x => x.Seguimiento).WithOne(x => x.Proyecto).HasForeignKey(x => x.ProyectoId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<Usuario>().WithMany(x => x.ProyectosCreados).HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(x => x.Gerente).WithMany().HasForeignKey(x => x.GerenteId).OnDelete(DeleteBehavior.SetNull);
            entity.Property(x => x.Version).HasColumnName("xmin").HasColumnType("xid").ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
        });
        modelBuilder.Entity<ProyectoEquipo>(entity => { entity.ToTable("proyecto_equipo"); entity.HasKey(x => x.Id); entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()"); entity.Ignore(x => x.CreatedAt); entity.Ignore(x => x.UpdatedAt); entity.Ignore(x => x.CreatedBy); entity.Ignore(x => x.UpdatedBy); entity.Property(x => x.Rol).HasMaxLength(100).IsRequired(); });
        modelBuilder.Entity<ProyectoProveedor>(entity =>
        {
            entity.ToTable("proyecto_proveedores", t => t.HasCheckConstraint("ck_proyecto_proveedores_calificacion", "calificacion IS NULL OR calificacion BETWEEN 1 AND 5"));
            entity.HasKey(x => new { x.ProyectoId, x.ProveedorId });
            entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.CalificadoPor).OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity<ProyectoSeguimiento>(entity =>
        {
            entity.ToTable("proyecto_seguimiento");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
            entity.Ignore(x => x.UpdatedAt); entity.Ignore(x => x.CreatedBy); entity.Ignore(x => x.UpdatedBy);
            entity.Property(x => x.Area).HasDefaultValue("General"); entity.Property(x => x.Fecha).HasDefaultValueSql("CURRENT_DATE"); entity.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
            entity.HasOne(x => x.Autor).WithMany(x => x.SeguimientosEscritos).HasForeignKey(x => x.AutorId).OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity<InformeSnapshot>(entity =>
        {
            entity.ToTable("informes_snapshot", t => t.HasCheckConstraint("ck_informes_snapshot_tipo", "tipo IN ('semanal', 'mensual')"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
            entity.Ignore(x => x.UpdatedAt); entity.Ignore(x => x.UpdatedBy);
            entity.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
            entity.HasOne<Usuario>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.SetNull);
            entity.HasIndex(x => new { x.Tipo, x.PeriodoKey }).IsUnique();
            entity.Property(x => x.PorEstado).HasColumnType("jsonb");
        });
        modelBuilder.Entity<SolicitudEliminacion>(entity =>
        {
            entity.ToTable("solicitudes_eliminacion", t =>
            {
                t.HasCheckConstraint("ck_solicitudes_eliminacion_tipo", "tipo_entidad IN ('cliente', 'proveedor', 'proyecto', 'usuario')");
                t.HasCheckConstraint("ck_solicitudes_eliminacion_estado", "estado IN ('pendiente_gerente', 'pendiente_admin', 'aprobada', 'rechazada')");
            });
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(x => x.TipoEntidad).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Estado).HasMaxLength(20).HasDefaultValue("pendiente_admin");
            entity.Property(x => x.EntidadNombre).HasMaxLength(255);
            entity.Property(x => x.CreatedAt).HasDefaultValueSql("now()");
            entity.Ignore(x => x.UpdatedAt); entity.Ignore(x => x.CreatedBy); entity.Ignore(x => x.UpdatedBy);
            entity.HasIndex(x => new { x.TipoEntidad, x.EntidadId });
            entity.HasIndex(x => x.Estado);
            // SetNull, no Restrict (2026-09-08): con Restrict, eliminar a alguien que alguna vez pidió una
            // eliminación fallaba con violación de llave foránea -- y eso rompía tanto el borrado manual
            // como la limpieza automática de los 30 días. La solicitud sobrevive sin dueño; quién la pidió
            // queda en el respaldo de `usuarios_eliminados`.
            entity.HasOne(x => x.SolicitadoPor).WithMany().HasForeignKey(x => x.SolicitadoPorId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(x => x.GerenteResponsable).WithMany().HasForeignKey(x => x.GerenteResponsableId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(x => x.AprobadoPorGerente).WithMany().HasForeignKey(x => x.AprobadoPorGerenteId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(x => x.RevisadoPor).WithMany().HasForeignKey(x => x.RevisadoPorId).OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity<Notificacion>(entity =>
        {
            // Los dos tipos de invitación se agregaron el 2026-09-08 (NotificacionFactory.InvitacionRespondida).
            // Sin ampliar este CHECK, aceptar o rechazar una invitación reventaba con violación de
            // restricción al guardar la notificación -- ver docs/schema/25_gestion_usuarios_al_dia.sql.
            entity.ToTable("notificaciones", t => t.HasCheckConstraint("ck_notificaciones_tipo",
                "tipo IN ('solicitud_eliminacion_creada', 'solicitud_eliminacion_endosada', 'solicitud_eliminacion_decidida', 'invitacion_aceptada', 'invitacion_rechazada')"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(x => x.Tipo).HasMaxLength(50).IsRequired();
            entity.Property(x => x.Titulo).HasMaxLength(255).IsRequired();
            entity.Property(x => x.TipoEntidad).HasMaxLength(20);
            entity.Property(x => x.FechaCreacion).HasDefaultValueSql("now()");
            entity.HasIndex(x => new { x.UsuarioDestinatarioId, x.Leida });
            entity.HasOne(x => x.UsuarioDestinatario).WithMany().HasForeignKey(x => x.UsuarioDestinatarioId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<HistorialCambio>(entity =>
        {
            entity.ToTable("historial_cambios", t => t.HasCheckConstraint("ck_historial_cambios_tipo_entidad", "tipo_entidad IN ('proyecto', 'proveedor', 'cliente')"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(x => x.TipoEntidad).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Accion).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Campo).HasMaxLength(100);
            entity.Property(x => x.Fecha).HasDefaultValueSql("now()");
            entity.HasIndex(x => new { x.TipoEntidad, x.EntidadId, x.Fecha });
            // SetNull, no Restrict (2026-09-08): el historial NUNCA se borra, pero tampoco puede impedir que
            // se elimine una cuenta -- si no, cualquiera que haya editado algo alguna vez sería ineliminable.
            // La fila queda con usuario_id NULL y el frontend la muestra como "Usuario eliminado".
            entity.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity<ProveedorColaborador>(entity =>
        {
            entity.ToTable("proveedor_colaboradores");
            entity.HasKey(x => new { x.ProveedorId, x.UsuarioId });
            entity.Property(x => x.FechaAgregado).HasDefaultValueSql("now()");
            entity.HasOne(x => x.Proveedor).WithMany(x => x.Colaboradores).HasForeignKey(x => x.ProveedorId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Usuario).WithMany().HasForeignKey(x => x.UsuarioId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<InvitacionEquipo>(entity =>
        {
            entity.ToTable("invitaciones_equipo", t => t.HasCheckConstraint("ck_invitaciones_equipo_estado", "estado IN ('Pendiente', 'Aceptada', 'Rechazada')"));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(x => x.Email).HasMaxLength(255).IsRequired();
            entity.Property(x => x.Rol).HasMaxLength(20).IsRequired();
            entity.Property(x => x.Mensaje).HasMaxLength(500);
            entity.Property(x => x.Estado).HasMaxLength(20).IsRequired();
            entity.HasIndex(x => new { x.Email, x.Estado });
            // SetNull, no Restrict (2026-09-08): mismo motivo que en historial_cambios y solicitudes_eliminacion
            // -- quien invitó puede irse del equipo, y sus invitaciones no deben bloquear su eliminación.
            entity.HasOne(x => x.InvitadoPor).WithMany().HasForeignKey(x => x.InvitadoPorId).OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity<RolConfig>(entity =>
        {
            entity.ToTable("roles_config");
            entity.HasKey(x => x.Rol);
            entity.Property(x => x.Rol).HasMaxLength(30);
            entity.Property(x => x.Etiqueta).HasMaxLength(60).IsRequired();
            entity.Property(x => x.Descripcion).HasMaxLength(255).IsRequired().HasDefaultValue(string.Empty);
        });
        modelBuilder.Entity<OpcionConfig>(entity =>
        {
            entity.ToTable("opciones_config");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasDefaultValueSql("gen_random_uuid()");
            entity.Property(x => x.Lista).HasMaxLength(40).IsRequired();
            entity.Property(x => x.Valor).HasMaxLength(100).IsRequired();
            entity.HasIndex(x => new { x.Lista, x.Valor }).IsUnique();
        });
    }
}
