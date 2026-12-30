
using System;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Xunit;

using Financeiro.Api.Models.DTO;
using FinanceiroApi.Data;
using FinanceiroApi.Services;

namespace Financeiro.Api.Tests.Financeiro
{
    public partial class PersistenciaEquivalenciaMySqlTests
    {
        // ====================================================
        // CI-024.06.05.07 - Historico de precos no MySQL
        // ====================================================

        private static string CriarUsuarioHistorico(
            string teste
        )
        {
            return $"ci024-{teste}-{Guid.NewGuid():N}";
        }

        private static FiltroHistoricoPrecosDto
            CriarFiltroHistoricoMySql(
                string? cnpj = null,
                string? identificador = null
            )
        {
            DateTime hoje = DateTime.SpecifyKind(
                DateTime.UtcNow.Date,
                DateTimeKind.Unspecified
            );

            return new FiltroHistoricoPrecosDto(
                hoje.AddDays(-1),
                hoje.AddDays(2),
                cnpj,
                identificador
            );
        }

        private static async Task<
            ResultadoConsultaHistoricoDto>
            ConsultarHistoricoMySqlAsync(
                AppDbContext context,
                string usuario,
                FiltroHistoricoPrecosDto? filtro = null
            )
        {
            var service =
                new HistoricoPrecosService(context);

            var resultado =
                await service.ConsultarAsync(
                    CriarPrincipal(usuario),

                    filtro ?? CriarFiltroHistoricoMySql()
                );

            Assert.True(
                resultado.Sucesso,
                resultado.Motivo
            );

            return resultado;
        }

        private static async Task<
            ResultadoConsultaEquivalenciasDto>
            ConsultarEquivalenciasMySqlAsync(
                AppDbContext context,
                string usuario,
                ResultadoConsultaHistoricoDto historico
            )
        {
            var service =
                new ConsultaEquivalenciasHistoricoService(
                    context,

                    new AutorizacaoEquivalenciaService(
                        context
                    )
                );

            var resultado =
                await service.ConsultarAsync(
                    CriarPrincipal(usuario),
                    historico
                );

            Assert.True(
                resultado.Sucesso,
                resultado.Motivo
            );

            return resultado;
        }

        private static async Task<(
            long Id,
            int ItemA,
            int ItemB
        )> PrepararHistoricoConfirmadoAsync(
            string usuario
        )
        {
            var dados =
                await PrepararConfirmacaoAsync(usuario);

            await using var context =
                CriarContextoConfirmacao();

            var service =
                CriarServicoConfirmacao(context);

            var resultado =
                await service.RegistrarDecisaoAsync(
                    CriarPrincipal(usuario),
                    dados.Id,
                    1,
                    "confirmar"
                );

            Assert.True(
                resultado.Sucesso,
                resultado.Motivo
            );

            return dados;
        }

        private static async Task RevogarHistoricoAsync(
            string usuario,
            long id
        )
        {
            await using var context =
                CriarContextoConfirmacao();

            var service =
                CriarServicoConfirmacao(context);

            var resultado =
                await service.RegistrarDecisaoAsync(
                    CriarPrincipal(usuario),
                    id,
                    2,
                    "revogar",
                    "Revogacao de teste do historico"
                );

            Assert.True(
                resultado.Sucesso,
                resultado.Motivo
            );
        }

        // ====================================================
        // T18 - Historico e tipos de lancamento
        // ====================================================

        [Ci024MySqlFact]
        public async Task T18_DeveConsultarHistoricoNoMySql()
        {
            string usuario =
                CriarUsuarioHistorico("t18");

            try
            {
                var dados =
                    await PrepararDadosAsync(usuario);

                await using var context =
                    CriarContextoConfirmacao();

                var resultado =
                    await ConsultarHistoricoMySqlAsync(
                        context,
                        usuario
                    );

                Assert.Equal(
                    2,
                    resultado.TotalRegistros
                );

                Assert.Equal(
                    new[] { dados.ItemA, dados.ItemB }
                        .OrderBy(x => x),

                    resultado.Registros
                        .Select(r => r.ItemId)
                        .OrderBy(x => x)
                );

                // Valida os tipos reais encontrados
                // no banco principal.

                var itemA =
                    await context.ItensLancamento

                        .Include(i => i.Lancamento)

                        .SingleAsync(i =>
                            i.Id == dados.ItemA
                        );

                var itemB =
                    await context.ItensLancamento

                        .Include(i => i.Lancamento)

                        .SingleAsync(i =>
                            i.Id == dados.ItemB
                        );

                itemA.Lancamento!.Tipo = "despesa";

                itemB.Lancamento!.Tipo = "Receita";

                await context.SaveChangesAsync();

                context.ChangeTracker.Clear();

                resultado =
                    await ConsultarHistoricoMySqlAsync(
                        context,
                        usuario
                    );

                var registro =
                    Assert.Single(resultado.Registros);

                Assert.Equal(
                    dados.ItemA,
                    registro.ItemId
                );

                Assert.Empty(
                    context.ChangeTracker.Entries()
                );
            }
            finally
            {
                await LimparAsync(usuario);
            }
        }

