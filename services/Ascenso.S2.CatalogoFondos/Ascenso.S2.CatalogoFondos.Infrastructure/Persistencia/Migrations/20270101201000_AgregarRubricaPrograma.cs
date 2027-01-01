using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S2.CatalogoFondos.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarRubricaPrograma : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "rubrica_actualizada_en_utc",
                schema: "s2_catalogo_fondos",
                table: "programas",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "rubrica_criterios_json",
                schema: "s2_catalogo_fondos",
                table: "programas",
                type: "character varying(16000)",
                maxLength: 16000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "rubrica_metodo_consolidacion",
                schema: "s2_catalogo_fondos",
                table: "programas",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "rubrica_umbral_discrepancia",
                schema: "s2_catalogo_fondos",
                table: "programas",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "rubrica_version",
                schema: "s2_catalogo_fondos",
                table: "programas",
                type: "integer",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "rubrica_actualizada_en_utc",
                schema: "s2_catalogo_fondos",
                table: "programas");

            migrationBuilder.DropColumn(
                name: "rubrica_criterios_json",
                schema: "s2_catalogo_fondos",
                table: "programas");

            migrationBuilder.DropColumn(
                name: "rubrica_metodo_consolidacion",
                schema: "s2_catalogo_fondos",
                table: "programas");

            migrationBuilder.DropColumn(
                name: "rubrica_umbral_discrepancia",
                schema: "s2_catalogo_fondos",
                table: "programas");

            migrationBuilder.DropColumn(
                name: "rubrica_version",
                schema: "s2_catalogo_fondos",
                table: "programas");
        }
    }
}
