using Nexit.Core.Exceptions;

namespace Nexit.Application.UseCases;

/// <summary>
/// El contenido de un archivo tiene que corresponder a su extensión (auditoría 2026-12-22): antes solo se
/// miraba el nombre, así que cualquier archivo renombrado a ".pdf" se guardaba y se servía como PDF.
/// Se comprueba la firma del inicio del archivo; no reemplaza a un antivirus.
/// </summary>
internal static class AdjuntoContenido
{
    private static readonly byte[] Pdf = "%PDF-"u8.ToArray();
    private static readonly byte[] Zip = [0x50, 0x4B, 0x03, 0x04]; // .xlsx
    private static readonly byte[] Ole = [0xD0, 0xCF, 0x11, 0xE0]; // .xls, y también .xlsx con contraseña

    public static async Task AsegurarCoincideAsync(Stream contenido, string extension, CancellationToken ct)
    {
        var inicio = new byte[1024];
        var origen = contenido.Position;
        var leidos = await contenido.ReadAtLeastAsync(inicio, inicio.Length, throwOnEndOfStream: false, ct);
        contenido.Position = origen;
        if (!Coincide(inicio.AsSpan(0, leidos), extension))
            throw new DatosInvalidosException("El contenido del archivo no corresponde a un PDF o Excel. Ábrelo, guárdalo de nuevo como .pdf o .xlsx y vuelve a subirlo.");
    }

    // El estándar permite unos bytes antes de "%PDF-" (algunos escáneres los agregan).
    private static bool Coincide(ReadOnlySpan<byte> datos, string extension) =>
        extension.Equals(".pdf", StringComparison.OrdinalIgnoreCase)
            ? datos.IndexOf(Pdf) >= 0
            : datos.StartsWith(Zip) || datos.StartsWith(Ole);
}
