namespace Nexit.Core.Exceptions;

/// <summary>Supabase Auth ya tiene una cuenta con ese correo: no manda otra invitación.</summary>
public class CuentaYaExisteException(string message) : BusinessRuleException(message);
