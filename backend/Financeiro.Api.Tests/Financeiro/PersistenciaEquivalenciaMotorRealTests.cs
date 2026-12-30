using System;
using System.Net.Http;
using System.Threading.Tasks;

using Microsoft.EntityFrameworkCore;

using FinanceiroApi.Services;

using Xunit;

namespace Financeiro.Api.Tests.Financeiro
{
    // ========================================================
    // Executa somente quando os ambientes de teste
    // MySQL e Python estiverem configurados.
    // ========================================================

    public sealed class Ci024MotorRealFactAttribute
        : FactAttribute
    {
        public Ci024MotorRealFactAttribute()
        {
            if (string.IsNullOrWhiteSpace(
                    Environment.GetEnvironmentVariable(
                        "CI024_MYSQL_HML_CONNECTION"
                    )
                )
                || string.IsNullOrWhiteSpace(
                    Environment.GetEnvironmentVariable(
                        "CI024_PYTHON_HML_URL"
                    )
                ))
            {
                Skip =
                    "MySQL ou motor Python de homologacao nao configurado.";
            }
        }
    }


    public partial class PersistenciaEquivalenciaMySqlTests
    {
        private static HttpClient CriarClienteMotorReal()
        {
            string? url =
                Environment.GetEnvironmentVariable(
                    "CI024_PYTHON_HML_URL"
                );

            if (url != "http://127.0.0.1:8082/")
            {
                throw new InvalidOperationException(
                    "Endereco do motor de homologacao invalido."
                );
            }

            return new HttpClient(
                new HttpClientHandler
                {
                    AllowAutoRedirect = false,
                    UseCookies = false
                }
            )
            {
                BaseAddress = new Uri(url),

                Timeout = TimeSpan.FromSeconds(5),

                MaxResponseContentBufferSize =
                    64 * 1024
            };
        }


        // ====================================================
        // T14 - Confirmacao com motor Python e MySQL reais
        // ====================================================

        [Ci024MotorRealFact]
        public async Task
            T14_DeveConfirmarComMotorPythonReal()
        {
            string usuario =
                "ci024-t14-" +
                Guid.NewGuid().ToString("N");

            try
            {
                var dados =
                    await PrepararConfirmacaoAsync(usuario);

                using var cliente =
                    CriarClienteMotorReal();

                var motor =
                    new MotorEquivalenciaService(cliente);

                await using (
                    var context =
                        CriarContextoConfirmacao()
                )
                {
                    var service =
                        CriarServicoConfirmacao(
                            context,
                            motor
                        );

                    var resultado =
                        await service.RegistrarDecisaoAsync(
                            CriarPrincipal(usuario),
                            dados.Id,
                            1,
                            "confirmar"
                        );

                    Assert.True(
                        resultado.Sucesso,
                        resultado.Motivo
                    );

                    Assert.Equal(
                        "confirmada",
                        resultado.StatusEquivalencia
                    );
                }

                await VerificarEstadoAsync(
                    usuario,
                    dados.Id,
                    confirmada: true
                );
            }
            finally
            {
                await LimparAsync(usuario);
            }
        }


        // ====================================================
        // T15 - Produtos incompatíveis no motor Python real
        // ====================================================

        [Ci024MotorRealFact]
        public async Task
            T15_DeveBloquearProdutosIncompativeisMotorReal()
        {
            string usuario =
                "ci024-t15-" +
                Guid.NewGuid().ToString("N");

            try
            {
                var dados =
                    await PrepararDadosAsync(usuario);

                long equivalenciaId;

                using var cliente =
                    CriarClienteMotorReal();

                var motor =
                    new MotorEquivalenciaService(cliente);

                await using (
                    var context =
                        CriarContextoConfirmacao()
                )
                {
                    var item =
                        await context.ItensLancamento
                            .SingleAsync(
                                i => i.Id == dados.ItemB
                                    && i.UsuarioId == usuario
                            );

                    item.Descricao = "ARROZ KICALDO 1KG";

                    item.DescricaoNormalizada =
                        "ARROZ KICALDO 1KG";

                    await context.SaveChangesAsync();

                    context.ChangeTracker.Clear();

                    var service =
                        CriarServicoConfirmacao(
                            context,
                            motor
                        );

                    var criacao =
                        await service.CriarPendenteAsync(
                            CriarPrincipal(usuario),
                            dados.ItemA,
                            dados.ItemB
                        );

                    Assert.True(criacao.Sucesso);

                    Assert.NotNull(
                        criacao.EquivalenciaId
                    );

                    equivalenciaId =
                        criacao.EquivalenciaId.Value;

                    var resultado =
                        await service.RegistrarDecisaoAsync(
                            CriarPrincipal(usuario),
                            equivalenciaId,
                            1,
                            "confirmar"
                        );

                    Assert.False(resultado.Sucesso);

                    Assert.Equal(
                        "revisao",
                        resultado.Status
                    );

                    Assert.Equal(
                        "motor_produtos_incompativeis",
                        resultado.Motivo
                    );
                }

                await VerificarEstadoAsync(
                    usuario,
                    equivalenciaId,
                    confirmada: false
                );
            }
            finally
            {
                await LimparAsync(usuario);
            }
        }
    }
}