using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Financeiro.Api.Migrations
{
    /// <inheritdoc />
    public partial class CI024_EquivalenciaProdutos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EquivalenciasProdutos",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    UsuarioId = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: false, collation: "utf8mb4_0900_bin")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ChavePar = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false, collation: "utf8mb4_0900_bin")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ItemLancamentoIdA = table.Column<int>(type: "int", nullable: false),
                    IdentificadorA = table.Column<string>(type: "varchar(115)", maxLength: 115, nullable: false, collation: "utf8mb4_0900_bin")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DescricaoA = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false, collation: "utf8mb4_0900_bin")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ItemLancamentoIdB = table.Column<int>(type: "int", nullable: false),
                    IdentificadorB = table.Column<string>(type: "varchar(115)", maxLength: 115, nullable: false, collation: "utf8mb4_0900_bin")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DescricaoB = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false, collation: "utf8mb4_0900_bin")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Status = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, collation: "utf8mb4_0900_bin")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    RevisorId = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: true, collation: "utf8mb4_0900_bin")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Referencia = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Metodo = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    VersaoMotor = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    MotivoDecisao = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CriadoEmUtc = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false),
                    AtualizadoEmUtc = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false),
                    DataDecisaoUtc = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: true),
                    DataConfirmacaoUtc = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: true),
                    Versao = table.Column<long>(type: "bigint", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquivalenciasProdutos", x => x.Id);
                    table.UniqueConstraint("AK_EquivalenciasProdutos_Id_UsuarioId", x => new { x.Id, x.UsuarioId });
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "EquivalenciasProdutosHistorico",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    EquivalenciaProdutoId = table.Column<long>(type: "bigint", nullable: false),
                    UsuarioId = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: false, collation: "utf8mb4_0900_bin")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ChavePar = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false, collation: "utf8mb4_0900_bin")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    VersaoEquivalencia = table.Column<long>(type: "bigint", nullable: false),
                    Acao = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, collation: "utf8mb4_0900_bin")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    StatusAnterior = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: true, collation: "utf8mb4_0900_bin")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    StatusNovo = table.Column<string>(type: "varchar(20)", maxLength: 20, nullable: false, collation: "utf8mb4_0900_bin")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    RevisorId = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: false, collation: "utf8mb4_0900_bin")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    MotivoDecisao = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Referencia = table.Column<string>(type: "varchar(500)", maxLength: 500, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ItemLancamentoIdA = table.Column<int>(type: "int", nullable: false),
                    IdentificadorA = table.Column<string>(type: "varchar(115)", maxLength: 115, nullable: false, collation: "utf8mb4_0900_bin")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DescricaoA = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false, collation: "utf8mb4_0900_bin")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ItemLancamentoIdB = table.Column<int>(type: "int", nullable: false),
                    IdentificadorB = table.Column<string>(type: "varchar(115)", maxLength: 115, nullable: false, collation: "utf8mb4_0900_bin")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DescricaoB = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false, collation: "utf8mb4_0900_bin")
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Metodo = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    VersaoMotor = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    VersaoPolitica = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    DataEventoUtc = table.Column<DateTime>(type: "datetime(6)", precision: 6, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EquivalenciasProdutosHistorico", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EquivalenciasProdutosHistorico_EquivalenciasProdutos_Equival~",
                        columns: x => new { x.EquivalenciaProdutoId, x.UsuarioId },
                        principalTable: "EquivalenciasProdutos",
                        principalColumns: new[] { "Id", "UsuarioId" },
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_EquivalenciasProdutos_UsuarioId_ChavePar",
                table: "EquivalenciasProdutos",
                columns: new[] { "UsuarioId", "ChavePar" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EquivalenciasProdutos_UsuarioId_IdentificadorA",
                table: "EquivalenciasProdutos",
                columns: new[] { "UsuarioId", "IdentificadorA" });

            migrationBuilder.CreateIndex(
                name: "IX_EquivalenciasProdutos_UsuarioId_IdentificadorB",
                table: "EquivalenciasProdutos",
                columns: new[] { "UsuarioId", "IdentificadorB" });

            migrationBuilder.CreateIndex(
                name: "IX_EquivalenciasProdutos_UsuarioId_Status",
                table: "EquivalenciasProdutos",
                columns: new[] { "UsuarioId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_EquivalenciasProdutosHistorico_EquivalenciaProdutoId_Usuario~",
                table: "EquivalenciasProdutosHistorico",
                columns: new[] { "EquivalenciaProdutoId", "UsuarioId" });

            migrationBuilder.CreateIndex(
                name: "IX_EquivalenciasProdutosHistorico_EquivalenciaProdutoId_VersaoE~",
                table: "EquivalenciasProdutosHistorico",
                columns: new[] { "EquivalenciaProdutoId", "VersaoEquivalencia" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_EquivalenciasProdutosHistorico_UsuarioId_ChavePar",
                table: "EquivalenciasProdutosHistorico",
                columns: new[] { "UsuarioId", "ChavePar" });

            migrationBuilder.CreateIndex(
                name: "IX_EquivalenciasProdutosHistorico_UsuarioId_DataEventoUtc",
                table: "EquivalenciasProdutosHistorico",
                columns: new[] { "UsuarioId", "DataEventoUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EquivalenciasProdutosHistorico");

            migrationBuilder.DropTable(
                name: "EquivalenciasProdutos");
        }
    }
}
