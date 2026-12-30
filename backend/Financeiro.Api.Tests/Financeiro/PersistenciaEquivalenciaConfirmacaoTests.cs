using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.EntityFrameworkCore;

using Financeiro.Api.Models;
using FinanceiroApi.Data;
using FinanceiroApi.Services;

using global::Financeiro.Api.Tests.Infrastructure;

using Xunit;

namespace Financeiro.Api.Tests.Financeiro
{
    public partial class PersistenciaEquivalenciaTests
    {
        // ====================================================
        // CI-024.06.04 - Testes da confirmacao integrada
        // ====================================================

        private static DbContextOptions<AppDbContext>
            CriarOpcoesConfirmacao()
        {
            return new DbContextOptionsBuilder<AppDbContext>()
                .UseInMemoryDatabase(
                    Guid.NewGuid().ToString()
                )
                .Options;
        }


        private static ResultadoMotorEquivalencia
            MotorAprovado()
        {
            return new ResultadoMotorEquivalencia(
                true,
                null,
                "1.0.0"
            );
        }


        private static async Task VerificarPendenteAsync(
            AppDbContext context,
            long id
        )
        {
            var equivalencia =
                await context.EquivalenciasProdutos
                    .AsNoTracking()
                    .SingleAsync(e => e.Id == id);

            Assert.Equal(
                "pendente",
                equivalencia.Status
            );

            Assert.Equal(1L, equivalencia.Versao);

            Assert.Null(equivalencia.DataConfirmacaoUtc);
            Assert.Null(equivalencia.VersaoMotor);
            Assert.Null(equivalencia.RevisorId);

            var eventos =
                await context.EquivalenciasProdutosHistorico
                    .AsNoTracking()
                    .Where(e => e.EquivalenciaProdutoId == id)
                    .ToListAsync();

            Assert.Single(eventos);

            Assert.Equal("criar", eventos[0].Acao);
        }


        // ====================================================
        // 1. Confirmacao aprovada pelo motor
        // ====================================================

        [Fact]
        public async Task Confirmacao_DeveConfirmarComAuditoria()
        {
            using var context = await CriarContextoAsync();

            int chamadasMotor = 0;

            var motor = new MotorEquivalenciaSimulado(
                (a, b, _) =>
                {
                    chamadasMotor++;

                    Assert.Equal("ARROZ KICALDO 5KG", a);
                    Assert.Equal("ARROZ KICALDO 5KG", b);

                    return Task.FromResult(MotorAprovado());
                }
            );

            var service = CriarServico(context, motor);

            long id = await CriarEquivalenciaAsync(service);

            var resultado =
                await service.RegistrarDecisaoAsync(
                    CriarPrincipal(),
                    id,
                    1,
                    "confirmar"
                );

            Assert.True(resultado.Sucesso);
            Assert.Equal("atualizado", resultado.Status);
            Assert.Equal("confirmada", resultado.StatusEquivalencia);

            Assert.Equal(1, chamadasMotor);

            var equivalencia =
                await context.EquivalenciasProdutos
                    .AsNoTracking()
                    .SingleAsync(e => e.Id == id);

            Assert.Equal("confirmada", equivalencia.Status);
            Assert.Equal(2L, equivalencia.Versao);
            Assert.Equal(UsuarioA, equivalencia.RevisorId);
            Assert.Equal("1.0.0", equivalencia.VersaoMotor);
            Assert.Equal("revisao_manual", equivalencia.Metodo);

            Assert.NotNull(equivalencia.DataConfirmacaoUtc);

            Assert.Equal(
                equivalencia.DataDecisaoUtc,
                equivalencia.DataConfirmacaoUtc
            );

            Assert.Equal(
                $"equivalencia:{id}:versao:2",
                equivalencia.Referencia
            );

            var eventos =
                await context.EquivalenciasProdutosHistorico
                    .AsNoTracking()
                    .Where(e => e.EquivalenciaProdutoId == id)
                    .OrderBy(e => e.VersaoEquivalencia)
                    .ToListAsync();

            Assert.Equal(2, eventos.Count);

            Assert.Equal("criar", eventos[0].Acao);

            var confirmacao = eventos[1];

            Assert.Equal("confirmar", confirmacao.Acao);
            Assert.Equal("pendente", confirmacao.StatusAnterior);
            Assert.Equal("confirmada", confirmacao.StatusNovo);
            Assert.Equal(2L, confirmacao.VersaoEquivalencia);
            Assert.Equal("1.0.0", confirmacao.VersaoMotor);
            Assert.Equal(UsuarioA, confirmacao.RevisorId);

            Assert.Equal(
                equivalencia.Referencia,
                confirmacao.Referencia
            );
        }


