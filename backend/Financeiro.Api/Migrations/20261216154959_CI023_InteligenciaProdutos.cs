using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Financeiro.Api.Migrations
{
    /// <inheritdoc />
    public partial class CI023_InteligenciaProdutos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CnpjEmitente",
                table: "Lancamentos",
                type: "varchar(14)",
                maxLength: 14,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "CodigoProduto",
                table: "ItensLancamento",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "DescricaoNormalizada",
                table: "ItensLancamento",
                type: "varchar(255)",
                maxLength: 255,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<string>(
                name: "IdentificadorProduto",
                table: "ItensLancamento",
                type: "varchar(115)",
                maxLength: 115,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ItensLancamento_UsuarioId_DescricaoNormalizada",
                table: "ItensLancamento",
                columns: new[] { "UsuarioId", "DescricaoNormalizada" });

            migrationBuilder.CreateIndex(
                name: "IX_ItensLancamento_UsuarioId_IdentificadorProduto",
                table: "ItensLancamento",
                columns: new[] { "UsuarioId", "IdentificadorProduto" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ItensLancamento_UsuarioId_DescricaoNormalizada",
                table: "ItensLancamento");

            migrationBuilder.DropIndex(
                name: "IX_ItensLancamento_UsuarioId_IdentificadorProduto",
                table: "ItensLancamento");

            migrationBuilder.DropColumn(
                name: "CnpjEmitente",
                table: "Lancamentos");

            migrationBuilder.DropColumn(
                name: "CodigoProduto",
                table: "ItensLancamento");

            migrationBuilder.DropColumn(
                name: "DescricaoNormalizada",
                table: "ItensLancamento");

            migrationBuilder.DropColumn(
                name: "IdentificadorProduto",
                table: "ItensLancamento");
        }
    }
}
