using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S4.Becas.Infrastructure.Persistencia.Migrations
{
    /// <summary>
    /// excluir-beca-revocada-del-doble-beneficio (design.md, decisión 6): las becas revocadas antes de este cambio dejan
    /// de contar para la regla de no doble beneficio (HU-16.1, S6). Solo datos, sin operaciones de esquema. Las tres
    /// tablas viven en s4_becas, así que no se cruza ningún schema (ADR-05).
    /// </summary>
    public partial class ExcluirBecasRevocadasDelDobleBeneficio : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Primero se sube la versión de cada BeneficiosPersona afectada, para que una aceptación en vuelo
            // choque por concurrencia (ADR-16, ADR-25); después se apagan sus beneficios.
            migrationBuilder.Sql(
                """
                UPDATE s4_becas.beneficios_persona AS bp
                SET version = version + 1
                WHERE EXISTS (
                    SELECT 1
                    FROM s4_becas.beneficios_vigentes AS bv
                    JOIN s4_becas.becas AS b ON b.id = bv.beca_id
                    WHERE bv.beneficios_persona_id = bp.id
                      AND bv.cuenta_como_activa
                      AND b.estado = 'Revocada');

                UPDATE s4_becas.beneficios_vigentes AS bv
                SET cuenta_como_activa = false
                FROM s4_becas.becas AS b
                WHERE b.id = bv.beca_id
                  AND bv.cuenta_como_activa
                  AND b.estado = 'Revocada';
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Intencionalmente vacío: volver a encender los beneficios de becas revocadas reintroduciría el defecto
            // de doble beneficio que corrige esta migración (design.md, decisión 6).
        }
    }
}
