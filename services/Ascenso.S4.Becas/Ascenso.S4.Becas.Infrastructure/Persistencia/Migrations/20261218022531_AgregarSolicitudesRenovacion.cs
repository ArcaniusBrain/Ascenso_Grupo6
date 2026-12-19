using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S4.Becas.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarSolicitudesRenovacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "solicitudes_renovacion",
                schema: "s4_becas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo_periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ventana_renovacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    monto = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    moneda = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    excede_duracion_original = table.Column<bool>(type: "boolean", nullable: false),
                    reserva_id = table.Column<Guid>(type: "uuid", nullable: true),
                    operation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    solicitada_por = table.Column<Guid>(type: "uuid", nullable: false),
                    solicitada_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_solicitudes_renovacion", x => x.id);
                    table.ForeignKey(
                        name: "FK_solicitudes_renovacion_becas_beca_id",
                        column: x => x.beca_id,
                        principalSchema: "s4_becas",
                        principalTable: "becas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ventanas_renovacion",
                schema: "s4_becas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo_periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    apertura = table.Column<DateOnly>(type: "date", nullable: false),
                    cierre = table.Column<DateOnly>(type: "date", nullable: false),
                    definida_por = table.Column<Guid>(type: "uuid", nullable: false),
                    definida_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ventanas_renovacion", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ux_solicitudes_renovacion_beca_periodo",
                schema: "s4_becas",
                table: "solicitudes_renovacion",
                columns: new[] { "beca_id", "codigo_periodo" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_solicitudes_renovacion_reserva",
                schema: "s4_becas",
                table: "solicitudes_renovacion",
                column: "reserva_id",
                unique: true,
                filter: "reserva_id IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_ventanas_renovacion_programa_periodo",
                schema: "s4_becas",
                table: "ventanas_renovacion",
                columns: new[] { "programa_id", "codigo_periodo" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "solicitudes_renovacion",
                schema: "s4_becas");

            migrationBuilder.DropTable(
                name: "ventanas_renovacion",
                schema: "s4_becas");
        }
    }
}