        // ====================================================
        // 2. Rejeicao e falhas do motor
        // ====================================================

        [Theory]
        [InlineData(
            false,
            "motor_produtos_incompativeis",
            null,
            "motor_produtos_incompativeis"
        )]
        [InlineData(
            false,
            "motor_indisponivel",
            null,
            "motor_indisponivel"
        )]
        [InlineData(
            false,
            "motor_timeout",
            null,
            "motor_timeout"
        )]
        [InlineData(
            false,
            "motor_resposta_invalida",
            null,
            "motor_resposta_invalida"
        )]
        [InlineData(
            true,
            null,
            "2.0.0",
            "motor_versao_incompativel"
        )]
        [InlineData(
            true,
            null,
            null,
            "motor_versao_incompativel"
        )]
        public async Task Confirmacao_DeveBloquearFalhasMotor(
            bool podeConfirmar,
            string? motivo,
            string? versaoMotor,
            string motivoEsperado
        )
        {
            using var context = await CriarContextoAsync();

            var motor = new MotorEquivalenciaSimulado(
                (_, _, _) => Task.FromResult(
                    new ResultadoMotorEquivalencia(
                        podeConfirmar,
                        motivo,
                        versaoMotor
                    )
                )
            );

            var service = CriarServico(context, motor);

            long id = await CriarEquivalenciaAsync(service);

            var resultado =
                await service.RegistrarDecisaoAsync(
                    CriarPrincipal(),
                    id,
                    1,
                    "confirmar"
                );

            Assert.False(resultado.Sucesso);

            Assert.Equal("revisao", resultado.Status);

            Assert.Equal(
                motivoEsperado,
                resultado.Motivo
            );

            await VerificarPendenteAsync(context, id);
        }


        // ====================================================
        // 3. Alteracao das evidencias comerciais
        // ====================================================

        private static async Task AlterarEvidenciaAsync(
            AppDbContext context,
            string alteracao
        )
        {
            var item =
                await context.ItensLancamento
                    .SingleAsync(i => i.Id == 2);

            switch (alteracao)
            {
                case "descricao":

                    item.Descricao =
                        "ARROZ KICALDO 1KG";

                    break;

                case "identificador":

                    item.CodigoProduto = "00999";

                    item.IdentificadorProduto =
                        $"{CnpjB}:00999";

                    break;

                case "rastreabilidade":

                    item.OrigemValorTotal = null;
                    item.MetodoExtracaoValorTotal = null;

                    break;

                case "exclusao":

                    context.ItensLancamento.Remove(item);

                    break;

                default:

                    throw new InvalidOperationException(
                        "Alteracao de teste desconhecida."
                    );
            }

            await context.SaveChangesAsync();
        }


        // ====================================================
        // 4. Evidencia alterada antes de consultar o motor
        // ====================================================

        [Theory]
        [InlineData("descricao")]
        [InlineData("identificador")]
        [InlineData("rastreabilidade")]
        public async Task
            Confirmacao_DeveBloquearAlteracaoAnterior(
                string alteracao
            )
        {
            var options = CriarOpcoesConfirmacao();

            using var context =
                await CriarContextoAsync(options);

            var motor = new MotorEquivalenciaSimulado(
                (_, _, _) => throw new InvalidOperationException(
                    "O motor nao deveria ser chamado."
                )
            );

            var service = CriarServico(context, motor);

            long id = await CriarEquivalenciaAsync(service);

            using (var outroContexto =
                new AppDbContext(options))
            {
                await AlterarEvidenciaAsync(
                    outroContexto,
                    alteracao
                );
            }

            var resultado =
                await service.RegistrarDecisaoAsync(
                    CriarPrincipal(),
                    id,
                    1,
                    "confirmar"
                );

            Assert.False(resultado.Sucesso);

            Assert.Equal("revisao", resultado.Status);

            Assert.Equal(
                "evidencia_alterada_ou_indisponivel",
                resultado.Motivo
            );

            await VerificarPendenteAsync(context, id);
        }


