using System.Text.Json;
using Financeiro.Api.Models.DTO;
using Xunit;

namespace Financeiro.Api.Tests.Financeiro
{
    public class OrigemValorTotalTests
    {
        [Fact]
        public void DeveDesserializarValorFiscalExtraido()
        {
            const string json = """
            {
                "descricao": "MAIONESE HELLMANNS",
                "quantidade": 2,
                "preco": 10.00,
                "valorTotal": 19.99,
                "origemValorTotal": "fiscal_extraido",
                "metodoExtracaoValorTotal": "total_explicito"
            }
            """;

            var item = JsonSerializer
                .Deserialize<ItemPythonDto>(json);

            Assert.NotNull(item);
            Assert.Equal(19.99m, item.ValorTotal);
            Assert.Equal("fiscal_extraido", item.OrigemValorTotal);
            Assert.Equal(
                "total_explicito",
                item.MetodoExtracaoValorTotal
            );
        }

        [Fact]
        public void DeveDesserializarValorCalculado()
        {
            const string json = """
            {
                "descricao": "ARROZ",
                "quantidade": 2,
                "preco": 10.00,
                "valorTotal": 20.00,
                "origemValorTotal": "calculado",
                "metodoExtracaoValorTotal": "quantidade_x_preco"
            }
            """;

            var item = JsonSerializer
                .Deserialize<ItemPythonDto>(json);

            Assert.NotNull(item);
            Assert.Equal(20.00m, item.ValorTotal);
            Assert.Equal("calculado", item.OrigemValorTotal);
            Assert.Equal(
                "quantidade_x_preco",
                item.MetodoExtracaoValorTotal
            );
        }

        [Fact]
        public void DevePreservarCompatibilidadeComJsonAntigo()
        {
            const string json = """
            {
                "descricao": "ARROZ",
                "quantidade": 2,
                "preco": 10.00,
                "valorTotal": 20.00
            }
            """;

            var item = JsonSerializer
                .Deserialize<ItemPythonDto>(json);

            Assert.NotNull(item);
            Assert.Equal(20.00m, item.ValorTotal);
            Assert.Null(item.OrigemValorTotal);
            Assert.Null(item.MetodoExtracaoValorTotal);
        }
    }
}