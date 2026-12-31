using System;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

using Financeiro.Api.Models.DTO;
using FinanceiroApi.Data;

namespace FinanceiroApi.Services
{
    // ========================================================
    // COMPRAS INTELIGENTES
    // CI-024.06.06.05 - Orquestracao da comparacao de precos
    // ========================================================

    public sealed class ComparacaoPrecosService
    {
        private const int LimiteRegistros = 20;

        private const int LimiteDiasPreco = 30;

        private const string VersaoContrato = "1.0.0";

        private readonly AppDbContext _context;

        private readonly HistoricoPrecosService _historico;

        private readonly ConsultaEquivalenciasHistoricoService
            _equivalencias;

        private readonly IMotorComparacaoPrecosService _motor;

        private readonly TimeProvider _relogio;

        public ComparacaoPrecosService(
            AppDbContext context,
            HistoricoPrecosService historico,
            ConsultaEquivalenciasHistoricoService equivalencias,
            IMotorComparacaoPrecosService motor,
            TimeProvider? relogio = null
        )
        {
            _context = context;

            _historico = historico;

            _equivalencias = equivalencias;

            _motor = motor;

            _relogio = relogio ?? TimeProvider.System;
        }

        // ====================================================
        // 1. Entrada principal da comparacao
        // ====================================================

        public async Task<ResultadoMotorComparacaoPrecos>
            CompararAsync(
                ClaimsPrincipal? principal,
                ConsultaComparacaoPrecosDto? consulta,
                CancellationToken cancellationToken = default
            )
        {
            cancellationToken.ThrowIfCancellationRequested();

            string? usuarioId =
                AutorizacaoEquivalenciaService
                    .ObterUsuarioId(principal);

            if (
                usuarioId is null
                || usuarioId != usuarioId.Trim()
            )
            {
                return Falha(
                    "nao_autenticado",
                    "usuario_nao_identificado"
                );
            }

            // ================================================
            // 2. Valida a selecao
            // ================================================

            if (
                consulta is null
                || consulta.ItemIdReferencia <= 0
                || consulta.ItensIds is null
                || consulta.ItensIds.Count < 2
                || consulta.ItensIds.Count > LimiteRegistros
            )
            {
                return Falha(
                    "invalido",
                    "selecao_invalida"
                );
            }

            int[] ids = consulta.ItensIds.ToArray();

            if (
                ids.Any(id => id <= 0)

                || ids.Distinct().Count() != ids.Length

                || !ids.Contains(
                    consulta.ItemIdReferencia
                )
            )
            {
                return Falha(
                    "invalido",
                    "selecao_invalida"
                );
            }

            // ================================================
            // 3. Define a data de referencia no servidor
            // ================================================

            TimeZoneInfo fuso;

            try
            {
                fuso = ObterFusoHorario();
            }
            catch (TimeZoneNotFoundException)
            {
                return Falha(
                    "revisao",
                    "fuso_horario_indisponivel"
                );
            }
            catch (InvalidTimeZoneException)
            {
                return Falha(
                    "revisao",
                    "fuso_horario_invalido"
                );
            }

            DateTime agoraUtc =
                _relogio.GetUtcNow().UtcDateTime;

            DateTime agoraLocal =
                TimeZoneInfo.ConvertTimeFromUtc(
                    agoraUtc,
                    fuso
                );

            DateOnly dataReferencia =
                DateOnly.FromDateTime(agoraLocal);

            var filtro = new FiltroHistoricoPrecosDto(

                DataInicio:
                    dataReferencia
                        .AddDays(-LimiteDiasPreco)
                        .ToDateTime(TimeOnly.MinValue),

                DataFimExclusiva:
                    dataReferencia
                        .AddDays(1)
                        .ToDateTime(TimeOnly.MinValue)
            );

            // ================================================
            // 4. Prepara dados em uma leitura consistente
            // ================================================

            PreparacaoComparacao preparacao;

            if (_context.Database.IsRelational())
            {
                // Este servico deve controlar a propria
                // transacao e encerra-la antes da chamada HTTP.

                if (
                    _context.Database.CurrentTransaction
                        is not null

                    || System.Transactions.Transaction.Current
                        is not null
                )
                {
                    return Falha(
                        "conflito",
                        "transacao_externa_nao_permitida"
                    );
                }

                var estrategia =
                    _context.Database
                        .CreateExecutionStrategy();

                preparacao =
                    await estrategia.ExecuteAsync(
                        async token =>
                        {
                            await using var transacao =
                                await _context.Database
                                    .BeginTransactionAsync(
                                        IsolationLevel.RepeatableRead,
                                        token
                                    );

                            var resultado =
                                await PrepararComparacaoAsync(
                                    principal!,
                                    usuarioId,
                                    ids,
                                    consulta.ItemIdReferencia,
                                    filtro,
                                    dataReferencia,
                                    agoraUtc,
                                    fuso,
                                    token
                                );

                            await transacao.CommitAsync(token);

                            return resultado;
                        },
                        cancellationToken
                    );
            }
            else
            {
                // Permite testes com Entity Framework InMemory.

                preparacao =
                    await PrepararComparacaoAsync(
                        principal!,
                        usuarioId,
                        ids,
                        consulta.ItemIdReferencia,
                        filtro,
                        dataReferencia,
                        agoraUtc,
                        fuso,
                        cancellationToken
                    );
            }

            if (preparacao.Erro is not null)
            {
                return preparacao.Erro;
            }

            if (preparacao.Requisicao is null)
            {
                return Falha(
                    "revisao",
                    "preparacao_invalida"
                );
            }

            // ================================================
            // 5. Executa o motor fora da transacao
            // ================================================

            cancellationToken.ThrowIfCancellationRequested();

            return await _motor.AnalisarAsync(
                preparacao.Requisicao,
                cancellationToken
            );
        }

