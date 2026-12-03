using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S4.Becas.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarSuspensionesBeca : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "suspensiones_beca",
                schema: "s4_becas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    motivo = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    accion_requerida = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    fecha_revision = table.Column<DateOnly>(type: "date", nullable: true),
                    inicio_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    fin_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    aviso_revision_enviado_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_suspensiones_beca", x => x.id);
                    table.ForeignKey(
                        name: "FK_suspensiones_beca_becas_beca_id",
                        column: x => x.beca_id,
                        principalSchema: "s4_becas",
                        principalTable: "becas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_suspensiones_beca_beca_id",
                schema: "s4_becas",
                table: "suspensiones_beca",
                column: "beca_id");

            migrationBuilder.CreateIndex(
                name: "ix_suspensiones_beca_revision_pendiente",
                schema: "s4_becas",
                table: "suspensiones_beca",
                column: "fecha_revision",
                filter: "fin_utc IS NULL AND aviso_revision_enviado_utc IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "suspensiones_beca",
                schema: "s4_becas");
        }
    }
}
