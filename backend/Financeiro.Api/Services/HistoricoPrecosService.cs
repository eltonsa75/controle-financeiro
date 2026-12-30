
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.EntityFrameworkCore;

using Financeiro.Api.Models.DTO;
using FinanceiroApi.Data;

namespace FinanceiroApi.Services
{
    // ========================================================
    // COMPRAS INTELIGENTES
    // CI-024.06.05.03 - Consulta de historico de precos
    // ========================================================

    public class HistoricoPrecosService
    {
        private readonly AppDbContext _context;

        public const int LimiteRegistros = 5000;

        public const int LimiteDias = 366;

        public HistoricoPrecosService(
            AppDbContext context
        )
        {
            _context = context;
        }

        // ====================================================
        // 1. Consulta do historico
        // ====================================================

        public async Task<ResultadoConsultaHistoricoDto>
            ConsultarAsync(
                ClaimsPrincipal? principal,
                FiltroHistoricoPrecosDto? filtro,
                CancellationToken cancellationToken = default
            )
        {
            cancellationToken.ThrowIfCancellationRequested();

            // ================================================
            // 2. Identificacao segura do usuario
            // ================================================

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
            // 3. Validacao dos filtros
            // ================================================

            if (filtro is null)
            {
                return Falha(
                    "invalido",
                    "filtro_obrigatorio"
                );
            }

            if (filtro.DataInicio < new DateTime(1000, 1, 1) ||
                filtro.DataFimExclusiva <= filtro.DataInicio ||
                filtro.DataInicio.Kind != DateTimeKind.Unspecified ||
                filtro.DataFimExclusiva.Kind != DateTimeKind.Unspecified)
            {
                return Falha(
                    "invalido",
                    "periodo_invalido"
                );
            }

            if (
                (filtro.DataFimExclusiva - filtro.DataInicio)
                    .TotalDays > LimiteDias
            )
            {
                return Falha(
                    "invalido",
                    "periodo_excede_limite"
                );
            }

            if (!FiltroTextoValido(
                filtro.CnpjEmitente,
                14
            ))
            {
                return Falha(
                    "invalido",
                    "cnpj_filtro_invalido"
                );
            }

            if (!FiltroTextoValido(
                filtro.IdentificadorProduto,
                115
            ))
            {
                return Falha(
                    "invalido",
                    "identificador_filtro_invalido"
                );
            }

            // ================================================
            // 4. Consulta restrita ao usuario autenticado
            // ================================================

            var consulta =
                from item in _context.ItensLancamento
                    .AsNoTracking()

                join lancamento in _context.Lancamentos
                    .AsNoTracking()

                on item.LancamentoId equals lancamento.Id

                where item.UsuarioId == usuarioId
                    && lancamento.Tipo != null
                    && lancamento.Tipo.ToLower() == "despesa"
                    && lancamento.UsuarioId == usuarioId
                    && lancamento.DataEmissao >= filtro.DataInicio
                    && lancamento.DataEmissao < filtro.DataFimExclusiva

                select new
                {
                    ItemId = item.Id,

                    TipoLancamento = lancamento.Tipo,

                    LancamentoId = lancamento.Id,

                    UsuarioItem = item.UsuarioId,

                    UsuarioLancamento = lancamento.UsuarioId,

                    Estabelecimento = lancamento.Descricao,

                    lancamento.CnpjEmitente,

                    lancamento.DataEmissao,

                    item.Descricao,

                    item.DescricaoNormalizada,

                    item.CodigoProduto,

                    item.IdentificadorProduto,

                    item.Quantidade,

                    item.Unidade,

                    PrecoUnitario = item.Preco,

                    item.ValorTotal,

                    OrigemValor = item.OrigemValorTotal,

                    MetodoExtracao =
                        item.MetodoExtracaoValorTotal
                };

            // ================================================
            // 5. Filtros opcionais
            // ================================================

            if (filtro.CnpjEmitente is not null)
            {
                consulta = consulta.Where(r =>
                    r.CnpjEmitente == filtro.CnpjEmitente
                );
            }

            if (filtro.IdentificadorProduto is not null)
            {
                consulta = consulta.Where(r =>
                    r.IdentificadorProduto ==
                        filtro.IdentificadorProduto
                );
            }

            // ================================================
            // 6. Ordenacao e limite de seguranca
            // ================================================

            var dados = await consulta

                .OrderBy(r => r.DataEmissao)

                .ThenBy(r => r.LancamentoId)

                .ThenBy(r => r.ItemId)

                .Take(LimiteRegistros + 1)

                .ToListAsync(cancellationToken);

            // Nao devolve um historico parcial.
            // Uma consulta incompleta pode distorcer
            // os resultados do comparador.

            if (dados.Count > LimiteRegistros)
            {
                return Falha(
                    "limite_excedido",
                    "refinar_filtros_consulta"
                );
            }

            // ================================================
            // 7. Revalidacao ordinal
            //
            // Protege contra comparacoes de texto realizadas
            // por collations nao binarias do banco.
            // ================================================

            var registros = dados

                .Where(r =>
                    string.Equals(
                        r.UsuarioItem,
                        usuarioId,
                        StringComparison.Ordinal
                    )

                    && string.Equals(
                        r.UsuarioLancamento,
                        usuarioId,
                        StringComparison.Ordinal
                    )
                )

                .Where(r =>
                    filtro.CnpjEmitente is null

                    || string.Equals(
                        r.CnpjEmitente,
                        filtro.CnpjEmitente,
                        StringComparison.Ordinal
                    )
                )

                .Where(r =>
                    filtro.IdentificadorProduto is null

                    || string.Equals(
                        r.IdentificadorProduto,
                        filtro.IdentificadorProduto,
                        StringComparison.Ordinal
                    )
                )

                // ============================================
                // 8. Preservacao dos dados originais
                // ============================================

                .Where(r =>
                    string.Equals(
                        r.TipoLancamento,
                        "Despesa",
                        StringComparison.OrdinalIgnoreCase
                    )
                )

                .Select(r => new RegistroHistoricoPrecoDto(

                    ItemId: r.ItemId,

                    LancamentoId: r.LancamentoId,

                    UsuarioId: usuarioId,

                    Estabelecimento: r.Estabelecimento,

                    CnpjEmitente: r.CnpjEmitente,

                    DataEmissao: r.DataEmissao,

                    Descricao: r.Descricao,

                    DescricaoNormalizada:
                        r.DescricaoNormalizada,

                    CodigoProduto: r.CodigoProduto,

                    IdentificadorProduto:
                        r.IdentificadorProduto,

                    Quantidade: r.Quantidade,

                    Unidade: r.Unidade,

                    PrecoUnitario: r.PrecoUnitario,

                    ValorTotal: r.ValorTotal,

                    OrigemValor: r.OrigemValor,

                    MetodoExtracao: r.MetodoExtracao,

                    QuantidadeRefereEmbalagem: false
                ))

                .ToList()

                .AsReadOnly();

            return new ResultadoConsultaHistoricoDto(
                Sucesso: true,
                Status: "ok",
                Motivo: null,
                Registros: registros
            );
        }

        // ====================================================
        // 9. Validacao de filtros textuais
        // ====================================================

        private static bool FiltroTextoValido(
            string? valor,
            int tamanhoMaximo
        )
        {
            if (valor is null)
                return true;

            return !string.IsNullOrWhiteSpace(valor)
                && valor.Length <= tamanhoMaximo
                && string.Equals(
                    valor,
                    valor.Trim(),
                    StringComparison.Ordinal
                );
        }

        // ====================================================
        // 10. Resultado de falha
        // ====================================================

        private static ResultadoConsultaHistoricoDto Falha(
            string status,
            string motivo
        )
        {
            return new ResultadoConsultaHistoricoDto(
                Sucesso: false,
                Status: status,
                Motivo: motivo,
                Registros:
                    Array.Empty<RegistroHistoricoPrecoDto>()
            );
        }
    }
}
