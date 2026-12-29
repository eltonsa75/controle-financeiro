
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.EntityFrameworkCore;
using MySqlConnector;

using Financeiro.Api.Models;
using FinanceiroApi.Data;

namespace FinanceiroApi.Services
{
    // ========================================================
    // CI-024.06.03.06 - Persistência de equivalência de produtos
    // ========================================================

    public class PersistenciaEquivalenciaService
    {
        private readonly AppDbContext _context;

        private readonly AutorizacaoEquivalenciaService
            _autorizacao;

        public PersistenciaEquivalenciaService(
            AppDbContext context,
            AutorizacaoEquivalenciaService autorizacao
        )
        {
            _context = context;
            _autorizacao = autorizacao;
        }

        public sealed record ResultadoPersistencia(
            bool Sucesso,
            string Status,
            string? Motivo,
            long? EquivalenciaId,
            string? StatusEquivalencia,
            long? Versao
        );

        // ====================================================
        // 1. Criação de equivalência pendente
        // ====================================================

        public async Task<ResultadoPersistencia>
            CriarPendenteAsync(
                ClaimsPrincipal? principal,
                int itemIdA,
                int itemIdB,
                CancellationToken cancellationToken = default
            )
        {
            // Evita persistir alterações de outras operações.
            if (_context.ChangeTracker.HasChanges())
            {
                return Falha(
                    "conflito",
                    "contexto_com_alteracoes_pendentes"
                );
            }

            // ================================================
            // 2. Autorização e identidade comercial
            // ================================================

            var autorizacao =
                await _autorizacao.AutorizarParAsync(
                    principal,
                    itemIdA,
                    itemIdB,
                    cancellationToken
                );

            if (!autorizacao.PodeAvaliarMotor)
            {
                return Falha(
                    autorizacao.Status,
                    autorizacao.Motivo
                        ?? "autorizacao_invalida"
                );
            }

            var identidade = autorizacao.Identidade;

            if (identidade is null
                || identidade.ProdutoA is null
                || identidade.ProdutoB is null
                || identidade.ChavePar is null
                || autorizacao.UsuarioId is null)
            {
                return Falha(
                    "invalido",
                    "identidade_incompleta"
                );
            }

            string usuarioId = autorizacao.UsuarioId;
            string chavePar = identidade.ChavePar;

            var produtoA = identidade.ProdutoA;
            var produtoB = identidade.ProdutoB;

            // ================================================
            // 3. Verificação de duplicidade
            // ================================================

            var existente =
                await _context.EquivalenciasProdutos
                    .AsNoTracking()
                    .SingleOrDefaultAsync(
                        e => e.UsuarioId == usuarioId
                            && e.ChavePar == chavePar,
                        cancellationToken
                    );

            if (existente is not null)
            {
                if (!string.Equals(
                    existente.UsuarioId,
                    usuarioId,
                    StringComparison.Ordinal))
                {
                    return Falha(
                        "conflito",
                        "identidade_existente_inconsistente"
                    );
                }

                return new ResultadoPersistencia(
                    false,
                    "conflito",
                    "equivalencia_ja_existente",
                    existente.Id,
                    existente.Status,
                    existente.Versao
                );
            }

            // ================================================
            // 4. Criação do estado inicial
            // ================================================

            DateTime agora = DateTime.UtcNow;

            var equivalencia = new EquivalenciaProduto
            {
                UsuarioId = usuarioId,
                ChavePar = chavePar,

                ItemLancamentoIdA =
                    produtoA.ItemLancamentoId,

                IdentificadorA =
                    produtoA.IdentificadorProduto,

                DescricaoA = produtoA.Descricao,

                ItemLancamentoIdB =
                    produtoB.ItemLancamentoId,

                IdentificadorB =
                    produtoB.IdentificadorProduto,

                DescricaoB = produtoB.Descricao,

                Status =
                    EquivalenciaProduto.StatusPendente,

                RevisorId = null,
                Referencia = null,
                Metodo = null,
                VersaoMotor = null,
                MotivoDecisao = null,

                CriadoEmUtc = agora,
                AtualizadoEmUtc = agora,

                DataDecisaoUtc = null,
                DataConfirmacaoUtc = null,

                Versao = 1
            };

            // ================================================
            // 5. Evento inicial de auditoria
            // ================================================

            var evento = CriarEvento(
                equivalencia,
                usuarioId,
                "criar",
                statusAnterior: null,
                motivo: null,
                dataEventoUtc: agora
            );

            // ================================================
            // 6. Persistência atômica
            // ================================================

            _context.EquivalenciasProdutos.Add(
                equivalencia
            );

            _context.EquivalenciasProdutosHistorico.Add(
                evento
            );

            try
            {
                await _context.SaveChangesAsync(
                    cancellationToken
                );
            }
            catch (DbUpdateException ex)
                when (
                    ex.InnerException is MySqlException mysql
                    && mysql.Number == 1062
                )
            {
                // Proteção contra inserções concorrentes.
                _context.ChangeTracker.Clear();

                return Falha(
                    "conflito",
                    "equivalencia_duplicada"
                );
            }
            catch
            {
                _context.ChangeTracker.Clear();
                throw;
            }

            return new ResultadoPersistencia(
                true,
                "criado",
                null,
                equivalencia.Id,
                equivalencia.Status,
                equivalencia.Versao
            );
        }


