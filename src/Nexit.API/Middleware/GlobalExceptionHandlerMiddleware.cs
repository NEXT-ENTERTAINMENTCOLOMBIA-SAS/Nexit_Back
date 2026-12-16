using Microsoft.EntityFrameworkCore;
using Nexit.API.Models;
using Nexit.Core.Exceptions;
using Npgsql;

namespace Nexit.API.Middleware;

public class GlobalExceptionHandlerMiddleware(RequestDelegate next, ILogger<GlobalExceptionHandlerMiddleware> logger)
{
    public const string CodigoConflictoEdicion = "conflicto_edicion";

    public async Task InvokeAsync(HttpContext context)
    {
        try { await next(context); }
        // La persona cerró la pestaña o canceló la petición a mitad de camino: no es un error del
        // servidor. Antes se registraba como error, se mandaba a Sentry y se intentaba responder 500
        // a una conexión que ya no existe, ensuciando el monitoreo.
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            logger.LogDebug("Petición cancelada por el cliente: {Path}", context.Request.Path);
        }
        catch (Exception exception)
        {
            var (statusCode, message) = exception switch
            {
                EntityNotFoundException => (StatusCodes.Status404NotFound, exception.Message),
                ForbiddenOperationException => (StatusCodes.Status403Forbidden, exception.Message),
                DatosInvalidosException => (StatusCodes.Status400BadRequest, exception.Message),
                BusinessRuleException => (StatusCodes.Status409Conflict, exception.Message),
                ConflictoEdicionException => (StatusCodes.Status409Conflict, exception.Message),
                DbUpdateConcurrencyException => (StatusCodes.Status409Conflict, new ConflictoEdicionException().Message),
                DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.UniqueViolation } } => (StatusCodes.Status409Conflict, "El registro ya existe o entra en conflicto con uno existente."),
                // Borrar algo que otros registros usan (un país con clientes, un estado con proyectos):
                // la FK puede ser NO ACTION (23503) o RESTRICT (23001). Antes el RESTRICT caía en el
                // mensaje genérico "restricción de datos" y no se entendía por qué no se podía borrar.
                DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation or PostgresErrorCodes.RestrictViolation } }
                    when HttpMethods.IsDelete(context.Request.Method) => (StatusCodes.Status409Conflict, "No se puede eliminar porque otros registros lo están usando. Cámbialos primero y vuelve a intentarlo."),
                DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation } } => (StatusCodes.Status409Conflict, "La operación viola una relación requerida."),
                DbUpdateException => (StatusCodes.Status409Conflict, "La operación no pudo completarse por una restricción de datos."),
                _ => (StatusCodes.Status500InternalServerError, "Ocurrió un error interno.")
            };
            // Solo los errores inesperados (500) se registran como error, con su traza, y se reportan a
            // Sentry. Los 403/404/409 son respuestas normales (validaciones, permisos): antes también
            // salían como [ERR] con traza completa y escondían los errores reales en el log.
            if (statusCode == StatusCodes.Status500InternalServerError)
            {
                logger.LogError(exception, "Unhandled exception for {Path}", context.Request.Path);
                SentrySdk.CaptureException(exception);
            }
            else if (exception is DbUpdateException)
            {
                // El 409 de base de datos sí se deja con traza: su mensaje público es genérico y la causa
                // real (qué restricción, qué columna) solo queda acá.
                logger.LogWarning(exception, "{Status} por restricción de datos en {Path}", statusCode, context.Request.Path);
            }
            else
            {
                logger.LogInformation("{Status} en {Path}: {Mensaje}", statusCode, context.Request.Path, exception.Message);
            }
            context.Response.StatusCode = statusCode;
            context.Response.ContentType = "application/json";
            // "conflicto_edicion": el front lo usa para ofrecer recargar el registro en vez de solo mostrar el error.
            var codigo = exception is ConflictoEdicionException or DbUpdateConcurrencyException ? CodigoConflictoEdicion : null;
            await context.Response.WriteAsJsonAsync(new ErrorResponse { StatusCode = statusCode, Message = message, Codigo = codigo, TraceId = context.TraceIdentifier });
        }
    }
}
