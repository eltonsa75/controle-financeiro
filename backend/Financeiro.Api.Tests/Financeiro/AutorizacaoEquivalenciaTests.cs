
using System;
using System.Security.Claims;
using System.Threading.Tasks;

using Microsoft.EntityFrameworkCore;
using Xunit;

using Financeiro.Api.Models;
using FinanceiroApi.Data;
using FinanceiroApi.Services;

namespace Financeiro.Api.Tests.Financeiro
{
    public class AutorizacaoEquivalenciaTests
    {
        private const string UsuarioA = "usuario-teste-01";
        private const string UsuarioB = "usuario-teste-02";

        private const string CnpjA = "11222333000181";
        private const string CnpjB = "12345678000195";

        // ====================================================
        // 1. Infraestrutura dos testes
        // ====================================================

        private static ClaimsPrincipal CriarPrincipal(
            string usuario = UsuarioA,
            string tipoClaim = ClaimTypes.NameIdentifier
        )
        {
            return new ClaimsPrincipal(
                new ClaimsIdentity(
                    new[]
                    {
                        new Claim(tipoClaim, usuario)
                    },
                    "TesteJWT"
                )
            );
        }

        private static void AdicionarProduto(
            AppDbContext context,
            int id,
            string cnpj,
            string usuarioItem = UsuarioA,
            string usuarioLancamento = UsuarioA,
            string? origem = "fiscal_extraido",
            string? metodo = "total_explicito",
            bool identificadorValido = true
        )
        {
            var lancamento = new Lancamento
            {
                Id = id + 100,
                UsuarioId = usuarioLancamento,
                CnpjEmitente = cnpj,
                Descricao = "SUPERMERCADO TESTE",
                Tipo = "Despesa",
                DataEmissao = new DateTime(2026, 12, 20),
                Valor = -25.90m,
                CategoriaId = 1
            };

            var item = new ItemLancamento
            {
                Id = id,
                LancamentoId = lancamento.Id,
                UsuarioId = usuarioItem,
                Descricao = "ARROZ KICALDO 5KG",
                CodigoProduto = "00123",

                IdentificadorProduto = identificadorValido
                    ? $"{cnpj}:00123"
                    : "IDENTIFICADOR_INVALIDO",

                Quantidade = 1,
                Unidade = "un",
                Preco = 25.90m,
                ValorTotal = 25.90m,

                OrigemValorTotal = origem,
                MetodoExtracaoValorTotal = metodo,

                CategoriaId = 1
            };

            context.Lancamentos.Add(lancamento);
            context.ItensLancamento.Add(item);
        }

        private static async Task<AppDbContext>
            CriarContextoAsync()
        {
            var options =
                new DbContextOptionsBuilder<AppDbContext>()
                    .UseInMemoryDatabase(
                        Guid.NewGuid().ToString()
                    )
                    .Options;

            var context = new AppDbContext(options);

            // Produtos válidos do usuário A.
            AdicionarProduto(context, 1, CnpjA);
            AdicionarProduto(context, 2, CnpjB);

            // Produto pertencente ao usuário B.
            AdicionarProduto(
                context,
                3,
                CnpjB,
                usuarioItem: UsuarioB,
                usuarioLancamento: UsuarioB
            );

            // Item do usuário A com lançamento do usuário B.
            AdicionarProduto(
                context,
                4,
                CnpjB,
                usuarioLancamento: UsuarioB
            );

            // Produto histórico sem rastreabilidade.
            AdicionarProduto(
                context,
                5,
                CnpjB,
                origem: null,
                metodo: null
            );

            // Origem calculada reconhecida pelo parser.
            AdicionarProduto(
                context,
                6,
                CnpjB,
                origem: "calculado",
                metodo: "quantidade_x_preco"
            );

            // Método fiscal inválido.
            AdicionarProduto(
                context,
                7,
                CnpjB,
                origem: "fiscal_extraido",
                metodo: "metodo_invalido"
            );

            // Outro produto do mesmo estabelecimento.
            AdicionarProduto(context, 8, CnpjA);

            // Identificador comercial inconsistente.
            AdicionarProduto(
                context,
                9,
                CnpjB,
                identificadorValido: false
            );

            // Metadados com origem incompatível.
            AdicionarProduto(
                context,
                10,
                CnpjB,
                origem: "manual",
                metodo: "total_explicito"
            );

            // Item de terceiro com lançamento do usuário A.
            AdicionarProduto(
                context,
                11,
                CnpjB,
                usuarioItem: UsuarioB
            );

            await context.SaveChangesAsync();

            return context;
        }

