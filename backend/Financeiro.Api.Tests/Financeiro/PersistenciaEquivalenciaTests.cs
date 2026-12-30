
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;

using Microsoft.EntityFrameworkCore;
using Xunit;

using Financeiro.Api.Models;
using FinanceiroApi.Data;
using FinanceiroApi.Services;

namespace Financeiro.Api.Tests.Financeiro
{
    public partial class PersistenciaEquivalenciaTests
    {
        private const string UsuarioA = "usuario-teste-01";
        private const string UsuarioB = "usuario-teste-02";

        private const string CnpjA = "11222333000181";
        private const string CnpjB = "12345678000195";

        // ====================================================
        // 1. Infraestrutura dos testes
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
            string cnpj,
            string usuario,
            bool origemVerificada = true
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
                DataEmissao = new DateTime(2026, 12, 20)
            });

            context.ItensLancamento.Add(new ItemLancamento
            {
                Id = id,
                LancamentoId = id + 100,
                UsuarioId = usuario,

                Descricao = "ARROZ KICALDO 5KG",
                CodigoProduto = "00123",
                IdentificadorProduto = $"{cnpj}:00123",

                Quantidade = 1,
                Unidade = "un",
                Preco = 25.90m,
                ValorTotal = 25.90m,

                OrigemValorTotal = origemVerificada
                    ? "fiscal_extraido"
                    : null,

                MetodoExtracaoValorTotal = origemVerificada
                    ? "total_explicito"
                    : null,

                CategoriaId = 1
            });
        }

        private static async Task<AppDbContext>
            CriarContextoAsync(
                DbContextOptions<AppDbContext>? options = null
            )
        {
            options ??=
                new DbContextOptionsBuilder<AppDbContext>()
                    .UseInMemoryDatabase(
                        Guid.NewGuid().ToString()
                    )
                    .Options;

            var context = new AppDbContext(options);

            AdicionarProduto(context, 1, CnpjA, UsuarioA);
            AdicionarProduto(context, 2, CnpjB, UsuarioA);

            AdicionarProduto(context, 3, CnpjA, UsuarioB);
            AdicionarProduto(context, 4, CnpjB, UsuarioB);

            AdicionarProduto(
                context,
                5,
                CnpjB,
                UsuarioA,
                origemVerificada: false
            );

            await context.SaveChangesAsync();

            context.ChangeTracker.Clear();

            return context;
        }

        private static PersistenciaEquivalenciaService
      CriarServico(
          AppDbContext context,
          IMotorEquivalenciaService? motor = null
      )
        {
            return new PersistenciaEquivalenciaService(
                context,
                new AutorizacaoEquivalenciaService(context),
                motor
                    ?? new global::Financeiro.Api.Tests.Infrastructure
                        .MotorEquivalenciaSimulado()
            );
        }

        private static async Task<long> CriarEquivalenciaAsync(
            PersistenciaEquivalenciaService service
        )
        {
            var resultado = await service.CriarPendenteAsync(
                CriarPrincipal(),
                1,
                2
            );

            Assert.True(resultado.Sucesso);
            Assert.NotNull(resultado.EquivalenciaId);

            return resultado.EquivalenciaId.Value;
        }

        // ====================================================
        // 2. Criação e auditoria inicial
        // ====================================================

        [Fact]
        public async Task DeveCriarEquivalenciaPendente()
        {
            using var context = await CriarContextoAsync();

            var service = CriarServico(context);

            long id = await CriarEquivalenciaAsync(service);

            var equivalencia =
                await context.EquivalenciasProdutos
                    .AsNoTracking()
                    .SingleAsync(e => e.Id == id);

            Assert.Equal("pendente", equivalencia.Status);
            Assert.Equal(1L, equivalencia.Versao);
            Assert.Equal(UsuarioA, equivalencia.UsuarioId);

            Assert.Equal(64, equivalencia.ChavePar.Length);

            Assert.Null(equivalencia.DataConfirmacaoUtc);
            Assert.Null(equivalencia.VersaoMotor);
            Assert.Null(equivalencia.RevisorId);
        }

        [Fact]
        public async Task DeveRegistrarAuditoriaInicial()
        {
            using var context = await CriarContextoAsync();

            var service = CriarServico(context);

            long id = await CriarEquivalenciaAsync(service);

            var evento =
                await context.EquivalenciasProdutosHistorico
                    .AsNoTracking()
                    .SingleAsync();

            Assert.Equal(id, evento.EquivalenciaProdutoId);

            Assert.Equal("criar", evento.Acao);
            Assert.Null(evento.StatusAnterior);
            Assert.Equal("pendente", evento.StatusNovo);

            Assert.Equal(1L, evento.VersaoEquivalencia);

            Assert.Equal(UsuarioA, evento.UsuarioId);
            Assert.Equal(UsuarioA, evento.RevisorId);

            Assert.Equal(
                $"{CnpjA}:00123",
                evento.IdentificadorA
            );

            Assert.Equal(
                $"{CnpjB}:00123",
                evento.IdentificadorB
            );

            Assert.Equal(
                "ARROZ KICALDO 5KG",
                evento.DescricaoA
            );

            Assert.Equal(
                PoliticaDecisaoEquivalenciaService.VersaoPolitica,
                evento.VersaoPolitica
            );
        }

        // ====================================================
        // 3. Proteção contra duplicidade
        // ====================================================

        [Theory]
        [InlineData(1, 2)]
        [InlineData(2, 1)]
        public async Task DeveBloquearEquivalenciaDuplicada(
            int itemA,
            int itemB
        )
        {
            using var context = await CriarContextoAsync();

            var service = CriarServico(context);

            long id = await CriarEquivalenciaAsync(service);

            var resultado = await service.CriarPendenteAsync(
                CriarPrincipal(),
                itemA,
                itemB
            );

            Assert.False(resultado.Sucesso);
            Assert.Equal("conflito", resultado.Status);

            Assert.Equal(
                "equivalencia_ja_existente",
                resultado.Motivo
            );

            Assert.Equal<long?>(id, resultado.EquivalenciaId);

            Assert.Equal(
                1,
                await context.EquivalenciasProdutos.CountAsync()
            );

            Assert.Equal(
                1,
                await context
                    .EquivalenciasProdutosHistorico.CountAsync()
            );
        }

        // ====================================================
        // 4. Isolamento por usuário
        // ====================================================

        [Fact]
        public async Task DevePermitirMesmoParParaUsuariosDistintos()
        {
            using var context = await CriarContextoAsync();

            var service = CriarServico(context);

            await CriarEquivalenciaAsync(service);

            var segundo = await service.CriarPendenteAsync(
                CriarPrincipal(UsuarioB),
                3,
                4
            );

            Assert.True(segundo.Sucesso);

            var equivalencias =
                await context.EquivalenciasProdutos
                    .AsNoTracking()
                    .ToListAsync();

            Assert.Equal(2, equivalencias.Count);

            Assert.Equal(
                equivalencias[0].ChavePar,
                equivalencias[1].ChavePar
            );

            Assert.NotEqual(
                equivalencias[0].UsuarioId,
                equivalencias[1].UsuarioId
            );
        }

        [Theory]
        [InlineData(3, "nao_encontrado")]
        [InlineData(999, "nao_encontrado")]
        [InlineData(5, "revisao")]
        public async Task DeveBloquearCriacaoNaoAutorizada(
            int itemId,
            string statusEsperado
        )
        {
            using var context = await CriarContextoAsync();

            var service = CriarServico(context);

            var resultado = await service.CriarPendenteAsync(
                CriarPrincipal(),
                1,
                itemId
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                statusEsperado,
                resultado.Status
            );

            Assert.Empty(
                await context.EquivalenciasProdutos
                    .ToListAsync()
            );

            Assert.Empty(
                await context.EquivalenciasProdutosHistorico
                    .ToListAsync()
            );
        }

        [Fact]
        public async Task DeveBloquearCriacaoSemAutenticacao()
        {
            using var context = await CriarContextoAsync();

            var service = CriarServico(context);

            var resultado = await service.CriarPendenteAsync(
                null,
                1,
                2
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "nao_autenticado",
                resultado.Status
            );
        }

        [Fact]
        public async Task DeveBloquearDecisaoDeOutroUsuario()
        {
            using var context = await CriarContextoAsync();

            var service = CriarServico(context);

            long id = await CriarEquivalenciaAsync(service);

            var resultado = await service.RegistrarDecisaoAsync(
                CriarPrincipal(UsuarioB),
                id,
                1,
                "rejeitar",
                "Teste de acesso indevido"
            );

            Assert.False(resultado.Sucesso);
            Assert.Equal("nao_encontrado", resultado.Status);
            Assert.Null(resultado.EquivalenciaId);

            Assert.Equal(
                1,
                await context
                    .EquivalenciasProdutosHistorico.CountAsync()
            );
        }

        [Fact]
        public async Task DeveBloquearDecisaoSemAutenticacao()
        {
            using var context = await CriarContextoAsync();

            var service = CriarServico(context);

            long id = await CriarEquivalenciaAsync(service);

            var resultado = await service.RegistrarDecisaoAsync(
                null,
                id,
                1,
                "rejeitar",
                "Teste"
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "nao_autenticado",
                resultado.Status
            );
        }

        [Fact]
        public async Task DeveOcultarEquivalenciaInexistente()
        {
            using var context = await CriarContextoAsync();

            var service = CriarServico(context);

            var resultado = await service.RegistrarDecisaoAsync(
                CriarPrincipal(),
                999,
                1,
                "rejeitar",
                "Teste"
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "nao_encontrado",
                resultado.Status
            );

            Assert.Null(resultado.EquivalenciaId);
        }

        // ====================================================
        // 5. Rejeição e reabertura
        // ====================================================

        [Fact]
        public async Task DeveRegistrarRejeicaoComAuditoria()
        {
            using var context = await CriarContextoAsync();

            var service = CriarServico(context);

            long id = await CriarEquivalenciaAsync(service);

            var resultado = await service.RegistrarDecisaoAsync(
                CriarPrincipal(),
                id,
                1,
                "rejeitar",
                "Produtos não equivalentes"
            );

            Assert.True(resultado.Sucesso);

            Assert.Equal(
                "rejeitada",
                resultado.StatusEquivalencia
            );

            Assert.Equal<long?>(2L, resultado.Versao);

            var eventos =
                await context.EquivalenciasProdutosHistorico
                    .AsNoTracking()
                    .OrderBy(e => e.VersaoEquivalencia)
                    .ToListAsync();

            Assert.Equal(2, eventos.Count);

            Assert.Equal("criar", eventos[0].Acao);

            Assert.Equal("rejeitar", eventos[1].Acao);
            Assert.Equal(
                "pendente",
                eventos[1].StatusAnterior
            );
            Assert.Equal(
                "rejeitada",
                eventos[1].StatusNovo
            );

            Assert.Equal(
                "Produtos não equivalentes",
                eventos[1].MotivoDecisao
            );

            Assert.Equal(
                UsuarioA,
                eventos[1].RevisorId
            );
        }

        [Fact]
        public async Task DeveReabrirPreservandoHistorico()
        {
            using var context = await CriarContextoAsync();

            var service = CriarServico(context);

            long id = await CriarEquivalenciaAsync(service);

            var rejeicao = await service.RegistrarDecisaoAsync(
                CriarPrincipal(),
                id,
                1,
                "rejeitar",
                "Necessita revisão"
            );

            Assert.True(rejeicao.Sucesso);

            var resultado = await service.RegistrarDecisaoAsync(
                CriarPrincipal(),
                id,
                2,
                "reabrir",
                "Nova análise necessária"
            );

            Assert.True(resultado.Sucesso);

            Assert.Equal(
                "pendente",
                resultado.StatusEquivalencia
            );

            Assert.Equal<long?>(3L, resultado.Versao);

            var eventos =
                await context.EquivalenciasProdutosHistorico
                    .AsNoTracking()
                    .OrderBy(e => e.VersaoEquivalencia)
                    .ToListAsync();

            Assert.Equal(3, eventos.Count);

            Assert.Equal(
                new[] { "criar", "rejeitar", "reabrir" },
                eventos.Select(e => e.Acao).ToArray()
            );

            Assert.Equal(
                new long[] { 1, 2, 3 },
                eventos.Select(
                    e => e.VersaoEquivalencia
                ).ToArray()
            );
        }

        // ====================================================
        // 6. Controle de versão
        // ====================================================

        [Fact]
        public async Task DeveBloquearVersaoDesatualizada()
        {
            using var context = await CriarContextoAsync();

            var service = CriarServico(context);

            long id = await CriarEquivalenciaAsync(service);

            var primeira = await service.RegistrarDecisaoAsync(
                CriarPrincipal(),
                id,
                1,
                "rejeitar",
                "Primeira decisão"
            );

            Assert.True(primeira.Sucesso);

            var segunda = await service.RegistrarDecisaoAsync(
                CriarPrincipal(),
                id,
                1,
                "reabrir",
                "Versão desatualizada"
            );

            Assert.False(segunda.Sucesso);
            Assert.Equal("conflito", segunda.Status);

            Assert.Equal(
                "versao_desatualizada",
                segunda.Motivo
            );

            Assert.Equal<long?>(2L, segunda.Versao);

            Assert.Equal(
                2,
                await context
                    .EquivalenciasProdutosHistorico.CountAsync()
            );
        }

        [Theory]
        [InlineData(0)]
        [InlineData(-1)]
        public async Task DeveRejeitarVersaoInvalida(
            long versao
        )
        {
            using var context = await CriarContextoAsync();

            var service = CriarServico(context);

            long id = await CriarEquivalenciaAsync(service);

            var resultado = await service.RegistrarDecisaoAsync(
                CriarPrincipal(),
                id,
                versao,
                "rejeitar",
                "Teste"
            );

            Assert.False(resultado.Sucesso);
            Assert.Equal("invalido", resultado.Status);
        }

        // ====================================================
        // 7. Bloqueio de decisões inválidas
        // ====================================================

        [Fact]
        public async Task DeveBloquearConfirmacaoSemMotor()
        {
            using var context = await CriarContextoAsync();

            var service = CriarServico(context);

            long id = await CriarEquivalenciaAsync(service);

            var resultado = await service.RegistrarDecisaoAsync(
                CriarPrincipal(),
                id,
                1,
                "confirmar"
            );

            Assert.False(resultado.Sucesso);
            Assert.Equal("revisao", resultado.Status);

            Assert.Equal(
               "motor_indisponivel",
                resultado.Motivo
            );

            var equivalencia =
                await context.EquivalenciasProdutos
                    .AsNoTracking()
                    .SingleAsync();

            Assert.Equal("pendente", equivalencia.Status);
            Assert.Equal(1L, equivalencia.Versao);
            Assert.Null(equivalencia.DataConfirmacaoUtc);

            Assert.Equal(
                1,
                await context
                    .EquivalenciasProdutosHistorico.CountAsync()
            );
        }

        [Fact]
        public async Task DeveBloquearTransicaoInvalida()
        {
            using var context = await CriarContextoAsync();

            var service = CriarServico(context);

            long id = await CriarEquivalenciaAsync(service);

            var resultado = await service.RegistrarDecisaoAsync(
                CriarPrincipal(),
                id,
                1,
                "revogar",
                "Teste"
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "transicao_nao_permitida",
                resultado.Motivo
            );
        }

        [Fact]
        public async Task DeveBloquearRejeicaoSemJustificativa()
        {
            using var context = await CriarContextoAsync();

            var service = CriarServico(context);

            long id = await CriarEquivalenciaAsync(service);

            var resultado = await service.RegistrarDecisaoAsync(
                CriarPrincipal(),
                id,
                1,
                "rejeitar"
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "motivo_obrigatorio",
                resultado.Motivo
            );

            Assert.Equal(
                1,
                await context
                    .EquivalenciasProdutosHistorico.CountAsync()
            );
        }

        // ====================================================
        // 8. Preservação de alterações de outras operações
        // ====================================================

        [Fact]
        public async Task DeveBloquearContextoComAlteracoesPendentes()
        {
            using var context = await CriarContextoAsync();

            var service = CriarServico(context);

            var item =
                await context.ItensLancamento.FindAsync(1);

            Assert.NotNull(item);

            item.Descricao = "ALTERACAO NAO PERSISTIDA";

            var resultado = await service.CriarPendenteAsync(
                CriarPrincipal(),
                1,
                2
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "contexto_com_alteracoes_pendentes",
                resultado.Motivo
            );

            Assert.True(
                context.ChangeTracker.HasChanges()
            );
        }

        // ====================================================
        // 9. Revogação de equivalência preexistente
        // ====================================================

        [Fact]
        public async Task DeveRevogarMesmoSemNotaOriginal()
        {
            using var context = await CriarContextoAsync();

            var service = CriarServico(context);

            long id = await CriarEquivalenciaAsync(service);

            var equivalencia =
                await context.EquivalenciasProdutos
                    .SingleAsync(e => e.Id == id);

            // Fixture exclusivamente de teste:
            // simula uma confirmação anterior.
            // Não executa nem simula aprovação real do Python.

            equivalencia.Status = "confirmada";
            equivalencia.Versao = 2;
            equivalencia.RevisorId = UsuarioA;
            equivalencia.Metodo = "revisao_manual";
            equivalencia.VersaoMotor = "teste";
            equivalencia.Referencia = "fixture-teste";
            equivalencia.DataDecisaoUtc = DateTime.UtcNow;
            equivalencia.DataConfirmacaoUtc = DateTime.UtcNow;

            context.EquivalenciasProdutosHistorico.Add(
                new EquivalenciaProdutoHistorico
                {
                    EquivalenciaProduto = equivalencia,
                    EquivalenciaProdutoId = id,

                    UsuarioId = UsuarioA,
                    ChavePar = equivalencia.ChavePar,

                    VersaoEquivalencia = 2,
                    Acao = "confirmar",

                    StatusAnterior = "pendente",
                    StatusNovo = "confirmada",

                    RevisorId = UsuarioA,

                    ItemLancamentoIdA =
                        equivalencia.ItemLancamentoIdA,

                    IdentificadorA =
                        equivalencia.IdentificadorA,

                    DescricaoA =
                        equivalencia.DescricaoA,

                    ItemLancamentoIdB =
                        equivalencia.ItemLancamentoIdB,

                    IdentificadorB =
                        equivalencia.IdentificadorB,

                    DescricaoB =
                        equivalencia.DescricaoB,

                    Metodo = "revisao_manual",
                    VersaoMotor = "teste",
                    Referencia = "fixture-teste",

                    VersaoPolitica =
                        PoliticaDecisaoEquivalenciaService
                            .VersaoPolitica,

                    DataEventoUtc = DateTime.UtcNow
                }
            );

            await context.SaveChangesAsync();

            // Remove o item e a nota fiscal utilizados como
            // evidência original.
            var item =
                await context.ItensLancamento.FindAsync(1);

            var lancamento =
                await context.Lancamentos.FindAsync(101);

            Assert.NotNull(item);
            Assert.NotNull(lancamento);

            context.ItensLancamento.Remove(item);
            context.Lancamentos.Remove(lancamento);

            await context.SaveChangesAsync();

            var resultado = await service.RegistrarDecisaoAsync(
                CriarPrincipal(),
                id,
                2,
                "revogar",
                "Nota fiscal original excluída"
            );

            Assert.True(resultado.Sucesso);

            Assert.Equal(
                "revogada",
                resultado.StatusEquivalencia
            );

            Assert.Equal<long?>(3L, resultado.Versao);

            var atualizado =
                await context.EquivalenciasProdutos
                    .AsNoTracking()
                    .SingleAsync(e => e.Id == id);

            Assert.Null(atualizado.DataConfirmacaoUtc);
            Assert.Null(atualizado.VersaoMotor);

            var eventos =
                await context.EquivalenciasProdutosHistorico
                    .AsNoTracking()
                    .OrderBy(e => e.VersaoEquivalencia)
                    .ToListAsync();

            Assert.Equal(3, eventos.Count);

            Assert.Equal(
                "confirmada",
                eventos[1].StatusNovo
            );

            Assert.Equal(
                "teste",
                eventos[1].VersaoMotor
            );

            Assert.Equal(
                "revogada",
                eventos[2].StatusNovo
            );

            Assert.Equal(
                "ARROZ KICALDO 5KG",
                eventos[2].DescricaoA
            );
        }
    }
}
