using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class ConflictosYAsignaciones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_postulacion_evaluadores_asignados",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_evaluadores_asignados");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ExcepcionAutorizadaEnUtc",
                schema: "s3_postulacion_evaluacion",
                table: "postulaciones",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ExcepcionAutorizadaPor",
                schema: "s3_postulacion_evaluacion",
                table: "postulaciones",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "Id",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_evaluadores_asignados",
                type: "uuid",
                nullable: false,
                defaultValueSql: "gen_random_uuid()");

            migrationBuilder.Sql("""ALTER TABLE s3_postulacion_evaluacion.postulacion_evaluadores_asignados ALTER COLUMN "Id" DROP DEFAULT;""");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "AsignadaEnUtc",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_evaluadores_asignados",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AsignadaPor",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_evaluadores_asignados",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReemplazaId",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_evaluadores_asignados",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RetiradaEnUtc",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_evaluadores_asignados",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "PK_postulacion_evaluadores_asignados",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_evaluadores_asignados",
                column: "Id");

            migrationBuilder.CreateTable(
                name: "conflictos_interes",
                schema: "s3_postulacion_evaluacion",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uuid", nullable: false),
                    PostulanteId = table.Column<Guid>(type: "uuid", nullable: false),
                    DeclaradoEnUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_conflictos_interes", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_postulacion_evaluadores_asignados_postulacion_id_evaluador_~",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_evaluadores_asignados",
                columns: new[] { "postulacion_id", "evaluador_usuario_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_postulacion_evaluadores_asignados_ReemplazaId",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_evaluadores_asignados",
                column: "ReemplazaId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_conflicto_usuario_postulante",
                schema: "s3_postulacion_evaluacion",
                table: "conflictos_interes",
                columns: new[] { "UsuarioId", "PostulanteId" },
                unique: true);

            migrationBuilder.Sql("""
                CREATE FUNCTION s3_postulacion_evaluacion.impedir_cambio_conflicto() RETURNS trigger
                LANGUAGE plpgsql AS $$
                BEGIN
                    RAISE EXCEPTION 'Las declaraciones de conflicto son permanentes';
                END;
                $$;
                CREATE TRIGGER conflicto_permanente BEFORE UPDATE OR DELETE ON s3_postulacion_evaluacion.conflictos_interes
                    FOR EACH ROW EXECUTE FUNCTION s3_postulacion_evaluacion.impedir_cambio_conflicto();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM s3_postulacion_evaluacion.conflictos_interes)
                        OR EXISTS (SELECT 1 FROM s3_postulacion_evaluacion.postulacion_evaluadores_asignados WHERE "AsignadaEnUtc" IS NOT NULL)
                    THEN RAISE EXCEPTION 'La reversión eliminaría decisiones de evaluación';
                    END IF;
                END $$;
                DROP TRIGGER conflicto_permanente ON s3_postulacion_evaluacion.conflictos_interes;
                DROP FUNCTION s3_postulacion_evaluacion.impedir_cambio_conflicto();
                """);
            migrationBuilder.DropTable(
                name: "conflictos_interes",
                schema: "s3_postulacion_evaluacion");

            migrationBuilder.DropPrimaryKey(
                name: "PK_postulacion_evaluadores_asignados",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_evaluadores_asignados");

            migrationBuilder.DropIndex(
                name: "IX_postulacion_evaluadores_asignados_postulacion_id_evaluador_~",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_evaluadores_asignados");

            migrationBuilder.DropIndex(
                name: "IX_postulacion_evaluadores_asignados_ReemplazaId",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_evaluadores_asignados");

            migrationBuilder.DropColumn(
                name: "ExcepcionAutorizadaEnUtc",
                schema: "s3_postulacion_evaluacion",
                table: "postulaciones");

            migrationBuilder.DropColumn(
                name: "ExcepcionAutorizadaPor",
                schema: "s3_postulacion_evaluacion",
                table: "postulaciones");

            migrationBuilder.DropColumn(
                name: "Id",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_evaluadores_asignados");

            migrationBuilder.DropColumn(
                name: "AsignadaEnUtc",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_evaluadores_asignados");

            migrationBuilder.DropColumn(
                name: "AsignadaPor",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_evaluadores_asignados");

            migrationBuilder.DropColumn(
                name: "ReemplazaId",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_evaluadores_asignados");

            migrationBuilder.DropColumn(
                name: "RetiradaEnUtc",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_evaluadores_asignados");

            migrationBuilder.AddPrimaryKey(
                name: "PK_postulacion_evaluadores_asignados",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_evaluadores_asignados",
                columns: new[] { "postulacion_id", "evaluador_usuario_id" });
        }
    }
}
