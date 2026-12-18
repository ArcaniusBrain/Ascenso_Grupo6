using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S5.SeguimientoAcademico.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarEvaluacionCumplimiento : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "evaluaciones_cumplimiento",
                schema: "s5_seguimiento",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    reporte_id = table.Column<Guid>(type: "uuid", nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo_periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    resultado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    evaluador_id = table.Column<Guid>(type: "uuid", nullable: false),
                    evaluado_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_evaluaciones_cumplimiento", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "referencia_condiciones_programa",
                schema: "s5_seguimiento",
                columns: table => new
                {
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    promedio_minimo = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    exige_horas_servicio = table.Column<bool>(type: "boolean", nullable: false),
                    horas_servicio = table.Column<int>(type: "integer", nullable: true),
                    reportes_exigidos = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    actualizado_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_referencia_condiciones_programa", x => x.programa_id);
                });

            migrationBuilder.CreateTable(
                name: "resultados_condicion",
                schema: "s5_seguimiento",
                columns: table => new
                {
                    orden = table.Column<int>(type: "integer", nullable: false),
                    evaluacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    condicion = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    cumple = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_resultados_condicion", x => new { x.evaluacion_id, x.orden });
                    table.ForeignKey(
                        name: "FK_resultados_condicion_evaluaciones_cumplimiento_evaluacion_id",
                        column: x => x.evaluacion_id,
                        principalSchema: "s5_seguimiento",
                        principalTable: "evaluaciones_cumplimiento",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_evaluaciones_cumplimiento_programa_resultado",
                schema: "s5_seguimiento",
                table: "evaluaciones_cumplimiento",
                columns: new[] { "programa_id", "resultado" });

            migrationBuilder.CreateIndex(
                name: "ux_evaluaciones_cumplimiento_reporte",
                schema: "s5_seguimiento",
                table: "evaluaciones_cumplimiento",
                column: "reporte_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "referencia_condiciones_programa",
                schema: "s5_seguimiento");

            migrationBuilder.DropTable(
                name: "resultados_condicion",
                schema: "s5_seguimiento");

            migrationBuilder.DropTable(
                name: "evaluaciones_cumplimiento",
                schema: "s5_seguimiento");
        }
    }
}
