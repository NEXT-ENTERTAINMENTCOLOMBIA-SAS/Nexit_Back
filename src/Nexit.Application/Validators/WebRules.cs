using FluentValidation;

namespace Nexit.Application.Validators;

/// <summary>
/// Sitio web de clientes y proveedores: se acepta "empresa.com" o "https://empresa.com", pero no un
/// esquema que el navegador ejecute (javascript:, data:, vbscript:). El front ya lo filtra al pintar
/// el enlace; esto evita que quede guardado por cualquier otra vía (API directa, importación).
/// </summary>
public static class WebRules
{
    public static IRuleBuilderOptions<T, string?> SitioWebSeguro<T>(this IRuleBuilder<T, string?> rule) =>
        rule.MaximumLength(500)
            .Must(EsSeguro).WithMessage("El sitio web debe ser una dirección como empresa.com o https://empresa.com.");

    public static bool EsSeguro(string? web)
    {
        if (string.IsNullOrWhiteSpace(web)) return true;
        var valor = web.Trim();
        var dosPuntos = valor.IndexOf(':');
        if (dosPuntos < 0) return true;                    // "empresa.com", "www.empresa.com/contacto"
        var esquema = valor[..dosPuntos].ToLowerInvariant();
        if (esquema is "http" or "https") return true;
        // "empresa.com:8080" no tiene esquema, tiene puerto: lo que viene antes de ':' lleva un punto.
        return esquema.Contains('.') && !esquema.Contains('/');
    }
}
