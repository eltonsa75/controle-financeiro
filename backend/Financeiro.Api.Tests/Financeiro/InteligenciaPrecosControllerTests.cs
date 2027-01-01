using System;
using System.Linq;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using Xunit;

using Financeiro.Api.Controllers;
using Financeiro.Api.Models;
using Financeiro.Api.Models.DTO;
using FinanceiroApi.Data;
using FinanceiroApi.Services;

namespace Financeiro.Api.Tests.Financeiro
{
    public class InteligenciaPrecosControllerTests
    {
        private const string UsuarioA = "usuario-inteligencia-a";
        private const string UsuarioB = "usuario-inteligencia-b";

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
            bool rastreabilidade = true,
            string metodo = "total_pos_unitario"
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
                        ? metodo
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

            // Registro valido.
            AdicionarRegistro(
                context, 1,
                UsuarioA, UsuarioA,
                CnpjA, Inicio
            );

            // Registro sem rastreabilidade.
            AdicionarRegistro(
                context, 2,
                UsuarioA, UsuarioA,
                CnpjB, Inicio.AddDays(1),
                rastreabilidade: false
            );

            // Outro usuario.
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

            // Registro na mesma data do item 2.
            AdicionarRegistro(
                context, 8,
                UsuarioA, UsuarioA,
                CnpjA, Inicio.AddDays(1),
                metodo: "total_explicito"
            );

            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();

            return context;
        }

        private static InteligenciaPrecosController
            CriarController(
                AppDbContext context,
                ClaimsPrincipal principal
            )
        {
            return new InteligenciaPrecosController(
                new HistoricoPrecosService(context)
            )
            {
                ControllerContext = new ControllerContext
                {
                    HttpContext = new DefaultHttpContext
                    {
                        User = principal
                    }
                }
            };
        }

        private static async Task<IActionResult> ConsultarAsync(
            InteligenciaPrecosController controller,
            int pagina = 1,
            int tamanhoPagina = 50,
            string? cnpj = null,
            string? identificador = null
        )
        {
            return await controller.ConsultarItens(
                dataInicio: "2026-12-20",
                dataFimExclusiva: "2026-12-22",
                cnpjEmitente: cnpj,
                identificadorProduto: identificador,
                pagina: pagina,
                tamanhoPagina: tamanhoPagina
            );
        }

        private static ConsultaItensInteligenciaPrecosDto
            ObterResposta(IActionResult resultado)
        {
            var ok = Assert.IsType<OkObjectResult>(
                resultado
            );

            return Assert.IsType<
                ConsultaItensInteligenciaPrecosDto
            >(ok.Value);
        }

        // ====================================================
        // 2. Autenticacao e isolamento
        // ====================================================

        [Fact]
        public async Task DeveBloquearUsuarioNaoAutenticado()
        {
            using var context = await CriarContextoAsync();

            var controller = CriarController(
                context,
                new ClaimsPrincipal(new ClaimsIdentity())
            );

            var resultado = await ConsultarAsync(controller);

            Assert.IsType<UnauthorizedObjectResult>(
                resultado
            );
        }

        [Fact]
        public async Task DeveRetornarSomenteItensDoUsuario()
        {
            using var context = await CriarContextoAsync();

            var controller = CriarController(
                context,
                CriarPrincipal()
            );

            var resposta = ObterResposta(
                await ConsultarAsync(controller)
            );

            Assert.Equal(3, resposta.TotalRegistros);

            Assert.Equal(
                new[] { 8, 2, 1 },
                resposta.Itens.Select(i => i.ItemId).ToArray()
            );

            Assert.DoesNotContain(
                resposta.Itens,
                i => i.ItemId == 3 ||
                     i.ItemId == 4 ||
                     i.ItemId == 5
            );
        }

        [Fact]
        public async Task DeveIsolarOutroUsuario()
        {
            using var context = await CriarContextoAsync();

            var controller = CriarController(
                context,
                CriarPrincipal(UsuarioB)
            );

            var resposta = ObterResposta(
                await ConsultarAsync(controller)
            );

            var item = Assert.Single(resposta.Itens);

            Assert.Equal(3, item.ItemId);
        }

        // ====================================================
        // 3. Periodo
        // ====================================================

