using System.Globalization;
using System.Text.Json;
using Financeiro.Api.Models;
using FinanceiroApi.Services;
using Xunit;

namespace Financeiro.Api.Tests.Financeiro
{
    public class RastreabilidadeValorTotalTests
    {
        // ====================================================
        // 1. METADADOS VALIDOS
        // ====================================================

        [Theory]
        [InlineData("10.00", "fiscal_extraido", "total_explicito")]
        [InlineData("10.00", "fiscal_extraido", "total_pos_unitario")]
        [InlineData("10.00", "calculado", "quantidade_x_preco")]
        [InlineData("0.00", "fiscal_extraido", "total_explicito")]
        [InlineData("10.000", "fiscal_extraido", "total_explicito")]
        public void Validar_DevePreservarMetadadosValidos(
            string valor,
            string origem,
            string metodo)
        {
            decimal valorTotal = decimal.Parse(
                valor,
                CultureInfo.InvariantCulture
            );

            var resultado =
                RastreabilidadeValorTotalService.Validar(
                    valorTotal,
                    origem,
                    metodo
                );

            Assert.Equal(
                origem,
                resultado.OrigemValorTotal
            );

            Assert.Equal(
                metodo,
                resultado.MetodoExtracaoValorTotal
            );
        }

        // ====================================================
        // 2. METADADOS INVALIDOS
        // ====================================================

        [Theory]
        [InlineData(null, "fiscal_extraido", "total_explicito")]
        [InlineData("-10.00", "fiscal_extraido", "total_explicito")]
        [InlineData("10.123", "fiscal_extraido", "total_explicito")]
        [InlineData("10.00", null, null)]
        [InlineData("10.00", null, "total_explicito")]
        [InlineData("10.00", "fiscal_extraido", null)]
        [InlineData("10.00", "fiscal_extraido", "quantidade_x_preco")]
        [InlineData("10.00", "calculado", "total_explicito")]
        [InlineData("10.00", "desconhecido", "total_explicito")]
        [InlineData("10.00", "FISCAL_EXTRAIDO", "total_explicito")]
        [InlineData("10.00", " fiscal_extraido", "total_explicito")]
        [InlineData("10.00", "", "")]
        public void Validar_DeveDescartarMetadadosInvalidos(
            string? valor,
            string? origem,
            string? metodo)
        {
            decimal? valorTotal = valor is null
                ? null
                : decimal.Parse(
                    valor,
                    CultureInfo.InvariantCulture
                );

            var resultado =
                RastreabilidadeValorTotalService.Validar(
                    valorTotal,
                    origem,
                    metodo
                );

            Assert.Null(
                resultado.OrigemValorTotal
            );

            Assert.Null(
                resultado.MetodoExtracaoValorTotal
            );
        }

        // ====================================================
        // 3. PROTECAO CONTRA ATRIBUICAO VIA JSON
        // ====================================================

        [Fact]
        public void Desserializar_DeveIgnorarOrigemFiscalEnviadaPeloCliente()
        {
            const string json = """
            {
                "descricao": "Produto teste",
                "quantidade": 1,
                "preco": 25.00,
                "valorTotal": 25.00,
                "origemValorTotal": "fiscal_extraido",
                "metodoExtracaoValorTotal": "total_explicito"
            }
            """;

            var options = new JsonSerializerOptions(
                JsonSerializerDefaults.Web
            );

            var item = JsonSerializer.Deserialize<ItemLancamento>(
                json,
                options
            );

            Assert.NotNull(item);

            // O valor financeiro informado continua preservado.
            Assert.Equal<decimal?>(25.00m, item!.ValorTotal);

            // Os metadados fiscais enviados pelo cliente
            // nao podem ser atribuidos automaticamente.
            Assert.Null(item.OrigemValorTotal);

            Assert.Null(item.MetodoExtracaoValorTotal);
        }

        // ====================================================
        // 4. PROTECAO DA SERIALIZACAO DA ENTIDADE
        // ====================================================

        [Fact]
        public void Serializar_DeveOcultarMetadadosFiscaisDaEntidade()
        {
            var item = new ItemLancamento
            {
                Descricao = "Produto teste",
                Quantidade = 1,
                Preco = 25.00m,
                ValorTotal = 25.00m,
                OrigemValorTotal = "fiscal_extraido",
                MetodoExtracaoValorTotal = "total_explicito"
            };

            var options = new JsonSerializerOptions(
                JsonSerializerDefaults.Web
            );

            string json = JsonSerializer.Serialize(
                item,
                options
            );

            using var documento = JsonDocument.Parse(json);

            Assert.False(
                documento.RootElement.TryGetProperty(
                    "origemValorTotal",
                    out _
                )
            );

            Assert.False(
                documento.RootElement.TryGetProperty(
                    "metodoExtracaoValorTotal",
                    out _
                )
            );

            Assert.True(
                documento.RootElement.TryGetProperty(
                    "valorTotal",
                    out _
                )
            );
        }
    }
}