        // ====================================================
        // T19 - Isolamento e titularidade
        // ====================================================

        [Ci024MySqlFact]
        public async Task T19_DeveIsolarHistoricoPorUsuario()
        {
            string prefixo =
                CriarUsuarioHistorico("t19");

            // UIDs diferentes somente pela caixa.

            string usuarioA = prefixo + "-a";
            string usuarioB = prefixo + "-A";

            try
            {
                var dadosA =
                    await PrepararDadosAsync(usuarioA);

                var dadosB =
                    await PrepararDadosAsync(usuarioB);

                await using var context =
                    CriarContexto();

                var resultadoA =
                    await ConsultarHistoricoMySqlAsync(
                        context,
                        usuarioA
                    );

                var resultadoB =
                    await ConsultarHistoricoMySqlAsync(
                        context,
                        usuarioB
                    );

                Assert.Equal(
                    2,
                    resultadoA.TotalRegistros
                );

                Assert.Equal(
                    2,
                    resultadoB.TotalRegistros
                );

                Assert.All(
                    resultadoA.Registros,
                    r => Assert.Equal(
                        usuarioA,
                        r.UsuarioId
                    )
                );

                Assert.Equal(
                    new[] { dadosA.ItemA, dadosA.ItemB }
                        .OrderBy(x => x),

                    resultadoA.Registros
                        .Select(r => r.ItemId)
                        .OrderBy(x => x)
                );

                Assert.Equal(
                    new[] { dadosB.ItemA, dadosB.ItemB }
                        .OrderBy(x => x),

                    resultadoB.Registros
                        .Select(r => r.ItemId)
                        .OrderBy(x => x)
                );

                // Titularidade inconsistente.
                // Item A passa a pertencer ao usuario B,
                // mas seu lancamento permanece em A.

                var item =
                    await context.ItensLancamento

                        .SingleAsync(i =>
                            i.Id == dadosA.ItemA
                        );

                item.UsuarioId = usuarioB;

                await context.SaveChangesAsync();

                context.ChangeTracker.Clear();

                resultadoA =
                    await ConsultarHistoricoMySqlAsync(
                        context,
                        usuarioA
                    );

                resultadoB =
                    await ConsultarHistoricoMySqlAsync(
                        context,
                        usuarioB
                    );

                Assert.Equal(
                    dadosA.ItemB,

                    Assert.Single(
                        resultadoA.Registros
                    ).ItemId
                );

                Assert.Equal(
                    2,
                    resultadoB.TotalRegistros
                );
            }
            finally
            {
                try
                {
                    await LimparAsync(usuarioA);
                }
                finally
                {
                    await LimparAsync(usuarioB);
                }
            }
        }

        // ====================================================
        // T20 - Collation e identidade comercial
        // ====================================================

        [Ci024MySqlFact]
        public async Task T20_DeveRespeitarIdentificadorExato()
        {
            string usuario =
                CriarUsuarioHistorico("t20");

            try
            {
                var dados =
                    await PrepararDadosAsync(usuario);

                await using var context =
                    CriarContexto();

                var item =
                    await context.ItensLancamento

                        .SingleAsync(i =>
                            i.Id == dados.ItemA
                        );

                item.CodigoProduto = "ABC123";

                item.IdentificadorProduto =
                    $"{CnpjA}:ABC123";

                await context.SaveChangesAsync();

                context.ChangeTracker.Clear();

                string identificadorIncorreto =
                    $"{CnpjA}:abc123";

                // Confirma o comportamento da collation
                // case-insensitive da coluna atual.

                int encontrados =
                    await context.ItensLancamento

                        .CountAsync(i =>
                            i.UsuarioId == usuario

                            && i.IdentificadorProduto ==
                                identificadorIncorreto
                        );

                Assert.Equal(1, encontrados);

                // A defesa ordinal do servico deve
                // excluir esse resultado.

                var incorreto =
                    await ConsultarHistoricoMySqlAsync(
                        context,

                        usuario,

                        CriarFiltroHistoricoMySql(
                            identificador:
                                identificadorIncorreto
                        )
                    );

                Assert.Empty(incorreto.Registros);

                var correto =
                    await ConsultarHistoricoMySqlAsync(
                        context,

                        usuario,

                        CriarFiltroHistoricoMySql(
                            identificador:
                                $"{CnpjA}:ABC123"
                        )
                    );

                Assert.Equal(
                    dados.ItemA,

                    Assert.Single(
                        correto.Registros
                    ).ItemId
                );
            }
            finally
            {
                await LimparAsync(usuario);
            }
        }