        // ====================================================
        // 5. Evidencia alterada durante a consulta ao motor
        // ====================================================

        [Theory]
        [InlineData("descricao")]
        [InlineData("identificador")]
        [InlineData("rastreabilidade")]
        [InlineData("exclusao")]
        public async Task
            Confirmacao_DeveBloquearAlteracaoDuranteMotor(
                string alteracao
            )
        {
            var options = CriarOpcoesConfirmacao();

            using var context =
                await CriarContextoAsync(options);

            int chamadasMotor = 0;

            var motor = new MotorEquivalenciaSimulado(
                async (_, _, _) =>
                {
                    chamadasMotor++;

                    using var outroContexto =
                        new AppDbContext(options);

                    await AlterarEvidenciaAsync(
                        outroContexto,
                        alteracao
                    );

                    return MotorAprovado();
                }
            );

            var service = CriarServico(context, motor);

            long id = await CriarEquivalenciaAsync(service);

            var resultado =
                await service.RegistrarDecisaoAsync(
                    CriarPrincipal(),
                    id,
                    1,
                    "confirmar"
                );

            Assert.False(resultado.Sucesso);

            Assert.Equal("revisao", resultado.Status);

            Assert.Equal(
                "evidencia_alterada_ou_indisponivel",
                resultado.Motivo
            );

            Assert.Equal(1, chamadasMotor);

            await VerificarPendenteAsync(context, id);
        }


        // ====================================================
        // 6. Decisao concorrente durante a consulta
        // ====================================================

        [Fact]
        public async Task
            Confirmacao_DeveBloquearDecisaoConcorrente()
        {
            var options = CriarOpcoesConfirmacao();

            using var context =
                await CriarContextoAsync(options);

            long id = await CriarEquivalenciaAsync(
                CriarServico(context)
            );

            var motor = new MotorEquivalenciaSimulado(
                async (_, _, _) =>
                {
                    using var outroContexto =
                        new AppDbContext(options);

                    var outroServico =
                        CriarServico(outroContexto);

                    var rejeicao =
                        await outroServico.RegistrarDecisaoAsync(
                            CriarPrincipal(),
                            id,
                            1,
                            "rejeitar",
                            "Decisao concorrente simulada"
                        );

                    Assert.True(rejeicao.Sucesso);

                    return MotorAprovado();
                }
            );

            var service = CriarServico(context, motor);

            var resultado =
                await service.RegistrarDecisaoAsync(
                    CriarPrincipal(),
                    id,
                    1,
                    "confirmar"
                );

            Assert.False(resultado.Sucesso);
            Assert.Equal("conflito", resultado.Status);

            Assert.Equal(
                "versao_desatualizada",
                resultado.Motivo
            );

            var equivalencia =
                await context.EquivalenciasProdutos
                    .AsNoTracking()
                    .SingleAsync(e => e.Id == id);

            Assert.Equal("rejeitada", equivalencia.Status);
            Assert.Equal(2L, equivalencia.Versao);

            Assert.Null(equivalencia.DataConfirmacaoUtc);
            Assert.Null(equivalencia.VersaoMotor);

            var eventos =
                await context.EquivalenciasProdutosHistorico
                    .AsNoTracking()
                    .Where(e => e.EquivalenciaProdutoId == id)
                    .ToListAsync();

            Assert.Equal(2, eventos.Count);

            Assert.DoesNotContain(
                eventos,
                e => e.Acao == "confirmar"
            );
        }


        // ====================================================
        // 7. Isolamento entre usuarios
        // ====================================================

        [Fact]
        public async Task
            Confirmacao_DeveBloquearOutroUsuario()
        {
            using var context = await CriarContextoAsync();

            var motor = new MotorEquivalenciaSimulado(
                (_, _, _) => throw new InvalidOperationException(
                    "O motor nao deveria ser chamado."
                )
            );

            var service = CriarServico(context, motor);

            long id = await CriarEquivalenciaAsync(service);

            var resultado =
                await service.RegistrarDecisaoAsync(
                    CriarPrincipal(UsuarioB),
                    id,
                    1,
                    "confirmar"
                );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "nao_encontrado",
                resultado.Status
            );