        // ====================================================
        // 2. Identificação do usuário autenticado
        // ====================================================

        [Theory]
        [InlineData(ClaimTypes.NameIdentifier)]
        [InlineData("sub")]
        [InlineData("user_id")]
        public void DeveIdentificarUsuarioAutenticado(
            string tipoClaim
        )
        {
            var principal = CriarPrincipal(
                UsuarioA,
                tipoClaim
            );

            Assert.Equal(
                UsuarioA,
                AutorizacaoEquivalenciaService
                    .ObterUsuarioId(principal)
            );
        }

        [Fact]
        public void DeveAceitarClaimsConsistentes()
        {
            var principal = new ClaimsPrincipal(
                new ClaimsIdentity(
                    new[]
                    {
                        new Claim(
                            ClaimTypes.NameIdentifier,
                            UsuarioA
                        ),
                        new Claim("sub", UsuarioA),
                        new Claim("user_id", UsuarioA)
                    },
                    "TesteJWT"
                )
            );

            Assert.Equal(
                UsuarioA,
                AutorizacaoEquivalenciaService
                    .ObterUsuarioId(principal)
            );
        }

        [Fact]
        public void DeveRejeitarPrincipalNulo()
        {
            Assert.Null(
                AutorizacaoEquivalenciaService
                    .ObterUsuarioId(null)
            );
        }

        [Fact]
        public void DeveRejeitarUsuarioNaoAutenticado()
        {
            var principal = new ClaimsPrincipal(
                new ClaimsIdentity(
                    new[]
                    {
                        new Claim("sub", UsuarioA)
                    }
                )
            );

            Assert.Null(
                AutorizacaoEquivalenciaService
                    .ObterUsuarioId(principal)
            );
        }

        [Fact]
        public void DeveRejeitarClaimsConflitantes()
        {
            var principal = new ClaimsPrincipal(
                new ClaimsIdentity(
                    new[]
                    {
                        new Claim(
                            ClaimTypes.NameIdentifier,
                            UsuarioA
                        ),
                        new Claim("sub", UsuarioB)
                    },
                    "TesteJWT"
                )
            );

            Assert.Null(
                AutorizacaoEquivalenciaService
                    .ObterUsuarioId(principal)
            );
        }

        [Fact]
        public void DeveRejeitarClaimsDuplicadasConflitantes()
        {
            var principal = new ClaimsPrincipal(
                new ClaimsIdentity(
                    new[]
                    {
                        new Claim("sub", UsuarioA),
                        new Claim("sub", UsuarioB)
                    },
                    "TesteJWT"
                )
            );

            Assert.Null(
                AutorizacaoEquivalenciaService
                    .ObterUsuarioId(principal)
            );
        }

