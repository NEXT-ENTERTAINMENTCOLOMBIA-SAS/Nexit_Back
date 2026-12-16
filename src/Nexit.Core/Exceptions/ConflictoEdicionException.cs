namespace Nexit.Core.Exceptions;

/// <summary>
/// Otra persona guardó el mismo registro después de que esta lo abrió (la versión que mandó el front
/// ya no es la actual). El middleware responde 409 con codigo "conflicto_edicion".
/// </summary>
public class ConflictoEdicionException() : Exception("Otra persona modificó este registro mientras lo editabas. Recarga los datos para ver sus cambios y vuelve a guardar.");
