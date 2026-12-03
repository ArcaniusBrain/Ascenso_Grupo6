using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S4.Becas.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarEmisionYProyeccionOfertas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_ofertas_postulacion_ciclo",
                schema: "s4_becas",
                table: "ofertas");

            migrationBuilder.AddColumn<bool>(
                name: "exige_compromiso",
                schema: "s4_becas",
                table: "referencia_programas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "horas_servicio",
                schema: "s4_becas",
                table: "referencia_programas",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "promedio_minimo",
                schema: "s4_becas",
                table: "referencia_programas",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "reportes_exigidos",
                schema: "s4_becas",
                table: "referencia_programas",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "tiene_condiciones_permanencia",
                schema: "s4_becas",
                table: "referencia_programas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "postulaciones_seleccionadas",
                schema: "s4_becas",
                columns: table => new
                {
                    postulacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    postulante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    universidad_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ciclo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo_periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    origen_seleccion = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    estado_postulacion = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    actualizado_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_postulaciones_seleccionadas", x => x.postulacion_id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ofertas_reserva",
                schema: "s4_becas",
                table: "ofertas",
                column: "reserva_id");

            migrationBuilder.CreateIndex(
                name: "ux_ofertas_postulacion_ciclo_pendiente",
                schema: "s4_becas",
                table: "ofertas",
                columns: new[] { "postulacion_id", "ciclo_id" },
                unique: true,
                filter: "estado = 'Pendiente'");

            migrationBuilder.CreateIndex(
                name: "ix_postulaciones_seleccionadas_programa",
                schema: "s4_becas",
                table: "postulaciones_seleccionadas",
                column: "programa_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "postulaciones_seleccionadas",
                schema: "s4_becas");

            migrationBuilder.DropIndex(
                name: "ix_ofertas_reserva",
                schema: "s4_becas",
                table: "ofertas");

            migrationBuilder.DropIndex(
                name: "ux_ofertas_postulacion_ciclo_pendiente",
                schema: "s4_becas",
                table: "ofertas");

            migrationBuilder.DropColumn(
                name: "exige_compromiso",
                schema: "s4_becas",
                table: "referencia_programas");

            migrationBuilder.DropColumn(
                name: "horas_servicio",
                schema: "s4_becas",
                table: "referencia_programas");

            migrationBuilder.DropColumn(
                name: "promedio_minimo",
                schema: "s4_becas",
                table: "referencia_programas");

            migrationBuilder.DropColumn(
                name: "reportes_exigidos",
                schema: "s4_becas",
                table: "referencia_programas");

            migrationBuilder.DropColumn(
                name: "tiene_condiciones_permanencia",
                schema: "s4_becas",
                table: "referencia_programas");

            migrationBuilder.CreateIndex(
                name: "ix_ofertas_postulacion_ciclo",
                schema: "s4_becas",
                table: "ofertas",
                columns: new[] { "postulacion_id", "ciclo_id" });
        }
    }
}
