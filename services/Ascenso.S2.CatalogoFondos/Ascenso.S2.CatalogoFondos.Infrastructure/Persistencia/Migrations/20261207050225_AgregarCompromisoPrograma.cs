using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S2.CatalogoFondos.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarCompromisoPrograma : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "condiciones_compromiso",
                schema: "s2_catalogo_fondos",
                table: "programas",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "exige_compromiso",
                schema: "s2_catalogo_fondos",
                table: "programas",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "condiciones_compromiso",
                schema: "s2_catalogo_fondos",
                table: "programas");

            migrationBuilder.DropColumn(
                name: "exige_compromiso",
                schema: "s2_catalogo_fondos",
                table: "programas");
        }
    }
}