        // ====================================================
        // 6. Recupera o historico autorizado
        // ====================================================

        private async Task<PreparacaoComparacao>
            PrepararComparacaoAsync(
                ClaimsPrincipal principal,
                string usuarioId,
                int[] ids,
                int itemIdReferencia,
                FiltroHistoricoPrecosDto filtro,
                DateOnly dataReferencia,
                DateTime agoraUtc,
                TimeZoneInfo fuso,
                CancellationToken cancellationToken
            )
        {
            var historico =
                await _historico.ConsultarAsync(
                    principal,
                    filtro,
                    cancellationToken
                );

            if (!historico.Sucesso)
            {
                return PreparacaoFalha(
                    historico.Status,
                    historico.Motivo
                        ?? "historico_indisponivel"
                );
            }

            if (
                historico.Status != "ok"

                || historico.Registros.Any(r =>
                    r.UsuarioId != usuarioId
                )
            )
            {
                return PreparacaoFalha(
                    "revisao",
                    "historico_inconsistente"
                );
            }

            var selecionados =
                historico.Registros

                    .Where(r =>
                        ids.Contains(r.ItemId)
                    )

                    .OrderBy(r => r.ItemId)

                    .ToArray();

            // Nao informa qual item existe ou pertence
            // a outro usuario.

            if (
                selecionados.Length != ids.Length

                || selecionados
                    .Select(r => r.ItemId)
                    .Distinct()
                    .Count() != ids.Length
            )
            {
                return PreparacaoFalha(
                    "nao_encontrado",
                    "itens_indisponiveis"
                );
            }

            // ================================================
            // 7. Valida os registros selecionados
            // ================================================

            if (selecionados.Any(r =>

                string.IsNullOrWhiteSpace(
                    r.CnpjEmitente
                )

                || string.IsNullOrWhiteSpace(
                    r.IdentificadorProduto
                )

                || string.IsNullOrWhiteSpace(
                    r.Descricao
                )

                || !double.IsFinite(r.Quantidade)

                || r.Quantidade <= 0

                || r.PrecoUnitario <= 0

                || r.ValorTotal is null

                || r.ValorTotal <= 0

                || r.OrigemValor != "fiscal_extraido"

                || r.QuantidadeRefereEmbalagem
            ))
            {
                return PreparacaoFalha(
                    "revisao",
                    "dados_fiscais_insuficientes"
                );
            }

            // Um registro por estabelecimento.

            if (
                selecionados
                    .Select(r => r.CnpjEmitente)
                    .Distinct(StringComparer.Ordinal)
                    .Count() != selecionados.Length
            )
            {
                return PreparacaoFalha(
                    "revisao",
                    "estabelecimento_duplicado"
                );
            }

            // ================================================
            // 8. Consulta somente equivalencias relevantes
            // ================================================

            var historicoSelecionado =
                historico with
                {
                    Registros = selecionados
                };

            var equivalencias =
                await _equivalencias.ConsultarAsync(
                    principal,
                    historicoSelecionado,
                    cancellationToken
                );

            if (!equivalencias.Sucesso)
            {
                return PreparacaoFalha(
                    equivalencias.Status,

                    equivalencias.Motivo
                        ?? "equivalencias_indisponiveis"
                );
            }

            if (
                equivalencias.Status != "ok"

                || equivalencias.Confirmacoes.Any(c =>

                    c.UsuarioId != usuarioId

                    || c.RevisorId != usuarioId

                    || c.DataConfirmacaoUtc.Kind
                        != DateTimeKind.Utc

                    || c.DataConfirmacaoUtc > agoraUtc
                )
            )
            {
                return PreparacaoFalha(
                    "revisao",
                    "equivalencias_inconsistentes"
                );
            }

            // ================================================
            // 9. Exige confirmacao direta de todos os pares
            // ================================================

            int totalPares =
                selecionados.Length
                * (selecionados.Length - 1) / 2;

            if (
                equivalencias.Confirmacoes.Count
                    != totalPares
            )
            {
                return PreparacaoFalha(
                    "revisao",
                    "confirmacao_ausente_ou_ambigua"
                );
            }

            for (
                int i = 0;
                i < selecionados.Length;
                i++
            )
            {
                for (
                    int j = i + 1;
                    j < selecionados.Length;
                    j++
                )
                {
                    var registroA = selecionados[i];

                    var registroB = selecionados[j];

                    int totalConfirmacoes =
                        equivalencias.Confirmacoes.Count(
                            c => ConfirmacaoCorresponde(
                                c,
                                registroA,
                                registroB
                            )
                        );

                    if (totalConfirmacoes != 1)
                    {
                        return PreparacaoFalha(
                            "revisao",
                            "confirmacao_ausente_ou_ambigua"
                        );
                    }
                }
            }

            // ================================================
            // 10. Converte os registros para o contrato Python
            // ================================================

            var registrosMotor =
                selecionados.Select(r =>
                    new RegistroComparacaoPrecoDto(

                        ItemId: r.ItemId,

                        LancamentoId: r.LancamentoId,

                        UsuarioId: r.UsuarioId,

                        Estabelecimento: r.Estabelecimento,

                        CnpjEmitente: r.CnpjEmitente,

                        DataEmissao:
                            FormatarDataHora(
                                r.DataEmissao
                            ),

                        Descricao: r.Descricao,

                        DescricaoNormalizada:
                            r.DescricaoNormalizada,

                        CodigoProduto: r.CodigoProduto,

                        IdentificadorProduto:
                            r.IdentificadorProduto,

                        Quantidade:
                            r.Quantidade.ToString(
                                "R",
                                CultureInfo.InvariantCulture
                            ),

                        Unidade: r.Unidade,

                        PrecoUnitario:
                            r.PrecoUnitario.ToString(
                                CultureInfo.InvariantCulture
                            ),

                        ValorTotal:
                            r.ValorTotal?.ToString(
                                CultureInfo.InvariantCulture
                            ),

                        OrigemValor: r.OrigemValor,

                        MetodoExtracao:
                            r.MetodoExtracao,

                        QuantidadeRefereEmbalagem:
                            r.QuantidadeRefereEmbalagem
                    )
                )
                .ToArray();

            // ================================================
            // 11. Converte as confirmacoes auditadas
            // ================================================

            var confirmacoesMotor =
                equivalencias.Confirmacoes.Select(c =>
                    new ConfirmacaoComparacaoPrecoDto(

                        EquivalenciaId: c.EquivalenciaId,

                        Versao: c.Versao,

                        UsuarioId: c.UsuarioId,

                        IdentificadorA: c.IdentificadorA,

                        DescricaoA: c.DescricaoA,

                        IdentificadorB: c.IdentificadorB,

                        DescricaoB: c.DescricaoB,

                        RevisorId: c.RevisorId,

                        Referencia: c.Referencia,

                        DataConfirmacao:
                            FormatarDataHora(
                                TimeZoneInfo.ConvertTimeFromUtc(
                                    c.DataConfirmacaoUtc,
                                    fuso
                                )
                            ),

                        Metodo: c.Metodo,

                        VersaoMotor: c.VersaoMotor
                    )
                )
                .ToArray();

            // ================================================
            // 12. Constroi a requisicao final
            // ================================================

            var requisicao =
                new ComparacaoPrecosRequestDto(

                    VersaoContrato: VersaoContrato,

                    UsuarioId: usuarioId,

                    ItemIdReferencia: itemIdReferencia,

                    DataReferencia:
                        dataReferencia.ToString(
                            "yyyy-MM-dd",
                            CultureInfo.InvariantCulture
                        ),

                    Registros: registrosMotor,

                    Confirmacoes: confirmacoesMotor
                );

            return new PreparacaoComparacao(
                requisicao,
                null
            );
        }

