
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

using Microsoft.EntityFrameworkCore;
using Xunit;

using Financeiro.Api.Models;
using Financeiro.Api.Models.DTO;
using FinanceiroApi.Data;
using FinanceiroApi.Services;

namespace Financeiro.Api.Tests.Financeiro
{
    public class HistoricoPrecosTests
    {
        private const string UsuarioA = "usuario-historico-a";

        private const string UsuarioB = "usuario-historico-b";

        private const string CnpjA = "11222333000181";

        private const string CnpjB = "12345678000195";

        private static readonly DateTime Inicio =
            new DateTime(2026, 12, 20);

        private static readonly DateTime Fim =
            new DateTime(2026, 12, 22);

        // ====================================================
        // 1. Infraestrutura
        // ====================================================

        private static ClaimsPrincipal CriarPrincipal(
            string usuario = UsuarioA
        )
        {
            return new ClaimsPrincipal(
                new ClaimsIdentity(
                    new[]
                    {
                        new Claim(
                            ClaimTypes.NameIdentifier,
                            usuario
                        )
                    },
                    "TesteJWT"
                )
            );
        }

        private static void AdicionarRegistro(
            AppDbContext context,
            int id,
            string usuarioItem,
            string usuarioLancamento,
            string cnpj,
            DateTime data,
            bool rastreabilidade = true
        )
        {
            context.Lancamentos.Add(new Lancamento
            {
                Id = id + 100,

                UsuarioId = usuarioLancamento,

                CnpjEmitente = cnpj,

                Descricao = "SUPERMERCADO TESTE",

                Tipo = "Despesa",

                Valor = -6.15m,

                CategoriaId = 1,

                Data = data,

                DataEmissao = data
            });

            context.ItensLancamento.Add(new ItemLancamento
            {
                Id = id,

                LancamentoId = id + 100,

                UsuarioId = usuarioItem,

                CategoriaId = 1,

                Descricao = "CEBOLA ROXA kg",

                DescricaoNormalizada = "CEBOLA ROXA",

                CodigoProduto = "00123",

                IdentificadorProduto = $"{cnpj}:00123",

                Quantidade = 0.565,

                Unidade = "kg",

                Preco = 10.90m,

                ValorTotal =
                    rastreabilidade ? 6.15m : null,

                OrigemValorTotal =
                    rastreabilidade
                        ? "fiscal_extraido"
                        : null,

                MetodoExtracaoValorTotal =
                    rastreabilidade
                        ? "total_pos_unitario"
                        : null
            });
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

            // Registro valido do usuario A.
            AdicionarRegistro(
                context, 1,
                UsuarioA, UsuarioA,
                CnpjA, Inicio
            );

            // Registro historico sem rastreabilidade.
            AdicionarRegistro(
                context, 2,
                UsuarioA, UsuarioA,
                CnpjB, Inicio.AddDays(1),
                rastreabilidade: false
            );

            // Registro pertencente a outro usuario.
            AdicionarRegistro(
                context, 3,
                UsuarioB, UsuarioB,
                CnpjA, Inicio
            );

            // Item proprio em lancamento de terceiro.
            AdicionarRegistro(
                context, 4,
                UsuarioA, UsuarioB,
                CnpjA, Inicio
            );

            // Item de terceiro em lancamento proprio.
            AdicionarRegistro(
                context, 5,
                UsuarioB, UsuarioA,
                CnpjA, Inicio
            );

            // Data final exclusiva.
            AdicionarRegistro(
                context, 6,
                UsuarioA, UsuarioA,
                CnpjA, Fim
            );

            // Registro anterior ao periodo.
            AdicionarRegistro(
                context, 7,
                UsuarioA, UsuarioA,
                CnpjA, Inicio.AddDays(-1)
            );

            // Usuario com diferenca de maiusculas.
            AdicionarRegistro(
                context, 8,
                UsuarioA.ToUpperInvariant(),
                UsuarioA.ToUpperInvariant(),
                CnpjA, Inicio
            );

            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();

            return context;
        }

        // ====================================================
        // 2. Autorizacao e isolamento
        // ====================================================

        [Fact]
        public async Task DeveBloquearUsuarioNaoAutenticado()
        {
            using var context = await CriarContextoAsync();

            var service = new HistoricoPrecosService(context);

            var resultado = await service.ConsultarAsync(
                null,
                new FiltroHistoricoPrecosDto(Inicio, Fim)
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "nao_autenticado",
                resultado.Status
            );

            Assert.Empty(resultado.Registros);
        }

