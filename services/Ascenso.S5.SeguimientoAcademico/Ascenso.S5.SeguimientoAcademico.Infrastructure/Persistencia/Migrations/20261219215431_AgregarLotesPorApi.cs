using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S5.SeguimientoAcademico.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarLotesPorApi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "actualizado_en_utc",
                schema: "s5_seguimiento",
                table: "referencia_universidades",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "codigos_estudiante",
                schema: "s5_seguimiento",
                columns: table => new
                {
                    universidad_id = table.Column<Guid>(type: "uuid", nullable: false),
                    postulante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    codigo_normalizado = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    asignado_por = table.Column<Guid>(type: "uuid", nullable: false),
                    asignado_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_codigos_estudiante", x => new { x.universidad_id, x.postulante_id });
                });

            migrationBuilder.CreateTable(
                name: "lotes_reportes",
                schema: "s5_seguimiento",
                columns: table => new
                {
                    universidad_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lote_id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo_periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    emisor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    recibido_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    huella = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    recibidos = table.Column<int>(type: "integer", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lotes_reportes", x => new { x.universidad_id, x.lote_id });
                });

            migrationBuilder.CreateTable(
                name: "lotes_reportes_filas",
                schema: "s5_seguimiento",
                columns: table => new
                {
                    universidad_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lote_id = table.Column<Guid>(type: "uuid", nullable: false),
                    numero = table.Column<int>(type: "integer", nullable: false),
                    codigo_estudiante = table.Column<string>(type: "text", nullable: true),
                    promedio = table.Column<decimal>(type: "numeric", nullable: true),
                    materias_aprobadas = table.Column<int>(type: "integer", nullable: true),
                    materias_reprobadas = table.Column<int>(type: "integer", nullable: true),
                    estado_matricula = table.Column<string>(type: "text", nullable: true),
                    resultado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    motivo = table.Column<string>(type: "text", nullable: true),
                    tardio = table.Column<bool>(type: "boolean", nullable: false),
                    matricula_reconocida = table.Column<bool>(type: "boolean", nullable: false),
                    completada = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lotes_reportes_filas", x => new { x.universidad_id, x.lote_id, x.numero });
                    table.ForeignKey(
                        name: "FK_lotes_reportes_filas_lotes_reportes_universidad_id_lote_id",
                        columns: x => new { x.universidad_id, x.lote_id },
                        principalSchema: "s5_seguimiento",
                        principalTable: "lotes_reportes",
                        principalColumns: new[] { "universidad_id", "lote_id" },
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ux_reportes_academicos_api_beca_periodo",
                schema: "s5_seguimiento",
                table: "reportes_academicos",
                columns: new[] { "beca_id", "codigo_periodo" },
                unique: true,
                filter: "origen = 'API_UNIVERSIDAD'");

            migrationBuilder.CreateIndex(
                name: "ux_codigos_estudiante_universidad_codigo",
                schema: "s5_seguimiento",
                table: "codigos_estudiante",
                columns: new[] { "universidad_id", "codigo_normalizado" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "codigos_estudiante",
                schema: "s5_seguimiento");

            migrationBuilder.DropTable(
                name: "lotes_reportes_filas",
                schema: "s5_seguimiento");

            migrationBuilder.DropTable(
                name: "lotes_reportes",
                schema: "s5_seguimiento");

            migrationBuilder.DropIndex(
                name: "ux_reportes_academicos_api_beca_periodo",
                schema: "s5_seguimiento",
                table: "reportes_academicos");

            migrationBuilder.DropColumn(
                name: "actualizado_en_utc",
                schema: "s5_seguimiento",
                table: "referencia_universidades");
        }
    }
}
