-- ============================================================================
-- 37_calificacion_proveedor_por_proyecto.sql
--
-- Estrellas del proveedor por proyecto (2026-12-22): cada Project Manager califica
-- de 1 a 5 a los proveedores de su proyecto y la puntuación del proveedor es el
-- promedio. `proveedores.score` (la puesta a mano) no se toca.
--
-- Idempotente. No cambia datos existentes. Correr ANTES de publicar el backend que
-- trae api/proyectos/{id}/proveedores/{proveedorId}/calificacion: sin estas columnas
-- fallan todas las consultas de proyectos y proveedores.
-- ============================================================================

BEGIN;

ALTER TABLE proyecto_proveedores ADD COLUMN IF NOT EXISTS calificacion integer;
ALTER TABLE proyecto_proveedores ADD COLUMN IF NOT EXISTS calificado_en timestamp with time zone;
ALTER TABLE proyecto_proveedores ADD COLUMN IF NOT EXISTS calificado_por uuid;

CREATE INDEX IF NOT EXISTS ix_proyecto_proveedores_calificado_por ON proyecto_proveedores (calificado_por);

DO $chk$ BEGIN
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'ck_proyecto_proveedores_calificacion') THEN
        ALTER TABLE proyecto_proveedores ADD CONSTRAINT ck_proyecto_proveedores_calificacion
            CHECK (calificacion IS NULL OR calificacion BETWEEN 1 AND 5);
    END IF;
    IF NOT EXISTS (SELECT 1 FROM pg_constraint WHERE conname = 'fk_proyecto_proveedores_usuarios_calificado_por') THEN
        ALTER TABLE proyecto_proveedores ADD CONSTRAINT fk_proyecto_proveedores_usuarios_calificado_por
            FOREIGN KEY (calificado_por) REFERENCES usuarios (id) ON DELETE SET NULL;
    END IF;
END $chk$;

DO $hist$ BEGIN
    IF to_regclass('public."__EFMigrationsHistory"') IS NOT NULL THEN
        INSERT INTO "__EFMigrationsHistory" (migration_id, product_version)
        VALUES ('20261222151720_CalificacionProveedorPorProyecto', '8.0.11')
        ON CONFLICT (migration_id) DO NOTHING;
    END IF;
END $hist$;

COMMIT;

-- Verificación (solo lectura):
-- SELECT column_name FROM information_schema.columns
--  WHERE table_name = 'proyecto_proveedores' AND column_name LIKE 'calific%';
