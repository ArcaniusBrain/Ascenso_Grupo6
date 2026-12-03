using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S4.Becas.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarOfertasYBeneficiosPersona : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "modalidad",
                schema: "s4_becas",
                table: "referencia_programas",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValueSql: "'PorPeriodo'");

            migrationBuilder.CreateTable(
                name: "beneficios_persona",
                schema: "s4_becas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    postulante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_beneficios_persona", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "costos_matricula_vigentes",
                schema: "s4_becas",
                columns: table => new
                {
                    universidad_id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo_periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    monto_cantidad = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    monto_moneda = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    actualizado_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_costos_matricula_vigentes", x => new { x.universidad_id, x.codigo_periodo });
                });

            migrationBuilder.CreateTable(
                name: "ofertas",
                schema: "s4_becas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    postulacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    postulante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    universidad_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ciclo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reserva_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    monto_cantidad = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    monto_moneda = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    duracion_periodos = table.Column<int>(type: "integer", nullable: false),
                    exige_compromiso = table.Column<bool>(type: "boolean", nullable: false),
                    condiciones_promedio_minimo = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    condiciones_horas_servicio = table.Column<int>(type: "integer", nullable: false),
                    condiciones_reportes_exigidos = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    fecha_limite = table.Column<DateOnly>(type: "date", nullable: false),
                    carta_referencia = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ofertas", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "beneficios_vigentes",
                schema: "s4_becas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    oferta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    alcance = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    monto_cantidad = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    monto_moneda = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    cuenta_como_activa = table.Column<bool>(type: "boolean", nullable: false),
                    beneficios_persona_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_beneficios_vigentes", x => x.id);
                    table.ForeignKey(
                        name: "FK_beneficios_vigentes_beneficios_persona_beneficios_persona_id",
                        column: x => x.beneficios_persona_id,
                        principalSchema: "s4_becas",
                        principalTable: "beneficios_persona",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_becas_oferta",
                schema: "s4_becas",
                table: "becas",
                column: "oferta_id");

            migrationBuilder.CreateIndex(
                name: "ux_beneficios_persona_postulante",
                schema: "s4_becas",
                table: "beneficios_persona",
                column: "postulante_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_beneficios_vigentes_beca",
                schema: "s4_becas",
                table: "beneficios_vigentes",
                column: "beca_id");

            migrationBuilder.CreateIndex(
                name: "IX_beneficios_vigentes_beneficios_persona_id",
                schema: "s4_becas",
                table: "beneficios_vigentes",
                column: "beneficios_persona_id");

            migrationBuilder.CreateIndex(
                name: "ix_ofertas_postulacion_ciclo",
                schema: "s4_becas",
                table: "ofertas",
                columns: new[] { "postulacion_id", "ciclo_id" });

            migrationBuilder.CreateIndex(
                name: "ix_ofertas_postulante",
                schema: "s4_becas",
                table: "ofertas",
                column: "postulante_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "beneficios_vigentes",
                schema: "s4_becas");

            migrationBuilder.DropTable(
                name: "costos_matricula_vigentes",
                schema: "s4_becas");

            migrationBuilder.DropTable(
                name: "ofertas",
                schema: "s4_becas");

            migrationBuilder.DropTable(
                name: "beneficios_persona",
                schema: "s4_becas");

            migrationBuilder.DropIndex(
                name: "ix_becas_oferta",
                schema: "s4_becas",
                table: "becas");

            migrationBuilder.DropColumn(
                name: "modalidad",
                schema: "s4_becas",
                table: "referencia_programas");
        }
    }
}
