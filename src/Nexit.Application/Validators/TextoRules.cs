using FluentValidation;

namespace Nexit.Application.Validators;

/// <summary>
/// Topes de tamaño y listas sin repetidos (auditoría 2026-12-15).
/// Antes los campos de texto libre (notas, dirección, cobertura...) no tenían límite: la API aceptó
/// una nota de 5 MB, que luego hacía lentos los listados y rompía la exportación a Excel. Y un mismo
/// correo repetido dentro de la misma petición pasaba la validación (solo se miraba contra OTROS
/// registros) y terminaba en un 409 genérico de base de datos.
/// </summary>
public static class TextoRules
{
    /// <summary>Holgado para notas reales y por debajo del máximo de una celda de Excel (32.767).</summary>
    public const int MaxTextoLargo = 20_000;

    public static IRuleBuilderOptions<T, string?> TextoLargo<T>(this IRuleBuilder<T, string?> rule, string campo) =>
        rule.MaximumLength(MaxTextoLargo).WithMessage($"{campo}: el texto es demasiado largo (máximo {MaxTextoLargo:N0} caracteres).");

    public static IRuleBuilderOptions<T, List<TItem>> SinRepetidos<T, TItem>(
        this IRuleBuilder<T, List<TItem>> rule, Func<TItem, string?> valor, string mensaje) =>
        rule.Must(lista => lista is null || lista
                .Select(valor)
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .Select(v => v!.Trim().ToLowerInvariant())
                .GroupBy(v => v)
                .All(g => g.Count() == 1))
            .WithMessage(mensaje);
}
