
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Financeiro.Api.Models;
using Financeiro.Api.Models.DTO;
using FinanceiroApi.Data;

namespace FinanceiroApi.Services
{
    // ========================================================
    // CI-024.06.05.05 - Consulta de equivalencias confirmadas
    // ========================================================

    public class ConsultaEquivalenciasHistoricoService
    {
        private readonly AppDbContext _context;

        private readonly AutorizacaoEquivalenciaService
            _autorizacao;

        public const int LimiteConfirmacoes = 500;

        public ConsultaEquivalenciasHistoricoService(
            AppDbContext context,
            AutorizacaoEquivalenciaService autorizacao
        )
        {
            _context = context;
            _autorizacao = autorizacao;
        }

        // ====================================================
        // 1. Consulta segura de equivalencias
        // ====================================================

        public async Task<ResultadoConsultaEquivalenciasDto>
            ConsultarAsync(
                ClaimsPrincipal? principal,
                ResultadoConsultaHistoricoDto? historico,
                CancellationToken cancellationToken = default
            )
        {
            cancellationToken.ThrowIfCancellationRequested();

            string? usuarioId =
                AutorizacaoEquivalenciaService
                    .ObterUsuarioId(principal);

            if (usuarioId is null ||
                usuarioId != usuarioId.Trim())
            {
                return Falha(
                    "nao_autenticado",
                    "usuario_nao_identificado"
                );
            }

            // ================================================
            // 2. Valida o resultado da consulta historica
            // ================================================

            if (historico is null
                || !historico.Sucesso
                || historico.Status != "ok"
                || historico.Registros is null
                || historico.Registros.Count >
                    HistoricoPrecosService.LimiteRegistros)
            {
                return Falha(
                    "invalido",
                    "historico_invalido"
                );
            }

            if (historico.Registros.Any(r =>
                r is null
                || !string.Equals(
                    r.UsuarioId,
                    usuarioId,
                    StringComparison.Ordinal
                )))
            {
                return Falha(
                    "invalido",
                    "historico_usuario_incompativel"
                );
            }

            // ================================================
            // 3. Identidades comerciais presentes no historico
            // ================================================

            var pares = historico.Registros

                .Where(r =>
                    !string.IsNullOrWhiteSpace(
                        r.IdentificadorProduto
                    )
                    && !string.IsNullOrWhiteSpace(
                        r.Descricao
                    )
                )

                .Select(r => (
                    Identificador: r.IdentificadorProduto!,
                    Descricao: r.Descricao!
                ))

                .ToHashSet();

            var identificadores = pares

                .Select(p => p.Identificador)

                .Distinct(StringComparer.Ordinal)

                .ToArray();

            if (identificadores.Length < 2)
            {
                return Sucesso(
                    Array.Empty<
                        ConfirmacaoEquivalenciaHistoricoDto>()
                );
            }

            // ================================================
            // 4. Consistencia das leituras relacionais
            // ================================================

            if (!_context.Database.IsRelational())
            {
                return await ConsultarInternoAsync(
                    principal,
                    usuarioId,
                    pares,
                    identificadores,
                    cancellationToken
                );
            }

            // Reaproveita uma transacao externa somente
            // quando seu isolamento protege as leituras.

            var transacaoAtual =
                _context.Database.CurrentTransaction;

            if (transacaoAtual is not null)
            {
                var isolamento =
                    transacaoAtual.GetDbTransaction()
                        .IsolationLevel;

                if (isolamento != IsolationLevel.RepeatableRead
                    && isolamento != IsolationLevel.Serializable)
                {
                    return Falha(
                        "conflito",
                        "isolamento_insuficiente"
                    );
                }

                return await ConsultarInternoAsync(
                    principal,
                    usuarioId,
                    pares,
                    identificadores,
                    cancellationToken
                );
            }

            var estrategia =
                _context.Database.CreateExecutionStrategy();

            return await estrategia.ExecuteAsync(
                async token =>
                {
                    await using var transacao =
                        await _context.Database
                            .BeginTransactionAsync(
                                IsolationLevel.RepeatableRead,
                                token
                            );

                    var resultado =
                        await ConsultarInternoAsync(
                            principal,
                            usuarioId,
                            pares,
                            identificadores,
                            token
                        );

                    await transacao.CommitAsync(token);

                    return resultado;
                },
                cancellationToken
            );
        }

