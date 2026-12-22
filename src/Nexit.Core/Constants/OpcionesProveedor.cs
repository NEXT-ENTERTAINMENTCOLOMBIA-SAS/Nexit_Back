using System.Globalization;
using System.Text;

namespace Nexit.Core.Constants;

/// <summary>
/// Valores que la base acepta en <c>proveedores.presupuesto</c> y <c>proveedores.cobertura</c>
/// (ck_proveedores_presupuesto y ck_proveedores_cobertura). El formulario mandaba "$ Bajo (&lt; 20k)", con un
/// espacio que la base no tiene, y la cobertura como texto libre: el guardado fallaba con un 409 genérico
/// ("restricción de datos"). Aquí se reconoce el valor aunque cambien espacios, mayúsculas, tildes o el
/// tipo de guion, y se guarda siempre la forma oficial.
/// </summary>
public static class OpcionesProveedor
{
    public static readonly IReadOnlyList<string> Presupuestos =
        ["$ Bajo (<20k)", "$$ Medio (20k–100k)", "$$$ Alto (100k–500k)", "$$$$ Premium (>500k)"];

    public static readonly IReadOnlyList<string> Coberturas = ["Solo ciudad", "Regional", "Nacional", "Internacional"];

    /// <summary>Devuelve false si el texto no corresponde a ninguna opción. Vacío es válido y queda en null.</summary>
    public static bool TryPresupuesto(string? texto, out string? valor) => TryNormalizar(texto, Presupuestos, out valor);

    /// <inheritdoc cref="TryPresupuesto"/>
    public static bool TryCobertura(string? texto, out string? valor)
    {
        // El propio formulario sugería escribir "solo su ciudad".
        if (Clave(texto) == "solosuciudad") { valor = Coberturas[0]; return true; }
        return TryNormalizar(texto, Coberturas, out valor);
    }

    private static bool TryNormalizar(string? texto, IReadOnlyList<string> opciones, out string? valor)
    {
        valor = null;
        if (string.IsNullOrWhiteSpace(texto)) return true;
        var clave = Clave(texto);
        valor = opciones.FirstOrDefault(o => Clave(o) == clave);
        return valor is not null;
    }

    private static string Clave(string? texto)
    {
        var sb = new StringBuilder();
        foreach (var c in (texto ?? string.Empty).Normalize(NormalizationForm.FormD))
        {
            if (char.IsWhiteSpace(c) || CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
            sb.Append(c is '–' or '—' ? '-' : char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }
}