        // ============================================================
        // CI-024.06.03.06 - Registro de decisões e concorrência
        // ============================================================

        public async Task<ResultadoPersistencia>
            RegistrarDecisaoAsync(
                ClaimsPrincipal? principal,
                long equivalenciaId,
                long versaoEsperada,
                string? acao,
                string? motivoDecisao = null,
                CancellationToken cancellationToken = default
            )
        {
            // ========================================================
            // 1. Identificação do responsável
            // ========================================================

            string? usuarioId =
                AutorizacaoEquivalenciaService.ObterUsuarioId(
                    principal
                );

            if (usuarioId is null)
            {
                return Falha(
                    "nao_autenticado",
                    "usuario_nao_identificado"
                );
            }

            if (equivalenciaId <= 0 || versaoEsperada <= 0)
            {
                return Falha(
                    "invalido",
                    "identificador_ou_versao_invalida"
                );
            }

            if (_context.ChangeTracker.HasChanges())
            {
                return Falha(
                    "conflito",
                    "contexto_com_alteracoes_pendentes"
                );
            }

            // ========================================================
            // 2. Consulta restrita ao proprietário
            // ========================================================

            var equivalencia =
                await _context.EquivalenciasProdutos
                    .AsTracking()
                    .SingleOrDefaultAsync(
                        e => e.Id == equivalenciaId
                            && e.UsuarioId == usuarioId,
                        cancellationToken
                    );

            if (equivalencia is null)
            {
                return Falha(
                    "nao_encontrado",
                    "equivalencia_nao_encontrada"
                );
            }

            // Atualiza o estado rastreado com os dados atuais do banco.
            var entrada = _context.Entry(equivalencia);

            await entrada.ReloadAsync(cancellationToken);

            if (entrada.State == EntityState.Detached
                || !string.Equals(
                    equivalencia.UsuarioId,
                    usuarioId,
                    StringComparison.Ordinal))
            {
                return Falha(
                    "nao_encontrado",
                    "equivalencia_nao_encontrada"
                );
            }

            // ========================================================
            // 3. Controle de versão
            // ========================================================

            if (equivalencia.Versao != versaoEsperada)
            {
                return new ResultadoPersistencia(
                    false,
                    "conflito",
                    "versao_desatualizada",
                    equivalencia.Id,
                    equivalencia.Status,
                    equivalencia.Versao
                );
            }

            if (equivalencia.Versao == long.MaxValue)
            {
                return Falha(
                    "conflito",
                    "limite_de_versao_atingido"
                );
            }

            // ========================================================
            // 4. Avaliação da política de decisão
            // ========================================================

            var transicao =
                PoliticaDecisaoEquivalenciaService
                    .AvaliarTransicao(
                        equivalencia.Status,
                        acao,
                        motivoDecisao
                    );

            if (!transicao.Permitida
                || transicao.NovoStatus is null
                || acao is null)
            {
                return Falha(
                    "invalido",
                    transicao.Erro
                        ?? "transicao_nao_permitida"
                );
            }

            // ========================================================
            // 5. Bloqueio seguro da confirmação
            //
            // A confirmação somente será disponibilizada após
            // a integração confiável com o motor Python.
            //
            // Nenhum parâmetro recebido do cliente pode substituir
            // essa validação.
            // ========================================================

            if (transicao.ExigeValidacaoMotor)
            {
                return Falha(
                    "revisao",
                    "validacao_motor_pendente"
                );
            }

            // ========================================================
            // 6. Atualização da equivalência
            // ========================================================

            DateTime agora = DateTime.UtcNow;

            string statusAnterior = equivalencia.Status;

            long novaVersao = equivalencia.Versao + 1;

            equivalencia.Status = transicao.NovoStatus;

            equivalencia.RevisorId = usuarioId;

            equivalencia.MotivoDecisao =
                transicao.MotivoDecisao;

            equivalencia.Metodo = "revisao_manual";

            equivalencia.Referencia =
                $"equivalencia:{equivalencia.Id}:versao:{novaVersao}";

            equivalencia.DataDecisaoUtc = agora;

            equivalencia.AtualizadoEmUtc = agora;

            equivalencia.Versao = novaVersao;

            // Nenhuma decisão não confirmatória mantém uma
            // autorização anterior ativa.
            equivalencia.DataConfirmacaoUtc = null;

            equivalencia.VersaoMotor = null;

            // ========================================================
            // 7. Registro do evento de auditoria
            // ========================================================

            var evento = CriarEvento(
                equivalencia,
                usuarioId,
                acao,
                statusAnterior,
                transicao.MotivoDecisao,
                agora
            );

            _context.EquivalenciasProdutosHistorico.Add(
                evento
            );

            // ========================================================
            // 8. Persistência com concorrência otimista
            // ========================================================

            try
            {
                await _context.SaveChangesAsync(
                    cancellationToken
                );
            }
            catch (DbUpdateConcurrencyException)
            {
                _context.ChangeTracker.Clear();

                return Falha(
                    "conflito",
                    "alteracao_concorrente"
                );
            }
            catch (DbUpdateException ex)
                when (
                    ex.InnerException is MySqlException mysql
                    && mysql.Number == 1062
                )
            {
                _context.ChangeTracker.Clear();

                return Falha(
                    "conflito",
                    "evento_de_auditoria_duplicado"
                );
            }
            catch
            {
                _context.ChangeTracker.Clear();
                throw;
            }

            // ========================================================
            // 9. Retorno da decisão registrada
            // ========================================================

            return new ResultadoPersistencia(
                true,
                "atualizado",
                null,
                equivalencia.Id,
                equivalencia.Status,
                equivalencia.Versao
            );
        }