        // ====================================================
        // T21 - Confirmacao auditada
        // ====================================================

        [Ci024MySqlFact]
        public async Task T21_DeveConsultarConfirmacaoAuditada()
        {
            string usuario =
                CriarUsuarioHistorico("t21");

            try
            {
                var dados =
                    await PrepararHistoricoConfirmadoAsync(
                        usuario
                    );

                await using var context =
                    CriarContextoConfirmacao();

                var historico =
                    await ConsultarHistoricoMySqlAsync(
                        context,
                        usuario
                    );

                var resultado =
                    await ConsultarEquivalenciasMySqlAsync(
                        context,
                        usuario,
                        historico
                    );

                var confirmacao =
                    Assert.Single(
                        resultado.Confirmacoes
                    );

                Assert.Equal(
                    dados.Id,
                    confirmacao.EquivalenciaId
                );

                Assert.Equal(
                    2L,
                    confirmacao.Versao
                );

                Assert.Equal(
                    usuario,
                    confirmacao.RevisorId
                );

                Assert.Equal(
                    DateTimeKind.Utc,

                    confirmacao
                        .DataConfirmacaoUtc.Kind
                );

                Assert.Equal(
                    $"equivalencia:{dados.Id}:versao:2",

                    confirmacao.Referencia
                );
            }
            finally
            {
                await LimparAsync(usuario);
            }
        }

        // ====================================================
        // T22 - Exclusao da equivalencia revogada
        // ====================================================

        [Ci024MySqlFact]
        public async Task T22_DeveExcluirConfirmacaoRevogada()
        {
            string usuario =
                CriarUsuarioHistorico("t22");

            try
            {
                var dados =
                    await PrepararHistoricoConfirmadoAsync(
                        usuario
                    );

                await RevogarHistoricoAsync(
                    usuario,
                    dados.Id
                );

                await using var context =
                    CriarContextoConfirmacao();

                var historico =
                    await ConsultarHistoricoMySqlAsync(
                        context,
                        usuario
                    );

                var resultado =
                    await ConsultarEquivalenciasMySqlAsync(
                        context,
                        usuario,
                        historico
                    );

                Assert.Empty(
                    resultado.Confirmacoes
                );
            }
            finally
            {
                await LimparAsync(usuario);
            }
        }

        // ====================================================
        // T23 - Consistencia do snapshot RepeatableRead
        // ====================================================

        [Ci024MySqlFact]
        public async Task T23_DeveRespeitarSnapshotRepeatableRead()
        {
            string usuario =
                CriarUsuarioHistorico("t23");

            try
            {
                var dados =
                    await PrepararHistoricoConfirmadoAsync(
                        usuario
                    );

                // Contexto sem estrategia automatica
                // de retry para controlar a transacao.

                await using var leitor =
                    CriarContexto();

                await using (
                    var transacao =
                        await leitor.Database
                            .BeginTransactionAsync(
                                IsolationLevel.RepeatableRead
                            )
                )
                {
                    Assert.Equal(
                        IsolationLevel.RepeatableRead,

                        transacao.GetDbTransaction()
                            .IsolationLevel
                    );

                    var historico =
                        await ConsultarHistoricoMySqlAsync(
                            leitor,
                            usuario
                        );

                    var antes =
                        await ConsultarEquivalenciasMySqlAsync(
                            leitor,
                            usuario,
                            historico
                        );

                    Assert.Single(
                        antes.Confirmacoes
                    );

                    // Outra conexao revoga a confirmacao
                    // enquanto o snapshot esta aberto.

                    await RevogarHistoricoAsync(
                        usuario,
                        dados.Id
                    );

                    var durante =
                        await ConsultarEquivalenciasMySqlAsync(
                            leitor,
                            usuario,
                            historico
                        );

                    // A mesma transacao enxerga a
                    // versao consistente original.

                    Assert.Single(
                        durante.Confirmacoes
                    );

                    await transacao.CommitAsync();
                }

                // Nova transacao deve enxergar
                // a revogacao ja persistida.

                var historicoAtual =
                    await ConsultarHistoricoMySqlAsync(
                        leitor,
                        usuario
                    );

                var depois =
                    await ConsultarEquivalenciasMySqlAsync(
                        leitor,
                        usuario,
                        historicoAtual
                    );

                Assert.Empty(
                    depois.Confirmacoes
                );
            }
            finally
            {
                await LimparAsync(usuario);
            }
        }

