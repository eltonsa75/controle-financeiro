
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.EntityFrameworkCore;
using Xunit;

using Financeiro.Api.Models;
using Financeiro.Api.Models.DTO;
using FinanceiroApi.Data;
using FinanceiroApi.Services;

namespace Financeiro.Api.Tests.Financeiro
{
    public class ConsultaEquivalenciasHistoricoTests
    {
        private const string UsuarioA = "historico-usuario-a";
        private const string UsuarioB = "historico-usuario-b";

        private const string CnpjA = "11222333000181";
        private const string CnpjB = "12345678000195";

        private static readonly DateTime Inicio =
            new DateTime(2026, 12, 20);

        private static readonly DateTime Fim =
            new DateTime(2026, 12, 23);

        // ====================================================
        // 1. Motor simulado favoravel
        // ====================================================

        private sealed class MotorFavoravel
            : IMotorEquivalenciaService
        {
            public Task<ResultadoMotorEquivalencia>
                AvaliarAsync(
                    string? descricaoA,
                    string? descricaoB,
                    CancellationToken cancellationToken = default
                )
            {
                cancellationToken.ThrowIfCancellationRequested();

                return Task.FromResult(
                    new ResultadoMotorEquivalencia(
                        true,
                        null,
                        MotorEquivalenciaService
                            .VersaoMotorSuportada
                    )
                );
            }
        }

        // ====================================================
        // 2. Infraestrutura dos testes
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

        private static void AdicionarProduto(
            AppDbContext context,
            int id,
            string usuario,
            string cnpj,
            string descricao,
            DateTime data
        )
        {
            context.Lancamentos.Add(new Lancamento
            {
                Id = id + 100,
                UsuarioId = usuario,
                CnpjEmitente = cnpj,
                Descricao = "SUPERMERCADO TESTE",
                Tipo = "Despesa",
                Valor = -25.90m,
                CategoriaId = 1,
                Data = data,
                DataEmissao = data
            });

            context.ItensLancamento.Add(
                new ItemLancamento
                {
                    Id = id,
                    LancamentoId = id + 100,
                    UsuarioId = usuario,
                    CategoriaId = 1,

                    Descricao = descricao,

                    DescricaoNormalizada = descricao,

                    CodigoProduto = "00123",

                    IdentificadorProduto =
                        $"{cnpj}:00123",

                    Quantidade = 1,
                    Unidade = "un",
                    Preco = 25.90m,
                    ValorTotal = 25.90m,

                    OrigemValorTotal =
                        "fiscal_extraido",

                    MetodoExtracaoValorTotal =
                        "total_pos_unitario"
                }
            );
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

            // Evidencias originais do usuario A.

            AdicionarProduto(
                context, 1, UsuarioA, CnpjA,
                "ARROZ KICALDO 5KG",
                Inicio
            );

            AdicionarProduto(
                context, 2, UsuarioA, CnpjB,
                "ARROZ KICALDO 5000G",
                Inicio
            );

            // Produtos equivalentes de outro usuario.

            AdicionarProduto(
                context, 3, UsuarioB, CnpjA,
                "ARROZ KICALDO 5KG",
                Inicio
            );

            AdicionarProduto(
                context, 4, UsuarioB, CnpjB,
                "ARROZ KICALDO 5000G",
                Inicio
            );

            // Compras posteriores do usuario A.

            AdicionarProduto(
                context, 5, UsuarioA, CnpjA,
                "ARROZ KICALDO 5KG",
                Inicio.AddDays(2)
            );

            AdicionarProduto(
                context, 6, UsuarioA, CnpjB,
                "ARROZ KICALDO 5000G",
                Inicio.AddDays(2)
            );

            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();

            return context;
        }

        private static PersistenciaEquivalenciaService
            CriarPersistencia(AppDbContext context)
        {
            return new PersistenciaEquivalenciaService(
                context,

                new AutorizacaoEquivalenciaService(
                    context
                ),

                new MotorFavoravel()
            );
        }

        private static ConsultaEquivalenciasHistoricoService
            CriarConsulta(AppDbContext context)
        {
            return new ConsultaEquivalenciasHistoricoService(
                context,

                new AutorizacaoEquivalenciaService(
                    context
                )
            );
        }

        private static async Task<long> CriarPendenteAsync(
            AppDbContext context,
            string usuario = UsuarioA,
            int itemA = 1,
            int itemB = 2
        )
        {
            var persistencia =
                CriarPersistencia(context);

            var resultado =
                await persistencia.CriarPendenteAsync(
                    CriarPrincipal(usuario),
                    itemA,
                    itemB
                );

            Assert.True(resultado.Sucesso);

            Assert.NotNull(resultado.EquivalenciaId);

            return resultado.EquivalenciaId.Value;
        }

