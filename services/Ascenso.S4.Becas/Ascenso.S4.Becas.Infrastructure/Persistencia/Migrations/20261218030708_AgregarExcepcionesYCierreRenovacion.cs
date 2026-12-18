using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S4.Becas.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarExcepcionesYCierreRenovacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "cierre_completado_utc",
                schema: "s4_becas",
                table: "ventanas_renovacion",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "excepciones_renovacion",
                schema: "s4_becas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo_periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    justificacion = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    registrada_por = table.Column<Guid>(type: "uuid", nullable: false),
                    registrada_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_excepciones_renovacion", x => x.id);
                    table.ForeignKey(
                        name: "FK_excepciones_renovacion_becas_beca_id",
                        column: x => x.beca_id,
                        principalSchema: "s4_becas",
                        principalTable: "becas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ventanas_renovacion_cierre_completado",
                schema: "s4_becas",
                table: "ventanas_renovacion",
                column: "cierre_completado_utc");

            migrationBuilder.CreateIndex(
                name: "ux_excepciones_renovacion_beca_periodo",
                schema: "s4_becas",
                table: "excepciones_renovacion",
                columns: new[] { "beca_id", "codigo_periodo" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "excepciones_renovacion",
                schema: "s4_becas");

            migrationBuilder.DropIndex(
                name: "ix_ventanas_renovacion_cierre_completado",
                schema: "s4_becas",
                table: "ventanas_renovacion");

            migrationBuilder.DropColumn(
                name: "cierre_completado_utc",
                schema: "s4_becas",
                table: "ventanas_renovacion");
        }
    }
}
