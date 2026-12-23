namespace Nexit.Core.Utils;

/// <summary>
/// La fecha de un evento se guarda como día (medianoche UTC). Para saber si es "hoy" o "en 7 días" se
/// compara con el día de hoy en Colombia (UTC-5, sin horario de verano), no con la hora exacta: antes un
/// evento de hoy no contaba, porque su medianoche ya había pasado.
/// </summary>
public static class RangoFechas
{
    public static DateTime Hoy(DateTime ahoraUtc) => DateTime.SpecifyKind(ahoraUtc.AddHours(-5).Date, DateTimeKind.Utc);
}
