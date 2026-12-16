-- 36: corrige la descripción sembrada del rol "admin" (auditoría 2026-12-15).
-- La semilla de 31_configuracion_editable.sql decía "No toca usuarios", pero admin sí invita y edita
-- usuarios (UsuariosController/InvitacionesController, política AdminOrAbove).
-- Idempotente y seguro de repetir: solo cambia la fila si todavía tiene el texto original de la
-- semilla, así no pisa una descripción que alguien ya haya editado desde Configuración.

-- Verificación de solo lectura antes de aplicar (debe devolver 0 o 1 fila):
-- SELECT rol, descripcion FROM roles_config WHERE rol = 'admin';

UPDATE roles_config
SET descripcion = 'Administra el sistema, invita y edita usuarios y decide las solicitudes de eliminación.'
WHERE rol = 'admin'
  AND descripcion = 'Administra el sistema y decide las solicitudes de eliminación. No toca usuarios.';