        // ====================================================
        // 7. Construção do evento de auditoria
        // ====================================================

        private static EquivalenciaProdutoHistorico CriarEvento(
            EquivalenciaProduto equivalencia,
            string usuarioId,
            string acao,
            string? statusAnterior,
            string? motivo,
            DateTime dataEventoUtc
        )
        {
            return new EquivalenciaProdutoHistorico
            {
                EquivalenciaProduto = equivalencia,

                EquivalenciaProdutoId =
                    equivalencia.Id,

                UsuarioId = usuarioId,

                ChavePar =
                    equivalencia.ChavePar,

                VersaoEquivalencia =
                    equivalencia.Versao,

                Acao = acao,

                StatusAnterior = statusAnterior,

                StatusNovo = equivalencia.Status,

                RevisorId = usuarioId,

                MotivoDecisao = motivo,

                Referencia =
                    equivalencia.Referencia,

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

                Metodo = equivalencia.Metodo,

                VersaoMotor =
                    equivalencia.VersaoMotor,

                VersaoPolitica =
                    PoliticaDecisaoEquivalenciaService
                        .VersaoPolitica,

                DataEventoUtc = dataEventoUtc
            };
        }

        // ====================================================
        // 8. Retornos de falha
        // ====================================================

        private static ResultadoPersistencia Falha(
            string status,
            string motivo
        )
        {
            return new ResultadoPersistencia(
                false,
                status,
                motivo,
                null,
                null,
                null
            );
        }
    }
}
