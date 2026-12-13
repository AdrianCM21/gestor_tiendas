using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace GestionTiendas.Servicio.Infraestructura.Migraciones
{
    /// <inheritdoc />
    public partial class StockYRecepciones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ajuste_stock",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    operacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ubicacion_id = table.Column<long>(type: "bigint", nullable: false),
                    registrado_por_id = table.Column<int>(type: "integer", nullable: false),
                    fecha = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    motivo = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ajuste_stock", x => x.id);
                    table.ForeignKey(
                        name: "FK_ajuste_stock_ubicacion_stock_ubicacion_id",
                        column: x => x.ubicacion_id,
                        principalTable: "ubicacion_stock",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ajuste_stock_usuario_registrado_por_id",
                        column: x => x.registrado_por_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "existencia",
                columns: table => new
                {
                    producto_id = table.Column<long>(type: "bigint", nullable: false),
                    ubicacion_id = table.Column<long>(type: "bigint", nullable: false),
                    cantidad_actual = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    actualizada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_existencia", x => new { x.producto_id, x.ubicacion_id });
                    table.ForeignKey(
                        name: "FK_existencia_producto_producto_id",
                        column: x => x.producto_id,
                        principalTable: "producto",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_existencia_ubicacion_stock_ubicacion_id",
                        column: x => x.ubicacion_id,
                        principalTable: "ubicacion_stock",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "recepcion",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    operacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    proveedor_id = table.Column<long>(type: "bigint", nullable: false),
                    ubicacion_id = table.Column<long>(type: "bigint", nullable: false),
                    registrada_por_id = table.Column<int>(type: "integer", nullable: false),
                    documento_proveedor = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    fecha = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_recepcion", x => x.id);
                    table.ForeignKey(
                        name: "FK_recepcion_proveedor_proveedor_id",
                        column: x => x.proveedor_id,
                        principalTable: "proveedor",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_recepcion_ubicacion_stock_ubicacion_id",
                        column: x => x.ubicacion_id,
                        principalTable: "ubicacion_stock",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_recepcion_usuario_registrada_por_id",
                        column: x => x.registrada_por_id,
                        principalTable: "usuario",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ajuste_detalle",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    ajuste_id = table.Column<long>(type: "bigint", nullable: false),
                    producto_id = table.Column<long>(type: "bigint", nullable: false),
                    cantidad_delta = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ajuste_detalle", x => x.id);
                    table.CheckConstraint("ck_ajuste_detalle_delta", "cantidad_delta <> 0");
                    table.ForeignKey(
                        name: "FK_ajuste_detalle_ajuste_stock_ajuste_id",
                        column: x => x.ajuste_id,
                        principalTable: "ajuste_stock",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ajuste_detalle_producto_producto_id",
                        column: x => x.producto_id,
                        principalTable: "producto",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "recepcion_detalle",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    recepcion_id = table.Column<long>(type: "bigint", nullable: false),
                    producto_id = table.Column<long>(type: "bigint", nullable: false),
                    cantidad = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    costo_unitario = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_recepcion_detalle", x => x.id);
                    table.CheckConstraint("ck_recepcion_detalle_cantidad", "cantidad > 0");
                    table.CheckConstraint("ck_recepcion_detalle_costo", "costo_unitario >= 0");
                    table.ForeignKey(
                        name: "FK_recepcion_detalle_producto_producto_id",
                        column: x => x.producto_id,
                        principalTable: "producto",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_recepcion_detalle_recepcion_recepcion_id",
                        column: x => x.recepcion_id,
                        principalTable: "recepcion",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "movimiento_stock",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    producto_id = table.Column<long>(type: "bigint", nullable: false),
                    ubicacion_id = table.Column<long>(type: "bigint", nullable: false),
                    recepcion_detalle_id = table.Column<long>(type: "bigint", nullable: true),
                    ajuste_detalle_id = table.Column<long>(type: "bigint", nullable: true),
                    cantidad_delta = table.Column<decimal>(type: "numeric(18,3)", precision: 18, scale: 3, nullable: false),
                    ocurrido_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_movimiento_stock", x => x.id);
                    table.CheckConstraint("ck_movimiento_stock_delta", "cantidad_delta <> 0");
                    table.CheckConstraint("ck_movimiento_stock_origen", "num_nonnulls(recepcion_detalle_id, ajuste_detalle_id) = 1");
                    table.ForeignKey(
                        name: "FK_movimiento_stock_ajuste_detalle_ajuste_detalle_id",
                        column: x => x.ajuste_detalle_id,
                        principalTable: "ajuste_detalle",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_movimiento_stock_existencia_producto_id_ubicacion_id",
                        columns: x => new { x.producto_id, x.ubicacion_id },
                        principalTable: "existencia",
                        principalColumns: new[] { "producto_id", "ubicacion_id" },
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_movimiento_stock_recepcion_detalle_recepcion_detalle_id",
                        column: x => x.recepcion_detalle_id,
                        principalTable: "recepcion_detalle",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ajuste_detalle_ajuste_id",
                table: "ajuste_detalle",
                column: "ajuste_id");

            migrationBuilder.CreateIndex(
                name: "IX_ajuste_detalle_producto_id",
                table: "ajuste_detalle",
                column: "producto_id");

            migrationBuilder.CreateIndex(
                name: "IX_ajuste_stock_registrado_por_id",
                table: "ajuste_stock",
                column: "registrado_por_id");

            migrationBuilder.CreateIndex(
                name: "IX_ajuste_stock_ubicacion_id",
                table: "ajuste_stock",
                column: "ubicacion_id");

            migrationBuilder.CreateIndex(
                name: "uq_ajuste_stock_operacion_id",
                table: "ajuste_stock",
                column: "operacion_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_existencia_ubicacion_id",
                table: "existencia",
                column: "ubicacion_id");

            migrationBuilder.CreateIndex(
                name: "IX_movimiento_stock_ajuste_detalle_id",
                table: "movimiento_stock",
                column: "ajuste_detalle_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_movimiento_stock_producto_id_ubicacion_id",
                table: "movimiento_stock",
                columns: new[] { "producto_id", "ubicacion_id" });

            migrationBuilder.CreateIndex(
                name: "IX_movimiento_stock_recepcion_detalle_id",
                table: "movimiento_stock",
                column: "recepcion_detalle_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_recepcion_proveedor_id",
                table: "recepcion",
                column: "proveedor_id");

            migrationBuilder.CreateIndex(
                name: "IX_recepcion_registrada_por_id",
                table: "recepcion",
                column: "registrada_por_id");

            migrationBuilder.CreateIndex(
                name: "IX_recepcion_ubicacion_id",
                table: "recepcion",
                column: "ubicacion_id");

            migrationBuilder.CreateIndex(
                name: "uq_recepcion_operacion_id",
                table: "recepcion",
                column: "operacion_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_recepcion_detalle_producto_id",
                table: "recepcion_detalle",
                column: "producto_id");

            migrationBuilder.CreateIndex(
                name: "IX_recepcion_detalle_recepcion_id",
                table: "recepcion_detalle",
                column: "recepcion_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "movimiento_stock");

            migrationBuilder.DropTable(
                name: "ajuste_detalle");

            migrationBuilder.DropTable(
                name: "existencia");

            migrationBuilder.DropTable(
                name: "recepcion_detalle");

            migrationBuilder.DropTable(
                name: "ajuste_stock");

            migrationBuilder.DropTable(
                name: "recepcion");
        }
    }
}
