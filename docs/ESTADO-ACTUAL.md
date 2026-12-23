# Estado actual y por donde retomar -- Nexit Backend

> Ultima actualizacion: 2026-12-15, auditoria completa del backend con Claude contra un servidor
> local corriendo (todos los endpoints, por rol). Este archivo es el "donde quedamos": cuando se
> cumpla un pendiente, se borra de aqui. Arquitectura, roles y estado de produccion estan en
> `CONTEXTO-PROYECTO.md`.

## Auditoria completa (2026-12-22, sin commit)

- Orden de estados de proyecto y etapas de cliente: al crear en un orden ocupado se corren los siguientes y al editar se intercambia con
  quien lo ocupa (`CatalogosRepository.AgregarConOrdenAsync` / `GuardarConOrdenAsync`). Antes daba 409 por el indice unico. Sin migracion.
- Subir archivos: se comprueba que el contenido sea PDF o Excel, no solo la extension (`AdjuntoContenido`).
- Los avisos de solicitudes de eliminacion dicen el nombre del registro.
- Invitar a quien ya tiene cuenta de acceso pero no perfil: se registra la invitacion y se le avisa por SMTP (`CuentaYaExisteException`).
- Pruebas: 435/435 (`AuditoriaCompletaFunctionalTests`). Ojo: usan usuarios propios porque el limite (300/min desde 2026-12-22) es por usuario.

## Estrellas de proveedores por proyecto (2026-12-22, sin commit)

- El Project Manager del proyecto (o un admin) califica de 1 a 5 a cada proveedor:
  `PUT /api/proyectos/{id}/proveedores/{proveedorId}/calificacion` con `{ "calificacion": 1..5 | null }`. Se guarda en
  `proyecto_proveedores`. La puntuacion del proveedor es el promedio (`scoreProyectos`, `proyectosCalificados`), se calcula
  al leer (`PuntuacionProveedor`). `Score` puesto a mano solo vale mientras no haya calificaciones en proyectos.
- Editar un proyecto ya no vacia y recrea sus proveedores: se perderian las calificaciones (`ProyectoMapper.Apply`).
- `docs/schema/37_calificacion_proveedor_por_proyecto.sql` YA se corrio en produccion (2026-12-22, SQL Editor de Supabase). Sin esas
  columnas fallan las consultas de proyectos y proveedores.

## Errores de la capacitacion (2026-12-22, sin commit)

- Presupuesto y cobertura de proveedor chocaban con `ck_proveedores_presupuesto` / `ck_proveedores_cobertura` -> 409
  "restriccion de datos". `OpcionesProveedor` normaliza el texto y el validador responde 400 con las opciones validas.
  Sin migracion. Pruebas: `CapacitacionFunctionalTests`. `dotnet test` con Docker: 414/414.

## Auditoria 2026-12-15 (cambios compilados y probados, SIN commit)

`dotnet test Nexit.sln -c Release` con Docker: 402/402 OK (unitarias, integracion y funcionales).

Arreglado:
- **Escalada de privilegios** (`ActualizarUsuarioUseCase`): una admin editando su propio perfil con
  `rol = super_admin` se ascendia sola, y podia desactivar o bajarle el rol al super_admin. Ahora la
  cuenta super_admin solo la edita ella misma y nadie cambia su propio rol ni se desactiva.
- **No se podia guardar ningun proyecto con fecha**: el front manda `"2026-12-25"` (input date) y
  Npgsql rechaza DateTime sin Kind=Utc en `timestamptz` -> 409 "restriccion de datos". Conversor
  global a UTC en `NexitDbContext.ConfigureConventions` (cubre API e importaciones).
- **Agregar seguimiento a un proyecto** fallaba siempre con 409 de concurrencia (hijo agregado por
  navegacion con Guid ya asignado -> EF hacia UPDATE). `Id = Guid.Empty` como en telefonos de cliente.
