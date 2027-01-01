using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using Financeiro.Api.Models.DTO;
using FinanceiroApi.Services;

namespace Financeiro.Api.Controllers
{
    [ApiController]
    [Authorize]
    [Route("api/inteligencia-precos")]
    [ResponseCache(
        NoStore = true,
        Location = ResponseCacheLocation.None
    )]
    public class InteligenciaPrecosController : ControllerBase
    {
        private readonly HistoricoPrecosService _historico;

        public InteligenciaPrecosController(
            HistoricoPrecosService historico
        )
        {
            _historico = historico;
        }

        // ====================================================
        // CI-024.07.02.01 - Consulta de produtos
        // ====================================================

        [HttpGet("itens")]
        public async Task<IActionResult> ConsultarItens(
            [FromQuery] string? dataInicio = null,
            [FromQuery] string? dataFimExclusiva = null,
            [FromQuery] string? cnpjEmitente = null,
            [FromQuery] string? identificadorProduto = null,
            [FromQuery] int pagina = 1,
            [FromQuery] int tamanhoPagina = 50,
            CancellationToken cancellationToken = default
        )
        {
            cancellationToken.ThrowIfCancellationRequested();

            // ================================================
            // 1. Autenticacao
            // ================================================

            string? usuarioId =
                AutorizacaoEquivalenciaService
                    .ObterUsuarioId(User);

            if (usuarioId is null ||
                usuarioId != usuarioId.Trim())
            {
                return Unauthorized(new
                {
                    status = "nao_autenticado",
                    motivo = "usuario_nao_identificado"
                });
            }

            // ================================================
            // 2. Validacao da paginacao
            // ================================================

            if (pagina < 1 ||
                pagina > HistoricoPrecosService.LimiteRegistros ||
                tamanhoPagina < 1 ||
                tamanhoPagina > 100)
            {
                return BadRequest(new
                {
                    status = "invalido",
                    motivo = "paginacao_invalida"
                });
            }

            // ================================================
            // 3. Periodo da consulta
            // ================================================

            DateTime inicio;
            DateTime fim;

            if (dataInicio is null &&
                dataFimExclusiva is null)
            {
                DateTime hoje = DateTime.SpecifyKind(
                    TimeZoneInfo.ConvertTimeFromUtc(
                        DateTime.UtcNow,
                        ObterFusoBrasilia()
                    ).Date,
                    DateTimeKind.Unspecified
                );

                inicio = hoje.AddDays(-30);
                fim = hoje.AddDays(1);
            }
            else if (
                !DateTime.TryParseExact(
                    dataInicio,
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out inicio
                )
                ||
                !DateTime.TryParseExact(
                    dataFimExclusiva,
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out fim
                )
            )
            {
                return BadRequest(new
                {
                    status = "invalido",
                    motivo = "periodo_invalido"
                });
            }

            // ================================================
            // 4. Reutilizacao do servico existente
            // ================================================

            var filtro = new FiltroHistoricoPrecosDto(
                DataInicio: inicio,
                DataFimExclusiva: fim,
                CnpjEmitente: cnpjEmitente,
                IdentificadorProduto: identificadorProduto
            );

            var resultado = await _historico.ConsultarAsync(
                User,
                filtro,
                cancellationToken
            );

            // ================================================
            // 5. Tratamento dos retornos
            // ================================================

            if (!resultado.Sucesso)
            {
                var erro = new
                {
                    status = resultado.Status,
                    motivo = resultado.Motivo
                };

                return resultado.Status switch
                {
                    "nao_autenticado" =>
                        Unauthorized(erro),

                    "invalido" =>
                        BadRequest(erro),

                    "limite_excedido" =>
                        UnprocessableEntity(erro),

                    _ => StatusCode(500, new
                    {
                        status = "erro",
                        motivo = "falha_consulta_historico"
                    })
                };
            }

            // ================================================
            // 6. Ordenacao e paginacao
            // ================================================

            int totalRegistros = resultado.Registros.Count;

            int totalPaginas = (int)Math.Ceiling(
                (double)totalRegistros / tamanhoPagina
            );

            var itens = resultado.Registros

                .OrderByDescending(r => r.DataEmissao)
                .ThenByDescending(r => r.LancamentoId)
                .ThenByDescending(r => r.ItemId)

                .Skip((pagina - 1) * tamanhoPagina)
                .Take(tamanhoPagina)

                .Select(r => new ItemInteligenciaPrecosDto(
                    ItemId: r.ItemId,

                    LancamentoId: r.LancamentoId,

                    Descricao: r.Descricao,

                    DescricaoNormalizada:
                        r.DescricaoNormalizada,

                    IdentificadorProduto:
                        r.IdentificadorProduto,

                    Estabelecimento: r.Estabelecimento,

                    CnpjEmitente: r.CnpjEmitente,

                    DataEmissao: r.DataEmissao,

                    Quantidade: double.IsFinite(r.Quantidade)
                        ? r.Quantidade.ToString(
                            CultureInfo.InvariantCulture
                        )
                        : null,

                    Unidade: r.Unidade,

                    PrecoUnitario:
                        r.PrecoUnitario.ToString(
                            CultureInfo.InvariantCulture
                        ),

                    ValorTotal:
                        r.ValorTotal?.ToString(
                            CultureInfo.InvariantCulture
                        ),

                    PossuiRastreabilidadeFiscal:
                        PossuiRastreabilidadeFiscal(r)
                ))

                .ToList();

            // ================================================
            // 7. Resposta publica
            // ================================================

            return Ok(new ConsultaItensInteligenciaPrecosDto(
                Status: "ok",

                DataInicio: inicio.ToString(
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture
                ),

                DataFimExclusiva: fim.ToString(
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture
                ),

                Pagina: pagina,

                TamanhoPagina: tamanhoPagina,

                TotalRegistros: totalRegistros,

                TotalPaginas: totalPaginas,

                Itens: itens
            ));
        }

        // ====================================================
        // 8. Indicador preliminar de rastreabilidade fiscal
        // ====================================================

        private static bool PossuiRastreabilidadeFiscal(
            RegistroHistoricoPrecoDto registro
        )
        {
            return
                registro.OrigemValor == "fiscal_extraido"
                &&
                (
                    registro.MetodoExtracao == "total_explicito"
                    ||
                    registro.MetodoExtracao == "total_pos_unitario"
                )
                &&
                registro.ValorTotal is > 0;
        }

        // ====================================================
        // 9. Fuso horario
        // ====================================================

        private static TimeZoneInfo ObterFusoBrasilia()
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
    }
}