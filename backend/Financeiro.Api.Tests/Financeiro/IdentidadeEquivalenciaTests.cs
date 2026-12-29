
using System;
using Xunit;

using Financeiro.Api.Models;
using FinanceiroApi.Services;

namespace Financeiro.Api.Tests.Financeiro
{
    public class IdentidadeEquivalenciaTests
    {
        private const string Usuario = "usuario-teste-01";

        private const string CnpjA = "11222333000181";
        private const string CnpjB = "12345678000195";

        // ====================================================
        // Infraestrutura dos testes
        // ====================================================

        private static (
            ItemLancamento Item,
            Lancamento Lancamento
        ) CriarProduto(
            int id,
            string cnpj,
            string codigo = "00123",
            string descricao = "ARROZ KICALDO 5KG"
        )
        {
            var lancamento = new Lancamento
            {
                Id = id + 100,
                UsuarioId = Usuario,
                CnpjEmitente = cnpj,
                Descricao = "SUPERMERCADO TESTE",
                Tipo = "Despesa",
                DataEmissao = new DateTime(2026, 12, 20)
            };

            var item = new ItemLancamento
            {
                Id = id,
                LancamentoId = lancamento.Id,
                UsuarioId = Usuario,
                Descricao = descricao,
                CodigoProduto = codigo,
                IdentificadorProduto = $"{cnpj}:{codigo}",
                Quantidade = 1,
                Unidade = "un",
                Preco = 25.90m,
                ValorTotal = 25.90m
            };

            return (item, lancamento);
        }

        // ====================================================
        // 1. Validação de CNPJ
        // ====================================================

        [Theory]
        [InlineData("11222333000181")]
        [InlineData("11.222.333/0001-81")]
        [InlineData("12345678000195")]
        [InlineData("12ABC34501DE35")]
        [InlineData("12.ABC.345/01DE-35")]
        [InlineData("12.abc.345/01de-35")]
        public void DeveAceitarCnpjValido(string cnpj)
        {
            Assert.True(
                IdentidadeEquivalenciaService.ValidarCnpj(cnpj)
            );
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("123")]
        [InlineData("00000000000000")]
        [InlineData("11111111111111")]
        [InlineData("11222333000182")]
        [InlineData("12ABC34501DE36")]
        [InlineData("12ABC34501DEAA")]
        [InlineData("11@222333000181")]
        public void DeveRejeitarCnpjInvalido(string? cnpj)
        {
            Assert.False(
                IdentidadeEquivalenciaService.ValidarCnpj(cnpj)
            );
        }

        [Fact]
        public void DeveNormalizarCnpjAlfanumerico()
        {
            var resultado =
                IdentidadeEquivalenciaService.NormalizarCnpj(
                    "12.abc.345/01de-35"
                );

            Assert.Equal("12ABC34501DE35", resultado);
        }

        // ====================================================
        // 2. Identidade comercial
        // ====================================================

        [Fact]
        public void DeveIdentificarProdutoValido()
        {
            var produto = CriarProduto(1, CnpjA);

            var resultado =
                IdentidadeEquivalenciaService.ObterIdentidade(
                    Usuario,
                    produto.Item,
                    produto.Lancamento
                );

            Assert.NotNull(resultado);
            Assert.Equal(CnpjA, resultado.Cnpj);
            Assert.Equal("00123", resultado.CodigoProduto);

            Assert.Equal(
                $"{CnpjA}:00123",
                resultado.IdentificadorProduto
            );
        }

        [Fact]
        public void DevePreservarCodigoComZerosAEsquerda()
        {
            var produto = CriarProduto(
                1,
                CnpjA,
                "0000456"
            );

            var resultado =
                IdentidadeEquivalenciaService.ObterIdentidade(
                    Usuario,
                    produto.Item,
                    produto.Lancamento
                );

            Assert.NotNull(resultado);
            Assert.Equal("0000456", resultado.CodigoProduto);
        }

        [Fact]
        public void DevePreservarDescricaoOriginal()
        {
            const string descricao = "Arroz Kicaldo 5Kg";

            var produto = CriarProduto(
                1,
                CnpjA,
                descricao: descricao
            );

            var resultado =
                IdentidadeEquivalenciaService.ObterIdentidade(
                    Usuario,
                    produto.Item,
                    produto.Lancamento
                );

            Assert.NotNull(resultado);
            Assert.Equal(descricao, resultado.Descricao);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("123 456")]
        [InlineData("123:456")]
        [InlineData("123@456")]
        public void DeveRejeitarCodigoInvalido(string? codigo)
        {
            var produto = CriarProduto(1, CnpjA);

            produto.Item.CodigoProduto = codigo;

            Assert.Null(
                IdentidadeEquivalenciaService.ObterIdentidade(
                    Usuario,
                    produto.Item,
                    produto.Lancamento
                )
            );
        }

        [Fact]
        public void DeveRejeitarCodigoAcimaDoLimite()
        {
            var produto = CriarProduto(
                1,
                CnpjA,
                new string('A', 101)
            );

            Assert.Null(
                IdentidadeEquivalenciaService.ObterIdentidade(
                    Usuario,
                    produto.Item,
                    produto.Lancamento
                )
            );
        }