        private static async Task ConfirmarAsync(
            AppDbContext context,
            long id,
            string usuario = UsuarioA
        )
        {
            var persistencia =
                CriarPersistencia(context);

            var resultado =
                await persistencia.RegistrarDecisaoAsync(
                    CriarPrincipal(usuario),
                    id,
                    1,
                    "confirmar"
                );

            Assert.True(resultado.Sucesso);

            context.ChangeTracker.Clear();
        }

        private static async Task<long> CriarConfirmadaAsync(
            AppDbContext context,
            string usuario = UsuarioA,
            int itemA = 1,
            int itemB = 2
        )
        {
            long id = await CriarPendenteAsync(
                context,
                usuario,
                itemA,
                itemB
            );

            await ConfirmarAsync(
                context,
                id,
                usuario
            );

            return id;
        }

        private static async Task<
            ResultadoConsultaHistoricoDto>
            ObterHistoricoAsync(
                AppDbContext context,
                string usuario = UsuarioA,
                bool somentePosteriores = false,
                string? cnpj = null
            )
        {
            var service =
                new HistoricoPrecosService(context);

            var inicio = somentePosteriores
                ? Inicio.AddDays(2)
                : Inicio;

            var resultado =
                await service.ConsultarAsync(
                    CriarPrincipal(usuario),

                    new FiltroHistoricoPrecosDto(
                        inicio,
                        Fim,
                        CnpjEmitente: cnpj
                    )
                );

            Assert.True(resultado.Sucesso);

            return resultado;
        }

        private static async Task<
            ResultadoConsultaEquivalenciasDto>
            ConsultarAsync(
                AppDbContext context,
                string usuario = UsuarioA,
                bool somentePosteriores = false,
                string? cnpj = null
            )
        {
            var historico =
                await ObterHistoricoAsync(
                    context,
                    usuario,
                    somentePosteriores,
                    cnpj
                );

            return await CriarConsulta(context)
                .ConsultarAsync(
                    CriarPrincipal(usuario),
                    historico
                );
        }

        // ====================================================
        // 3. Confirmacoes validas
        // ====================================================

        [Fact]
        public async Task DeveRetornarConfirmacaoValida()
        {
            using var context = await CriarContextoAsync();

            long id =
                await CriarConfirmadaAsync(context);

            var resultado =
                await ConsultarAsync(context);

            Assert.True(resultado.Sucesso);

            var confirmacao =
                Assert.Single(resultado.Confirmacoes);

            Assert.Equal(id, confirmacao.EquivalenciaId);

            Assert.Equal(2L, confirmacao.Versao);

            Assert.Equal(UsuarioA, confirmacao.UsuarioId);

            Assert.Equal(UsuarioA, confirmacao.RevisorId);

            Assert.Equal(
                "revisao_manual",
                confirmacao.Metodo
            );

            Assert.Equal(
                MotorEquivalenciaService
                    .VersaoMotorSuportada,
                confirmacao.VersaoMotor
            );

            Assert.Equal(
                $"equivalencia:{id}:versao:2",
                confirmacao.Referencia
            );

            Assert.Equal(
                DateTimeKind.Utc,
                confirmacao.DataConfirmacaoUtc.Kind
            );

            Assert.Empty(
                context.ChangeTracker.Entries()
            );
        }

        [Fact]
        public async Task DeveReutilizarConfirmacaoEmComprasPosteriores()
        {
            using var context = await CriarContextoAsync();

            await CriarConfirmadaAsync(context);

            var historico =
                await ObterHistoricoAsync(
                    context,
                    somentePosteriores: true
                );

            Assert.Equal(
                new[] { 5, 6 },
                historico.Registros.Select(r => r.ItemId)
            );

            var resultado =
                await CriarConsulta(context)
                    .ConsultarAsync(
                        CriarPrincipal(),
                        historico
                    );

            Assert.True(resultado.Sucesso);

            Assert.Single(resultado.Confirmacoes);
        }

        // ====================================================
        // 4. Estados nao elegiveis
        // ====================================================

