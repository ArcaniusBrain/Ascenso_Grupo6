using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class RubricaYEvaluaciones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "abierto_por",
                schema: "s3_postulacion_evaluacion",
                table: "ciclos_postulacion",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "cierre_revision",
                schema: "s3_postulacion_evaluacion",
                table: "ciclos_postulacion",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "evaluacion_abierta_utc",
                schema: "s3_postulacion_evaluacion",
                table: "ciclos_postulacion",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "rubrica_aplicada",
                schema: "s3_postulacion_evaluacion",
                table: "ciclos_postulacion",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "evaluaciones",
                schema: "s3_postulacion_evaluacion",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PostulacionId = table.Column<Guid>(type: "uuid", nullable: false),
                    EvaluadorId = table.Column<Guid>(type: "uuid", nullable: false),
                    RubricaAplicadaId = table.Column<Guid>(type: "uuid", nullable: false),
                    Puntuaciones = table.Column<string>(type: "text", nullable: false),
                    Observaciones = table.Column<string>(type: "text", nullable: true),
                    ActualizadaUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    EnviadaUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_evaluaciones", x => x.Id);
                    table.ForeignKey(
                        name: "FK_evaluaciones_postulaciones_PostulacionId",
                        column: x => x.PostulacionId,
                        principalSchema: "s3_postulacion_evaluacion",
                        principalTable: "postulaciones",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_evaluaciones_PostulacionId_EvaluadorId",
                schema: "s3_postulacion_evaluacion",
                table: "evaluaciones",
                columns: new[] { "PostulacionId", "EvaluadorId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Como en ConflictosYAsignaciones, impedir una reversión que pierda decisiones.
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM s3_postulacion_evaluacion.evaluaciones)
                       OR EXISTS (SELECT 1 FROM s3_postulacion_evaluacion.ciclos_postulacion
                                  WHERE rubrica_aplicada IS NOT NULL OR cierre_revision IS NOT NULL
                                     OR abierto_por IS NOT NULL OR evaluacion_abierta_utc IS NOT NULL)
                    THEN RAISE EXCEPTION 'La reversión eliminaría periodos o evaluaciones';
                    END IF;
                END $$;
                """);

            migrationBuilder.DropTable(
                name: "evaluaciones",
                schema: "s3_postulacion_evaluacion");

            migrationBuilder.DropColumn(
                name: "abierto_por",
                schema: "s3_postulacion_evaluacion",
                table: "ciclos_postulacion");

            migrationBuilder.DropColumn(
                name: "cierre_revision",
                schema: "s3_postulacion_evaluacion",
                table: "ciclos_postulacion");

            migrationBuilder.DropColumn(
                name: "evaluacion_abierta_utc",
                schema: "s3_postulacion_evaluacion",
                table: "ciclos_postulacion");

            migrationBuilder.DropColumn(
                name: "rubrica_aplicada",
                schema: "s3_postulacion_evaluacion",
                table: "ciclos_postulacion");
        }
    }
}