- **Adjuntos "file" registrados a mano** aceptaban cualquier ruta del bucket (de otro registro, o con
  `..`): se podia descargar un archivo ajeno o borrarlo al eliminar el adjunto. Ahora la ruta debe
  estar en `{clientes|proveedores|proyectos}/{id}/` (`AdjuntoRutas`).
- **Solicitudes de eliminacion duplicadas**: la misma persona podia pedir dos veces lo mismo y luego
  recibia avisos repetidos. Ahora responde "ya pediste eliminar este registro".
- Borrar la nota de otra persona respondia 409; ahora 403.

Segunda pasada (mismo dia, suite completa con Docker: 402/402 OK):
- **Exportar clientes daba 500** si una nota pasaba de 32.767 caracteres (limite de celda de Excel): se recortan (`ExcelSeguro.Celda`).
- **Importar un archivo que no es .xlsx daba 500**: ahora mensaje claro (`ExcelSeguro.Abrir`).
- **Exportar proveedores/clientes dejaba vacios Pais/Ciudad/Categoria**, y ese Excel no se podia reimportar: ahora salen con su nombre (`ExportarAsync`).
- **Limite anti-abuso de `estado-cuenta` no se aplicaba** (100/min en vez de 8/min): `RequireRateLimiting("api")` le ganaba al atributo; ahora "api" va en `BaseController`.
- Sitio web con `javascript:`/`data:` se guardaba: validacion `SitioWebSeguro()` en clientes y proveedores.
- Borrar un catalogo en uso decia "restriccion de datos": ahora "otros registros lo estan usando".
- El log marcaba como [ERR] cada 403/404/409 normal; ahora solo los 500 (y los 409 de base como warning).

- Textos libres sin tope (se acepto una nota de 5 MB): maximo 20.000 caracteres en notas, direccion, presupuesto,
  cobertura y contacto del proyecto (`TextoRules.TextoLargo`); seguimiento de proyecto, 4.000 como las notas de cliente.
- Correo o telefono repetido en la misma peticion daba 409 generico: ahora 400 "Hay un correo repetido en la lista".
- Cuando la super_admin borra directo un cliente/proveedor/proyecto, las solicitudes de eliminacion abiertas de ese
  registro quedaban pendientes para siempre: ahora se cierran como aprobadas y se avisa a quien las pidio.
- `GET /api/solicitudeseliminacion/{id}`: cualquiera con el id veia la solicitud ajena y su motivo. Ahora solo quien la
  pidio, el gerente responsable o admin/super_admin.
- Flujo de solicitudes probado por rol (miembro, manager/gerente, admin, super): endoso del gerente, saltarse al gerente,
  aprobar dos veces, aprobar tras borrado directo -- todo responde bien.

- **Ediciones simultaneas** (pedido de Alicia): Cliente/Proveedor/Proyecto exponen `version` (columna de sistema `xmin`,
  ahora propiedad `Version` en la entidad; sin migracion, solo cambia el snapshot). Los PUT aceptan `version` opcional:
  si ya no coincide -> 409 con `codigo: "conflicto_edicion"`. Sin `version`, igual que antes (importaciones). El front
  (otro hilo) manda la version y ofrece recargar.
- Panel de Project Managers: un miembro veia las tarjetas en cero de otros managers; con "cada uno ve los suyos" ahora
  solo sale su propia tarjeta (o nada si no es PM de ningun proyecto).
- **Cliente con proyectos ya no se elimina** (Alicia: "aplica la mejor practica"): antes sus proyectos quedaban sin
  cliente para siempre. Ahora 409 "Marcalo como Inactivo, o asignales otro cliente a esos proyectos" en borrado directo,
  al pedir la solicitud y al aprobarla (`ReglaClienteConProyectos`). La FK sigue `SET NULL` como red de seguridad.
- La ruta real es `/api/solicitudeseliminacion` (sin guion), por `[Route("api/[controller]")]`.

Tercera pasada (2026-12-16, cierre):
- **Rol desde la base, no del token** (`Filters/RolDesdeBaseClaimsTransformation`): si se le cambia el rol a alguien,
  aplica en su siguiente peticion (antes conservaba el rol viejo hasta ~1 h). Probado en vivo subiendo y bajando a un miembro.