        [Fact]
        public async Task DeveRetornarSomenteRegistrosDoUsuario()
        {
            using var context = await CriarContextoAsync();

            var service = new HistoricoPrecosService(context);

            var resultado = await service.ConsultarAsync(
                CriarPrincipal(),
                new FiltroHistoricoPrecosDto(Inicio, Fim)
            );

            Assert.True(resultado.Sucesso);

            Assert.Equal(2, resultado.TotalRegistros);

            Assert.Equal(
                new[] { 1, 2 },
                resultado.Registros.Select(r => r.ItemId)
            );

            Assert.All(
                resultado.Registros,
                r => Assert.Equal(UsuarioA, r.UsuarioId)
            );
        }

        [Fact]
        public async Task DeveIsolarConsultaDoSegundoUsuario()
        {
            using var context = await CriarContextoAsync();

            var service = new HistoricoPrecosService(context);

            var resultado = await service.ConsultarAsync(
                CriarPrincipal(UsuarioB),
                new FiltroHistoricoPrecosDto(Inicio, Fim)
            );

            Assert.True(resultado.Sucesso);

            var registro = Assert.Single(
                resultado.Registros
            );

            Assert.Equal(3, registro.ItemId);

            Assert.Equal(UsuarioB, registro.UsuarioId);
        }

        // ====================================================
        // 3. Filtros
        // ====================================================

        [Fact]
        public async Task DeveFiltrarPeloCnpj()
        {
            using var context = await CriarContextoAsync();

            var service = new HistoricoPrecosService(context);

            var resultado = await service.ConsultarAsync(
                CriarPrincipal(),
                new FiltroHistoricoPrecosDto(
                    Inicio,
                    Fim,
                    CnpjEmitente: CnpjB
                )
            );

            Assert.True(resultado.Sucesso);

            var registro = Assert.Single(
                resultado.Registros
            );

            Assert.Equal(2, registro.ItemId);

            Assert.Equal(CnpjB, registro.CnpjEmitente);
        }

        [Fact]
        public async Task DeveFiltrarPeloIdentificadorProduto()
        {
            using var context = await CriarContextoAsync();

            var service = new HistoricoPrecosService(context);

            var resultado = await service.ConsultarAsync(
                CriarPrincipal(),
                new FiltroHistoricoPrecosDto(
                    Inicio,
                    Fim,
                    IdentificadorProduto: $"{CnpjA}:00123"
                )
            );

            Assert.True(resultado.Sucesso);

            var registro = Assert.Single(
                resultado.Registros
            );

            Assert.Equal(1, registro.ItemId);

            Assert.Equal(
                $"{CnpjA}:00123",
                registro.IdentificadorProduto
            );
        }

        [Fact]
        public async Task DeveRetornarVazioQuandoNaoExistirHistorico()
        {
            using var context = await CriarContextoAsync();

            var service = new HistoricoPrecosService(context);

            var resultado = await service.ConsultarAsync(
                CriarPrincipal(),
                new FiltroHistoricoPrecosDto(
                    Inicio,
                    Fim,
                    IdentificadorProduto: $"{CnpjA}:99999"
                )
            );

            Assert.True(resultado.Sucesso);

            Assert.Equal("ok", resultado.Status);

            Assert.Equal(0, resultado.TotalRegistros);
        }

        // ====================================================
        // 4. Preservacao da evidencia fiscal
        // ====================================================

        [Fact]
        public async Task DevePreservarValoresFiscaisOriginais()
        {
            using var context = await CriarContextoAsync();

            var service = new HistoricoPrecosService(context);

            var resultado = await service.ConsultarAsync(
                CriarPrincipal(),
                new FiltroHistoricoPrecosDto(
                    Inicio,
                    Fim,
                    CnpjEmitente: CnpjA
                )
            );

            Assert.True(resultado.Sucesso);

            var registro = Assert.Single(
                resultado.Registros
            );

            Assert.Equal(0.565, registro.Quantidade);

            Assert.Equal("kg", registro.Unidade);

            Assert.Equal(10.90m, registro.PrecoUnitario);

            Assert.Equal(6.15m, registro.ValorTotal);

            Assert.Equal(
                "fiscal_extraido",
                registro.OrigemValor
            );

            Assert.Equal(
                "total_pos_unitario",
                registro.MetodoExtracao
            );

            Assert.False(
                registro.QuantidadeRefereEmbalagem
            );
        }