        // ====================================================
        // 5. Consulta das confirmacoes candidatas
        // ====================================================

        private async Task<ResultadoConsultaEquivalenciasDto>
            ConsultarInternoAsync(
                ClaimsPrincipal? principal,
                string usuarioId,
                HashSet<(
                    string Identificador,
                    string Descricao
                )> pares,
                string[] identificadores,
                CancellationToken cancellationToken
            )
        {
            var consulta =
                from equivalencia in
                    _context.EquivalenciasProdutos
                        .AsNoTracking()

                join evento in
                    _context.EquivalenciasProdutosHistorico
                        .AsNoTracking()

                on new
                {
                    Id = equivalencia.Id,

                    equivalencia.UsuarioId,

                    Versao = equivalencia.Versao
                }

                equals new
                {
                    Id = evento.EquivalenciaProdutoId,

                    evento.UsuarioId,

                    Versao = evento.VersaoEquivalencia
                }

                where equivalencia.UsuarioId == usuarioId

                    && equivalencia.Status ==
                        EquivalenciaProduto.StatusConfirmada

                    && identificadores.Contains(
                        equivalencia.IdentificadorA
                    )

                    && identificadores.Contains(
                        equivalencia.IdentificadorB
                    )

                select new
                {
                    Equivalencia = equivalencia,
                    Evento = evento
                };

            var candidatos = await consulta

                .OrderBy(r => r.Equivalencia.Id)

                .Take(LimiteConfirmacoes + 1)

                .ToListAsync(cancellationToken);

            if (candidatos.Count > LimiteConfirmacoes)
            {
                return Falha(
                    "limite_excedido",
                    "refinar_filtros_equivalencias"
                );
            }

            var confirmacoes =
                new List<ConfirmacaoEquivalenciaHistoricoDto>();

            DateTime agoraUtc = DateTime.UtcNow;

            // ================================================
            // 6. Validacao individual das confirmacoes
            // ================================================

            foreach (var grupo in candidatos.GroupBy(
                r => r.Equivalencia.Id
            ))
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Defesa adicional contra eventos duplicados.

                if (grupo.Count() != 1)
                    continue;

                var candidato = grupo.Single();

                var equivalencia = candidato.Equivalencia;

                var evento = candidato.Evento;

                if (!MetadadosValidos(
                    equivalencia,
                    evento,
                    usuarioId,
                    agoraUtc
                ))
                {
                    continue;
                }

                // Confere identificadores e descricoes
                // exatamente como foram confirmados.

                if (!pares.Contains((
                    equivalencia.IdentificadorA,
                    equivalencia.DescricaoA
                ))
                || !pares.Contains((
                    equivalencia.IdentificadorB,
                    equivalencia.DescricaoB
                )))
                {
                    continue;
                }

                // ============================================
                // 7. Revalida as evidencias originais
                // ============================================

                var evidencia =
                    await _autorizacao.RevalidarEvidenciaAsync(
                        principal,
                        equivalencia,
                        cancellationToken
                    );

                if (evidencia is null)
                    continue;

                // Datas armazenadas nas colunas UTC podem
                // retornar do MySQL sem um DateTimeKind.

                DateTime dataConfirmacaoUtc =
                    DateTime.SpecifyKind(
                        equivalencia.DataConfirmacaoUtc!.Value,
                        DateTimeKind.Utc
                    );

                confirmacoes.Add(
                    new ConfirmacaoEquivalenciaHistoricoDto(

                        EquivalenciaId: equivalencia.Id,

                        Versao: equivalencia.Versao,

                        UsuarioId: usuarioId,

                        IdentificadorA:
                            equivalencia.IdentificadorA,

                        DescricaoA:
                            equivalencia.DescricaoA,

                        IdentificadorB:
                            equivalencia.IdentificadorB,

                        DescricaoB:
                            equivalencia.DescricaoB,

                        RevisorId:
                            equivalencia.RevisorId!,

                        Referencia:
                            equivalencia.Referencia!,

                        DataConfirmacaoUtc:
                            dataConfirmacaoUtc,

                        Metodo:
                            equivalencia.Metodo!,

                        VersaoMotor:
                            equivalencia.VersaoMotor!
                    )
                );
            }

