namespace Nexit.Core.Exceptions;

/// <summary>
/// Lo que mandó el cliente no es válido (falta un dato, un catálogo indicado no existe, un archivo que
/// no es del tipo permitido...). El middleware responde 400, no 409: 409 queda para conflictos con el
/// estado actual (duplicados, solicitud ya decidida, edición simultánea). Hereda de
/// BusinessRuleException para que todo lo que ya la atrapaba siga funcionando (auditoría 2026-12-15).
/// </summary>
public class DatosInvalidosException(string message) : BusinessRuleException(message);
