namespace Ascenso.S5.SeguimientoAcademico.Infrastructure.Persistencia;

/// <summary>
/// Inmutabilidad de reportes_academicos en el motor (HU-24.2 Escenario 5; Anexo A HU-24.1/24.2): ningún usuario,
/// tampoco el rol de ejecución, puede editar ni eliminar un reporte ya registrado.
/// </summary>
public static class SqlInmutabilidadReportes
{
    public const string Mensaje = "El reporte académico no se puede modificar ni eliminar.";

    public static string GenerarSqlPostgreSql(string schema) => $"""
        CREATE OR REPLACE FUNCTION "{schema}".impedir_modificacion_reportes_academicos()
        RETURNS trigger
        LANGUAGE plpgsql
        AS $fn$
        BEGIN
            RAISE EXCEPTION '{Mensaje}' USING ERRCODE = '55000';
        END;
        $fn$;

        REVOKE UPDATE, DELETE, TRUNCATE ON TABLE "{schema}"."reportes_academicos" FROM "{schema}_app";
        DROP TRIGGER IF EXISTS trg_reportes_academicos_append_only ON "{schema}"."reportes_academicos";
        CREATE TRIGGER trg_reportes_academicos_append_only
        BEFORE UPDATE OR DELETE ON "{schema}"."reportes_academicos"
        FOR EACH ROW
        EXECUTE FUNCTION "{schema}".impedir_modificacion_reportes_academicos();
        """;

    public const string SqlTriggersSqlite = $"""
        CREATE TRIGGER IF NOT EXISTS trg_reportes_academicos_no_update
        BEFORE UPDATE ON reportes_academicos
        BEGIN
            SELECT RAISE(ABORT, '{Mensaje}');
        END;
        CREATE TRIGGER IF NOT EXISTS trg_reportes_academicos_no_delete
        BEFORE DELETE ON reportes_academicos
        BEGIN
            SELECT RAISE(ABORT, '{Mensaje}');
        END;
        """;
}
