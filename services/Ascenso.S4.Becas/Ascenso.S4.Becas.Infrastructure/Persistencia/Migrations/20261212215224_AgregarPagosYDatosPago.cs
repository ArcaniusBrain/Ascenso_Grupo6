using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.S4.Becas.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AgregarPagosYDatosPago : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "desembolsado_base",
                schema: "s4_becas",
                table: "referencia_programas",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "presupuesto_aprobado",
                schema: "s4_becas",
                table: "referencia_programas",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "datos_pago",
                schema: "s4_becas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    becario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    titular = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    cedula_titular = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    banco = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    tipo_cuenta = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    numero_cuenta_cifrado = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    numero_cuenta_ultimos_digitos = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    telefono_pago_movil = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    banco_pago_movil = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    ultima_actualizacion_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ultima_actualizacion_por_nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ultima_actualizacion_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_datos_pago", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "pagos_beca",
                schema: "s4_becas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    fecha = table.Column<DateOnly>(type: "date", nullable: false),
                    monto_cantidad = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    monto_moneda = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    metodo = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    destinatario = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    registrado_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    registrado_por_nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    registrado_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    confirmado_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    confirmado_por_nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    confirmado_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    tipo_incidencia = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    incidencia_registrada_por_usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    incidencia_registrada_por_nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    incidencia_registrada_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    descripcion_resolucion = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    pago_anterior_id = table.Column<Guid>(type: "uuid", nullable: true),
                    desembolso_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pagos_beca", x => x.id);
                    table.ForeignKey(
                        name: "FK_pagos_beca_desembolsos_beca_desembolso_id",
                        column: x => x.desembolso_id,
                        principalSchema: "s4_becas",
                        principalTable: "desembolsos_beca",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "bitacora_consultas_datos_pago",
                schema: "s4_becas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    datos_pago_id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    rol = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    motivo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    consultado_en_utc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_bitacora_consultas_datos_pago", x => x.id);
                    table.ForeignKey(
                        name: "FK_bitacora_consultas_datos_pago_datos_pago_datos_pago_id",
                        column: x => x.datos_pago_id,
                        principalSchema: "s4_becas",
                        principalTable: "datos_pago",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_bitacora_consultas_datos_pago_fecha",
                schema: "s4_becas",
                table: "bitacora_consultas_datos_pago",
                columns: new[] { "datos_pago_id", "consultado_en_utc" });

            migrationBuilder.CreateIndex(
                name: "ux_datos_pago_becario",
                schema: "s4_becas",
                table: "datos_pago",
                column: "becario_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_pagos_beca_desembolso_estado",
                schema: "s4_becas",
                table: "pagos_beca",
                columns: new[] { "desembolso_id", "estado" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "bitacora_consultas_datos_pago",
                schema: "s4_becas");

            migrationBuilder.DropTable(
                name: "pagos_beca",
                schema: "s4_becas");

            migrationBuilder.DropTable(
                name: "datos_pago",
                schema: "s4_becas");

            migrationBuilder.DropColumn(
                name: "desembolsado_base",
                schema: "s4_becas",
                table: "referencia_programas");

            migrationBuilder.DropColumn(
                name: "presupuesto_aprobado",
                schema: "s4_becas",
                table: "referencia_programas");
        }
    }
}
