using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarComites : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "comites",
                schema: "s3_postulacion_evaluacion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    autor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    autor = table.Column<string>(type: "text", nullable: false),
                    modificado_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    miembros = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_comites", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ux_comites_programa",
                schema: "s3_postulacion_evaluacion",
                table: "comites",
                column: "programa_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "comites",
                schema: "s3_postulacion_evaluacion");
        }
    }
}
