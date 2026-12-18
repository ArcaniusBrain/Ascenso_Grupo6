using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S2.CatalogoFondos.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarPoliticaConsecuencias : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "politica_consecuencias_contempladas",
                schema: "s2_catalogo_fondos",
                table: "programas",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "politica_consecuencias_descripcion",
                schema: "s2_catalogo_fondos",
                table: "programas",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "politica_consecuencias_contempladas",
                schema: "s2_catalogo_fondos",
                table: "programas");

            migrationBuilder.DropColumn(
                name: "politica_consecuencias_descripcion",
                schema: "s2_catalogo_fondos",
                table: "programas");
        }
    }
}
