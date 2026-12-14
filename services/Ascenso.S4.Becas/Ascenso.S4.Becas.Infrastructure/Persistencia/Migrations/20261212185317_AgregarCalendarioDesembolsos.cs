using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S4.Becas.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarCalendarioDesembolsos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "modalidad",
                schema: "s4_becas",
                table: "referencia_programas",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldDefaultValueSql: "'PorPeriodo'");

            migrationBuilder.AddColumn<decimal>(
                name: "monto_por_periodo",
                schema: "s4_becas",
                table: "referencia_programas",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "desembolsos_beca",
                schema: "s4_becas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    fecha_prevista = table.Column<DateOnly>(type: "date", nullable: false),
                    monto_cantidad = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    monto_moneda = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    destinatario = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_desembolsos_beca", x => x.id);
                    table.ForeignKey(
                        name: "FK_desembolsos_beca_becas_beca_id",
                        column: x => x.beca_id,
                        principalSchema: "s4_becas",
                        principalTable: "becas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "referencia_universidades",
                schema: "s4_becas",
                columns: table => new
                {
                    universidad_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_referencia_universidades", x => x.universidad_id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_desembolsos_beca_beca_periodo",
                schema: "s4_becas",
                table: "desembolsos_beca",
                columns: new[] { "beca_id", "periodo" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "desembolsos_beca",
                schema: "s4_becas");

            migrationBuilder.DropTable(
                name: "referencia_universidades",
                schema: "s4_becas");

            migrationBuilder.DropColumn(
                name: "monto_por_periodo",
                schema: "s4_becas",
                table: "referencia_programas");

            migrationBuilder.AlterColumn<string>(
                name: "modalidad",
                schema: "s4_becas",
                table: "referencia_programas",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValueSql: "'PorPeriodo'",
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldNullable: true);
        }
    }
}
