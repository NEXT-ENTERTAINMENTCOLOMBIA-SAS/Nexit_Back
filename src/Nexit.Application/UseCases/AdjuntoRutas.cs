namespace Nexit.Application.UseCases;

/// <summary>
/// Regla común de los tres tipos de adjunto (cliente, proveedor, proyecto): un adjunto de tipo
/// "file" solo puede apuntar a la carpeta de Storage de su propio registro, la misma que arma
/// SubirAsync ("{carpeta}/{id}/..."). Se usa al registrar un adjunto a mano (POST sin archivo).
/// </summary>
internal static class AdjuntoRutas
{
    public static bool EsRutaPropia(string? ruta, string carpeta, Guid id)
    {
        if (string.IsNullOrWhiteSpace(ruta)) return false;
        var limpia = ruta.Trim().Replace('\\', '/');
        if (limpia.Contains("..") || limpia.Contains("//")) return false;
        // Solo caracteres seguros: sin "%" (un "%2e%2e" o "%2F" se decodifica al armar la URL de Storage).
        if (!limpia.All(c => char.IsLetterOrDigit(c) || c is '/' or '.' or '-' or '_' or ' ')) return false;
        var prefijo = $"{carpeta}/{id}/";
        return limpia.StartsWith(prefijo, StringComparison.OrdinalIgnoreCase) && limpia.Length > prefijo.Length;
    }
}
