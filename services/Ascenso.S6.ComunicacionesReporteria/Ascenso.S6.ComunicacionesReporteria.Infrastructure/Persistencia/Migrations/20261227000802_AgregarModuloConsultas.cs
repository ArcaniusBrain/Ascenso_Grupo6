using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarModuloConsultas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "consultas",
                schema: "s6_comunicaciones",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    autor_usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    asunto = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    sujeto_tipo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    sujeto_referencia_id = table.Column<Guid>(type: "uuid", nullable: true),
                    creada_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actualizada_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    cerrada_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_consultas", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "consulta_mensajes",
                schema: "s6_comunicaciones",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    consulta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    autor_usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    autor_rol = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    texto = table.Column<string>(type: "text", nullable: false),
                    enviado_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_consulta_mensajes", x => x.id);
                    table.ForeignKey(
                        name: "FK_consulta_mensajes_consultas_consulta_id",
                        column: x => x.consulta_id,
                        principalSchema: "s6_comunicaciones",
                        principalTable: "consultas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_consulta_mensajes_consulta_enviado",
                schema: "s6_comunicaciones",
                table: "consulta_mensajes",
                columns: new[] { "consulta_id", "enviado_en_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_consultas_autor_actualizada",
                schema: "s6_comunicaciones",
                table: "consultas",
                columns: new[] { "autor_usuario_id", "actualizada_en_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_consultas_programa_estado_actualizada",
                schema: "s6_comunicaciones",
                table: "consultas",
                columns: new[] { "programa_id", "estado", "actualizada_en_utc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "consulta_mensajes",
                schema: "s6_comunicaciones");

            migrationBuilder.DropTable(
                name: "consultas",
                schema: "s6_comunicaciones");
        }
    }
}