        // ====================================================
        // T24 - Evidencia alterada
        // ====================================================

        [Ci024MySqlFact]
        public async Task T24_DeveExcluirEvidenciaAlterada()
        {
            string usuario =
                CriarUsuarioHistorico("t24");

            try
            {
                var dados =
                    await PrepararHistoricoConfirmadoAsync(
                        usuario
                    );

                ResultadoConsultaHistoricoDto historico;

                await using (
                    var context = CriarContexto()
                )
                {
                    historico =
                        await ConsultarHistoricoMySqlAsync(
                            context,
                            usuario
                        );

                    var item =
                        await context.ItensLancamento

                            .SingleAsync(i =>
                                i.Id == dados.ItemA
                            );

                    item.Descricao =
                        "ARROZ KICALDO 1KG";

                    await context.SaveChangesAsync();
                }

                // Mesmo com o historico anterior,
                // as evidencias atuais devem ser
                // revalidadas pelo servico.

                await using var leitor =
                    CriarContextoConfirmacao();

                var resultado =
                    await ConsultarEquivalenciasMySqlAsync(
                        leitor,
                        usuario,
                        historico
                    );

                Assert.Empty(
                    resultado.Confirmacoes
                );
            }
            finally
            {
                await LimparAsync(usuario);
            }
        }

        // ====================================================
        // T25 - Preservacao financeira e fiscal
        // ====================================================

        [Ci024MySqlFact]
        public async Task T25_DevePreservarDadosFiscais()
        {
            string usuario =
                CriarUsuarioHistorico("t25");

            try
            {
                var dados =
                    await PrepararDadosAsync(usuario);

                await using var context =
                    CriarContexto();

                var itemA =
                    await context.ItensLancamento

                        .SingleAsync(i =>
                            i.Id == dados.ItemA
                        );

                itemA.Quantidade = 0.565;

                itemA.Unidade = "kg";

                itemA.Preco = 10.90m;

                itemA.ValorTotal = 6.15m;

                itemA.OrigemValorTotal =
                    "fiscal_extraido";

                itemA.MetodoExtracaoValorTotal =
                    "total_pos_unitario";

                var itemB =
                    await context.ItensLancamento

                        .SingleAsync(i =>
                            i.Id == dados.ItemB
                        );

                // Registro legado sem rastreabilidade.

                itemB.ValorTotal = 12.34m;

                itemB.OrigemValorTotal = null;

                itemB.MetodoExtracaoValorTotal = null;

                await context.SaveChangesAsync();

                context.ChangeTracker.Clear();

                var resultado =
                    await ConsultarHistoricoMySqlAsync(
                        context,
                        usuario
                    );

                Assert.Equal(
                    2,
                    resultado.TotalRegistros
                );

                var fiscal =
                    resultado.Registros.Single(r =>
                        r.ItemId == dados.ItemA
                    );

                Assert.Equal(
                    0.565,
                    fiscal.Quantidade
                );

                Assert.Equal(
                    10.90m,
                    fiscal.PrecoUnitario
                );

                Assert.Equal(
                    6.15m,
                    fiscal.ValorTotal
                );

                Assert.Equal(
                    "fiscal_extraido",
                    fiscal.OrigemValor
                );

                Assert.Equal(
                    "total_pos_unitario",
                    fiscal.MetodoExtracao
                );

                Assert.False(
                    fiscal.QuantidadeRefereEmbalagem
                );

                var legado =
                    resultado.Registros.Single(r =>
                        r.ItemId == dados.ItemB
                    );

                Assert.Equal(
                    12.34m,
                    legado.ValorTotal
                );

                Assert.Null(legado.OrigemValor);

                Assert.Null(legado.MetodoExtracao);
            }
            finally
            {
                await LimparAsync(usuario);
            }
        }
    }
}
