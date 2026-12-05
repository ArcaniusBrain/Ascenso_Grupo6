using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S4.Becas.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarUniversidadBeca : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "universidad_id",
                schema: "s4_becas",
                table: "becas",
                type: "uuid",
                nullable: true);

            // registrar-reporte-academico (design §11): las becas ya existentes toman la universidad de su oferta.
            // Ambas tablas viven en s4_becas, así que no se cruza ningún schema (ADR-05).
            migrationBuilder.Sql(
                """
                UPDATE s4_becas.becas AS b
                SET universidad_id = o.universidad_id
                FROM s4_becas.ofertas AS o
                WHERE b.oferta_id = o.id AND b.universidad_id IS NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "universidad_id",
                schema: "s4_becas",
                table: "becas");
        }
    }
}