        [Theory]
        [InlineData("data-invalida", "2026-12-22")]
        [InlineData("2026-12-20", "data-invalida")]
        [InlineData("2026-12-20", "2026-12-20")]
        [InlineData("2026-12-22", "2026-12-20")]
        [InlineData("2024-01-01", "2026-12-22")]
        [InlineData(null, "2026-12-22")]
        public async Task DeveBloquearPeriodoInvalido(
            string? inicio,
            string? fim
        )
        {
            using var context = await CriarContextoAsync();

            var controller = CriarController(
                context,
                CriarPrincipal()
            );

            var resultado = await controller.ConsultarItens(
                dataInicio: inicio,
                dataFimExclusiva: fim
            );

            Assert.IsType<BadRequestObjectResult>(
                resultado
            );
        }

        [Fact]
        public async Task DeveRespeitarDataFinalExclusiva()
        {
            using var context = await CriarContextoAsync();

            var controller = CriarController(
                context,
                CriarPrincipal()
            );

            var resposta = ObterResposta(
                await ConsultarAsync(controller)
            );

            Assert.All(
                resposta.Itens,
                item => Assert.True(
                    item.DataEmissao >= Inicio &&
                    item.DataEmissao < Fim
                )
            );
        }

        [Fact]
        public async Task DeveUtilizarPeriodoPadraoDe31Dias()
        {
            using var context = await CriarContextoAsync();

            var controller = CriarController(
                context,
                CriarPrincipal()
            );

            var resposta = ObterResposta(
                await controller.ConsultarItens()
            );

            var inicio = DateOnly.ParseExact(
                resposta.DataInicio,
                "yyyy-MM-dd"
            );

            var fim = DateOnly.ParseExact(
                resposta.DataFimExclusiva,
                "yyyy-MM-dd"
            );

            Assert.Equal(
                31,
                fim.DayNumber - inicio.DayNumber
            );
        }

        // ====================================================
        // 4. Paginacao e ordenacao
        // ====================================================

        [Theory]
        [InlineData(0, 50)]
        [InlineData(-1, 50)]
        [InlineData(5001, 50)]
        [InlineData(1, 0)]
        [InlineData(1, 101)]
        public async Task DeveBloquearPaginacaoInvalida(
            int pagina,
            int tamanhoPagina
        )
        {
            using var context = await CriarContextoAsync();

            var controller = CriarController(
                context,
                CriarPrincipal()
            );

            var resultado = await ConsultarAsync(
                controller,
                pagina,
                tamanhoPagina
            );

            Assert.IsType<BadRequestObjectResult>(
                resultado
            );
        }

        [Fact]
        public async Task DeveOrdenarEPaginarProdutos()
        {
            using var context = await CriarContextoAsync();

            var controller = CriarController(
                context,
                CriarPrincipal()
            );

            var primeira = ObterResposta(
                await ConsultarAsync(
                    controller,
                    pagina: 1,
                    tamanhoPagina: 2
                )
            );

            var segunda = ObterResposta(
                await ConsultarAsync(
                    controller,
                    pagina: 2,
                    tamanhoPagina: 2
                )
            );

            Assert.Equal(3, primeira.TotalRegistros);
            Assert.Equal(2, primeira.TotalPaginas);

            Assert.Equal(
                new[] { 8, 2 },
                primeira.Itens.Select(i => i.ItemId).ToArray()
            );

            Assert.Equal(
                1,
                Assert.Single(segunda.Itens).ItemId
            );
        }

        // ====================================================
        // 5. Filtros
        // ====================================================

        [Fact]
        public async Task DeveFiltrarPorCnpj()
        {
            using var context = await CriarContextoAsync();

            var controller = CriarController(
                context,
                CriarPrincipal()
            );

            var resposta = ObterResposta(
                await ConsultarAsync(
                    controller,
                    cnpj: CnpjB
                )
            );

            Assert.Equal(
                2,
                Assert.Single(resposta.Itens).ItemId
            );
        }