            await VerificarPendenteAsync(context, id);
        }


        // ====================================================
        // 8. Versao desatualizada antes da avaliacao
        // ====================================================

        [Fact]
        public async Task
            Confirmacao_DeveBloquearVersaoDesatualizada()
        {
            using var context = await CriarContextoAsync();

            var motor = new MotorEquivalenciaSimulado(
                (_, _, _) => throw new InvalidOperationException(
                    "O motor nao deveria ser chamado."
                )
            );

            var service = CriarServico(context, motor);

            long id = await CriarEquivalenciaAsync(service);

            var resultado =
                await service.RegistrarDecisaoAsync(
                    CriarPrincipal(),
                    id,
                    2,
                    "confirmar"
                );

            Assert.False(resultado.Sucesso);

            Assert.Equal("conflito", resultado.Status);

            Assert.Equal(
                "versao_desatualizada",
                resultado.Motivo
            );

            await VerificarPendenteAsync(context, id);
        }


        // ====================================================
        // 9. Revogacao da equivalencia confirmada
        // ====================================================

        [Fact]
        public async Task
            Confirmacao_DevePermitirRevogacaoAuditada()
        {
            using var context = await CriarContextoAsync();

            int chamadasMotor = 0;

            var motor = new MotorEquivalenciaSimulado(
                (_, _, _) =>
                {
                    chamadasMotor++;

                    return Task.FromResult(
                        MotorAprovado()
                    );
                }
            );

            var service = CriarServico(context, motor);

            long id = await CriarEquivalenciaAsync(service);

            var confirmacao =
                await service.RegistrarDecisaoAsync(
                    CriarPrincipal(),
                    id,
                    1,
                    "confirmar"
                );

            Assert.True(confirmacao.Sucesso);

            var revogacao =
                await service.RegistrarDecisaoAsync(
                    CriarPrincipal(),
                    id,
                    2,
                    "revogar",
                    "Equivalencia revisada pelo usuario"
                );

            Assert.True(revogacao.Sucesso);

            Assert.Equal(1, chamadasMotor);

            var equivalencia =
                await context.EquivalenciasProdutos
                    .AsNoTracking()
                    .SingleAsync(e => e.Id == id);

            Assert.Equal("revogada", equivalencia.Status);

            Assert.Equal(3L, equivalencia.Versao);

            Assert.Null(equivalencia.DataConfirmacaoUtc);
            Assert.Null(equivalencia.VersaoMotor);

            var eventos =
                await context.EquivalenciasProdutosHistorico
                    .AsNoTracking()
                    .Where(e => e.EquivalenciaProdutoId == id)
                    .OrderBy(e => e.VersaoEquivalencia)
                    .ToListAsync();

            Assert.Equal(3, eventos.Count);

            Assert.Equal("confirmar", eventos[1].Acao);
            Assert.Equal("1.0.0", eventos[1].VersaoMotor);

            Assert.Equal("revogar", eventos[2].Acao);
            Assert.Null(eventos[2].VersaoMotor);
        }


        // ====================================================
        // 10. Cancelamento durante a avaliacao
        // ====================================================

        [Fact]
        public async Task
            Confirmacao_DevePreservarCancelamento()
        {
            using var context = await CriarContextoAsync();

            using var cancelamento =
                new CancellationTokenSource();

            var motor = new MotorEquivalenciaSimulado(
                (_, _, token) =>
                {
                    cancelamento.Cancel();

                    token.ThrowIfCancellationRequested();

                    return Task.FromResult(
                        MotorAprovado()
                    );
                }
            );

            var service = CriarServico(context, motor);

            long id = await CriarEquivalenciaAsync(service);

            await Assert.ThrowsAnyAsync
                <OperationCanceledException>(
                    () => service.RegistrarDecisaoAsync(
                        CriarPrincipal(),
                        id,
                        1,
                        "confirmar",
                        cancellationToken:
                            cancelamento.Token
                    )
                );

            await VerificarPendenteAsync(context, id);
        }
    }
}