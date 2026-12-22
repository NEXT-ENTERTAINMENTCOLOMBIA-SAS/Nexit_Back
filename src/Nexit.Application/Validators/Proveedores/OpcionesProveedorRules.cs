using FluentValidation;
using Nexit.Core.Constants;

namespace Nexit.Application.Validators.Proveedores;

/// <summary>Presupuesto y cobertura: un valor que la base no acepta se explica aquí (400) en vez de terminar en un 409 genérico.</summary>
public static class OpcionesProveedorRules
{
    public static IRuleBuilderOptions<T, string?> PresupuestoValido<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(v => OpcionesProveedor.TryPresupuesto(v, out _))
            .WithMessage($"Presupuesto: elige una de estas opciones: {string.Join(", ", OpcionesProveedor.Presupuestos)}.");

    public static IRuleBuilderOptions<T, string?> CoberturaValida<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(v => OpcionesProveedor.TryCobertura(v, out _))
            .WithMessage($"Cobertura: elige una de estas opciones: {string.Join(", ", OpcionesProveedor.Coberturas)}.");
}