        [Theory]
        [InlineData("pendente")]
        [InlineData("rejeitada")]
        [InlineData("revogada")]
        public async Task DeveExcluirEstadosNaoConfirmados(
            string status
        )
        {
            using var context = await CriarContextoAsync();

            long id =
                await CriarPendenteAsync(context);

            var persistencia =
                CriarPersistencia(context);

            if (status == "rejeitada")
            {
                var rejeicao =
                    await persistencia.RegistrarDecisaoAsync(
                        CriarPrincipal(),
                        id,
                        1,
                        "rejeitar",
                        "Teste de rejeicao"
                    );

                Assert.True(rejeicao.Sucesso);
            }

            if (status == "revogada")
            {
                await ConfirmarAsync(context, id);

                var revogacao =
                    await persistencia.RegistrarDecisaoAsync(
                        CriarPrincipal(),
                        id,
                        2,
                        "revogar",
                        "Teste de revogacao"
                    );

                Assert.True(revogacao.Sucesso);
            }

            context.ChangeTracker.Clear();

            var resultado =
                await ConsultarAsync(context);

            Assert.True(resultado.Sucesso);

            Assert.Empty(resultado.Confirmacoes);
        }

        // ====================================================
        // 5. Isolamento por usuario
        // ====================================================

        [Fact]
        public async Task DeveExcluirConfirmacaoDeOutroUsuario()
        {
            using var context = await CriarContextoAsync();

            await CriarConfirmadaAsync(
                context,
                UsuarioB,
                3,
                4
            );

            var resultado =
                await ConsultarAsync(context, UsuarioA);

            Assert.True(resultado.Sucesso);

            Assert.Empty(resultado.Confirmacoes);
        }

        [Fact]
        public async Task DeveBloquearHistoricoDeOutroUsuario()
        {
            using var context = await CriarContextoAsync();

            var historico =
                await ObterHistoricoAsync(context, UsuarioA);

            var resultado =
                await CriarConsulta(context)
                    .ConsultarAsync(
                        CriarPrincipal(UsuarioB),
                        historico
                    );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "historico_usuario_incompativel",
                resultado.Motivo
            );

            Assert.Empty(resultado.Confirmacoes);
        }

        [Fact]
        public async Task DeveBloquearUsuarioNaoAutenticado()
        {
            using var context = await CriarContextoAsync();

            var historico =
                await ObterHistoricoAsync(context);

            var resultado =
                await CriarConsulta(context)
                    .ConsultarAsync(null, historico);

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "nao_autenticado",
                resultado.Status
            );

