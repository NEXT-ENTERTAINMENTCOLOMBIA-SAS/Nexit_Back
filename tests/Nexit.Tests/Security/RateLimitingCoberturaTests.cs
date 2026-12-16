using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Nexit.API.Controllers;

namespace Nexit.Tests.Security;

/// <summary>
/// La política "api" ya no se pone global en MapControllers (le ganaba a los límites propios de cada
/// acción), sino con [EnableRateLimiting] en cada controlador. Esta prueba evita que un controlador
/// nuevo quede sin límite, como pasó con los de adjuntos (revisión de código 2026-12-16).
/// </summary>
public class RateLimitingCoberturaTests
{
    [Fact]
    public void Todos_los_controladores_tienen_limite_de_peticiones()
    {
        var sinLimite = typeof(BaseController).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
            .Where(t => !t.GetCustomAttributes(typeof(EnableRateLimitingAttribute), inherit: true).Any())
            .Select(t => t.Name)
            .ToList();
        Assert.Empty(sinLimite);
    }
}
