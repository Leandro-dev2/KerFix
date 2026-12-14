using Microsoft.EntityFrameworkCore;

namespace KerFix.Data;

public static class DespachosSchema
{
    public static async Task AplicarAsync(KerFixDbContext db)
    {
        await using var transaction = await db.Database.BeginTransactionAsync();
        await db.Database.ExecuteSqlRawAsync("""
            SELECT pg_advisory_xact_lock(1729062302);
            ALTER TABLE despacho
                ADD COLUMN IF NOT EXISTS descuento_tipo varchar(20) NOT NULL DEFAULT 'Ninguno',
                ADD COLUMN IF NOT EXISTS descuento_valor numeric(18,2) NOT NULL DEFAULT 0,
                ADD COLUMN IF NOT EXISTS descuento_monto numeric(18,2) NOT NULL DEFAULT 0,
                ADD COLUMN IF NOT EXISTS motivo_descuento varchar(200);
            ALTER TABLE despacho_detalle
                ADD COLUMN IF NOT EXISTS descripcion varchar(200);
            ALTER TABLE despacho_detalle DROP CONSTRAINT IF EXISTS chk_detalle_tipo;
            DO $$
            BEGIN
                IF NOT EXISTS (
                    SELECT 1 FROM pg_constraint
                    WHERE conrelid = 'despacho_detalle'::regclass AND conname = 'chk_detalle_origen'
                ) THEN
                    ALTER TABLE despacho_detalle ADD CONSTRAINT chk_detalle_origen CHECK (
                        (inventario_repuesto_id IS NOT NULL AND servicio_id IS NULL)
                        OR (inventario_repuesto_id IS NULL AND servicio_id IS NOT NULL)
                        OR (inventario_repuesto_id IS NULL AND servicio_id IS NULL
                            AND NULLIF(trim(descripcion), '') IS NOT NULL)
                    );
                END IF;
            END $$;
            """);
        await transaction.CommitAsync();
    }
}