        [Fact]
        public async Task DeveFiltrarPorIdentificador()
        {
            using var context = await CriarContextoAsync();

            var controller = CriarController(
                context,
                CriarPrincipal()
            );

            var resposta = ObterResposta(
                await ConsultarAsync(
                    controller,
                    identificador: $"{CnpjA}:00123"
                )
            );

            Assert.Equal(2, resposta.TotalRegistros);

            Assert.All(
                resposta.Itens,
                item => Assert.Equal(
                    $"{CnpjA}:00123",
                    item.IdentificadorProduto
                )
            );
        }

        [Fact]
        public async Task DeveRetornarListaVaziaSemRegistros()
        {
            using var context = await CriarContextoAsync();

            var controller = CriarController(
                context,
                CriarPrincipal()
            );

            var resposta = ObterResposta(
                await ConsultarAsync(
                    controller,
                    identificador: "PRODUTO-INEXISTENTE"
                )
            );

            Assert.Empty(resposta.Itens);
            Assert.Equal(0, resposta.TotalRegistros);
            Assert.Equal(0, resposta.TotalPaginas);
        }

        // ====================================================
        // 6. Rastreabilidade e preservacao fiscal
        // ====================================================

        [Fact]
        public async Task DeveIdentificarRastreabilidadeFiscal()
        {
            using var context = await CriarContextoAsync();

            var controller = CriarController(
                context,
                CriarPrincipal()
            );

            var resposta = ObterResposta(
                await ConsultarAsync(controller)
            );

            Assert.True(
                resposta.Itens.Single(
                    i => i.ItemId == 1
                ).PossuiRastreabilidadeFiscal
            );

            Assert.True(
                resposta.Itens.Single(
                    i => i.ItemId == 8
                ).PossuiRastreabilidadeFiscal
            );

            Assert.False(
                resposta.Itens.Single(
                    i => i.ItemId == 2
                ).PossuiRastreabilidadeFiscal
            );
        }

        [Fact]
        public async Task DevePreservarValoresOriginais()
        {
            using var context = await CriarContextoAsync();

            var controller = CriarController(
                context,
                CriarPrincipal()
            );

            var resposta = ObterResposta(
                await ConsultarAsync(controller)
            );

            var item = resposta.Itens.Single(
                i => i.ItemId == 1
            );

            Assert.Equal("0.565", item.Quantidade);
            Assert.Equal("10.90", item.PrecoUnitario);
            Assert.Equal("6.15", item.ValorTotal);
            Assert.Equal("kg", item.Unidade);
        }

        [Fact]
        public async Task NaoDeveAlterarDadosDuranteConsulta()
        {
            using var context = await CriarContextoAsync();

            var controller = CriarController(
                context,
                CriarPrincipal()
            );

            int totalAntes =
                await context.ItensLancamento.CountAsync();

            await ConsultarAsync(controller);

            Assert.Empty(context.ChangeTracker.Entries());

            Assert.Equal(
                totalAntes,
                await context.ItensLancamento.CountAsync()
            );

            var item = await context.ItensLancamento
                .AsNoTracking()
                .SingleAsync(i => i.Id == 1);

            Assert.Equal(6.15m, item.ValorTotal);
            Assert.Equal(10.90m, item.Preco);
        }

        // ====================================================
        // 7. Protecao dos dados internos
        // ====================================================

        [Fact]
        public async Task NaoDeveExporMetadadosInternos()
        {
            using var context = await CriarContextoAsync();

            var controller = CriarController(
                context,
                CriarPrincipal()
            );

            var resposta = ObterResposta(
                await ConsultarAsync(controller)
            );

            string json = JsonSerializer.Serialize(
                resposta,
                new JsonSerializerOptions
                {
                    PropertyNamingPolicy =
                        JsonNamingPolicy.CamelCase
                }
            );

            using var documento = JsonDocument.Parse(json);

            foreach (
                var item in documento.RootElement
                    .GetProperty("itens")
                    .EnumerateArray()
            )
            {
                Assert.False(
                    item.TryGetProperty("usuarioId", out _)
                );

                Assert.False(
                    item.TryGetProperty("origemValor", out _)
                );

                Assert.False(
                    item.TryGetProperty("metodoExtracao", out _)
                );

                Assert.True(
                    item.TryGetProperty(
                        "possuiRastreabilidadeFiscal",
                        out _
                    )
                );
            }

            Assert.DoesNotContain(UsuarioA, json);
            Assert.DoesNotContain(UsuarioB, json);
        }
    }
}