            return Sucesso(confirmacoes.AsReadOnly());
        }

        // ====================================================
        // 8. Valida os metadados e o evento de auditoria
        // ====================================================

        private static bool MetadadosValidos(
            EquivalenciaProduto equivalencia,
            EquivalenciaProdutoHistorico evento,
            string usuarioId,
            DateTime agoraUtc
        )
        {
            if (equivalencia.Id <= 0

                || equivalencia.Versao < 2

                || equivalencia.UsuarioId != usuarioId

                || equivalencia.Status !=
                    EquivalenciaProduto.StatusConfirmada

                || equivalencia.RevisorId != usuarioId

                || equivalencia.Metodo != "revisao_manual"

                || equivalencia.VersaoMotor !=
                    MotorEquivalenciaService
                        .VersaoMotorSuportada

                || equivalencia.Referencia !=
                    $"equivalencia:{equivalencia.Id}:versao:{equivalencia.Versao}"

                || equivalencia.DataConfirmacaoUtc is null)
            {
                return false;
            }

            DateTime confirmacao =
                equivalencia.DataConfirmacaoUtc.Value;

            if (confirmacao.Kind == DateTimeKind.Local

                || confirmacao == default

                || confirmacao > agoraUtc

                || confirmacao < equivalencia.CriadoEmUtc

                || equivalencia.DataDecisaoUtc != confirmacao

                || equivalencia.AtualizadoEmUtc != confirmacao)
            {
                return false;
            }

            // Confere o evento associado a versao atual.

            return evento.Id > 0

                && evento.EquivalenciaProdutoId ==
                    equivalencia.Id

                && evento.UsuarioId == usuarioId

                && evento.VersaoEquivalencia ==
                    equivalencia.Versao

                && evento.ChavePar ==
                    equivalencia.ChavePar

                && evento.Acao == "confirmar"

                && evento.StatusAnterior ==
                    EquivalenciaProduto.StatusPendente

                && evento.StatusNovo ==
                    EquivalenciaProduto.StatusConfirmada

                && evento.RevisorId ==
                    equivalencia.RevisorId

                && evento.Referencia ==
                    equivalencia.Referencia

                && evento.MotivoDecisao ==
                    equivalencia.MotivoDecisao

                && evento.ItemLancamentoIdA ==
                    equivalencia.ItemLancamentoIdA

                && evento.IdentificadorA ==
                    equivalencia.IdentificadorA

                && evento.DescricaoA ==
                    equivalencia.DescricaoA

                && evento.ItemLancamentoIdB ==
                    equivalencia.ItemLancamentoIdB

                && evento.IdentificadorB ==
                    equivalencia.IdentificadorB

                && evento.DescricaoB ==
                    equivalencia.DescricaoB

                && evento.Metodo ==
                    equivalencia.Metodo

                && evento.VersaoMotor ==
                    equivalencia.VersaoMotor

                && evento.VersaoPolitica ==
                    PoliticaDecisaoEquivalenciaService
                        .VersaoPolitica

                && evento.DataEventoUtc == confirmacao;
        }

        // ====================================================
        // 9. Resultados da consulta
        // ====================================================

        private static ResultadoConsultaEquivalenciasDto
            Sucesso(
                IReadOnlyList<
                    ConfirmacaoEquivalenciaHistoricoDto>
                    confirmacoes
            )
        {
            return new ResultadoConsultaEquivalenciasDto(
                true,
                "ok",
                null,
                confirmacoes
            );
        }

        private static ResultadoConsultaEquivalenciasDto
            Falha(
                string status,
                string motivo
            )
        {
            return new ResultadoConsultaEquivalenciasDto(
                false,
                status,
                motivo,
                Array.Empty<
                    ConfirmacaoEquivalenciaHistoricoDto>()
            );
        }
    }
}
