using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S1.Identidad.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarProgramasAsignados : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "usuarios_programas",
                schema: "s1_identidad",
                columns: table => new
                {
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_usuarios_programas", x => new { x.usuario_id, x.programa_id });
                    table.ForeignKey(
                        name: "FK_usuarios_programas_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalSchema: "s1_identidad",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_usuarios_programas_programa",
                schema: "s1_identidad",
                table: "usuarios_programas",
                column: "programa_id");

            // Conserva los programas ya guardados en la columna JSON antes de eliminarla (HU-37.1).
            migrationBuilder.Sql(
                """
                INSERT INTO s1_identidad.usuarios_programas (usuario_id, programa_id)
                SELECT DISTINCT u.id, CAST(j.valor AS uuid)
                FROM s1_identidad.usuarios u
                CROSS JOIN LATERAL jsonb_array_elements_text(COALESCE(NULLIF(u.programas_asignados_json, ''), '[]')::jsonb) AS j(valor)
                WHERE CAST(j.valor AS uuid) <> '00000000-0000-0000-0000-000000000000';
                """);

            migrationBuilder.DropColumn(
                name: "programas_asignados_json",
                schema: "s1_identidad",
                table: "usuarios");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "programas_asignados_json",
                schema: "s1_identidad",
                table: "usuarios",
                type: "text",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.Sql(
                """
                UPDATE s1_identidad.usuarios u
                SET programas_asignados_json = p.lista::text
                FROM (
                    SELECT usuario_id, jsonb_agg(programa_id ORDER BY programa_id) AS lista
                    FROM s1_identidad.usuarios_programas
                    GROUP BY usuario_id
                ) p
                WHERE p.usuario_id = u.id;
                """);

            migrationBuilder.DropTable(
                name: "usuarios_programas",
                schema: "s1_identidad");
        }
    }
}
