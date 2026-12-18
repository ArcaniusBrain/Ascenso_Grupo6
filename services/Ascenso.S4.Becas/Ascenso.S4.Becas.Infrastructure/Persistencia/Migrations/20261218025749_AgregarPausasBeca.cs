using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S4.Becas.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarPausasBeca : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "referencia_pausa_programas",
                schema: "s4_becas",
                columns: table => new
                {
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    duracion_max_pausa_meses = table.Column<int>(type: "integer", nullable: false),
                    actualizado_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_referencia_pausa_programas", x => x.programa_id);
                });

            migrationBuilder.CreateTable(
                name: "solicitudes_pausa_beca",
                schema: "s4_becas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    motivo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    duracion_meses = table.Column<int>(type: "integer", nullable: false),
                    explicacion = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    solicitante_usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    solicitada_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    resuelta_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    resuelta_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    justificacion_resolucion = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    suspension_id = table.Column<Guid>(type: "uuid", nullable: true),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_solicitudes_pausa_beca", x => x.id);
                    table.ForeignKey(
                        name: "FK_solicitudes_pausa_beca_becas_beca_id",
                        column: x => x.beca_id,
                        principalSchema: "s4_becas",
                        principalTable: "becas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_solicitudes_pausa_beca_beca_id",
                schema: "s4_becas",
                table: "solicitudes_pausa_beca",
                column: "beca_id");

            migrationBuilder.CreateIndex(
                name: "ix_solicitudes_pausa_beca_estado",
                schema: "s4_becas",
                table: "solicitudes_pausa_beca",
                column: "estado");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "referencia_pausa_programas",
                schema: "s4_becas");

            migrationBuilder.DropTable(
                name: "solicitudes_pausa_beca",
                schema: "s4_becas");
        }
    }
}
