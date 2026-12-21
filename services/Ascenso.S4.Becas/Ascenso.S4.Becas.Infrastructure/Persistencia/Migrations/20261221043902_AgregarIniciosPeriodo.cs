using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S4.Becas.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarIniciosPeriodo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "inicios_periodo",
                schema: "s4_becas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo_periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    marcado_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    recibido_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    completado_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    reemplazado_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_inicios_periodo", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_inicios_periodo_marcado",
                schema: "s4_becas",
                table: "inicios_periodo",
                column: "marcado_en_utc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "inicios_periodo",
                schema: "s4_becas");
        }
    }
}
