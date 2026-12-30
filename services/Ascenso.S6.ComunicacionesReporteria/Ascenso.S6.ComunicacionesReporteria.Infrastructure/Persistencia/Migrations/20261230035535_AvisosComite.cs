using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AvisosComite : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "dia_validado",
                schema: "s6_comunicaciones",
                table: "registros_envio",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "verificacion_comite_id",
                schema: "s6_comunicaciones",
                table: "registros_envio",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "notif_asignaciones_comite",
                schema: "s6_comunicaciones",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PostulacionId = table.Column<Guid>(type: "uuid", nullable: false),
                    CicloId = table.Column<Guid>(type: "uuid", nullable: false),
                    ProgramaId = table.Column<Guid>(type: "uuid", nullable: false),
                    EvaluadorId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReemplazaId = table.Column<Guid>(type: "uuid", nullable: true),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    Vigente = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notif_asignaciones_comite", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "notif_cierres_comite",
                schema: "s6_comunicaciones",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProgramaId = table.Column<Guid>(type: "uuid", nullable: false),
                    CodigoPeriodo = table.Column<string>(type: "text", nullable: false),
                    CierreRevision = table.Column<DateOnly>(type: "date", nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notif_cierres_comite", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_notif_asignaciones_comite_CicloId_EvaluadorId_Vigente",
                schema: "s6_comunicaciones",
                table: "notif_asignaciones_comite",
                columns: new[] { "CicloId", "EvaluadorId", "Vigente" });

            migrationBuilder.CreateIndex(
                name: "IX_notif_cierres_comite_CierreRevision",
                schema: "s6_comunicaciones",
                table: "notif_cierres_comite",
                column: "CierreRevision");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "notif_asignaciones_comite",
                schema: "s6_comunicaciones");

            migrationBuilder.DropTable(
                name: "notif_cierres_comite",
                schema: "s6_comunicaciones");

            migrationBuilder.DropColumn(
                name: "dia_validado",
                schema: "s6_comunicaciones",
                table: "registros_envio");

            migrationBuilder.DropColumn(
                name: "verificacion_comite_id",
                schema: "s6_comunicaciones",
                table: "registros_envio");
        }
    }
}
