using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class ConsolidacionSeleccionEspera : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "consolidado",
                schema: "s3_postulacion_evaluacion",
                table: "postulaciones",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "espera",
                schema: "s3_postulacion_evaluacion",
                table: "postulaciones",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "seleccion",
                schema: "s3_postulacion_evaluacion",
                table: "postulaciones",
                type: "text",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM s3_postulacion_evaluacion.postulaciones
                               WHERE consolidado IS NOT NULL OR seleccion IS NOT NULL OR espera IS NOT NULL)
                    THEN RAISE EXCEPTION 'La reversión eliminaría decisiones de selección';
                    END IF;
                END $$;
                """);
            migrationBuilder.DropColumn(
                name: "consolidado",
                schema: "s3_postulacion_evaluacion",
                table: "postulaciones");

            migrationBuilder.DropColumn(
                name: "espera",
                schema: "s3_postulacion_evaluacion",
                table: "postulaciones");

            migrationBuilder.DropColumn(
                name: "seleccion",
                schema: "s3_postulacion_evaluacion",
                table: "postulaciones");
        }
    }
}