        // ====================================================
        // 13. Valida identidade direta e descricao original
        // ====================================================

        private static bool ConfirmacaoCorresponde(
            ConfirmacaoEquivalenciaHistoricoDto confirmacao,
            RegistroHistoricoPrecoDto registroA,
            RegistroHistoricoPrecoDto registroB
        )
        {
            return
                (
                    confirmacao.IdentificadorA
                        == registroA.IdentificadorProduto

                    && confirmacao.DescricaoA
                        == registroA.Descricao

                    && confirmacao.IdentificadorB
                        == registroB.IdentificadorProduto

                    && confirmacao.DescricaoB
                        == registroB.Descricao
                )
                ||
                (
                    confirmacao.IdentificadorA
                        == registroB.IdentificadorProduto

                    && confirmacao.DescricaoA
                        == registroB.Descricao

                    && confirmacao.IdentificadorB
                        == registroA.IdentificadorProduto

                    && confirmacao.DescricaoB
                        == registroA.Descricao
                );
        }

        // ====================================================
        // 14. Horario oficial da comparacao
        // ====================================================

        private static TimeZoneInfo ObterFusoHorario()
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(
                    "America/Sao_Paulo"
                );
            }
            catch (TimeZoneNotFoundException)
            {
                return TimeZoneInfo.FindSystemTimeZoneById(
                    "E. South America Standard Time"
                );
            }
        }

        private static string FormatarDataHora(
            DateTime data
        )
        {
            return data.ToString(
                "yyyy-MM-dd'T'HH:mm:ss.ffffff",
                CultureInfo.InvariantCulture
            );
        }

        // ====================================================
        // 15. Resultado interno da preparacao
        // ====================================================

        private sealed record PreparacaoComparacao(
            ComparacaoPrecosRequestDto? Requisicao,
            ResultadoMotorComparacaoPrecos? Erro
        );

        private static PreparacaoComparacao PreparacaoFalha(
            string status,
            string motivo
        )
        {
            return new PreparacaoComparacao(
                null,
                Falha(status, motivo)
            );
        }

        private static ResultadoMotorComparacaoPrecos Falha(
            string status,
            string motivo
        )
        {
            return new ResultadoMotorComparacaoPrecos(
                false,
                status,
                motivo,
                null
            );
        }
    }
}