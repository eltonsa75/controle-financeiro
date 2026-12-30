using System;
using System.Data;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;

using MySqlConnector;

using FinanceiroApi.Data;
using FinanceiroApi.Services;

using global::Financeiro.Api.Tests.Infrastructure;

using Xunit;

namespace Financeiro.Api.Tests.Financeiro
{
    public partial class PersistenciaEquivalenciaMySqlTests
    {
        // ====================================================
        // CI-024.06.04 - Confirmacao integrada no MySQL
        // ====================================================

        private static AppDbContext CriarContextoConfirmacao(
            SaveChangesInterceptor? interceptor = null
        )
        {
            string conexao = ObterConexao();

            var builder =
                new DbContextOptionsBuilder<AppDbContext>()
                    .UseMySql(
                        conexao,
                        ServerVersion.AutoDetect(conexao),
                        mysql =>
                        {
                            mysql.EnableRetryOnFailure(
                                maxRetryCount: 5,
                                maxRetryDelay:
                                    TimeSpan.FromSeconds(10),
                                errorNumbersToAdd: null
                            );
                        }
                    );

            if (interceptor is not null)
            {
                builder.AddInterceptors(interceptor);
            }

            return new AppDbContext(builder.Options);
        }


        private static ResultadoMotorEquivalencia
            ResultadoMotorAprovado()
        {
            return new ResultadoMotorEquivalencia(
                true,
                null,
                "1.0.0"
            );
        }


        private static MotorEquivalenciaSimulado
            CriarMotorAprovado()
        {
            return new MotorEquivalenciaSimulado(
                (_, _, _) => Task.FromResult(
                    ResultadoMotorAprovado()
                )
            );
        }


        private static PersistenciaEquivalenciaService
            CriarServicoConfirmacao(
                AppDbContext context,
                IMotorEquivalenciaService? motor = null
            )
        {
            return new PersistenciaEquivalenciaService(
                context,
                new AutorizacaoEquivalenciaService(context),
                motor ?? CriarMotorAprovado()
            );
        }


        // ====================================================
        // Preparacao da equivalencia pendente
        // ====================================================

        private static async Task<(
            long Id,
            int ItemA,
            int ItemB
        )> PrepararConfirmacaoAsync(
            string usuario
        )
        {
            var dados =
                await PrepararDadosAsync(usuario);

            await using var context =
                CriarContextoConfirmacao();

            var service =
                CriarServicoConfirmacao(context);

            var resultado =
                await service.CriarPendenteAsync(
                    CriarPrincipal(usuario),
                    dados.ItemA,
                    dados.ItemB
                );

            Assert.True(resultado.Sucesso);

            Assert.NotNull(resultado.EquivalenciaId);

            return (
                resultado.EquivalenciaId.Value,
                dados.ItemA,
                dados.ItemB
            );
        }


        // ====================================================
        // Verificacao independente do estado persistido
        // ====================================================

        private static async Task VerificarEstadoAsync(
            string usuario,
            long id,
            bool confirmada
        )
        {
            await using var context = CriarContexto();

            var equivalencia =
                await context.EquivalenciasProdutos
                    .AsNoTracking()
                    .SingleAsync(
                        e => e.Id == id
                            && e.UsuarioId == usuario
                    );

            Assert.Equal(
                confirmada ? "confirmada" : "pendente",
                equivalencia.Status
            );

            Assert.Equal(
                confirmada ? 2L : 1L,
                equivalencia.Versao
            );

            var eventos =
                await context.EquivalenciasProdutosHistorico
                    .AsNoTracking()
                    .Where(
                        e => e.EquivalenciaProdutoId == id
                            && e.UsuarioId == usuario
                    )
                    .OrderBy(e => e.VersaoEquivalencia)
                    .ToListAsync();

            Assert.Equal(
                confirmada ? 2 : 1,
                eventos.Count
            );

            Assert.Equal("criar", eventos[0].Acao);

            if (confirmada)
            {
                Assert.NotNull(
                    equivalencia.DataConfirmacaoUtc
                );

                Assert.Equal(
                    "1.0.0",
                    equivalencia.VersaoMotor
                );

                Assert.Equal(
                    usuario,
                    equivalencia.RevisorId
                );

                Assert.Equal(
                    "confirmar",
                    eventos[1].Acao
                );

                Assert.Equal(
                    "confirmada",
                    eventos[1].StatusNovo
                );

                Assert.Equal(
                    2L,
                    eventos[1].VersaoEquivalencia
                );

                Assert.Equal(
                    "1.0.0",
                    eventos[1].VersaoMotor
                );

                Assert.Equal(
                    equivalencia.Referencia,
                    eventos[1].Referencia
                );
            }
            else
            {
                Assert.Null(
                    equivalencia.DataConfirmacaoUtc
                );

                Assert.Null(equivalencia.VersaoMotor);
                Assert.Null(equivalencia.RevisorId);
            }
        }


