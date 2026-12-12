using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S3.PostulacionEvaluacion.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarPostulantesYPostulaciones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "auditoria_accesos_denegados",
                schema: "s3_postulacion_evaluacion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_rol = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    recurso_tipo = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    recurso_id = table.Column<Guid>(type: "uuid", nullable: false),
                    accion = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    motivo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    correlation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ocurrido_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_auditoria_accesos_denegados", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "postulantes",
                schema: "s3_postulacion_evaluacion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cedula_normalizada = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    correo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    telefono = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    universidad_id = table.Column<Guid>(type: "uuid", nullable: true),
                    condicion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    ingreso_familiar = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: true),
                    moneda_ingreso = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    composicion_familiar = table.Column<int>(type: "integer", nullable: true),
                    creado_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actualizado_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    carrera = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    periodo_actual = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_postulantes", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "postulaciones",
                schema: "s3_postulacion_evaluacion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    postulante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ciclo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo_periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    estado = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    copia_tomada_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    copia_universidad_id = table.Column<Guid>(type: "uuid", nullable: false),
                    copia_condicion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    copia_carrera = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    copia_periodo_actual = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    copia_ingreso_familiar = table.Column<decimal>(type: "numeric(14,2)", precision: 14, scale: 2, nullable: false),
                    copia_moneda_ingreso = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    copia_composicion_familiar = table.Column<int>(type: "integer", nullable: false),
                    fecha_postulacion_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    fecha_retiro_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    motivo_retiro = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    justificacion_retiro = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    oferta_pendiente_id = table.Column<Guid>(type: "uuid", nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_postulaciones", x => x.id);
                    table.ForeignKey(
                        name: "FK_postulaciones_ciclos_postulacion_ciclo_id",
                        column: x => x.ciclo_id,
                        principalSchema: "s3_postulacion_evaluacion",
                        principalTable: "ciclos_postulacion",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_postulaciones_postulantes_postulante_id",
                        column: x => x.postulante_id,
                        principalSchema: "s3_postulacion_evaluacion",
                        principalTable: "postulantes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "postulacion_documentos",
                schema: "s3_postulacion_evaluacion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    postulacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    obligatorio = table.Column<bool>(type: "boolean", nullable: false),
                    estado = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_postulacion_documentos", x => x.id);
                    table.ForeignKey(
                        name: "FK_postulacion_documentos_postulaciones_postulacion_id",
                        column: x => x.postulacion_id,
                        principalSchema: "s3_postulacion_evaluacion",
                        principalTable: "postulaciones",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "postulacion_evaluadores_asignados",
                schema: "s3_postulacion_evaluacion",
                columns: table => new
                {
                    postulacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    evaluador_usuario_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_postulacion_evaluadores_asignados", x => new { x.postulacion_id, x.evaluador_usuario_id });
                    table.ForeignKey(
                        name: "FK_postulacion_evaluadores_asignados_postulaciones_postulacion~",
                        column: x => x.postulacion_id,
                        principalSchema: "s3_postulacion_evaluacion",
                        principalTable: "postulaciones",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_auditoria_accesos_denegados_recurso",
                schema: "s3_postulacion_evaluacion",
                table: "auditoria_accesos_denegados",
                columns: new[] { "recurso_tipo", "recurso_id", "ocurrido_en_utc" });

            migrationBuilder.CreateIndex(
                name: "ix_postulacion_documentos_postulacion",
                schema: "s3_postulacion_evaluacion",
                table: "postulacion_documentos",
                column: "postulacion_id");

            migrationBuilder.CreateIndex(
                name: "ix_postulaciones_ciclo_estado",
                schema: "s3_postulacion_evaluacion",
                table: "postulaciones",
                columns: new[] { "ciclo_id", "estado" });

            migrationBuilder.CreateIndex(
                name: "ix_postulaciones_postulante",
                schema: "s3_postulacion_evaluacion",
                table: "postulaciones",
                column: "postulante_id");

            migrationBuilder.CreateIndex(
                name: "ix_postulaciones_programa_periodo",
                schema: "s3_postulacion_evaluacion",
                table: "postulaciones",
                columns: new[] { "programa_id", "codigo_periodo" });

            migrationBuilder.CreateIndex(
                name: "ux_postulantes_cedula_normalizada",
                schema: "s3_postulacion_evaluacion",
                table: "postulantes",
                column: "cedula_normalizada",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "auditoria_accesos_denegados",
                schema: "s3_postulacion_evaluacion");

            migrationBuilder.DropTable(
                name: "postulacion_documentos",
                schema: "s3_postulacion_evaluacion");

            migrationBuilder.DropTable(
                name: "postulacion_evaluadores_asignados",
                schema: "s3_postulacion_evaluacion");

            migrationBuilder.DropTable(
                name: "postulaciones",
                schema: "s3_postulacion_evaluacion");

            migrationBuilder.DropTable(
                name: "postulantes",
                schema: "s3_postulacion_evaluacion");
        }
    }
}