        [Fact]
        public void DeveRejeitarIdentificadorInconsistente()
        {
            var produto = CriarProduto(1, CnpjA);

            produto.Item.IdentificadorProduto =
                $"{CnpjB}:00123";

            Assert.Null(
                IdentidadeEquivalenciaService.ObterIdentidade(
                    Usuario,
                    produto.Item,
                    produto.Lancamento
                )
            );
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void DeveRejeitarDescricaoAusente(
            string descricao
        )
        {
            var produto = CriarProduto(
                1,
                CnpjA,
                descricao: descricao
            );

            Assert.Null(
                IdentidadeEquivalenciaService.ObterIdentidade(
                    Usuario,
                    produto.Item,
                    produto.Lancamento
                )
            );
        }

        [Fact]
        public void DeveRejeitarDescricaoAcimaDoLimite()
        {
            var produto = CriarProduto(
                1,
                CnpjA,
                descricao: new string('A', 256)
            );

            Assert.Null(
                IdentidadeEquivalenciaService.ObterIdentidade(
                    Usuario,
                    produto.Item,
                    produto.Lancamento
                )
            );
        }

        // ====================================================
        // 3. Isolamento por usuário
        // ====================================================

        [Fact]
        public void DeveRejeitarUsuarioAusente()
        {
            var produto = CriarProduto(1, CnpjA);

            Assert.Null(
                IdentidadeEquivalenciaService.ObterIdentidade(
                    "",
                    produto.Item,
                    produto.Lancamento
                )
            );
        }

        [Fact]
        public void DeveRejeitarItemDeOutroUsuario()
        {
            var produto = CriarProduto(1, CnpjA);

            produto.Item.UsuarioId = "outro-usuario";

            Assert.Null(
                IdentidadeEquivalenciaService.ObterIdentidade(
                    Usuario,
                    produto.Item,
                    produto.Lancamento
                )
            );
        }

        [Fact]
        public void DeveRejeitarLancamentoDeOutroUsuario()
        {
            var produto = CriarProduto(1, CnpjA);

            produto.Lancamento.UsuarioId = "outro-usuario";

            Assert.Null(
                IdentidadeEquivalenciaService.ObterIdentidade(
                    Usuario,
                    produto.Item,
                    produto.Lancamento
                )
            );
        }

        [Fact]
        public void DeveCompararUsuarioComDistincaoDeMaiusculas()
        {
            var produto = CriarProduto(1, CnpjA);

            Assert.Null(
                IdentidadeEquivalenciaService.ObterIdentidade(
                    Usuario.ToUpperInvariant(),
                    produto.Item,
                    produto.Lancamento
                )
            );
        }

        [Fact]
        public void DeveRejeitarVinculoIncorretoDoLancamento()
        {
            var produto = CriarProduto(1, CnpjA);

            produto.Item.LancamentoId = 999;

            Assert.Null(
                IdentidadeEquivalenciaService.ObterIdentidade(
                    Usuario,
                    produto.Item,
                    produto.Lancamento
                )
            );
        }

        [Fact]
        public void DeveRejeitarLancamentoDeReceita()
        {
            var produto = CriarProduto(1, CnpjA);

            produto.Lancamento.Tipo = "Receita";

            Assert.Null(
                IdentidadeEquivalenciaService.ObterIdentidade(
                    Usuario,
                    produto.Item,
                    produto.Lancamento
                )
            );
        }

        // ====================================================
        // 4. Validação dos pares
        // ====================================================

        [Fact]
        public void DeveAceitarParDeEstabelecimentosDistintos()
        {
            var a = CriarProduto(1, CnpjA);
            var b = CriarProduto(2, CnpjB);

            var resultado =
                IdentidadeEquivalenciaService.ValidarPar(
                    Usuario,
                    a.Item,
                    a.Lancamento,
                    b.Item,
                    b.Lancamento
                );

            Assert.True(resultado.Valido);
            Assert.Null(resultado.Motivo);
            Assert.NotNull(resultado.ChavePar);
            Assert.NotNull(resultado.ProdutoA);
            Assert.NotNull(resultado.ProdutoB);
        }

        [Fact]
        public void DeveRejeitarMesmoEstabelecimento()
        {
            var a = CriarProduto(1, CnpjA);
            var b = CriarProduto(2, CnpjA, "00456");

            var resultado =
                IdentidadeEquivalenciaService.ValidarPar(
                    Usuario,
                    a.Item,
                    a.Lancamento,
                    b.Item,
                    b.Lancamento
                );

            Assert.False(resultado.Valido);
            Assert.Equal(
                "mesmo_estabelecimento",
                resultado.Motivo
            );

            Assert.Null(resultado.ChavePar);
        }

        [Fact]
        public void DeveRejeitarMesmoItem()
        {
            var a = CriarProduto(1, CnpjA);

            var resultado =
                IdentidadeEquivalenciaService.ValidarPar(
                    Usuario,
                    a.Item,
                    a.Lancamento,
                    a.Item,
                    a.Lancamento
                );

            Assert.False(resultado.Valido);
            Assert.Equal("mesmo_item", resultado.Motivo);
        }

        [Fact]
        public void DeveRejeitarParComItemDeOutroUsuario()
        {
            var a = CriarProduto(1, CnpjA);
            var b = CriarProduto(2, CnpjB);

            b.Item.UsuarioId = "outro-usuario";

            var resultado =
                IdentidadeEquivalenciaService.ValidarPar(
                    Usuario,
                    a.Item,
                    a.Lancamento,
                    b.Item,
                    b.Lancamento
                );

            Assert.False(resultado.Valido);
            Assert.Null(resultado.ChavePar);
            Assert.Null(resultado.ProdutoA);
            Assert.Null(resultado.ProdutoB);
        }

        // ====================================================
        // 5. Geração determinística SHA-256
        // ====================================================

        [Fact]
        public void DeveGerarChaveHexadecimalDe64Caracteres()
        {
            var a = CriarProduto(1, CnpjA);
            var b = CriarProduto(2, CnpjB);

            var resultado =
                IdentidadeEquivalenciaService.ValidarPar(
                    Usuario,
                    a.Item,
                    a.Lancamento,
                    b.Item,
                    b.Lancamento
                );

            Assert.True(resultado.Valido);
            Assert.NotNull(resultado.ChavePar);

            Assert.Equal(64, resultado.ChavePar.Length);

            Assert.Matches(
                @"\A[A-F0-9]{64}\z",
                resultado.ChavePar
            );
        }

        [Fact]
        public void DeveGerarMesmaChaveComOrdemInvertida()
        {
            var a = CriarProduto(1, CnpjA);
            var b = CriarProduto(2, CnpjB);

            var ab =
                IdentidadeEquivalenciaService.ValidarPar(
                    Usuario,
                    a.Item,
                    a.Lancamento,
                    b.Item,
                    b.Lancamento
                );

            var ba =
                IdentidadeEquivalenciaService.ValidarPar(
                    Usuario,
                    b.Item,
                    b.Lancamento,
                    a.Item,
                    a.Lancamento
                );

            Assert.True(ab.Valido);
            Assert.True(ba.Valido);

            Assert.Equal(ab.ChavePar, ba.ChavePar);
            Assert.Equal(ab.ProdutoA, ba.ProdutoA);
            Assert.Equal(ab.ProdutoB, ba.ProdutoB);
        }

        [Fact]
        public void DeveGerarMesmaChaveParaNovaCompraDoProduto()
        {
            var a = CriarProduto(1, CnpjA);
            var b = CriarProduto(2, CnpjB);

            var novaCompra = CriarProduto(3, CnpjA);

            var primeiro =
                IdentidadeEquivalenciaService.ValidarPar(
                    Usuario,
                    a.Item,
                    a.Lancamento,
                    b.Item,
                    b.Lancamento
                );

            var segundo =
                IdentidadeEquivalenciaService.ValidarPar(
                    Usuario,
                    novaCompra.Item,
                    novaCompra.Lancamento,
                    b.Item,
                    b.Lancamento
                );

            Assert.True(primeiro.Valido);
            Assert.True(segundo.Valido);

            Assert.Equal(
                primeiro.ChavePar,
                segundo.ChavePar
            );
        }

        [Fact]
        public void DeveGerarNovaChaveQuandoDescricaoMudar()
        {
            var a = CriarProduto(1, CnpjA);
            var b = CriarProduto(2, CnpjB);

            var primeiro =
                IdentidadeEquivalenciaService.ValidarPar(
                    Usuario,
                    a.Item,
                    a.Lancamento,
                    b.Item,
                    b.Lancamento
                );

            b.Item.Descricao = "ARROZ KICALDO 1KG";

            var segundo =
                IdentidadeEquivalenciaService.ValidarPar(
                    Usuario,
                    a.Item,
                    a.Lancamento,
                    b.Item,
                    b.Lancamento
                );

            Assert.True(primeiro.Valido);
            Assert.True(segundo.Valido);

            Assert.NotEqual(
                primeiro.ChavePar,
                segundo.ChavePar
            );
        }

        [Fact]
        public void DeveGerarNovaChaveQuandoCodigoMudar()
        {
            var a = CriarProduto(1, CnpjA);
            var b = CriarProduto(2, CnpjB);
            var c = CriarProduto(3, CnpjB, "00999");

            var primeiro =
                IdentidadeEquivalenciaService.ValidarPar(
                    Usuario,
                    a.Item,
                    a.Lancamento,
                    b.Item,
                    b.Lancamento
                );

            var segundo =
                IdentidadeEquivalenciaService.ValidarPar(
                    Usuario,
                    a.Item,
                    a.Lancamento,
                    c.Item,
                    c.Lancamento
                );

            Assert.True(primeiro.Valido);
            Assert.True(segundo.Valido);

            Assert.NotEqual(
                primeiro.ChavePar,
                segundo.ChavePar
            );
        }
    }
}
