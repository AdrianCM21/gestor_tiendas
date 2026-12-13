using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace GestionTiendas.Servicio.Infraestructura.Migraciones
{
    /// <inheritdoc />
    public partial class CobroVentas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_movimiento_stock_origen",
                table: "movimiento_stock");

            migrationBuilder.AddColumn<long>(
                name: "venta_detalle_id",
                table: "movimiento_stock",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "terminal_venta",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ubicacion_id = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_terminal_venta", x => x.id);
                    table.ForeignKey(
                        name: "FK_terminal_venta_ubicacion_stock_ubicacion_id",
                        column: x => x.ubicacion_id,
                        principalTable: "ubicacion_stock",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "venta",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    operacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    huella_solicitud = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    terminal_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ubicacion_id = table.Column<long>(type: "bigint", nullable: false),
                    ubicacion_nombre = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    registrada_por_id = table.Column<int>(type: "integer", nullable: false),
                    vendedor_id = table.Column<int>(type: "integer", nullable: false),
                    operador = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    autorizada_por_id = table.Column<int>(type: "integer", nullable: true),
                    autorizada_por = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    autorizo_stock_negativo = table.Column<bool>(type: "boolean", nullable: false),
                    autorizo_descuento = table.Column<bool>(type: "boolean", nullable: false),
                    fecha = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    subtotal = table.Column<decimal>(type: "numeric(30,10)", precision: 30, scale: 10, nullable: false),
                    descuento = table.Column<decimal>(type: "numeric(30,10)", precision: 30, scale: 10, nullable: false),
                    iva = table.Column<decimal>(type: "numeric(18,0)", precision: 18, scale: 0, nullable: false),
                    ajuste_redondeo = table.Column<decimal>(type: "numeric(30,10)", precision: 30, scale: 10, nullable: false),
                    total = table.Column<decimal>(type: "numeric(18,0)", precision: 18, scale: 0, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_venta", x => x.id);
                    table.ForeignKey(
                        name: "FK_venta_empleado_vendedor_id",
                        column: x => x.vendedor_id,
                        principalTable: "empleado",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_venta_terminal_venta_terminal_id",
                        column: x => x.terminal_id,
                        principalTable: "terminal_venta",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_venta_ubicacion_stock_ubicacion_id",
                        column: x => x.ubicacion_id,
                        principalTable: "ubicacion_stock",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_venta_usuario_autorizada_por_id",
                        column: x => x.autorizada_por_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_venta_usuario_registrada_por_id",
                        column: x => x.registrada_por_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "pago_venta",
                columns: table => new
                {
                    venta_id = table.Column<long>(type: "bigint", nullable: false),
                    medio = table.Column<string>(type: "character varying(24)", maxLength: 24, nullable: false),
                    importe = table.Column<decimal>(type: "numeric(18,0)", precision: 18, scale: 0, nullable: false),
                    recibido = table.Column<decimal>(type: "numeric(18,0)", precision: 18, scale: 0, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pago_venta", x => x.venta_id);
                    table.ForeignKey(
                        name: "FK_pago_venta_venta_venta_id",
                        column: x => x.venta_id,
                        principalTable: "venta",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "venta_detalle",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    venta_id = table.Column<long>(type: "bigint", nullable: false),
                    producto_id = table.Column<long>(type: "bigint", nullable: false),
                    producto = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    unidad = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    tasa_iva = table.Column<int>(type: "integer", nullable: false),
                    cantidad = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    precio_unitario = table.Column<decimal>(type: "numeric(18,0)", precision: 18, scale: 0, nullable: false),
                    descuento = table.Column<decimal>(type: "numeric(30,10)", precision: 30, scale: 10, nullable: false),
                    iva = table.Column<decimal>(type: "numeric(30,10)", precision: 30, scale: 10, nullable: false),
                    importe = table.Column<decimal>(type: "numeric(30,10)", precision: 30, scale: 10, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_venta_detalle", x => x.id);
                    table.ForeignKey(
                        name: "FK_venta_detalle_producto_producto_id",
                        column: x => x.producto_id,
                        principalTable: "producto",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_venta_detalle_venta_venta_id",
                        column: x => x.venta_id,
                        principalTable: "venta",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_movimiento_stock_venta_detalle_id",
                table: "movimiento_stock",
                column: "venta_detalle_id",
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_movimiento_stock_origen",
                table: "movimiento_stock",
                sql: "num_nonnulls(recepcion_detalle_id, ajuste_detalle_id, venta_detalle_id) = 1");

            migrationBuilder.CreateIndex(
                name: "IX_terminal_venta_ubicacion_id",
                table: "terminal_venta",
                column: "ubicacion_id");

            migrationBuilder.CreateIndex(
                name: "IX_venta_autorizada_por_id",
                table: "venta",
                column: "autorizada_por_id");

            migrationBuilder.CreateIndex(
                name: "IX_venta_operacion_id",
                table: "venta",
                column: "operacion_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_venta_registrada_por_id",
                table: "venta",
                column: "registrada_por_id");

            migrationBuilder.CreateIndex(
                name: "IX_venta_terminal_id_id",
                table: "venta",
                columns: new[] { "terminal_id", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_venta_ubicacion_id",
                table: "venta",
                column: "ubicacion_id");

            migrationBuilder.CreateIndex(
                name: "IX_venta_vendedor_id",
                table: "venta",
                column: "vendedor_id");

            migrationBuilder.CreateIndex(
                name: "IX_venta_detalle_producto_id",
                table: "venta_detalle",
                column: "producto_id");

            migrationBuilder.CreateIndex(
                name: "IX_venta_detalle_venta_id",
                table: "venta_detalle",
                column: "venta_id");

            migrationBuilder.AddForeignKey(
                name: "FK_movimiento_stock_venta_detalle_venta_detalle_id",
                table: "movimiento_stock",
                column: "venta_detalle_id",
                principalTable: "venta_detalle",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_movimiento_stock_venta_detalle_venta_detalle_id",
                table: "movimiento_stock");

            migrationBuilder.DropTable(
                name: "pago_venta");

            migrationBuilder.DropTable(
                name: "venta_detalle");

            migrationBuilder.DropTable(
                name: "venta");

            migrationBuilder.DropTable(
                name: "terminal_venta");

            migrationBuilder.DropIndex(
                name: "IX_movimiento_stock_venta_detalle_id",
                table: "movimiento_stock");

            migrationBuilder.DropCheckConstraint(
                name: "ck_movimiento_stock_origen",
                table: "movimiento_stock");

            migrationBuilder.DropColumn(
                name: "venta_detalle_id",
                table: "movimiento_stock");

            migrationBuilder.AddCheckConstraint(
                name: "ck_movimiento_stock_origen",
                table: "movimiento_stock",
                sql: "num_nonnulls(recepcion_detalle_id, ajuste_detalle_id) = 1");
        }
    }
}
