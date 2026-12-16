using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Nexit.Core.Interfaces;

namespace Nexit.API.Filters;

/// <summary>
/// El rol con el que se autoriza cada petición sale de la tabla <c>usuarios</c>, no del token.
///
/// Antes las políticas (AdminOrAbove, SuperAdminOnly) y los casos de uso leían el rol del JWT, que
/// Supabase emite con el rol del momento del login y dura ~1 hora: si a una admin le bajaban el rol a
/// miembro, seguía entrando como admin hasta que el token se renovara (auditoría 2026-12-15). Aquí se
/// reemplazan los claims de rol (app_role, user_role y el Role estándar) por el rol actual de la base,
/// una consulta por clave primaria por petición. Si no hay perfil, se deja el token como está: de eso
/// se encarga <see cref="PerfilRequeridoFilter"/> (403 perfil_requerido).
/// </summary>
public sealed class RolDesdeBaseClaimsTransformation(IUsuarioRepository usuarios, IHttpContextAccessor http) : IClaimsTransformation
{
    private const string Marca = "nexit_rol_desde_base";
    private static readonly string[] ClaimsDeRol = ["app_role", "user_role", ClaimTypes.Role];

    public async Task<ClaimsPrincipal> TransformAsync(ClaimsPrincipal principal)
    {
        // TransformAsync puede llamarse más de una vez por petición: la marca evita repetir la consulta.
        if (principal.Identity?.IsAuthenticated != true || principal.HasClaim(c => c.Type == Marca)) return principal;

        var id = principal.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? principal.FindFirst("sub")?.Value;
        if (!Guid.TryParse(id, out var userId)) return principal;

        var rol = await usuarios.GetRolAsync(userId, http.HttpContext?.RequestAborted ?? CancellationToken.None);
        if (rol is null) return principal;

        var identidad = new ClaimsIdentity(
            principal.Claims.Where(c => !ClaimsDeRol.Contains(c.Type)),
            principal.Identity.AuthenticationType, ClaimTypes.NameIdentifier, ClaimTypes.Role);
        identidad.AddClaim(new Claim("app_role", rol));
        identidad.AddClaim(new Claim("user_role", rol));
        identidad.AddClaim(new Claim(ClaimTypes.Role, rol));
        identidad.AddClaim(new Claim(Marca, "1"));
        return new ClaimsPrincipal(identidad);
    }
}
