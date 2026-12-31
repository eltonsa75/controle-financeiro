using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Financeiro.Api.Models.DTO;
using FinanceiroApi.Services;

namespace Financeiro.Api.Controllers
{
    // ========================================================
    // COMPRAS INTELIGENTES
    // CI-024.06.06.06 - Comparacao de precos autenticada
    // ========================================================

    [ApiController]
    [Authorize]
    [Route("api/comparacao-precos")]

    [ResponseCache(
        NoStore = true,
        Location = ResponseCacheLocation.None
    )]

    public sealed class ComparacaoPrecosController
        : ControllerBase
    {
        private readonly ComparacaoPrecosService _service;

        private static readonly string[] LimitacoesPublicas =
        {
            "precos_historicos_observados",
            "disponibilidade_nao_verificada",
            "descontos_globais_nao_considerados"
        };

        private static readonly HashSet<string>
            MotivosPublicosPermitidos = new(
                StringComparer.Ordinal
            )
        {
            "dados_fiscais_insuficientes",
            "estabelecimento_duplicado",
            "confirmacao_ausente_ou_ambigua",
            "amostra_insuficiente",
            "registro_nao_identificado",
            "multiplas_observacoes_mesmo_estabelecimento",
            "preco_nao_elegivel",
            "estabelecimentos_nao_comparaveis",
            "alternativa_nao_encontrada",
            "comparacao_nao_elegivel",
            "quantidade_referencia_invalida",
            "valor_referencia_invalido",
            "calculo_economia_invalido"
        };

        public ComparacaoPrecosController(
            ComparacaoPrecosService service
        )
        {
            _service = service;
        }

        // ====================================================
        // 1. Endpoint publico
        // ====================================================

        [HttpPost("analisar")]

        [Consumes("application/json")]
        [Produces("application/json")]

        [RequestSizeLimit(8 * 1024)]

        [ProducesResponseType(
            typeof(ComparacaoPrecosPublicaDto),
            200
        )]

        [ProducesResponseType(400)]
        [ProducesResponseType(401)]
        [ProducesResponseType(404)]
        [ProducesResponseType(409)]
        [ProducesResponseType(422)]
        [ProducesResponseType(503)]

        public async Task<IActionResult> Analisar(
            [FromBody] ConsultaComparacaoPrecosDto? consulta,
            CancellationToken cancellationToken
        )
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (
                User.Identity?.IsAuthenticated != true
            )
            {
                return Challenge();
            }

            var resultado =
                await _service.CompararAsync(
                    User,
                    consulta,
                    cancellationToken
                );

            // ================================================
            // 2. Tratamento de falhas
            // ================================================

            if (!resultado.Sucesso)
            {
                return TratarFalha(
                    resultado,
                    consulta
                );
            }

            if (resultado.Dados is null)
            {
                return StatusCode(
                    503,
                    new
                    {
                        status = "indisponivel",
                        motivo = "comparacao_indisponivel"
                    }
                );
            }

            // ================================================
            // 3. Converte para resposta publica
            // ================================================

            var resposta =
                ConverterResposta(
                    resultado.Dados
                );

            if (resposta.Status == "invalido")
            {
                return UnprocessableEntity(
                    resposta
                );
            }

            if (
                resposta.Status != "classificado"
                && resposta.Status != "revisao"
            )
            {
                return StatusCode(
                    503,
                    new
                    {
                        status = "indisponivel",
                        motivo = "comparacao_indisponivel"
                    }
                );
            }

            return Ok(resposta);
        }

        // ====================================================
        // 4. Tratamento seguro de erros
        // ====================================================

        private IActionResult TratarFalha(
            ResultadoMotorComparacaoPrecos resultado,
            ConsultaComparacaoPrecosDto? consulta
        )
        {
            switch (resultado.Status)
            {
                case "nao_autenticado":

                    return Challenge();

                case "invalido":

                    return BadRequest(
                        new
                        {
                            status = "invalido",
                            motivo = "selecao_invalida"
                        }
                    );

                case "nao_encontrado":

                    return NotFound(
                        new
                        {
                            status = "nao_encontrado",
                            motivo = "itens_indisponiveis"
                        }
                    );

                case "conflito":

                    return Conflict(
                        new
                        {
                            status = "conflito",
                            motivo = "comparacao_nao_disponivel"
                        }
                    );

                case "revisao":

                    if (
                        resultado.Motivo is not null

                        && MotivosPublicosPermitidos.Contains(
                            resultado.Motivo
                        )
                    )
                    {
                        return Ok(
                            CriarRespostaRevisao(
                                consulta?.ItemIdReferencia ?? 0,
                                resultado.Motivo
                            )
                        );
                    }

                    break;
            }

            // Nao encaminha detalhes internos do Python,
            // do HttpClient ou da infraestrutura.

            return StatusCode(
                503,
                new
                {
                    status = "indisponivel",
                    motivo = "comparacao_indisponivel"
                }
            );
        }