- **400 vs 409**: los datos invalidos (catalogo/estado/region inexistente, archivo de tipo o tamano no permitido, rol o
  dominio mal escrito, falta el archivo) lanzan `DatosInvalidosException` -> 400. 409 queda para conflictos reales
  (duplicados, solicitud ya decidida, edicion simultanea, registro en uso). Hereda de BusinessRuleException.
- Nombres repetidos: no se crean dos clientes ni dos proveedores con el mismo nombre (sin distinguir mayusculas) -> 400.
- Fecha del evento anterior a la de solicitud -> 400.
- Un miembro que manda `gerenteId` al crear un proyecto recibe 403 (antes se ignoraba en silencio); un director puede ponerse a si mismo.
- Solo la super_admin cambia nombre/descripcion del rol super_admin. Descripcion de "admin" corregida en el codigo y en
  `docs/schema/36_descripcion_rol_admin.sql` (idempotente; aplicado en nexit_dev, **falta correrlo en produccion**).
- Mensajes "falta configurar" ya no muestran nombres de claves internas; el detalle va al log del servidor.
- Aviso al admin reescrito: "Hay N solicitudes pendientes para eliminar este mismo registro".
- CI: ademas de compilar/probar/auditar paquetes, construye la imagen Docker (job `docker-build`) y sube los resultados de
  pruebas si algo falla. Dependabot ya no abre PRs de versiones mayores de Microsoft/EF/Npgsql (no compilan en .NET 8).
- **`.dockerignore` no excluia los appsettings con secretos** (los patrones sin `**/` solo aplican a la raiz): una imagen
  construida en local llevaba `appsettings.Production.json`. Corregido y verificado dentro de la imagen.
- Barrido de todos los GET de la API con los 6 usuarios QA: ningun 500.

- Revision de codigo con la skill `code-review` (2026-12-16), corregido:
  - Los 3 controladores de adjuntos no heredan de `BaseController` y habian quedado **sin limite de peticiones** (subidas de 20 MB sin tope). Ahora llevan `[EnableRateLimiting("api")]`, y `RateLimitingCoberturaTests` falla si un controlador nuevo queda sin limite.
  - Nombres repetidos: si ya habia dos clientes/proveedores con el mismo nombre (de antes de la regla), ninguno se podia editar. Ahora `NombreOcupadoAsync` solo exige el nombre unico cuando el registro cambia de nombre.
  - Rutas de adjuntos con `%2e%2e` o `%2F` pasaban el control: ahora solo se aceptan letras, numeros, `/ . - _` y espacio.
  - Fecha del evento: los proyectos viejos con fechas invertidas se pueden seguir editando y reimportando; al editar solo se revisa si cambian las fechas.
  - `GET /api/solicitudeseliminacion/{id}` ajena responde 404 (antes 403 vacio, que delataba que el id existe).
  - Dockerfile: corre como usuario sin privilegios (`app`), escucha en `PORT` si la plataforma lo manda (8080 si no) y la carpeta `logs/` es escribible. `.gitignore` ignora `appsettings.Production/Development.json` en cualquier carpeta.
  - Recorte de celdas de Excel ya no parte emojis; exportar proveedores carga las ciudades en una sola consulta.
  - No corregido (requiere migracion e indice en produccion): dos clics simultaneos en "Solicitar eliminacion" aun pueden crear dos solicitudes. Solucion: indice unico parcial en `(tipo_entidad, entidad_id, solicitado_por_id)` para estados pendientes, verificando antes que no haya duplicados.