        // ====================================================
        // T09 - Confirmacao e auditoria no MySQL real
        // ====================================================

        [Ci024MySqlFact]
        public async Task
            T09_DeveConfirmarEquivalenciaNoMySql()
        {
            string usuario =
                "ci024-t09-" +
                Guid.NewGuid().ToString("N");

            try
            {
                var dados =
                    await PrepararConfirmacaoAsync(usuario);

                await using (
                    var context =
                        CriarContextoConfirmacao()
                )
                {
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
                }

                await VerificarEstadoAsync(
                    usuario,
                    dados.Id,
                    confirmada: true
                );
            }
            finally
            {
                await LimparAsync(usuario);
            }
        }


        // ====================================================
        // T10 - Rollback quando a auditoria falhar
        // ====================================================

        [Ci024MySqlFact]
        public async Task
            T10_DeveReverterConfirmacaoQuandoAuditoriaFalhar()
        {
            string usuario =
                "ci024-t10-falha-" +
                Guid.NewGuid().ToString("N");

            try
            {
                var dados =
                    await PrepararConfirmacaoAsync(usuario);

                await using (
                    var context =
                        CriarContextoConfirmacao()
                )
                {
                    var service =
                        CriarServicoConfirmacao(context);

                    var exception =
                        await Assert.ThrowsAsync<DbUpdateException>(
                            () => service.RegistrarDecisaoAsync(
                                CriarPrincipal(usuario),
                                dados.Id,
                                1,
                                "confirmar"
                            )
                        );

                    var mysql =
                        Assert.IsType<MySqlException>(
                            exception.InnerException
                        );

                    Assert.Equal(1644, mysql.Number);

                    Assert.Contains(
                        "CI024_T10_FALHA_AUDITORIA",
                        mysql.Message
                    );
                }

                await VerificarEstadoAsync(
                    usuario,
                    dados.Id,
                    confirmada: false
                );

                await using var verificacao =
                    CriarContexto();

                Assert.Equal(
                    2,
                    await verificacao.ItensLancamento
                        .CountAsync(
                            i => i.UsuarioId == usuario
                        )
                );
            }
            finally
            {
                await LimparAsync(usuario);
            }
        }


        // ====================================================
        // T11 - Duas confirmacoes concorrentes
        // ====================================================

        [Ci024MySqlFact]
        public async Task
            T11_DevePersistirSomenteUmaConfirmacaoConcorrente()
        {
            string usuario =
                "ci024-t11-" +
                Guid.NewGuid().ToString("N");

            try
            {
                var dados =
                    await PrepararConfirmacaoAsync(usuario);

                int participantes = 0;

                var liberacao =
                    new TaskCompletionSource<bool>(
                        TaskCreationOptions
                            .RunContinuationsAsynchronously
                    );

                var motor = new MotorEquivalenciaSimulado(
                    async (_, _, token) =>
                    {
                        if (Interlocked.Increment(
                            ref participantes
                        ) == 2)
                        {
                            liberacao.TrySetResult(true);
                        }

                        await liberacao.Task.WaitAsync(
                            TimeSpan.FromSeconds(20),
                            token
                        );

                        return ResultadoMotorAprovado();
                    }
                );

                await using var contextoA =
                    CriarContextoConfirmacao();

                await using var contextoB =
                    CriarContextoConfirmacao();

                var serviceA =
                    CriarServicoConfirmacao(
                        contextoA,
                        motor
                    );

                var serviceB =
                    CriarServicoConfirmacao(
                        contextoB,
                        motor
                    );

                var tarefaA =
                    serviceA.RegistrarDecisaoAsync(
                        CriarPrincipal(usuario),
                        dados.Id,
                        1,
                        "confirmar"
                    );

                var tarefaB =
                    serviceB.RegistrarDecisaoAsync(
                        CriarPrincipal(usuario),
                        dados.Id,
                        1,
                        "confirmar"
                    );

                var resultados =
                    await Task.WhenAll(
                        tarefaA,
                        tarefaB
                    );

                Assert.Equal(2, participantes);

                Assert.Single(
                    resultados.Where(r => r.Sucesso)
                );

                var perdedor = Assert.Single(
                    resultados.Where(r => !r.Sucesso)
                );

                Assert.Equal(
                    "conflito",
                    perdedor.Status
                );

                await VerificarEstadoAsync(
                    usuario,
                    dados.Id,
                    confirmada: true
                );
            }
            finally
            {
                await LimparAsync(usuario);
            }
        }


        // ====================================================
        // T12 - Alteracao do produto durante a avaliacao
        // ====================================================

