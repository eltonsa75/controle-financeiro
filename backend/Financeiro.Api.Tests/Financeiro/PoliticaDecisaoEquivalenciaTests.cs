
using Xunit;

using FinanceiroApi.Services;

namespace Financeiro.Api.Tests.Financeiro
{
    public class PoliticaDecisaoEquivalenciaTests
    {
        // ====================================================
        // CI-024.06.03.05 - Testes das transições de estado
        // ====================================================

        // ====================================================
        // 1. Matriz completa de transições
        // ====================================================

        [Theory]

        // Pendente
        [InlineData(
            "pendente", "confirmar",
            true, "confirmada", true
        )]
        [InlineData(
            "pendente", "rejeitar",
            true, "rejeitada", false
        )]
        [InlineData(
            "pendente", "revogar",
            false, null, false
        )]
        [InlineData(
            "pendente", "reabrir",
            false, null, false
        )]

        // Confirmada
        [InlineData(
            "confirmada", "confirmar",
            false, null, false
        )]
        [InlineData(
            "confirmada", "rejeitar",
            false, null, false
        )]
        [InlineData(
            "confirmada", "revogar",
            true, "revogada", false
        )]
        [InlineData(
            "confirmada", "reabrir",
            false, null, false
        )]

        // Rejeitada
        [InlineData(
            "rejeitada", "confirmar",
            false, null, false
        )]
        [InlineData(
            "rejeitada", "rejeitar",
            false, null, false
        )]
        [InlineData(
            "rejeitada", "revogar",
            false, null, false
        )]
        [InlineData(
            "rejeitada", "reabrir",
            true, "pendente", false
        )]

        // Revogada
        [InlineData(
            "revogada", "confirmar",
            false, null, false
        )]
        [InlineData(
            "revogada", "rejeitar",
            false, null, false
        )]
        [InlineData(
            "revogada", "revogar",
            false, null, false
        )]
        [InlineData(
            "revogada", "reabrir",
            true, "pendente", false
        )]

        public void DeveRespeitarMatrizDeTransicoes(
            string statusAtual,
            string acao,
            bool permitido,
            string? novoStatus,
            bool exigeMotor
        )
        {
            var resultado =
                PoliticaDecisaoEquivalenciaService
                    .AvaliarTransicao(
                        statusAtual,
                        acao,
                        "  Justificativa de teste  "
                    );

            Assert.Equal(
                permitido,
                resultado.Permitida
            );

            Assert.Equal(
                novoStatus,
                resultado.NovoStatus
            );

            Assert.Equal(
                exigeMotor,
                resultado.ExigeValidacaoMotor
            );

            if (permitido)
            {
                Assert.Null(resultado.Erro);

                Assert.Equal(
                    "Justificativa de teste",
                    resultado.MotivoDecisao
                );
            }
            else
            {
                Assert.Equal(
                    "transicao_nao_permitida",
                    resultado.Erro
                );

                Assert.Null(
                    resultado.MotivoDecisao
                );
            }
        }

        // ====================================================
        // 2. Estados inválidos
        // ====================================================

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("PENDENTE")]
        [InlineData(" pendente")]
        [InlineData("desconhecido")]

        public void DeveRejeitarStatusInvalido(
            string? status
        )
        {
            var resultado =
                PoliticaDecisaoEquivalenciaService
                    .AvaliarTransicao(
                        status,
                        "confirmar"
                    );

            Assert.False(resultado.Permitida);
            Assert.Null(resultado.NovoStatus);

            Assert.Equal(
                "status_atual_invalido",
                resultado.Erro
            );
        }

        // ====================================================
        // 3. Operações inválidas
        // ====================================================

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("CONFIRMAR")]
        [InlineData(" confirmar")]
        [InlineData("excluir")]

        public void DeveRejeitarAcaoInvalida(
            string? acao
        )
        {
            var resultado =
                PoliticaDecisaoEquivalenciaService
                    .AvaliarTransicao(
                        "pendente",
                        acao
                    );

            Assert.False(resultado.Permitida);
            Assert.Null(resultado.NovoStatus);

            Assert.Equal(
                "acao_invalida",
                resultado.Erro
            );
        }

        // ====================================================
        // 4. Justificativa obrigatória
        // ====================================================

        [Theory]

        [InlineData("pendente", "rejeitar", null)]
        [InlineData("pendente", "rejeitar", "")]
        [InlineData("pendente", "rejeitar", "   ")]

        [InlineData("confirmada", "revogar", null)]
        [InlineData("confirmada", "revogar", "")]
        [InlineData("confirmada", "revogar", "   ")]

        [InlineData("revogada", "reabrir", null)]
        [InlineData("revogada", "reabrir", "")]
        [InlineData("revogada", "reabrir", "   ")]

        public void DeveExigirMotivoDaDecisao(
            string status,
            string acao,
            string? motivo
        )
        {
            var resultado =
                PoliticaDecisaoEquivalenciaService
                    .AvaliarTransicao(
                        status,
                        acao,
                        motivo
                    );

            Assert.False(resultado.Permitida);
            Assert.Null(resultado.NovoStatus);

            Assert.Equal(
                "motivo_obrigatorio",
                resultado.Erro
            );
        }

        // ====================================================
        // 5. Limites da justificativa
        // ====================================================

        [Fact]
        public void DeveAceitarMotivoCom500Caracteres()
        {
            string motivo = new string('A', 500);

            var resultado =
                PoliticaDecisaoEquivalenciaService
                    .AvaliarTransicao(
                        "pendente",
                        "rejeitar",
                        motivo
                    );

            Assert.True(resultado.Permitida);

            Assert.Equal(
                "rejeitada",
                resultado.NovoStatus
            );

            Assert.Equal(
                motivo,
                resultado.MotivoDecisao
            );
        }

        [Fact]
        public void DeveRejeitarMotivoCom501Caracteres()
        {
            string motivo = new string('A', 501);

            var resultado =
                PoliticaDecisaoEquivalenciaService
                    .AvaliarTransicao(
                        "pendente",
                        "rejeitar",
                        motivo
                    );

            Assert.False(resultado.Permitida);
            Assert.Null(resultado.NovoStatus);

            Assert.Equal(
                "motivo_acima_do_limite",
                resultado.Erro
            );
        }

        // ====================================================
        // 6. Confirmação exige validação do motor
        // ====================================================

        [Theory]
        [InlineData(null)]
        [InlineData("   ")]

        public void DeveExigirMotorMesmoSemJustificativa(
            string? motivo
        )
        {
            var resultado =
                PoliticaDecisaoEquivalenciaService
                    .AvaliarTransicao(
                        "pendente",
                        "confirmar",
                        motivo
                    );

            Assert.True(resultado.Permitida);
            Assert.True(resultado.ExigeValidacaoMotor);

            Assert.Equal(
                "confirmada",
                resultado.NovoStatus
            );

            Assert.Null(resultado.MotivoDecisao);
            Assert.Null(resultado.Erro);
        }
    }
}
