using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S5.SeguimientoAcademico.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarConsecuenciaEvaluacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "consecuencia",
                schema: "s5_seguimiento",
                table: "evaluaciones_cumplimiento",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "consecuencia_aplicada_utc",
                schema: "s5_seguimiento",
                table: "evaluaciones_cumplimiento",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "siguiente_paso",
                schema: "s5_seguimiento",
                table: "evaluaciones_cumplimiento",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "consecuencia",
                schema: "s5_seguimiento",
                table: "evaluaciones_cumplimiento");

            migrationBuilder.DropColumn(
                name: "consecuencia_aplicada_utc",
                schema: "s5_seguimiento",
                table: "evaluaciones_cumplimiento");

            migrationBuilder.DropColumn(
                name: "siguiente_paso",
                schema: "s5_seguimiento",
                table: "evaluaciones_cumplimiento");
        }
    }
}