Pendiente (decide Alicia):
- Correr `docs/schema/36_descripcion_rol_admin.sql` en produccion.
- Cerrar a mano las PRs de Dependabot que no compilan (#26, #27, #28: EF Core 9 / Microsoft.Extensions 11 en .NET 8).
- Si alguna vez se construyo la imagen Docker desde la carpeta local y se subio a algun registro, esa imagen tiene
  `appsettings.Production.json`: borrarla y rotar las credenciales.
Entorno local preparado en esta sesion: base `nexit_dev` (Postgres local, 20 migraciones), fases y
estados de proyecto, dominios `agencianextmkt.com` y `k11technologies.com`, usuarios `qa.*@agencianextmkt.com`
(uno por rol, ids 1111...-6666...) y una invitacion super_admin para el correo de Alicia.

## Donde quedamos (sesion 2026-10-23)

- El bug de "crear contrasena dos veces" se arreglo en el front (`Nexit_Front`, ver su
  `docs/ESTADO-ACTUAL.md`). En el backend no hizo falta tocar la logica: `POST /api/auth/confirmar-contrasena`
  ya tolera que no exista fila en `usuarios` (no hace nada), y esa es justamente la causa del bug --
  el front ahora guarda la marca tambien en Supabase (`user_metadata.password_set`) y vuelve a llamar
  al endpoint cuando el perfil ya existe.

## Cambios de esta sesion

- `dockerignore` -> `.dockerignore`. Sin el punto, Docker no lo leia: el `COPY src/ src/` del
  Dockerfile podia meter `appsettings.Production.json` (credenciales reales) y `logs/` en la imagen
  si se construia desde una carpeta local. Se agregaron `logs/`, `*.log`, `.vs/`, `.vscode/`, `TestResults/`.
- `src/Nexit.API/Program.cs`: si el arranque fallaba, el `catch` final registraba el error y el proceso
  terminaba con codigo 0 (Railway/Docker lo veian como salida normal). Ahora fija `ExitCode = 1`, salvo
  `HostAbortedException`/`StopTheHostException` (las usan las pruebas con WebApplicationFactory y `dotnet ef`
  para detener el host a proposito).
- `src/Nexit.API/Middleware/GlobalExceptionHandlerMiddleware.cs`: una peticion cancelada por el cliente
  (cierra la pestana, navega) se registraba como error, iba a Sentry y trataba de responder 500. Ahora
  se ignora con un log de depuracion.
- Pruebas nuevas en `tests/Nexit.Tests/SecurityMiddlewareTests.cs` (cancelacion del cliente -> sin
  respuesta de error; cancelacion ajena al cliente -> sigue siendo 500). Escritas sin poder compilarlas:
  si `dotnet test` se queja, empezar por ahi.

## Hallazgos que NO se tocaron (decide Alicia)

- `src/Nexit.API/appsettings.Production.json` (local, ignorado por git, nunca estuvo en el repo) tiene
  credenciales reales en texto plano: cadena de conexion, `ServiceRoleKey`, secreto JWT y la contrasena
  de aplicacion de Gmail. Durante esta sesion se imprimio su contenido en la consola de Claude; conviene
  **rotar la contrasena de aplicacion de Gmail** y, si se comparte la sesion, el `ServiceRoleKey`.
  Mejor practica: dejar esos valores solo como variables de entorno en Railway y mantener en el archivo
  local unicamente lo que no es secreto.
- Ese mismo archivo trae `Cors:AllowedOrigins = ["http://localhost:3000"]` con un comentario
  "PENDIENTE antes de desplegar". Confirmar que en Railway la variable de entorno tenga el dominio real de
  Vercel; con localhost el arranque pasa pero el navegador bloquea todas las peticiones del front real.
- `UsuarioRepository.GetByEmailAsync` / `ExistsByEmailAsync` comparan con `Email.ToLower()`: si no existe un
  indice sobre `lower(email)` en Supabase, cada consulta de `estado-cuenta` recorre la tabla. Verificar.
- Los ~40 documentos numerados de `docs/` siguen sin archivar los obsoletos (pendiente ya anotado en
  `CONTEXTO-PROYECTO.md`).

## Como retomar con Claude

Decir: "Lee `docs/ESTADO-ACTUAL.md` y sigue con los pendientes". `CLAUDE.md` ya importa `AGENTS.md`,
`CONTEXTO-PROYECTO.md` y este archivo, asi que Claude los carga solo.
