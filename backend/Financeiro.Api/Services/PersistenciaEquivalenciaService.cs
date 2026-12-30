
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

        private readonly IMotorEquivalenciaService
            _motor;

        public PersistenciaEquivalenciaService(
            AppDbContext context,
            AutorizacaoEquivalenciaService autorizacao,
            IMotorEquivalenciaService motor
        )
        {
            _context = context;
            _autorizacao = autorizacao;
            _motor = motor;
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

            // ========================================================
            // 5. Confirmacao mediante validacao do motor
            // ========================================================

            if (transicao.ExigeValidacaoMotor)
            {
                return await ConfirmarComMotorAsync(
                    principal,
                    usuarioId,
                    equivalencia,
                    versaoEsperada,
                    transicao.MotivoDecisao,
                    cancellationToken
                );
            }

            return await PersistirDecisaoAsync(
                equivalencia,
                usuarioId,
                acao,
                transicao.NovoStatus,
                transicao.MotivoDecisao,
                null,
                cancellationToken
            );

        }

        // ============================================================
        // CI-024.06.04 - Persistencia compartilhada das decisoes
        // ============================================================

        private async Task<ResultadoPersistencia>
            PersistirDecisaoAsync(
                EquivalenciaProduto equivalencia,
                string usuarioId,
                string acao,
                string novoStatus,
                string? motivoDecisao,
                string? versaoMotor,
                CancellationToken cancellationToken
            )
        {
            // ========================================================
            // 1. Atualizacao da equivalencia
            // ========================================================

            DateTime agora = DateTime.UtcNow;

            string statusAnterior = equivalencia.Status;

            long novaVersao = equivalencia.Versao + 1;

            equivalencia.Status = novoStatus;

            equivalencia.RevisorId = usuarioId;

            equivalencia.MotivoDecisao = motivoDecisao;

            equivalencia.Metodo = "revisao_manual";

            equivalencia.Referencia =
                $"equivalencia:{equivalencia.Id}:versao:{novaVersao}";

            equivalencia.DataDecisaoUtc = agora;

            equivalencia.AtualizadoEmUtc = agora;

            equivalencia.Versao = novaVersao;

            // Preenche os dados de confirmacao somente quando
            // existe uma versao validada do motor.

            equivalencia.DataConfirmacaoUtc =
                versaoMotor is not null
                    ? agora
                    : null;

            equivalencia.VersaoMotor = versaoMotor;

            // ========================================================
            // 2. Registro do evento de auditoria
            // ========================================================

            var evento = CriarEvento(
                equivalencia,
                usuarioId,
                acao,
                statusAnterior,
                motivoDecisao,
                agora
            );

            _context.EquivalenciasProdutosHistorico.Add(
                evento
            );

            // ========================================================
            // 3. Persistencia e controle de concorrencia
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
            // 4. Retorno da decisao registrada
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

        // ============================================================
        // CI-024.06.04 - Revalidacao das evidencias originais
        // ============================================================

        private async Task<
            IdentidadeEquivalenciaService.ResultadoValidacao?>
            ObterEvidenciaAtualAsync(
                ClaimsPrincipal? principal,
                EquivalenciaProduto equivalencia,
                CancellationToken cancellationToken
            )
        {
            var autorizacao =
                await _autorizacao.AutorizarParAsync(
                    principal,
                    equivalencia.ItemLancamentoIdA,
                    equivalencia.ItemLancamentoIdB,
                    cancellationToken
                );

            if (!autorizacao.PodeAvaliarMotor
                || !string.Equals(
                    autorizacao.UsuarioId,
                    equivalencia.UsuarioId,
                    StringComparison.Ordinal))
            {
                return null;
            }

            var identidade = autorizacao.Identidade;

            if (identidade is null
                || !identidade.Valido
                || identidade.ProdutoA is null
                || identidade.ProdutoB is null)
            {
                return null;
            }

            var produtoA = identidade.ProdutoA;
            var produtoB = identidade.ProdutoB;

            if (identidade.ChavePar != equivalencia.ChavePar
                || produtoA.ItemLancamentoId
                    != equivalencia.ItemLancamentoIdA
                || produtoB.ItemLancamentoId
                    != equivalencia.ItemLancamentoIdB
                || produtoA.IdentificadorProduto
                    != equivalencia.IdentificadorA
                || produtoB.IdentificadorProduto
                    != equivalencia.IdentificadorB
                || produtoA.Descricao
                    != equivalencia.DescricaoA
                || produtoB.Descricao
                    != equivalencia.DescricaoB)
            {
                return null;
            }

            return identidade;
        }

        // ============================================================
        // CI-024.06.04 - Confirmacao integrada com o motor Python
        // ============================================================

        private async Task<ResultadoPersistencia>
            ConfirmarComMotorAsync(
                ClaimsPrincipal? principal,
                string usuarioId,
                EquivalenciaProduto equivalencia,
                long versaoEsperada,
                string? motivoDecisao,
                CancellationToken cancellationToken
            )
        {
            if (_context.Database.IsRelational()
                && _context.Database.CurrentTransaction is not null)
            {
                return Falha(
                    "conflito",
                    "transacao_externa_ativa"
                );
            }

            // ========================================================
            // 1. Valida as evidencias antes de consultar o Python
            // ========================================================

            var evidenciaAntes =
                await ObterEvidenciaAtualAsync(
                    principal,
                    equivalencia,
                    cancellationToken
                );

            if (evidenciaAntes?.ProdutoA is null
                || evidenciaAntes.ProdutoB is null)
            {
                return Falha(
                    "revisao",
                    "evidencia_alterada_ou_indisponivel"
                );
            }

            // ========================================================
            // 2. Consulta o motor fora da transacao
            // ========================================================

            var resultadoMotor =
                await _motor.AvaliarAsync(
                    evidenciaAntes.ProdutoA.Descricao,
                    evidenciaAntes.ProdutoB.Descricao,
                    cancellationToken
                );

            if (!resultadoMotor.PodeConfirmar)
            {
                return Falha(
                    "revisao",
                    resultadoMotor.Motivo
                        ?? "motor_validacao_rejeitada"
                );
            }

            if (resultadoMotor.VersaoMotor
                != MotorEquivalenciaService.VersaoMotorSuportada)
            {
                return Falha(
                    "revisao",
                    "motor_versao_incompativel"
                );
            }

            long equivalenciaId = equivalencia.Id;

            cancellationToken.ThrowIfCancellationRequested();

            if (_context.ChangeTracker.HasChanges())
            {
                return Falha(
                    "conflito",
                    "contexto_com_alteracoes_pendentes"
                );
            }

            // ========================================================
            // 3. Utiliza a estrategia de execucao do EF Core
            // ========================================================

            var estrategia =
                _context.Database.CreateExecutionStrategy();

            try
            {
                return await estrategia.ExecuteAsync(
                    async token =>
                    {
                        try
                        {
                            // ========================================
                            // 4. Inicia transacao para banco relacional
                            // ========================================

                            await using var transacao =
                                _context.Database.IsRelational()
                                    ? await _context.Database
                                        .BeginTransactionAsync(
                                            System.Data.IsolationLevel
                                                .Serializable,
                                            token
                                        )
                                    : null;

                            // ========================================
                            // 5. Recupera o estado atual
                            // ========================================

                            var atual =
                                await _context.EquivalenciasProdutos
                                    .AsTracking()
                                    .SingleOrDefaultAsync(
                                        e => e.Id == equivalenciaId
                                            && e.UsuarioId == usuarioId,
                                        token
                                    );

                            if (atual is null)
                            {
                                return Falha(
                                    "nao_encontrado",
                                    "equivalencia_nao_encontrada"
                                );
                            }

                            var entrada = _context.Entry(atual);

                            await entrada.ReloadAsync(token);

                            if (entrada.State == EntityState.Detached
                                || !string.Equals(
                                    atual.UsuarioId,
                                    usuarioId,
                                    StringComparison.Ordinal))
                            {
                                return Falha(
                                    "nao_encontrado",
                                    "equivalencia_nao_encontrada"
                                );
                            }

                            // ========================================
                            // 6. Revalida a versao e o estado
                            // ========================================

                            if (atual.Versao != versaoEsperada
                                || atual.Status
                                    != EquivalenciaProduto.StatusPendente)
                            {
                                return new ResultadoPersistencia(
                                    false,
                                    "conflito",
                                    "versao_desatualizada",
                                    atual.Id,
                                    atual.Status,
                                    atual.Versao
                                );
                            }

                            // ========================================
                            // 7. Revalida as evidencias na transacao
                            // ========================================

                            var evidenciaDepois =
                                await ObterEvidenciaAtualAsync(
                                    principal,
                                    atual,
                                    token
                                );

                            if (evidenciaDepois is null
                                || !Equals(
                                    evidenciaAntes,
                                    evidenciaDepois
                                ))
                            {
                                return Falha(
                                    "revisao",
                                    "evidencia_alterada_ou_indisponivel"
                                );
                            }

                            // ========================================
                            // 8. Persiste confirmacao e auditoria
                            // ========================================

                            var resultado =
                                await PersistirDecisaoAsync(
                                    atual,
                                    usuarioId,
                                    "confirmar",
                                    EquivalenciaProduto.StatusConfirmada,
                                    motivoDecisao,
                                    resultadoMotor.VersaoMotor,
                                    token
                                );

                            if (!resultado.Sucesso)
                            {
                                return resultado;
                            }

                            // ========================================
                            // 9. Confirma a transacao
                            // ========================================

                            if (transacao is not null)
                            {
                                await transacao.CommitAsync(token);
                            }

                            return resultado;
                        }
                        catch
                        {
                            // Descarta estado rastreado em caso de falha.
                            // Permite que uma nova tentativa consulte
                            // novamente os dados atuais.

                            _context.ChangeTracker.Clear();

                            throw;
                        }
                    },
                    cancellationToken
                );
            }

            catch (Exception ex)
                when (EhConflitoTransacionalMySql(ex))
            {
                _context.ChangeTracker.Clear();

                return Falha(
                    "conflito",
                    "alteracao_concorrente"
                );
            }
        }


        // ============================================================
        // Identificacao de concorrencia transacional MySQL
        // ============================================================

        private static bool EhConflitoTransacionalMySql(
            Exception exception
        )
        {
            Exception? atual = exception;

            while (atual is not null)
            {
                if (atual is MySqlException mysql
                    && mysql.Number is 1205 or 1213)
                {
                    return true;
                }

                atual = atual.InnerException;
            }

            return false;
        }
    }


}
