
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

using MySqlConnector;
using Xunit;

using FinanceiroApi.Data;
using FinanceiroApi.Services;

namespace Financeiro.Api.Tests.Financeiro
{
    // ========================================================
    // Habilita os testes somente quando a conexao de
    // homologacao estiver explicitamente configurada.
    // ========================================================

    public sealed class Ci024MySqlFactAttribute : FactAttribute
    {
        public Ci024MySqlFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(
                Environment.GetEnvironmentVariable(
                    "CI024_MYSQL_HML_CONNECTION")))
            {
                Skip = "MySQL de homologacao nao configurado.";
            }
        }
    }

    public partial class PersistenciaEquivalenciaMySqlTests
    {
        private const string BancoHomologacao =
            "comprasintelig_ci024_hml";

        private const string CnpjA = "11222333000181";
        private const string CnpjB = "12345678000195";

        // ====================================================
        // 1. Protecao da conexao
        // ====================================================

        private static string ObterConexao()
        {
            string? conexao =
                Environment.GetEnvironmentVariable(
                    "CI024_MYSQL_HML_CONNECTION"
                );

            if (string.IsNullOrWhiteSpace(conexao))
            {
                throw new InvalidOperationException(
                    "Conexao de homologacao nao configurada."
                );
            }

            var builder =
                new MySqlConnectionStringBuilder(conexao);

            if (builder.Server != "127.0.0.1"
                || builder.Port != 3306
                || builder.Database != BancoHomologacao
                || builder.UserID != "ci024_hml_test")
            {
                throw new InvalidOperationException(
                    "Conexao fora do ambiente autorizado."
                );
            }

            builder.Pooling = false;

            return builder.ConnectionString;
        }

        private static AppDbContext CriarContexto(
            SaveChangesInterceptor? interceptor = null
        )
        {
            string conexao = ObterConexao();

            var options =
                new DbContextOptionsBuilder<AppDbContext>()
                    .UseMySql(
                        conexao,
                        ServerVersion.AutoDetect(conexao)
                    );

            if (interceptor is not null)
            {
                options.AddInterceptors(interceptor);
            }

            return new AppDbContext(options.Options);
        }

        private static PersistenciaEquivalenciaService
         CriarServico(AppDbContext context)
        {
            return new PersistenciaEquivalenciaService(
                context,
                new AutorizacaoEquivalenciaService(context),
                new global::Financeiro.Api.Tests.Infrastructure
                    .MotorEquivalenciaSimulado()
            );
        }

        private static ClaimsPrincipal CriarPrincipal(
            string usuario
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
                    "TesteMySqlJWT"
                )
            );
        }

        // ====================================================
        // 2. Criacao dos dados ficticios
        // ====================================================

        private static async Task<(int ItemA, int ItemB)>
            PrepararDadosAsync(string usuario)
        {
            await using var conexao =
                new MySqlConnection(ObterConexao());

            await conexao.OpenAsync();

            int categoriaId;

            await using (
                var cmd = conexao.CreateCommand()
            )
            {
                cmd.CommandText = """
                    INSERT INTO Categorias
                    (Nome, MetaMensal, UsuarioId, Ordem)
                    VALUES
                    ('CI024 TESTE', 0, @usuario, 1)
                    """;

                cmd.Parameters.AddWithValue(
                    "@usuario",
                    usuario
                );

                await cmd.ExecuteNonQueryAsync();

                categoriaId = checked(
                    (int)cmd.LastInsertedId
                );
            }

            int itemA = await InserirProdutoAsync(
                conexao,
                usuario,
                categoriaId,
                CnpjA
            );

            int itemB = await InserirProdutoAsync(
                conexao,
                usuario,
                categoriaId,
                CnpjB
            );

            return (itemA, itemB);
        }

        private static async Task<int> InserirProdutoAsync(
            MySqlConnection conexao,
            string usuario,
            int categoriaId,
            string cnpj
        )
        {
            int lancamentoId;

            await using (
                var cmd = conexao.CreateCommand()
            )
            {
                cmd.CommandText = """
                    INSERT INTO Lancamentos
                    (
                        Descricao,
                        Valor,
                        Tipo,
                        Data,
                        DataEmissao,
                        UsuarioId,
                        CategoriaID,
                        CnpjEmitente
                    )
                    VALUES
                    (
                        'SUPERMERCADO TESTE',
                        -25.90,
                        'Despesa',
                        UTC_TIMESTAMP(6),
                        UTC_TIMESTAMP(6),
                        @usuario,
                        @categoria,
                        @cnpj
                    )
                    """;

                cmd.Parameters.AddWithValue(
                    "@usuario", usuario
                );

                cmd.Parameters.AddWithValue(
                    "@categoria", categoriaId
                );

                cmd.Parameters.AddWithValue(
                    "@cnpj", cnpj
                );

                await cmd.ExecuteNonQueryAsync();

                lancamentoId = checked(
                    (int)cmd.LastInsertedId
                );
            }

            await using (
                var cmd = conexao.CreateCommand()
            )
            {
                cmd.CommandText = """
                    INSERT INTO ItensLancamento
                    (
                        Descricao,
                        Preco,
                        Quantidade,
                        Categoria,
                        Unidade,
                        Comprado,
                        CategoriaId,
                        LancamentoId,
                        UsuarioId,
                        CodigoProduto,
                        DescricaoNormalizada,
                        IdentificadorProduto,
                        ValorTotal,
                        OrigemValorTotal,
                        MetodoExtracaoValorTotal
                    )
                    VALUES
                    (
                        'ARROZ KICALDO 5KG',
                        25.90,
                        1,
                        'Geral',
                        'un',
                        1,
                        @categoria,
                        @lancamento,
                        @usuario,
                        '00123',
                        'ARROZ KICALDO 5KG',
                        @identificador,
                        25.90,
                        'fiscal_extraido',
                        'total_explicito'
                    )
                    """;

                cmd.Parameters.AddWithValue(
                    "@categoria", categoriaId
                );

                cmd.Parameters.AddWithValue(
                    "@lancamento", lancamentoId
                );

                cmd.Parameters.AddWithValue(
                    "@usuario", usuario
                );

                cmd.Parameters.AddWithValue(
                    "@identificador",
                    $"{cnpj}:00123"
                );

                await cmd.ExecuteNonQueryAsync();

                return checked(
                    (int)cmd.LastInsertedId
                );
            }
        }

        // ====================================================
        // 3. Limpeza exclusiva dos dados do teste
        // ====================================================

        private static async Task LimparAsync(
            string usuario
        )
        {
            if (!usuario.StartsWith(
                "ci024-t",
                StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "Usuario de teste invalido."
                );
            }

            await using var conexao =
                new MySqlConnection(ObterConexao());

            await conexao.OpenAsync();

            await using var transacao =
                await conexao.BeginTransactionAsync();

            string[] tabelas =
            {
                "EquivalenciasProdutosHistorico",
                "EquivalenciasProdutos",
                "ItensLancamento",
                "Lancamentos",
                "Categorias"
            };

            foreach (string tabela in tabelas)
            {
                await using var cmd =
                    conexao.CreateCommand();

                cmd.Transaction = transacao;

                cmd.CommandText =
                    $"DELETE FROM `{tabela}` " +
                    "WHERE UsuarioId = @usuario";

                cmd.Parameters.AddWithValue(
                    "@usuario",
                    usuario
                );

                await cmd.ExecuteNonQueryAsync();
            }

            await transacao.CommitAsync();
        }

        // ====================================================
        // T07 - Atomicidade da equivalencia e da auditoria
        // ====================================================

        [Ci024MySqlFact]
        public async Task T07_DeveReverterCriacaoQuandoAuditoriaFalhar()
        {
            string usuario =
                "ci024-t07-falha-" +
                Guid.NewGuid().ToString("N");

            try
            {
                var dados =
                    await PrepararDadosAsync(usuario);

                await using (
                    var context = CriarContexto()
                )
                {
                    var service = CriarServico(context);

                    var exception =
                        await Assert.ThrowsAsync<DbUpdateException>(
                            () => service.CriarPendenteAsync(
                                CriarPrincipal(usuario),
                                dados.ItemA,
                                dados.ItemB
                            )
                        );

                    var mysql =
                        Assert.IsType<MySqlException>(
                            exception.InnerException
                        );

                    Assert.Equal(1644, mysql.Number);

                    Assert.Contains(
                        "CI024_T07_FALHA_AUDITORIA",
                        mysql.Message
                    );
                }

                // Consulta independente para verificar o
                // estado realmente persistido no MySQL.

                await using var verificacao =
                    CriarContexto();

                Assert.Equal(
                    0,
                    await verificacao.EquivalenciasProdutos
                        .CountAsync(
                            e => e.UsuarioId == usuario
                        )
                );

                Assert.Equal(
                    0,
                    await verificacao
                        .EquivalenciasProdutosHistorico
                        .CountAsync(
                            e => e.UsuarioId == usuario
                        )
                );

                // Os produtos de origem continuam existentes.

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
        // T08 - Concorrencia otimista com conexoes reais
        // ====================================================

        [Ci024MySqlFact]
        public async Task T08_DevePersistirSomenteUmaDecisaoConcorrente()
        {
            string usuario =
                "ci024-t08-" +
                Guid.NewGuid().ToString("N");

            try
            {
                var dados =
                    await PrepararDadosAsync(usuario);

                long equivalenciaId;

                await using (
                    var contextoInicial = CriarContexto()
                )
                {
                    var service =
                        CriarServico(contextoInicial);

                    var criacao =
                        await service.CriarPendenteAsync(
                            CriarPrincipal(usuario),
                            dados.ItemA,
                            dados.ItemB
                        );

                    Assert.True(criacao.Sucesso);

                    Assert.NotNull(
                        criacao.EquivalenciaId
                    );

                    equivalenciaId =
                        criacao.EquivalenciaId.Value;
                }

                var barreira =
                    new BarreiraPersistencia();

                await using var contextoA =
                    CriarContexto(barreira);

                await using var contextoB =
                    CriarContexto(barreira);

                var serviceA =
                    CriarServico(contextoA);

                var serviceB =
                    CriarServico(contextoB);

                var tarefaA =
                    serviceA.RegistrarDecisaoAsync(
                        CriarPrincipal(usuario),
                        equivalenciaId,
                        1,
                        "rejeitar",
                        "Decisao concorrente A"
                    );

                var tarefaB =
                    serviceB.RegistrarDecisaoAsync(
                        CriarPrincipal(usuario),
                        equivalenciaId,
                        1,
                        "rejeitar",
                        "Decisao concorrente B"
                    );

                var resultados = await Task.WhenAll(
                    tarefaA,
                    tarefaB
                );

                Assert.Equal(2, barreira.TotalParticipantes);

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

                // Verificacao em um terceiro contexto.

                await using var verificacao =
                    CriarContexto();

                var equivalencia =
                    await verificacao.EquivalenciasProdutos
                        .AsNoTracking()
                        .SingleAsync(
                            e => e.Id == equivalenciaId
                                && e.UsuarioId == usuario
                        );

                Assert.Equal(
                    "rejeitada",
                    equivalencia.Status
                );

                Assert.Equal(
                    2L,
                    equivalencia.Versao
                );

                var eventos =
                    await verificacao
                        .EquivalenciasProdutosHistorico
                        .AsNoTracking()
                        .Where(
                            e => e.EquivalenciaProdutoId
                                == equivalenciaId
                                && e.UsuarioId == usuario
                        )
                        .OrderBy(
                            e => e.VersaoEquivalencia
                        )
                        .ToListAsync();

                Assert.Equal(2, eventos.Count);

                Assert.Equal("criar", eventos[0].Acao);
                Assert.Equal("rejeitar", eventos[1].Acao);

                Assert.Equal(
                    equivalencia.MotivoDecisao,
                    eventos[1].MotivoDecisao
                );
            }
            finally
            {
                await LimparAsync(usuario);
            }
        }

        // ====================================================
        // 4. Sincronizacao das gravacoes concorrentes
        //
        // Garante que as duas operacoes cheguem ao
        // SaveChangesAsync antes de liberar a persistencia.
        // ====================================================

        private sealed class BarreiraPersistencia
            : SaveChangesInterceptor
        {
            private int _participantes;

            private readonly TaskCompletionSource<bool>
                _liberacao = new(
                    TaskCreationOptions
                        .RunContinuationsAsynchronously
                );

            public int TotalParticipantes =>
                Volatile.Read(ref _participantes);

            public override async
                ValueTask<InterceptionResult<int>>
                SavingChangesAsync(
                    DbContextEventData eventData,
                    InterceptionResult<int> result,
                    CancellationToken cancellationToken = default
                )
            {
                if (
                    Interlocked.Increment(
                        ref _participantes
                    ) == 2
                )
                {
                    _liberacao.TrySetResult(true);
                }

                await _liberacao.Task.WaitAsync(
                    TimeSpan.FromSeconds(20),
                    cancellationToken
                );

                return result;
            }
        }
    }
}
