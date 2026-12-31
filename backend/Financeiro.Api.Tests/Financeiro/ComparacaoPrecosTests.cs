using System;
using System.Linq;
using System.Globalization;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.EntityFrameworkCore;

using Financeiro.Api.Models;
using Financeiro.Api.Models.DTO;
using FinanceiroApi.Data;
using FinanceiroApi.Services;

using Xunit;

namespace Financeiro.Api.Tests.Financeiro
{
    public partial class ComparacaoPrecosTests
    {
        private const string UsuarioA = "usuario-comparacao-a";
        private const string UsuarioB = "usuario-comparacao-b";

        private const string CnpjA = "11222333000181";
        private const string CnpjB = "12345678000195";
        private const string CnpjC = "04252011000110";

        // ====================================================
        // 1. Motores simulados
        // ====================================================

        private sealed class MotorEquivalenciaAprovado
            : IMotorEquivalenciaService
        {
            public Task<ResultadoMotorEquivalencia> AvaliarAsync(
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
                        "1.0.0"
                    )
                );
            }
        }

        private sealed class MotorComparacaoSimulado
            : IMotorComparacaoPrecosService
        {
            public int TotalChamadas { get; private set; }

            public ComparacaoPrecosRequestDto? UltimaRequisicao
            {
                get; private set;
            }

            public Task<ResultadoMotorComparacaoPrecos> AnalisarAsync(
                ComparacaoPrecosRequestDto requisicao,
                CancellationToken cancellationToken = default
            )
            {
                cancellationToken.ThrowIfCancellationRequested();

                TotalChamadas++;

                UltimaRequisicao = requisicao;

                return Task.FromResult(
                    new ResultadoMotorComparacaoPrecos(
                        false,
                        "revisao",
                        "motor_simulado",
                        null
                    )
                );
            }
        }

        // ====================================================
        // 2. Relogio controlado
        // ====================================================

        private sealed class RelogioFixo : TimeProvider
        {
            private readonly DateTimeOffset _agora;

            public RelogioFixo(DateTimeOffset agora)
            {
                _agora = agora;
            }

            public override DateTimeOffset GetUtcNow()
            {
                return _agora;
            }
        }

        private static DateTime AgoraLocal()
        {
            TimeZoneInfo fuso;

            try
            {
                fuso = TimeZoneInfo.FindSystemTimeZoneById(
                    "America/Sao_Paulo"
                );
            }
            catch (TimeZoneNotFoundException)
            {
                fuso = TimeZoneInfo.FindSystemTimeZoneById(
                    "E. South America Standard Time"
                );
            }

            return TimeZoneInfo.ConvertTimeFromUtc(
                DateTime.UtcNow,
                fuso
            );
        }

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

        // ====================================================
        // 3. Dados ficticios
        // ====================================================

        private static void AdicionarProduto(
            AppDbContext context,
            int id,
            string cnpj,
            string usuario,
            decimal preco
        )
        {
            var data = AgoraLocal().Date.AddDays(-1);

            context.Lancamentos.Add(
                new Lancamento
                {
                    Id = id + 100,

                    UsuarioId = usuario,

                    CnpjEmitente = cnpj,

                    Descricao = $"MERCADO TESTE {id}",

                    Tipo = "Despesa",

                    Valor = -preco,

                    Subtotal = preco,

                    CategoriaId = 1,

                    Data = data,

                    DataEmissao = data
                }
            );

            context.ItensLancamento.Add(
                new ItemLancamento
                {
                    Id = id,

                    LancamentoId = id + 100,

                    UsuarioId = usuario,

                    Descricao = "ARROZ KICALDO 5KG",

                    DescricaoNormalizada =
                        "ARROZ KICALDO 5KG",

                    CodigoProduto = "00123",

                    IdentificadorProduto =
                        $"{cnpj}:00123",

                    Quantidade = 1,

                    Unidade = "un",

                    Preco = preco,

                    ValorTotal = preco,

                    OrigemValorTotal = "fiscal_extraido",

                    MetodoExtracaoValorTotal =
                        "total_explicito",

                    CategoriaId = 1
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

            AdicionarProduto(
                context, 1, CnpjA, UsuarioA, 29.90m
            );

            AdicionarProduto(
                context, 2, CnpjB, UsuarioA, 24.90m
            );

            AdicionarProduto(
                context, 3, CnpjA, UsuarioB, 19.90m
            );

            AdicionarProduto(
                context, 4, CnpjC, UsuarioA, 22.90m
            );

            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();

            return context;
        }

        // ====================================================
        // 4. Confirmacao usando a persistencia existente
        // ====================================================

        private static PersistenciaEquivalenciaService
            CriarPersistencia(AppDbContext context)
        {
            return new PersistenciaEquivalenciaService(
                context,
                new AutorizacaoEquivalenciaService(context),
                new MotorEquivalenciaAprovado()
            );
        }

        private static async Task<long> ConfirmarAsync(
            AppDbContext context,
            int itemA = 1,
            int itemB = 2
        )
        {
            var service = CriarPersistencia(context);

            var pendente =
                await service.CriarPendenteAsync(
                    CriarPrincipal(),
                    itemA,
                    itemB
                );

            Assert.True(
                pendente.Sucesso,
                pendente.Motivo
            );

            Assert.NotNull(pendente.EquivalenciaId);

            long id = pendente.EquivalenciaId!.Value;

            var confirmado =
                await service.RegistrarDecisaoAsync(
                    CriarPrincipal(),
                    id,
                    1L,
                    "confirmar",
                    "Revisao manual de teste"
                );

            Assert.True(
                confirmado.Sucesso,
                confirmado.Motivo
            );

            context.ChangeTracker.Clear();

            return id;
        }

        private static ComparacaoPrecosService CriarServico(
            AppDbContext context,
            MotorComparacaoSimulado motor
        )
        {
            return new ComparacaoPrecosService(
                context,

                new HistoricoPrecosService(context),

                new ConsultaEquivalenciasHistoricoService(
                    context,
                    new AutorizacaoEquivalenciaService(context)
                ),

                motor,

                new RelogioFixo(DateTimeOffset.UtcNow)
            );
        }

        private static ConsultaComparacaoPrecosDto
            CriarConsulta()
        {
            return new ConsultaComparacaoPrecosDto(
                1,
                new[] { 1, 2 }
            );
        }

        // ====================================================
        // 5. Orquestracao autorizada
        // ====================================================

        [Fact]
        public async Task DeveEnviarDadosFiscaisAutorizadosAoMotor()
        {
            using var context = await CriarContextoAsync();

            long equivalenciaId =
                await ConfirmarAsync(context);

            var motor = new MotorComparacaoSimulado();

            var service = CriarServico(
                context,
                motor
            );

            var resultado = await service.CompararAsync(
                CriarPrincipal(),
                CriarConsulta()
            );

            Assert.Equal(1, motor.TotalChamadas);

            // Confirma que o resultado do motor foi propagado.

            Assert.Equal(
                "motor_simulado",
                resultado.Motivo
            );

            var requisicao = motor.UltimaRequisicao;

            Assert.NotNull(requisicao);

            Assert.Equal(
                UsuarioA,
                requisicao!.UsuarioId
            );

            Assert.Equal(
                1,
                requisicao.ItemIdReferencia
            );

            Assert.Equal(
                2,
                requisicao.Registros.Count
            );

            Assert.All(
                requisicao.Registros,
                r => Assert.Equal(
                    UsuarioA,
                    r.UsuarioId
                )
            );

            var registroA =
                requisicao.Registros.Single(
                    r => r.ItemId == 1
                );

            Assert.Equal(
                "29.90",
                registroA.ValorTotal
            );

            Assert.Equal(
                "fiscal_extraido",
                registroA.OrigemValor
            );

            Assert.Equal(
                "total_explicito",
                registroA.MetodoExtracao
            );

            Assert.Single(requisicao.Confirmacoes);

            var confirmacao =
                requisicao.Confirmacoes.Single();

            Assert.Equal(
                equivalenciaId,
                confirmacao.EquivalenciaId
            );

            Assert.Equal(2L, confirmacao.Versao);

            Assert.Equal(
                "revisao_manual",
                confirmacao.Metodo
            );

            Assert.Equal(
                $"equivalencia:{equivalenciaId}:versao:2",
                confirmacao.Referencia
            );

            Assert.False(
                context.ChangeTracker.HasChanges()
            );
        }

        // ====================================================
        // 6. Autorizacao
        // ====================================================

        [Fact]
        public async Task DeveBloquearUsuarioNaoAutenticado()
        {
            using var context = await CriarContextoAsync();

            var motor = new MotorComparacaoSimulado();

            var service = CriarServico(context, motor);

            var resultado = await service.CompararAsync(
                null,
                CriarConsulta()
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "nao_autenticado",
                resultado.Status
            );

            Assert.Equal(0, motor.TotalChamadas);
        }

        [Fact]
        public async Task DeveBloquearItemDeOutroUsuario()
        {
            using var context = await CriarContextoAsync();

            var motor = new MotorComparacaoSimulado();

            var service = CriarServico(context, motor);

            var resultado = await service.CompararAsync(
                CriarPrincipal(),
                new ConsultaComparacaoPrecosDto(
                    1,
                    new[] { 1, 3 }
                )
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "nao_encontrado",
                resultado.Status
            );

            Assert.Equal(
                "itens_indisponiveis",
                resultado.Motivo
            );

            Assert.Equal(0, motor.TotalChamadas);
        }

        [Fact]
        public async Task DeveBloquearItemInexistente()
        {
            using var context = await CriarContextoAsync();

            var motor = new MotorComparacaoSimulado();

            var service = CriarServico(context, motor);

            var resultado = await service.CompararAsync(
                CriarPrincipal(),
                new ConsultaComparacaoPrecosDto(
                    1,
                    new[] { 1, 999 }
                )
            );

            Assert.Equal(
                "nao_encontrado",
                resultado.Status
            );

            Assert.Equal(
                "itens_indisponiveis",
                resultado.Motivo
            );

            Assert.Equal(0, motor.TotalChamadas);
        }

        // ====================================================
        // 7. Validacao da selecao
        // ====================================================

        [Theory]
        [InlineData("sem_consulta")]
        [InlineData("um_item")]
        [InlineData("duplicado")]
        [InlineData("referencia_ausente")]
        [InlineData("id_negativo")]
        [InlineData("limite_excedido")]
        public async Task DeveBloquearSelecaoInvalida(
            string cenario
        )
        {
            using var context = await CriarContextoAsync();

            var motor = new MotorComparacaoSimulado();

            var service = CriarServico(context, motor);

            ConsultaComparacaoPrecosDto? consulta =
                cenario switch
                {
                    "sem_consulta" => null,

                    "um_item" =>
                        new ConsultaComparacaoPrecosDto(
                            1, new[] { 1 }
                        ),

                    "duplicado" =>
                        new ConsultaComparacaoPrecosDto(
                            1, new[] { 1, 1 }
                        ),

                    "referencia_ausente" =>
                        new ConsultaComparacaoPrecosDto(
                            3, new[] { 1, 2 }
                        ),

                    "id_negativo" =>
                        new ConsultaComparacaoPrecosDto(
                            1, new[] { 1, -2 }
                        ),

                    "limite_excedido" =>
                        new ConsultaComparacaoPrecosDto(
                            1,
                            Enumerable.Range(1, 21).ToArray()
                        ),

                    _ => throw new ArgumentException()
                };

            var resultado = await service.CompararAsync(
                CriarPrincipal(),
                consulta
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "selecao_invalida",
                resultado.Motivo
            );

            Assert.Equal(0, motor.TotalChamadas);
        }

        // ====================================================
        // 8. Regras fiscais e temporais
        // ====================================================

        [Theory]
        [InlineData("sem_origem")]
        [InlineData("sem_valor_total")]
        [InlineData("quantidade_zero")]
        [InlineData("preco_zero")]
        public async Task DeveBloquearDadosFiscaisInsuficientes(
            string cenario
        )
        {
            using var context = await CriarContextoAsync();

            await ConfirmarAsync(context);

            var item =
                await context.ItensLancamento.SingleAsync(
                    i => i.Id == 2
                );

            switch (cenario)
            {
                case "sem_origem":
                    item.OrigemValorTotal = null;
                    break;

                case "sem_valor_total":
                    item.ValorTotal = null;
                    break;

                case "quantidade_zero":
                    item.Quantidade = 0;
                    break;

                case "preco_zero":
                    item.Preco = 0;
                    break;
            }

            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();

            var motor = new MotorComparacaoSimulado();

            var service = CriarServico(context, motor);

            var resultado = await service.CompararAsync(
                CriarPrincipal(),
                CriarConsulta()
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "dados_fiscais_insuficientes",
                resultado.Motivo
            );

            Assert.Equal(0, motor.TotalChamadas);
        }

        [Theory]
        [InlineData(-31)]
        [InlineData(1)]
        public async Task DeveBloquearCompraForaDoPeriodo(
            int dias
        )
        {
            using var context = await CriarContextoAsync();

            var lancamento =
                await context.Lancamentos.SingleAsync(
                    l => l.Id == 102
                );

            lancamento.DataEmissao =
                AgoraLocal().Date.AddDays(dias);

            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();

            var motor = new MotorComparacaoSimulado();

            var service = CriarServico(context, motor);

            var resultado = await service.CompararAsync(
                CriarPrincipal(),
                CriarConsulta()
            );

            Assert.Equal(
                "itens_indisponiveis",
                resultado.Motivo
            );

            Assert.Equal(0, motor.TotalChamadas);
        }

        // ====================================================
        // 9. Confirmacoes auditadas
        // ====================================================

        [Fact]
        public async Task DeveBloquearSemConfirmacaoAuditada()
        {
            using var context = await CriarContextoAsync();

            var motor = new MotorComparacaoSimulado();

            var service = CriarServico(context, motor);

            var resultado = await service.CompararAsync(
                CriarPrincipal(),
                CriarConsulta()
            );

            Assert.Equal(
                "confirmacao_ausente_ou_ambigua",
                resultado.Motivo
            );

            Assert.Equal(0, motor.TotalChamadas);
        }

        [Fact]
        public async Task DeveBloquearConfirmacaoRevogada()
        {
            using var context = await CriarContextoAsync();

            long id = await ConfirmarAsync(context);

            var persistencia =
                CriarPersistencia(context);

            var revogacao =
                await persistencia.RegistrarDecisaoAsync(
                    CriarPrincipal(),
                    id,
                    2L,
                    "revogar",
                    "Revogacao de teste"
                );

            Assert.True(
                revogacao.Sucesso,
                revogacao.Motivo
            );

            context.ChangeTracker.Clear();

            var motor = new MotorComparacaoSimulado();

            var service = CriarServico(context, motor);

            var resultado = await service.CompararAsync(
                CriarPrincipal(),
                CriarConsulta()
            );

            Assert.Equal(
                "confirmacao_ausente_ou_ambigua",
                resultado.Motivo
            );

            Assert.Equal(0, motor.TotalChamadas);
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public async Task DeveExigirConfirmacoesDiretasDeTodosOsPares(
            bool completarConfirmacoes
        )
        {
            using var context = await CriarContextoAsync();

            await ConfirmarAsync(context, 1, 2);

            await ConfirmarAsync(context, 1, 4);

            if (completarConfirmacoes)
            {
                await ConfirmarAsync(context, 2, 4);
            }

            var motor = new MotorComparacaoSimulado();

            var service = CriarServico(context, motor);

            var resultado = await service.CompararAsync(
                CriarPrincipal(),

                new ConsultaComparacaoPrecosDto(
                    1,
                    new[] { 1, 2, 4 }
                )
            );

            if (completarConfirmacoes)
            {
                Assert.Equal(1, motor.TotalChamadas);

                Assert.NotNull(motor.UltimaRequisicao);

                Assert.Equal(
                    3,
                    motor.UltimaRequisicao!.Registros.Count
                );

                Assert.Equal(
                    3,
                    motor.UltimaRequisicao.Confirmacoes.Count
                );
            }
            else
            {
                Assert.Equal(0, motor.TotalChamadas);

                Assert.Equal(
                    "confirmacao_ausente_ou_ambigua",
                    resultado.Motivo
                );
            }
        }

        // ====================================================
        // 10. Cancelamento
        // ====================================================

        [Fact]
        public async Task DeveRespeitarCancelamento()
        {
            using var context = await CriarContextoAsync();

            var motor = new MotorComparacaoSimulado();

            var service = CriarServico(context, motor);

            using var cancellation =
                new CancellationTokenSource();

            cancellation.Cancel();

            await Assert.ThrowsAnyAsync<
                OperationCanceledException
            >(
                () => service.CompararAsync(
                    CriarPrincipal(),
                    CriarConsulta(),
                    cancellation.Token
                )
            );

            Assert.Equal(0, motor.TotalChamadas);
        }
    }
}