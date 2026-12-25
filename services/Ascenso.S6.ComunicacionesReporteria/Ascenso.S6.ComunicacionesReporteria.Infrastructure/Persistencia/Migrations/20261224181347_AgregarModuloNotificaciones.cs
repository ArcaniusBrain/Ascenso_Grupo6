using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S6.ComunicacionesReporteria.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarModuloNotificaciones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "configuraciones_notificacion_programa",
                schema: "s6_comunicaciones",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actualizado_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    canales_adicionales = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    dias_anticipacion_recordatorio = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_configuraciones_notificacion_programa", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "notif_contactos_usuario",
                schema: "s6_comunicaciones",
                columns: table => new
                {
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    correo = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    telefono = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    tipo_usuario = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    nombre_completo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    actualizado_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notif_contactos_usuario", x => x.usuario_id);
                });

            migrationBuilder.CreateTable(
                name: "notif_coordinadores_programa",
                schema: "s6_comunicaciones",
                columns: table => new
                {
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    coordinador_usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    registrado_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notif_coordinadores_programa", x => new { x.programa_id, x.coordinador_usuario_id });
                });

            migrationBuilder.CreateTable(
                name: "notif_correlacion_referencias",
                schema: "s6_comunicaciones",
                columns: table => new
                {
                    tipo_referencia = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    referencia_id = table.Column<Guid>(type: "uuid", nullable: false),
                    postulante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ciclo_id = table.Column<Guid>(type: "uuid", nullable: true),
                    estado_actual = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: true),
                    actualizado_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notif_correlacion_referencias", x => new { x.tipo_referencia, x.referencia_id });
                });

            migrationBuilder.CreateTable(
                name: "notif_vencimientos_proyeccion",
                schema: "s6_comunicaciones",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo_plazo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    sujeto_id = table.Column<Guid>(type: "uuid", nullable: false),
                    destinatario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre_plazo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    fecha_limite_utc4 = table.Column<DateOnly>(type: "date", nullable: false),
                    estado_caso = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    cumplido = table.Column<bool>(type: "boolean", nullable: false),
                    actualizado_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notif_vencimientos_proyeccion", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "registros_envio",
                schema: "s6_comunicaciones",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    destinatario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    destinatario_direccion = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    hito = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    anticipacion_dias = table.Column<int>(type: "integer", nullable: false),
                    sujeto_id = table.Column<Guid>(type: "uuid", nullable: false),
                    canal = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    lote_id = table.Column<Guid>(type: "uuid", nullable: true),
                    asunto = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    cuerpo = table.Column<string>(type: "text", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    intentos = table.Column<int>(type: "integer", nullable: false),
                    detalle_error = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    creado_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actualizado_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    entregado_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_registros_envio", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_configuraciones_notificacion_programa_unico",
                schema: "s6_comunicaciones",
                table: "configuraciones_notificacion_programa",
                column: "programa_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_notif_correlacion_ciclo_programa",
                schema: "s6_comunicaciones",
                table: "notif_correlacion_referencias",
                columns: new[] { "tipo_referencia", "ciclo_id", "programa_id" });

            migrationBuilder.CreateIndex(
                name: "ix_notif_vencimientos_activos",
                schema: "s6_comunicaciones",
                table: "notif_vencimientos_proyeccion",
                columns: new[] { "cumplido", "fecha_limite_utc4" });

            migrationBuilder.CreateIndex(
                name: "ix_notif_vencimientos_clave_unica",
                schema: "s6_comunicaciones",
                table: "notif_vencimientos_proyeccion",
                columns: new[] { "tipo_plazo", "sujeto_id", "destinatario_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_registros_envio_estado",
                schema: "s6_comunicaciones",
                table: "registros_envio",
                column: "estado");

            migrationBuilder.CreateIndex(
                name: "ix_registros_envio_idempotencia_unico",
                schema: "s6_comunicaciones",
                table: "registros_envio",
                columns: new[] { "destinatario_id", "hito", "anticipacion_dias", "sujeto_id", "canal" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_registros_envio_lote",
                schema: "s6_comunicaciones",
                table: "registros_envio",
                column: "lote_id");

            migrationBuilder.CreateIndex(
                name: "ix_registros_envio_programa",
                schema: "s6_comunicaciones",
                table: "registros_envio",
                column: "programa_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "configuraciones_notificacion_programa",
                schema: "s6_comunicaciones");

            migrationBuilder.DropTable(
                name: "notif_contactos_usuario",
                schema: "s6_comunicaciones");

            migrationBuilder.DropTable(
                name: "notif_coordinadores_programa",
                schema: "s6_comunicaciones");

            migrationBuilder.DropTable(
                name: "notif_correlacion_referencias",
                schema: "s6_comunicaciones");

            migrationBuilder.DropTable(
                name: "notif_vencimientos_proyeccion",
                schema: "s6_comunicaciones");

            migrationBuilder.DropTable(
                name: "registros_envio",
                schema: "s6_comunicaciones");
        }
    }
}