        // ====================================================
        // 5. Resposta de negocio sem comparacao disponivel
        // ====================================================

        private static ComparacaoPrecosPublicaDto
            CriarRespostaRevisao(
                int itemIdReferencia,
                string motivo
            )
        {
            return new ComparacaoPrecosPublicaDto(

                Status: "revisao",

                ItemIdReferencia: itemIdReferencia,

                DataReferencia: null,

                RankingDisponivel: false,

                EconomiaDisponivel: false,

                PrecoAtualConfirmado: false,

                TotalEstabelecimentos: 0,

                TotalComparacoes: 0,

                UnidadeBase: null,

                Dimensao: null,

                Ranking:
                    Array.Empty<RankingPrecoPublicoDto>(),

                Economia: null,

                Motivos: new[] { motivo },

                Limitacoes: LimitacoesPublicas.ToArray()
            );
        }

        // ====================================================
        // 6. Projecao da resposta do motor
        // ====================================================

        private static ComparacaoPrecosPublicaDto
            ConverterResposta(
                ComparacaoPrecosResponseDto dados
            )
        {
            var ranking =
                dados.Ranking.Select(r =>
                    new RankingPrecoPublicoDto(

                        Posicao: r.Posicao,

                        ItemId: r.ItemId,

                        CnpjEmitente: r.CnpjEmitente,

                        Estabelecimento: r.Estabelecimento,

                        Descricao: r.Descricao,

                        DataEmissao: r.DataEmissao,

                        PrecoPadronizado:
                            r.PrecoPadronizado,

                        UnidadeBase: r.UnidadeBase,

                        Dimensao: r.Dimensao,

                        IdadePrecoDias: r.IdadePrecoDias
                    )
                )
                .ToArray();

            EconomiaPotencialPublicaDto? economia = null;

            if (
                dados.EconomiaDisponivel
                && dados.Economia is not null
            )
            {
                var e = dados.Economia;

                economia =
                    new EconomiaPotencialPublicaDto(

                        Status: e.Status,

                        ItemIdReferencia:
                            e.ItemIdReferencia,

                        ItemIdAlternativo:
                            e.ItemIdAlternativo,

                        EstabelecimentoReferencia:
                            e.EstabelecimentoReferencia,

                        EstabelecimentoAlternativo:
                            e.EstabelecimentoAlternativo,

                        QuantidadeBase:
                            e.QuantidadeBase,

                        UnidadeBase:
                            e.UnidadeBase,

                        PrecoReferencia:
                            e.PrecoReferencia,

                        PrecoAlternativo:
                            e.PrecoAlternativo,

                        ValorCompraReferencia:
                            e.ValorCompraReferencia,

                        ValorCompraEstimado:
                            e.ValorCompraEstimado,

                        DiferencaFinanceira:
                            e.DiferencaFinanceira,

                        EconomiaPotencial:
                            e.EconomiaPotencial,

                        EconomiaPercentual:
                            e.EconomiaPercentual,

                        CustoAdicional:
                            e.CustoAdicional,

                        PossuiEconomia:
                            e.PossuiEconomia
                    );
            }

            var motivos =
                dados.Motivos

                    .Where(m =>
                        MotivosPublicosPermitidos.Contains(m)
                    )

                    .Distinct(StringComparer.Ordinal)

                    .ToArray();

            if (
                motivos.Length == 0

                && (
                    !dados.RankingDisponivel
                    || !dados.EconomiaDisponivel
                )
            )
            {
                motivos = new[]
                {
                    "comparacao_nao_disponivel"
                };
            }

            return new ComparacaoPrecosPublicaDto(

                Status: dados.Status,

                ItemIdReferencia:
                    dados.ItemIdReferencia,

                DataReferencia:
                    dados.DataReferencia,

                RankingDisponivel:
                    dados.RankingDisponivel,

                EconomiaDisponivel:
                    dados.EconomiaDisponivel,

                PrecoAtualConfirmado: false,

                TotalEstabelecimentos:
                    dados.TotalEstabelecimentos,

                TotalComparacoes:
                    dados.TotalComparacoes,

                UnidadeBase:
                    dados.UnidadeBase,

                Dimensao:
                    dados.Dimensao,

                Ranking: ranking,

                Economia: economia,

                Motivos: motivos,

                Limitacoes:
                    LimitacoesPublicas.ToArray()
            );
        }
    }
}