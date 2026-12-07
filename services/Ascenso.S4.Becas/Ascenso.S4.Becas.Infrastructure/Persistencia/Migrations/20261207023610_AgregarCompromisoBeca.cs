using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S4.Becas.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarCompromisoBeca : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "condiciones_compromiso",
                schema: "s4_becas",
                table: "referencia_programas",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "compromiso_condiciones",
                schema: "s4_becas",
                table: "becas",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "compromiso_firmado_en_utc",
                schema: "s4_becas",
                table: "becas",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "exige_compromiso",
                schema: "s4_becas",
                table: "becas",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "condiciones_compromiso",
                schema: "s4_becas",
                table: "referencia_programas");

            migrationBuilder.DropColumn(
                name: "compromiso_condiciones",
                schema: "s4_becas",
                table: "becas");

            migrationBuilder.DropColumn(
                name: "compromiso_firmado_en_utc",
                schema: "s4_becas",
                table: "becas");

            migrationBuilder.DropColumn(
                name: "exige_compromiso",
                schema: "s4_becas",
                table: "becas");
        }
    }
}