        [Fact]
        public void DeveRejeitarClaimNaoReconhecida()
        {
            var principal = CriarPrincipal(
                UsuarioA,
                "id"
            );

            Assert.Null(
                AutorizacaoEquivalenciaService
                    .ObterUsuarioId(principal)
            );
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void DeveRejeitarUidVazio(string usuario)
        {
            Assert.Null(
                AutorizacaoEquivalenciaService
                    .ObterUsuarioId(
                        CriarPrincipal(usuario)
                    )
            );
        }

        [Fact]
        public void DeveRejeitarUidAcimaDoLimite()
        {
            var principal = CriarPrincipal(
                new string('A', 129)
            );

            Assert.Null(
                AutorizacaoEquivalenciaService
                    .ObterUsuarioId(principal)
            );
        }

        [Fact]
        public void DeveRejeitarMultiplasIdentidades()
        {
            var principal = CriarPrincipal();

            principal.AddIdentity(
                new ClaimsIdentity(
                    new[]
                    {
                        new Claim("sub", UsuarioB)
                    },
                    "OutroJWT"
                )
            );

            Assert.Null(
                AutorizacaoEquivalenciaService
                    .ObterUsuarioId(principal)
            );
        }

        [Fact]
        public void DeveIgnorarClaimsNaoAutenticadas()
        {
            var principal = CriarPrincipal();

            principal.AddIdentity(
                new ClaimsIdentity(
                    new[]
                    {
                        new Claim("sub", UsuarioB)
                    }
                )
            );

            Assert.Equal(
                UsuarioA,
                AutorizacaoEquivalenciaService
                    .ObterUsuarioId(principal)
            );
        }

        // ====================================================
        // 3. Autorização de produtos
        // ====================================================

        [Fact]
        public async Task DeveAutorizarProdutosDoProprioUsuario()
        {
            using var context = await CriarContextoAsync();

            var service =
                new AutorizacaoEquivalenciaService(context);

            var resultado = await service.AutorizarParAsync(
                CriarPrincipal(),
                1,
                2
            );

            Assert.True(resultado.PodeAvaliarMotor);
            Assert.Equal(
                "identidade_autorizada",
                resultado.Status
            );

            Assert.Equal(UsuarioA, resultado.UsuarioId);
            Assert.Null(resultado.Motivo);
            Assert.NotNull(resultado.Identidade);
            Assert.NotNull(resultado.Identidade.ChavePar);
        }

        [Fact]
        public async Task DeveAutorizarParComOrdemInvertida()
        {
            using var context = await CriarContextoAsync();

            var service =
                new AutorizacaoEquivalenciaService(context);

            var ab = await service.AutorizarParAsync(
                CriarPrincipal(),
                1,
                2
            );

            var ba = await service.AutorizarParAsync(
                CriarPrincipal(),
                2,
                1
            );

            Assert.True(ab.PodeAvaliarMotor);
            Assert.True(ba.PodeAvaliarMotor);

            Assert.Equal(
                ab.Identidade!.ChavePar,
                ba.Identidade!.ChavePar
            );
        }

        [Fact]
        public async Task DeveBloquearRequisicaoNaoAutenticada()
        {
            using var context = await CriarContextoAsync();

            var service =
                new AutorizacaoEquivalenciaService(context);

            var resultado = await service.AutorizarParAsync(
                null,
                1,
                2
            );

            Assert.False(resultado.PodeAvaliarMotor);
            Assert.Equal(
                "nao_autenticado",
                resultado.Status
            );

            Assert.Null(resultado.Identidade);
            Assert.Null(resultado.UsuarioId);
        }

        [Theory]
        [InlineData(0, 2)]
        [InlineData(-1, 2)]
        [InlineData(1, 0)]
        public async Task DeveRejeitarIdsInvalidos(
            int itemA,
            int itemB
        )
        {
            using var context = await CriarContextoAsync();

            var service =
                new AutorizacaoEquivalenciaService(context);

            var resultado = await service.AutorizarParAsync(
                CriarPrincipal(),
                itemA,
                itemB
            );

            Assert.False(resultado.PodeAvaliarMotor);
            Assert.Equal("invalido", resultado.Status);

            Assert.Equal(
                "identificadores_invalidos",
                resultado.Motivo
            );
        }

        [Fact]
        public async Task DeveRejeitarMesmoItem()
        {
            using var context = await CriarContextoAsync();

            var service =
                new AutorizacaoEquivalenciaService(context);

            var resultado = await service.AutorizarParAsync(
                CriarPrincipal(),
                1,
                1
            );

            Assert.False(resultado.PodeAvaliarMotor);
            Assert.Equal("mesmo_item", resultado.Motivo);
        }

        // ====================================================
        // 4. Isolamento e proteção de dados
        // ====================================================

        [Theory]
        [InlineData(3)]
        [InlineData(4)]
        [InlineData(11)]
        [InlineData(999)]
        public async Task DeveOcultarProdutosNaoAutorizados(
            int itemId
        )
        {
            using var context = await CriarContextoAsync();

            var service =
                new AutorizacaoEquivalenciaService(context);

            var resultado = await service.AutorizarParAsync(
                CriarPrincipal(),
                1,
                itemId
            );

            Assert.False(resultado.PodeAvaliarMotor);

            Assert.Equal(
                "nao_encontrado",
                resultado.Status
            );

            Assert.Equal(
                "produtos_nao_encontrados",
                resultado.Motivo
            );

            Assert.Null(resultado.UsuarioId);
            Assert.Null(resultado.Identidade);
        }

        [Fact]
        public async Task DeveBloquearUsuarioComUidDiferente()
        {
            using var context = await CriarContextoAsync();

            var service =
                new AutorizacaoEquivalenciaService(context);

            var resultado = await service.AutorizarParAsync(
                CriarPrincipal(UsuarioB),
                1,
                2
            );

            Assert.False(resultado.PodeAvaliarMotor);
            Assert.Equal("nao_encontrado", resultado.Status);
        }

        [Fact]
        public async Task DeveDistinguirMaiusculasNoUid()
        {
            using var context = await CriarContextoAsync();

            var service =
                new AutorizacaoEquivalenciaService(context);

            var resultado = await service.AutorizarParAsync(
                CriarPrincipal(
                    UsuarioA.ToUpperInvariant()
                ),
                1,
                2
            );

            Assert.False(resultado.PodeAvaliarMotor);
            Assert.Equal("nao_encontrado", resultado.Status);
        }

        // ====================================================
        // 5. Rastreabilidade
        // ====================================================

        [Theory]
        [InlineData(5)]
        [InlineData(7)]
        [InlineData(10)]
        public async Task DeveRevisarOrigemNaoVerificada(
            int itemId
        )
        {
            using var context = await CriarContextoAsync();

            var service =
                new AutorizacaoEquivalenciaService(context);

            var resultado = await service.AutorizarParAsync(
                CriarPrincipal(),
                1,
                itemId
            );

            Assert.False(resultado.PodeAvaliarMotor);
            Assert.Equal("revisao", resultado.Status);

            Assert.Equal(
                "origem_produto_nao_verificada",
                resultado.Motivo
            );

            Assert.Null(resultado.Identidade);
        }

        [Fact]
        public async Task DeveAutorizarAnaliseDeOrigemCalculada()
        {
            using var context = await CriarContextoAsync();

            var service =
                new AutorizacaoEquivalenciaService(context);

            var resultado = await service.AutorizarParAsync(
                CriarPrincipal(),
                1,
                6
            );

            // Autoriza somente a análise da identidade.
            // Não autoriza a comparação financeira.
            Assert.True(resultado.PodeAvaliarMotor);
            Assert.Equal(
                "identidade_autorizada",
                resultado.Status
            );
        }

        // ====================================================
        // 6. Integridade comercial
        // ====================================================

        [Fact]
        public async Task DeveBloquearMesmoEstabelecimento()
        {
            using var context = await CriarContextoAsync();

            var service =
                new AutorizacaoEquivalenciaService(context);

            var resultado = await service.AutorizarParAsync(
                CriarPrincipal(),
                1,
                8
            );

            Assert.False(resultado.PodeAvaliarMotor);
            Assert.Equal("invalido", resultado.Status);

            Assert.Equal(
                "mesmo_estabelecimento",
                resultado.Motivo
            );
        }

        [Fact]
        public async Task DeveBloquearIdentidadeInconsistente()
        {
            using var context = await CriarContextoAsync();

            var service =
                new AutorizacaoEquivalenciaService(context);

            var resultado = await service.AutorizarParAsync(
                CriarPrincipal(),
                1,
                9
            );

            Assert.False(resultado.PodeAvaliarMotor);
            Assert.Equal("invalido", resultado.Status);

            Assert.Equal(
                "identidade_comercial_invalida",
                resultado.Motivo
            );
        }

        [Fact]
        public async Task ConsultaNaoDevePersistirEquivalencia()
        {
            using var context = await CriarContextoAsync();

            var service =
                new AutorizacaoEquivalenciaService(context);

            var resultado = await service.AutorizarParAsync(
                CriarPrincipal(),
                1,
                2
            );

            Assert.True(resultado.PodeAvaliarMotor);

            Assert.Empty(
                await context.EquivalenciasProdutos
                    .ToListAsync()
            );

            Assert.False(
                context.ChangeTracker.HasChanges()
            );
        }
    }
}
