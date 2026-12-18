using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S4.Becas.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class ResolverSolicitudesRenovacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "justificacion_resolucion",
                schema: "s4_becas",
                table: "solicitudes_renovacion",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "operation_id_resolucion",
                schema: "s4_becas",
                table: "solicitudes_renovacion",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "resuelta_por",
                schema: "s4_becas",
                table: "solicitudes_renovacion",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "resuelta_utc",
                schema: "s4_becas",
                table: "solicitudes_renovacion",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "referencia_cumplimiento_becas",
                schema: "s4_becas",
                columns: table => new
                {
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    evaluacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo_periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    resultado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    evaluado_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_referencia_cumplimiento_becas", x => x.beca_id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "referencia_cumplimiento_becas",
                schema: "s4_becas");

            migrationBuilder.DropColumn(
                name: "justificacion_resolucion",
                schema: "s4_becas",
                table: "solicitudes_renovacion");

            migrationBuilder.DropColumn(
                name: "operation_id_resolucion",
                schema: "s4_becas",
                table: "solicitudes_renovacion");

            migrationBuilder.DropColumn(
                name: "resuelta_por",
                schema: "s4_becas",
                table: "solicitudes_renovacion");

            migrationBuilder.DropColumn(
                name: "resuelta_utc",
                schema: "s4_becas",
                table: "solicitudes_renovacion");
        }
    }
}
