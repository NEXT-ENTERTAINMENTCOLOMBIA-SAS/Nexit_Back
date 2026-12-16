using ClosedXML.Excel;
using Nexit.Core.Exceptions;

namespace Nexit.Infrastructure.Services;

/// <summary>
/// Dos fallas comunes de importar/exportar Excel que respondían 500 (auditoría 2026-12-15):
/// una celda de Excel admite hasta 32.767 caracteres y las notas no tienen tope, así que una sola
/// nota larga tumbaba la exportación completa; y subir algo que no es un .xlsx real (un PDF
/// renombrado, un archivo dañado) reventaba al abrirlo en vez de decir qué pasó.
/// </summary>
internal static class ExcelSeguro
{
    private const int MaxCaracteresCelda = 32_767;
    private const string Recorte = " […]";

    public static string Celda(string? texto)
    {
        if (string.IsNullOrEmpty(texto)) return string.Empty;
        if (texto.Length <= MaxCaracteresCelda) return texto;
        var corte = MaxCaracteresCelda - Recorte.Length;
        if (char.IsHighSurrogate(texto[corte - 1])) corte--; // no partir un emoji por la mitad
        return texto[..corte] + Recorte;
    }

    public static XLWorkbook Abrir(Stream archivo)
    {
        try { return new XLWorkbook(archivo); }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new DatosInvalidosException("El archivo no es un Excel (.xlsx) válido o está dañado. Descarga la plantilla con Exportar y vuelve a intentarlo.");
        }
    }
}