        [Fact]
        public async Task DevePreservarAusenciaDeRastreabilidade()
        {
            using var context = await CriarContextoAsync();

            var service = new HistoricoPrecosService(context);

            var resultado = await service.ConsultarAsync(
                CriarPrincipal(),
                new FiltroHistoricoPrecosDto(
                    Inicio,
                    Fim,
                    CnpjEmitente: CnpjB
                )
            );

            Assert.True(resultado.Sucesso);

            var registro = Assert.Single(
                resultado.Registros
            );

            Assert.Null(registro.ValorTotal);

            Assert.Null(registro.OrigemValor);

            Assert.Null(registro.MetodoExtracao);
        }

        // ====================================================
        // 5. Validacao do periodo
        // ====================================================

        [Fact]
        public async Task DeveBloquearPeriodoInvertido()
        {
            using var context = await CriarContextoAsync();

            var service = new HistoricoPrecosService(context);

            var resultado = await service.ConsultarAsync(
                CriarPrincipal(),
                new FiltroHistoricoPrecosDto(Fim, Inicio)
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "periodo_invalido",
                resultado.Motivo
            );

            Assert.Empty(resultado.Registros);
        }

        [Fact]
        public async Task DeveBloquearPeriodoAcimaDoLimite()
        {
            using var context = await CriarContextoAsync();

            var service = new HistoricoPrecosService(context);

            var resultado = await service.ConsultarAsync(
                CriarPrincipal(),
                new FiltroHistoricoPrecosDto(
                    Inicio,
                    Inicio.AddDays(367)
                )
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "periodo_excede_limite",
                resultado.Motivo
            );

            Assert.Empty(resultado.Registros);
        }

        // ====================================================
        // 6. Consulta somente leitura
        // ====================================================

        [Fact]
        public async Task DeveConsultarSemRastrearEntidades()
        {
            using var context = await CriarContextoAsync();

            var service = new HistoricoPrecosService(context);

            var resultado = await service.ConsultarAsync(
                CriarPrincipal(),
                new FiltroHistoricoPrecosDto(Inicio, Fim)
            );

            Assert.True(resultado.Sucesso);

            Assert.Empty(
                context.ChangeTracker.Entries()
            );
        }


        // ============================================================
        // 7. Validacao dos filtros textuais
        // ============================================================

