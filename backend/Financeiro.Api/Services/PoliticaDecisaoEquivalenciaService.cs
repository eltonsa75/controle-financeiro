
using System;

using Financeiro.Api.Models;

namespace FinanceiroApi.Services
{
    // ========================================================
    // CI-024.06.03.05 - Política de decisão de equivalência
    // ========================================================

    public static class PoliticaDecisaoEquivalenciaService
    {
        public const string VersaoPolitica = "1.0.0";

        public const string AcaoConfirmar = "confirmar";

        public const string AcaoRejeitar = "rejeitar";

        public const string AcaoRevogar = "revogar";

        public const string AcaoReabrir = "reabrir";

        private const int LimiteMotivo = 500;

        public sealed record ResultadoTransicao(
            bool Permitida,
            string? NovoStatus,
            bool ExigeValidacaoMotor,
            string? MotivoDecisao,
            string? Erro
        );

        // ====================================================
        // 1. Avaliação das transições de estado
        // ====================================================

        public static ResultadoTransicao AvaliarTransicao(
            string? statusAtual,
            string? acao,
            string? motivoDecisao = null
        )
        {
            if (!StatusValido(statusAtual))
            {
                return Bloquear("status_atual_invalido");
            }

            if (!AcaoValida(acao))
            {
                return Bloquear("acao_invalida");
            }

            if (motivoDecisao is not null
                && motivoDecisao.Length > LimiteMotivo)
            {
                return Bloquear("motivo_acima_do_limite");
            }

            string? motivo = string.IsNullOrWhiteSpace(
                motivoDecisao
            )
                ? null
                : motivoDecisao.Trim();

            // ================================================
            // 2. Confirmação de equivalência
            // ================================================

            if (acao == AcaoConfirmar)
            {
                if (statusAtual !=
                    EquivalenciaProduto.StatusPendente)
                {
                    return Bloquear(
                        "transicao_nao_permitida"
                    );
                }

                return Permitir(
                    EquivalenciaProduto.StatusConfirmada,
                    exigeValidacaoMotor: true,
                    motivo: motivo
                );
            }

            // ================================================
            // 3. Rejeição da equivalência
            // ================================================

            if (acao == AcaoRejeitar)
            {
                if (statusAtual !=
                    EquivalenciaProduto.StatusPendente)
                {
                    return Bloquear(
                        "transicao_nao_permitida"
                    );
                }

                if (motivo is null)
                {
                    return Bloquear("motivo_obrigatorio");
                }

                return Permitir(
                    EquivalenciaProduto.StatusRejeitada,
                    exigeValidacaoMotor: false,
                    motivo: motivo
                );
            }

            // ================================================
            // 4. Revogação da equivalência
            // ================================================

            if (acao == AcaoRevogar)
            {
                if (statusAtual !=
                    EquivalenciaProduto.StatusConfirmada)
                {
                    return Bloquear(
                        "transicao_nao_permitida"
                    );
                }

                if (motivo is null)
                {
                    return Bloquear("motivo_obrigatorio");
                }

                return Permitir(
                    EquivalenciaProduto.StatusRevogada,
                    exigeValidacaoMotor: false,
                    motivo: motivo
                );
            }

            // ================================================
            // 5. Reabertura para revisão
            // ================================================

            if (acao == AcaoReabrir)
            {
                if (statusAtual !=
                    EquivalenciaProduto.StatusRejeitada
                    && statusAtual !=
                    EquivalenciaProduto.StatusRevogada)
                {
                    return Bloquear(
                        "transicao_nao_permitida"
                    );
                }

                if (motivo is null)
                {
                    return Bloquear("motivo_obrigatorio");
                }

                return Permitir(
                    EquivalenciaProduto.StatusPendente,
                    exigeValidacaoMotor: false,
                    motivo: motivo
                );
            }

            return Bloquear("acao_invalida");
        }

        // ====================================================
        // 6. Estados reconhecidos
        // ====================================================

        public static bool StatusValido(string? status)
        {
            return status is
                EquivalenciaProduto.StatusPendente
                or EquivalenciaProduto.StatusConfirmada
                or EquivalenciaProduto.StatusRejeitada
                or EquivalenciaProduto.StatusRevogada;
        }

        // ====================================================
        // 7. Operações reconhecidas
        // ====================================================

        public static bool AcaoValida(string? acao)
        {
            return acao is
                AcaoConfirmar
                or AcaoRejeitar
                or AcaoRevogar
                or AcaoReabrir;
        }

        // ====================================================
        // 8. Retorno de autorização da transição
        // ====================================================

        private static ResultadoTransicao Permitir(
            string novoStatus,
            bool exigeValidacaoMotor,
            string? motivo
        )
        {
            return new ResultadoTransicao(
                true,
                novoStatus,
                exigeValidacaoMotor,
                motivo,
                null
            );
        }

        // ====================================================
        // 9. Retorno de bloqueio
        // ====================================================

        private static ResultadoTransicao Bloquear(
            string erro
        )
        {
            return new ResultadoTransicao(
                false,
                null,
                false,
                null,
                erro
            );
        }
    }
}
