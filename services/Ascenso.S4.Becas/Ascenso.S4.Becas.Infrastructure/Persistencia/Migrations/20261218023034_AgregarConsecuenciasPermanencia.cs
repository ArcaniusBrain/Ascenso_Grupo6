using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S4.Becas.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarConsecuenciasPermanencia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "casos_incumplimiento",
                schema: "s4_becas",
                columns: table => new
                {
                    evaluacion_cumplimiento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reporte_id = table.Column<Guid>(type: "uuid", nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo_periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    condiciones_incumplidas = table.Column<string>(type: "text", nullable: false),
                    detectado_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_casos_incumplimiento", x => x.evaluacion_cumplimiento_id);
                });

            migrationBuilder.CreateTable(
                name: "consecuencias_permanencia",
                schema: "s4_becas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    evaluacion_cumplimiento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo_periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    condiciones_incumplidas = table.Column<string>(type: "text", nullable: false),
                    tipo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    siguiente_paso = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    justificacion = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    autor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    aplicada_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_consecuencias_permanencia", x => x.id);
                    table.ForeignKey(
                        name: "FK_consecuencias_permanencia_becas_beca_id",
                        column: x => x.beca_id,
                        principalSchema: "s4_becas",
                        principalTable: "becas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "referencia_politicas_consecuencias",
                schema: "s4_becas",
                columns: table => new
                {
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    contempladas = table.Column<string>(type: "text", nullable: false),
                    actualizado_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_referencia_politicas_consecuencias", x => x.programa_id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_casos_incumplimiento_beca",
                schema: "s4_becas",
                table: "casos_incumplimiento",
                column: "beca_id");

            migrationBuilder.CreateIndex(
                name: "ux_consecuencias_permanencia_beca_evaluacion",
                schema: "s4_becas",
                table: "consecuencias_permanencia",
                columns: new[] { "beca_id", "evaluacion_cumplimiento_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "casos_incumplimiento",
                schema: "s4_becas");

            migrationBuilder.DropTable(
                name: "consecuencias_permanencia",
                schema: "s4_becas");

            migrationBuilder.DropTable(
                name: "referencia_politicas_consecuencias",
                schema: "s4_becas");
        }
    }
}
