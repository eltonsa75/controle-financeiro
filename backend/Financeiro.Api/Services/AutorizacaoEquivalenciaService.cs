
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.EntityFrameworkCore;

using Financeiro.Api.Models;
using FinanceiroApi.Data;

namespace FinanceiroApi.Services
{
    // ========================================================
    // CI-024.06.03.04 - Autorização de equivalência de produtos
    // ========================================================

    public class AutorizacaoEquivalenciaService
    {
        private readonly AppDbContext _context;

        public AutorizacaoEquivalenciaService(
            AppDbContext context
        )
        {
            _context = context;
        }

        public sealed record ResultadoAutorizacao(
            bool PodeAvaliarMotor,
            string Status,
            string? Motivo,
            string? UsuarioId,
            IdentidadeEquivalenciaService.ResultadoValidacao?
                Identidade
        );

        // ====================================================
        // 1. Identificação segura do usuário autenticado
        // ====================================================

        public static string? ObterUsuarioId(
            ClaimsPrincipal? principal
        )
        {
            if (principal is null)
                return null;

            var identidades = principal.Identities
                .Where(i => i.IsAuthenticated)
                .ToList();

            if (identidades.Count != 1)
                return null;

            var claims = identidades[0].Claims
                .Where(c =>
                    c.Type == ClaimTypes.NameIdentifier
                    || c.Type == "sub"
                    || c.Type == "user_id"
                )
                .Select(c => c.Value)
                .Distinct(StringComparer.Ordinal)
                .ToList();

            // Bloqueia identidade ausente ou conflitante.
            if (claims.Count != 1)
                return null;

            string usuarioId = claims[0];

            if (string.IsNullOrWhiteSpace(usuarioId)
                || usuarioId.Length > 128)
            {
                return null;
            }

            // Não modifica o UID recebido do Firebase.
            return usuarioId;
        }

        // ====================================================
        // 2. Consulta restrita aos produtos do usuário
        // ====================================================

        public async Task<ResultadoAutorizacao>
            AutorizarParAsync(
                ClaimsPrincipal? principal,
                int itemIdA,
                int itemIdB,
                CancellationToken cancellationToken = default
            )
        {
            string? usuarioId = ObterUsuarioId(principal);

            if (usuarioId is null)
            {
                return Falha(
                    "nao_autenticado",
                    "usuario_nao_identificado"
                );
            }

            if (itemIdA <= 0 || itemIdB <= 0)
            {
                return Falha(
                    "invalido",
                    "identificadores_invalidos"
                );
            }

            if (itemIdA == itemIdB)
            {
                return Falha(
                    "invalido",
                    "mesmo_item"
                );
            }

            var itens = await _context.ItensLancamento
                .AsNoTracking()
                .Include(i => i.Lancamento)
                .Where(i =>
                    (i.Id == itemIdA || i.Id == itemIdB)
                    && i.UsuarioId == usuarioId
                    && i.Lancamento != null
                    && i.Lancamento.UsuarioId == usuarioId
                )
                .ToListAsync(cancellationToken);

            var itemA = itens.SingleOrDefault(
                i => i.Id == itemIdA
            );

            var itemB = itens.SingleOrDefault(
                i => i.Id == itemIdB
            );

            // ------------------------------------------------
            // Não revela a existência de produtos de terceiros.
            // ------------------------------------------------

            if (!PertenceAoUsuario(itemA, usuarioId)
                || !PertenceAoUsuario(itemB, usuarioId)
                || itemA is null
                || itemB is null)
            {
                return Falha(
                    "nao_encontrado",
                    "produtos_nao_encontrados"
                );
            }

            // ================================================
            // 3. Validação estrutural das identidades
            // ================================================

            var identidade =
                IdentidadeEquivalenciaService.ValidarPar(
                    usuarioId,
                    itemA,
                    itemA.Lancamento,
                    itemB,
                    itemB.Lancamento
                );

            if (!identidade.Valido)
            {
                return Falha(
                    "invalido",
                    identidade.Motivo
                        ?? "identidade_comercial_invalida"
                );
            }

            // ================================================
            // 4. Verificação da rastreabilidade disponível
            // ================================================

            if (!PossuiRastreabilidade(itemA)
                || !PossuiRastreabilidade(itemB))
            {
                return Falha(
                    "revisao",
                    "origem_produto_nao_verificada"
                );
            }

            // ================================================
            // 5. Autoriza somente a próxima etapa de análise
            // ================================================

            return new ResultadoAutorizacao(
                true,
                "identidade_autorizada",
                null,
                usuarioId,
                identidade
            );
        }


        // ============================================================
        // CI-024.06.05.05 - Revalidacao compartilhada de evidencias
        // ============================================================

        internal async Task<
            IdentidadeEquivalenciaService.ResultadoValidacao?>
            RevalidarEvidenciaAsync(
                ClaimsPrincipal? principal,
                EquivalenciaProduto equivalencia,
                CancellationToken cancellationToken = default
            )
        {
            var autorizacao =
                await AutorizarParAsync(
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


        // ====================================================
        // 6. Defesa adicional de titularidade
        // ====================================================

        private static bool PertenceAoUsuario(
            ItemLancamento? item,
            string usuarioId
        )
        {
            if (item is null || item.Lancamento is null)
                return false;

            return item.LancamentoId == item.Lancamento.Id
                && string.Equals(
                    item.UsuarioId,
                    usuarioId,
                    StringComparison.Ordinal
                )
                && string.Equals(
                    item.Lancamento.UsuarioId,
                    usuarioId,
                    StringComparison.Ordinal
                );
        }

        // ====================================================
        // 7. Verificação dos metadados de rastreabilidade
        // ====================================================

        private static bool PossuiRastreabilidade(
            ItemLancamento item
        )
        {
            var origem =
                RastreabilidadeValorTotalService.Validar(
                    item.ValorTotal,
                    item.OrigemValorTotal,
                    item.MetodoExtracaoValorTotal
                );

            return origem.OrigemValorTotal is not null
                && origem.MetodoExtracaoValorTotal is not null;
        }

        // ====================================================
        // 8. Retorno seguro de falha
        // ====================================================

        private static ResultadoAutorizacao Falha(
            string status,
            string motivo
        )
        {
            return new ResultadoAutorizacao(
                false,
                status,
                motivo,
                null,
                null
            );
        }
    }
}
