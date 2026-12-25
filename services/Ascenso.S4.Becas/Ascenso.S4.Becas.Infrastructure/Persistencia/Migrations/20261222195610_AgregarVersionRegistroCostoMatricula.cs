using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S4.Becas.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarVersionRegistroCostoMatricula : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "version_registro",
                schema: "s4_becas",
                table: "costos_matricula_vigentes",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "version_registro",
                schema: "s4_becas",
                table: "costos_matricula_vigentes");
        }
    }
}