            Assert.Empty(resultado.Confirmacoes);
        }

        // ====================================================
        // 6. Consistencia da auditoria
        // ====================================================

        [Fact]
        public async Task DeveExcluirConfirmacaoSemEvento()
        {
            using var context = await CriarContextoAsync();

            long id =
                await CriarConfirmadaAsync(context);

            var evento =
                await context.EquivalenciasProdutosHistorico

                    .SingleAsync(e =>
                        e.EquivalenciaProdutoId == id
                        && e.VersaoEquivalencia == 2
                    );

            context.EquivalenciasProdutosHistorico.Remove(
                evento
            );

            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();

            var resultado =
                await ConsultarAsync(context);

            Assert.True(resultado.Sucesso);

            Assert.Empty(resultado.Confirmacoes);
        }

        [Theory]
        [InlineData("referencia")]
        [InlineData("acao")]
        [InlineData("politica")]
        [InlineData("data")]
        [InlineData("descricao")]
        public async Task DeveExcluirEventoInconsistente(
            string alteracao
        )
        {
            using var context = await CriarContextoAsync();

            long id =
                await CriarConfirmadaAsync(context);

            var evento =
                await context.EquivalenciasProdutosHistorico

                    .SingleAsync(e =>
                        e.EquivalenciaProdutoId == id
                        && e.VersaoEquivalencia == 2
                    );

            switch (alteracao)
            {
                case "referencia":
                    evento.Referencia = "invalida";
                    break;

                case "acao":
                    evento.Acao = "rejeitar";
                    break;

                case "politica":
                    evento.VersaoPolitica = "0.0.0";
                    break;

                case "data":
                    evento.DataEventoUtc =
                        evento.DataEventoUtc.AddSeconds(1);
                    break;

                case "descricao":
                    evento.DescricaoA =
                        "PRODUTO ALTERADO";
                    break;

                default:
                    throw new InvalidOperationException();
            }

            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();

            var resultado =
                await ConsultarAsync(context);

            Assert.True(resultado.Sucesso);

            Assert.Empty(resultado.Confirmacoes);
        }

        // ====================================================
        // 7. Metadados invalidos
        // ====================================================

        [Theory]
        [InlineData("motor")]
        [InlineData("data")]
        [InlineData("revisor")]
        [InlineData("metodo")]
        public async Task DeveExcluirMetadadosInvalidos(
            string alteracao
        )
        {
            using var context = await CriarContextoAsync();

            long id =
                await CriarConfirmadaAsync(context);

            var equivalencia =
                await context.EquivalenciasProdutos
                    .SingleAsync(e => e.Id == id);

            switch (alteracao)
            {
                case "motor":
                    equivalencia.VersaoMotor = "0.0.0";
                    break;

                case "data":
                    equivalencia.DataConfirmacaoUtc = null;
                    break;

                case "revisor":
                    equivalencia.RevisorId = UsuarioB;
                    break;

                case "metodo":
                    equivalencia.Metodo = "automatico";
                    break;

                default:
                    throw new InvalidOperationException();
            }

            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();

            var resultado =
                await ConsultarAsync(context);

            Assert.True(resultado.Sucesso);

            Assert.Empty(resultado.Confirmacoes);
        }

        // ====================================================
        // 8. Revalidacao das evidencias originais
        // ====================================================

        [Theory]
        [InlineData("descricao")]
        [InlineData("identificador")]
        [InlineData("origem")]
        [InlineData("exclusao")]
        [InlineData("usuario")]
        public async Task DeveExcluirEvidenciaAlterada(
            string alteracao
        )
        {
            using var context = await CriarContextoAsync();

            await CriarConfirmadaAsync(context);

            // Altera a evidencia original.
            // As compras posteriores permanecem intactas.

            var item = await context.ItensLancamento
                .SingleAsync(i => i.Id == 1);

            switch (alteracao)
            {
                case "descricao":
                    item.Descricao = "ARROZ KICALDO 1KG";
                    break;

                case "identificador":
                    item.IdentificadorProduto =
                        $"{CnpjA}:99999";
                    break;

                case "origem":
                    item.OrigemValorTotal = null;
                    item.MetodoExtracaoValorTotal = null;
                    break;

                case "exclusao":
                    context.ItensLancamento.Remove(item);
                    break;

                case "usuario":
                    item.UsuarioId = UsuarioB;
                    break;

                default:
                    throw new InvalidOperationException();
            }

            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();

            var resultado =
                await ConsultarAsync(
                    context,
                    somentePosteriores: true
                );

            Assert.True(resultado.Sucesso);

            Assert.Empty(resultado.Confirmacoes);
        }

        // ====================================================
        // 9. Correspondencia com o historico consultado
        // ====================================================

        [Fact]
        public async Task DeveExcluirDescricaoHistoricaDiferente()
        {
            using var context = await CriarContextoAsync();

            await CriarConfirmadaAsync(context);

            var item = await context.ItensLancamento
                .SingleAsync(i => i.Id == 6);

            item.Descricao = "ARROZ KICALDO 1KG";

            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();

            var resultado =
                await ConsultarAsync(
                    context,
                    somentePosteriores: true
                );

            Assert.True(resultado.Sucesso);

            Assert.Empty(resultado.Confirmacoes);
        }

        [Fact]
        public async Task DeveExcluirParAusenteDoHistorico()
        {
            using var context = await CriarContextoAsync();

            await CriarConfirmadaAsync(context);

            var resultado =
                await ConsultarAsync(
                    context,
                    cnpj: CnpjA
                );

            Assert.True(resultado.Sucesso);

            Assert.Empty(resultado.Confirmacoes);
        }


        // ============================================================
        // 10. Bloqueio de equivalencia indireta
        // ============================================================

        [Fact]
        public async Task NaoDeveInferirEquivalenciaTransitiva()
        {
            using var context = await CriarContextoAsync();

            const string cnpjC = "04252011000110";

            AdicionarProduto(
                context,
                7,
                UsuarioA,
                cnpjC,
                "ARROZ KICALDO 5KG",
                Inicio.AddDays(1)
            );

            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();

            // Confirma A-B.

            await CriarConfirmadaAsync(
                context,
                UsuarioA,
                1,
                2
            );

            // Confirma B-C.

            await CriarConfirmadaAsync(
                context,
                UsuarioA,
                2,
                7
            );

            var historico =
                await ObterHistoricoAsync(context);

            // Consulta apenas os produtos A e C.

            historico = historico with
            {
                Registros = historico.Registros

                    .Where(r =>
                        r.CnpjEmitente == CnpjA

                        || r.CnpjEmitente == cnpjC
                    )

                    .ToArray()
            };

            var resultado =
                await CriarConsulta(context)
                    .ConsultarAsync(
                        CriarPrincipal(),
                        historico
                    );

            Assert.True(resultado.Sucesso);

            // A-B e B-C nao comprovam A-C.

            Assert.Empty(resultado.Confirmacoes);
        }

        // ============================================================
        // 11. Historico de entrada invalido
        // ============================================================

        [Theory]
        [InlineData("nulo")]
        [InlineData("falha")]
        [InlineData("limite")]
        public async Task DeveBloquearHistoricoInvalido(
            string modo
        )
        {
            using var context = await CriarContextoAsync();

            var historico =
                await ObterHistoricoAsync(context);

            ResultadoConsultaHistoricoDto? entrada =
                modo switch
                {
                    "nulo" => null,

                    "falha" => historico with
                    {
                        Sucesso = false,
                        Status = "invalido"
                    },

                    "limite" => historico with
                    {
                        Registros = Enumerable.Repeat(
                            historico.Registros[0],

                            HistoricoPrecosService
                                .LimiteRegistros + 1
                        ).ToArray()
                    },

                    _ => throw new InvalidOperationException()
                };

            var resultado =
                await CriarConsulta(context)
                    .ConsultarAsync(
                        CriarPrincipal(),
                        entrada
                    );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "historico_invalido",
                resultado.Motivo
            );

            Assert.Empty(resultado.Confirmacoes);
        }

        // ============================================================
        // 12. Limite de confirmacoes candidatas
        // ============================================================

        [Theory]
        [InlineData(500, true)]
        [InlineData(501, false)]
        public async Task DeveRespeitarLimiteDeConfirmacoes(
            int quantidade,
            bool sucessoEsperado
        )
        {
            using var context = await CriarContextoAsync();

            // Uma confirmacao criada pelo fluxo legitimo.

            await CriarConfirmadaAsync(context);

            var historico =
                await ObterHistoricoAsync(context);

            var registros = historico.Registros.ToList();

            var produtoB = historico.Registros
                .Single(r => r.ItemId == 2);

            // Candidatos sinteticos para testar o limite.
            // Estes registros nao possuem uma confirmacao
            // fiscal valida e nao devem ser aprovados.

            for (int i = 1; i < quantidade; i++)
            {
                long id = 1000L + i;

                string identificadorB =
                    $"{CnpjB}:LIMITE{i:000}";

                context.EquivalenciasProdutos.Add(
                    new EquivalenciaProduto
                    {
                        Id = id,

                        UsuarioId = UsuarioA,

                        ChavePar = i.ToString("x64"),

                        ItemLancamentoIdA = 1,

                        IdentificadorA =
                            $"{CnpjA}:00123",

                        DescricaoA =
                            "ARROZ KICALDO 5KG",

                        ItemLancamentoIdB =
                            10000 + i,

                        IdentificadorB =
                            identificadorB,

                        DescricaoB =
                            produtoB.Descricao!,

                        Status =
                            EquivalenciaProduto.StatusConfirmada,

                        Versao = 2
                    }
                );

                context.EquivalenciasProdutosHistorico.Add(
                    new EquivalenciaProdutoHistorico
                    {
                        Id = id,

                        EquivalenciaProdutoId = id,

                        UsuarioId = UsuarioA,

                        ChavePar = i.ToString("x64"),

                        VersaoEquivalencia = 2,

                        Acao = "confirmar",

                        StatusAnterior = "pendente",

                        StatusNovo = "confirmada",

                        RevisorId = UsuarioA
                    }
                );

                registros.Add(
                    produtoB with
                    {
                        ItemId = 10000 + i,

                        IdentificadorProduto =
                            identificadorB
                    }
                );
            }

            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();

            historico = historico with
            {
                Registros = registros.AsReadOnly()
            };

            var resultado =
                await CriarConsulta(context)
                    .ConsultarAsync(
                        CriarPrincipal(),
                        historico
                    );

            Assert.Equal(
                sucessoEsperado,
                resultado.Sucesso
            );

            if (sucessoEsperado)
            {
                // Somente a confirmacao legitima.

                Assert.Single(
                    resultado.Confirmacoes
                );
            }
            else
            {
                Assert.Equal(
                    "limite_excedido",
                    resultado.Status
                );

                Assert.Equal(
                    "refinar_filtros_equivalencias",
                    resultado.Motivo
                );

                // Nao devolve resultados parciais.

                Assert.Empty(resultado.Confirmacoes);
            }
        }

        // ============================================================
        // 13. Cancelamento
        // ============================================================

        [Fact]
        public async Task DeveRespeitarCancelamentoDaConsulta()
        {
            using var context = await CriarContextoAsync();

            var historico =
                await ObterHistoricoAsync(context);

            using var cancellation =
                new CancellationTokenSource();

            cancellation.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(
                () => CriarConsulta(context).ConsultarAsync(
                    CriarPrincipal(),
                    historico,
                    cancellation.Token
                )
            );
        }

    }
}