        [Ci024MySqlFact]
        public async Task
            T12_DeveBloquearEvidenciaAlteradaDuranteMotor()
        {
            string usuario =
                "ci024-t12-" +
                Guid.NewGuid().ToString("N");

            try
            {
                var dados =
                    await PrepararConfirmacaoAsync(usuario);

                var motor = new MotorEquivalenciaSimulado(
                    async (_, _, token) =>
                    {
                        await using var outroContexto =
                            CriarContexto();

                        var item =
                            await outroContexto.ItensLancamento
                                .SingleAsync(
                                    i => i.Id == dados.ItemB
                                        && i.UsuarioId == usuario,
                                    token
                                );

                        item.Descricao = "ARROZ KICALDO 1KG";

                        await outroContexto.SaveChangesAsync(
                            token
                        );

                        return ResultadoMotorAprovado();
                    }
                );

                await using var context =
                    CriarContextoConfirmacao();

                var service =
                    CriarServicoConfirmacao(
                        context,
                        motor
                    );

                var resultado =
                    await service.RegistrarDecisaoAsync(
                        CriarPrincipal(usuario),
                        dados.Id,
                        1,
                        "confirmar"
                    );

                Assert.False(resultado.Sucesso);

                Assert.Equal("revisao", resultado.Status);

                Assert.Equal(
                    "evidencia_alterada_ou_indisponivel",
                    resultado.Motivo
                );

                await VerificarEstadoAsync(
                    usuario,
                    dados.Id,
                    confirmada: false
                );
            }
            finally
            {
                await LimparAsync(usuario);
            }
        }


        // ====================================================
        // T13 - Bloqueio real da evidencia na transacao
        // ====================================================

        [Ci024MySqlFact]
        public async Task
            T13_DeveProtegerEvidenciaNaTransacaoSerializable()
        {
            string usuario =
                "ci024-t13-" +
                Guid.NewGuid().ToString("N");

            try
            {
                var dados =
                    await PrepararConfirmacaoAsync(usuario);

                var interceptor =
                    new VerificadorBloqueioEvidencia(
                        usuario,
                        dados.ItemB
                    );

                await using (
                    var context =
                        CriarContextoConfirmacao(interceptor)
                )
                {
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
                }

                Assert.Equal(
                    1,
                    interceptor.BloqueiosComprovados
                );

                await VerificarEstadoAsync(
                    usuario,
                    dados.Id,
                    confirmada: true
                );

                await using var verificacao =
                    CriarContexto();

                var item =
                    await verificacao.ItensLancamento
                        .AsNoTracking()
                        .SingleAsync(
                            i => i.Id == dados.ItemB
                                && i.UsuarioId == usuario
                        );

                Assert.Equal(
                    "ARROZ KICALDO 5KG",
                    item.Descricao
                );
            }
            finally
            {
                await LimparAsync(usuario);
            }
        }


        // ====================================================
        // Interceptor: tentativa de alterar evidencia bloqueada
        // ====================================================

        private sealed class VerificadorBloqueioEvidencia
            : SaveChangesInterceptor
        {
            private readonly string _usuario;
            private readonly int _itemId;

            public int BloqueiosComprovados
            {
                get;
                private set;
            }

            public VerificadorBloqueioEvidencia(
                string usuario,
                int itemId
            )
            {
                _usuario = usuario;
                _itemId = itemId;
            }

            public override async
                ValueTask<InterceptionResult<int>>
                SavingChangesAsync(
                    DbContextEventData eventData,
                    InterceptionResult<int> result,
                    CancellationToken cancellationToken = default
                )
            {
                var context = eventData.Context;

                Assert.NotNull(context);

                var transacao =
                    context!.Database.CurrentTransaction;

                Assert.NotNull(transacao);

                Assert.Equal(
                    IsolationLevel.Serializable,
                    transacao!.GetDbTransaction()
                        .IsolationLevel
                );

                // Abre uma conexao independente da transacao
                // que esta confirmando a equivalencia.

                await using var conexao =
                    new MySqlConnection(ObterConexao());

                await conexao.OpenAsync(cancellationToken);

                await using (
                    var configuracao =
                        conexao.CreateCommand()
                )
                {
                    configuracao.CommandText =
                        "SET SESSION innodb_lock_wait_timeout = 1";

                    await configuracao.ExecuteNonQueryAsync(
                        cancellationToken
                    );
                }

                await using var cmd =
                    conexao.CreateCommand();

                cmd.CommandTimeout = 10;

                cmd.CommandText = """
                    UPDATE ItensLancamento
                    SET Descricao = @descricao
                    WHERE Id = @itemId
                      AND UsuarioId = @usuario
                    """;

                cmd.Parameters.AddWithValue(
                    "@descricao",
                    "ARROZ KICALDO 1KG"
                );

                cmd.Parameters.AddWithValue(
                    "@itemId",
                    _itemId
                );

                cmd.Parameters.AddWithValue(
                    "@usuario",
                    _usuario
                );

                var exception =
                    await Assert.ThrowsAsync<MySqlException>(
                        () => cmd.ExecuteNonQueryAsync(
                            cancellationToken
                        )
                    );

                // 1205 = Lock wait timeout exceeded.

                Assert.Equal(1205, exception.Number);

                BloqueiosComprovados++;

                return result;
            }
        }
    }
}