        [Theory]
        [InlineData("cnpj", "", false)]
        [InlineData("cnpj", " 11222333000181", false)]
        [InlineData("cnpj", "", true)]
        [InlineData("identificador", "", false)]
        [InlineData("identificador", "ABC ", false)]
        [InlineData("identificador", "", true)]
        public async Task DeveBloquearFiltroTextualInvalido(
            string campo,
            string valor,
            bool excederLimite
        )
        {
            using var context = await CriarContextoAsync();

            var service = new HistoricoPrecosService(context);

            if (excederLimite)
            {
                valor = new string(
                    'X',
                    campo == "cnpj" ? 15 : 116
                );
            }

            var filtro = new FiltroHistoricoPrecosDto(
                Inicio,
                Fim,

                CnpjEmitente:
                    campo == "cnpj" ? valor : null,

                IdentificadorProduto:
                    campo == "identificador" ? valor : null
            );

            var resultado = await service.ConsultarAsync(
                CriarPrincipal(),
                filtro
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal("invalido", resultado.Status);

            Assert.Equal(
                campo == "cnpj"
                    ? "cnpj_filtro_invalido"
                    : "identificador_filtro_invalido",

                resultado.Motivo
            );

            Assert.Empty(resultado.Registros);
        }

        // ============================================================
        // 8. Datas invalidas ou com fuso inadequado
        // ============================================================

        [Theory]
        [InlineData("igual")]
        [InlineData("utc")]
        [InlineData("local")]
        public async Task DeveBloquearDatasInvalidas(
            string modo
        )
        {
            using var context = await CriarContextoAsync();

            var service = new HistoricoPrecosService(context);

            DateTime inicio = Inicio;
            DateTime fim = Fim;

            if (modo == "igual")
            {
                fim = inicio;
            }

            if (modo == "utc")
            {
                inicio = DateTime.SpecifyKind(
                    inicio,
                    DateTimeKind.Utc
                );
            }

            if (modo == "local")
            {
                fim = DateTime.SpecifyKind(
                    fim,
                    DateTimeKind.Local
                );
            }

            var resultado = await service.ConsultarAsync(
                CriarPrincipal(),

                new FiltroHistoricoPrecosDto(
                    inicio,
                    fim
                )
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "periodo_invalido",
                resultado.Motivo
            );

            Assert.Empty(resultado.Registros);
        }

        // ============================================================
        // 9. Limite de volume
        // ============================================================

        [Theory]
        [InlineData(5000, true)]
        [InlineData(5001, false)]
        public async Task DeveRespeitarLimiteDeRegistros(
            int quantidade,
            bool sucessoEsperado
        )
        {
            using var context = await CriarContextoAsync();

            // Ja existem dois registros elegiveis na fixture.

            for (int i = 0; i < quantidade - 2; i++)
            {
                context.ItensLancamento.Add(
                    new ItemLancamento
                    {
                        Id = 1000 + i,

                        LancamentoId = 101,

                        UsuarioId = UsuarioA,

                        CategoriaId = 1,

                        Descricao = "PRODUTO TESTE",

                        Quantidade = 1,

                        Unidade = "un",

                        Preco = 10.00m
                    }
                );
            }

            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();

            var service = new HistoricoPrecosService(context);

            var resultado = await service.ConsultarAsync(
                CriarPrincipal(),

                new FiltroHistoricoPrecosDto(
                    Inicio,
                    Fim
                )
            );

            Assert.Equal(
                sucessoEsperado,
                resultado.Sucesso
            );

            if (sucessoEsperado)
            {
                Assert.Equal(
                    quantidade,
                    resultado.TotalRegistros
                );
            }
            else
            {
                Assert.Equal(
                    "limite_excedido",
                    resultado.Status
                );

                Assert.Equal(
                    "refinar_filtros_consulta",
                    resultado.Motivo
                );

                Assert.Empty(resultado.Registros);
            }
        }

        // ============================================================
        // 10. Valor legado sem comprovacao fiscal
        // ============================================================

        [Fact]
        public async Task DevePreservarValorTotalLegado()
        {
            using var context = await CriarContextoAsync();

            var item = await context.ItensLancamento
                .SingleAsync(i => i.Id == 2);

            item.ValorTotal = 12.34m;

            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();

            var service = new HistoricoPrecosService(context);

            var resultado = await service.ConsultarAsync(
                CriarPrincipal(),

                new FiltroHistoricoPrecosDto(
                    Inicio,
                    Fim,
                    CnpjEmitente: CnpjB
                )
            );

            Assert.True(resultado.Sucesso);

            var registro = Assert.Single(
                resultado.Registros
            );

            Assert.Equal(
                12.34m,
                registro.ValorTotal
            );

            Assert.Null(registro.OrigemValor);

            Assert.Null(registro.MetodoExtracao);
        }

        // ============================================================
        // 11. Comparacao textual exata
        // ============================================================

        [Fact]
        public async Task DeveDistinguirMaiusculasNoIdentificador()
        {
            using var context = await CriarContextoAsync();

            var item = await context.ItensLancamento
                .SingleAsync(i => i.Id == 1);

            item.CodigoProduto = "ABC123";

            item.IdentificadorProduto =
                $"{CnpjA}:ABC123";

            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();

            var service = new HistoricoPrecosService(context);

            var incorreto = await service.ConsultarAsync(
                CriarPrincipal(),

                new FiltroHistoricoPrecosDto(
                    Inicio,
                    Fim,
                    IdentificadorProduto: $"{CnpjA}:abc123"
                )
            );

            Assert.True(incorreto.Sucesso);

            Assert.Empty(incorreto.Registros);

            var correto = await service.ConsultarAsync(
                CriarPrincipal(),

                new FiltroHistoricoPrecosDto(
                    Inicio,
                    Fim,
                    IdentificadorProduto: $"{CnpjA}:ABC123"
                )
            );

            Assert.True(correto.Sucesso);

            Assert.Single(correto.Registros);
        }

        // ============================================================
        // 12. Cancelamento
        // ============================================================

        [Fact]
        public async Task DeveRespeitarCancelamentoDaConsulta()
        {
            using var context = await CriarContextoAsync();

            using var cancellation =
                new System.Threading.CancellationTokenSource();

            cancellation.Cancel();

            var service = new HistoricoPrecosService(context);

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => service.ConsultarAsync(

                    CriarPrincipal(),

                    new FiltroHistoricoPrecosDto(
                        Inicio,
                        Fim
                    ),

                    cancellation.Token
                )
            );
        }

    }
}
