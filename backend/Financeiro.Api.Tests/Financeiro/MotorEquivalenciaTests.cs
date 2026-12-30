using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

using FinanceiroApi.Services;

using Xunit;

namespace Financeiro.Api.Tests.Financeiro
{
    public class MotorEquivalenciaTests
    {
        private const string DescricaoA =
            "ARROZ KICALDO 5KG";

        private const string DescricaoB =
            "ARROZ KICALDO 5000G";

        private const string RespostaValida = """
        {
            "versao_contrato": "1.0.0",
            "versao_motor": "1.0.0",
            "status": "candidato_equivalente",
            "nivel_confianca": "alta",
            "metodo_confianca": "descricao_padronizada",
            "equivalencia_confirmada": false,
            "motivos": [
                "atributos_e_descricao_padronizada_compativeis"
            ],
            "incompatibilidades": []
        }
        """;


        // ====================================================
        // 1. Infraestrutura HTTP simulada
        // ====================================================

        private sealed class HandlerSimulado
            : HttpMessageHandler
        {
            private readonly Func<
                HttpRequestMessage,
                CancellationToken,
                Task<HttpResponseMessage>> _executar;

            public HandlerSimulado(
                Func<
                    HttpRequestMessage,
                    CancellationToken,
                    Task<HttpResponseMessage>> executar
            )
            {
                _executar = executar;
            }

            protected override Task<HttpResponseMessage>
                SendAsync(
                    HttpRequestMessage request,
                    CancellationToken cancellationToken
                )
            {
                return _executar(
                    request,
                    cancellationToken
                );
            }
        }


        private static HttpClient CriarCliente(
            Func<
                HttpRequestMessage,
                CancellationToken,
                Task<HttpResponseMessage>> executar
        )
        {
            return new HttpClient(
                new HandlerSimulado(executar)
            )
            {
                BaseAddress = new Uri(
                    "http://pdf-parser:8081/"
                ),

                Timeout = TimeSpan.FromSeconds(5),

                MaxResponseContentBufferSize =
                    64 * 1024
            };
        }


        private static HttpResponseMessage CriarResposta(
            string json,
            HttpStatusCode status = HttpStatusCode.OK,
            string contentType = "application/json"
        )
        {
            return new HttpResponseMessage(status)
            {
                Content = new StringContent(
                    json,
                    Encoding.UTF8,
                    contentType
                )
            };
        }


        // ====================================================
        // 2. Requisicao valida e contrato HTTP
        // ====================================================

        [Fact]
        public async Task DeveEnviarRequisicaoValida()
        {
            using var cliente = CriarCliente(
                async (request, token) =>
                {
                    Assert.Equal(
                        HttpMethod.Post,
                        request.Method
                    );

                    Assert.Equal(
                        "http://pdf-parser:8081/interno/equivalencias/avaliar",
                        request.RequestUri!.AbsoluteUri
                    );

                    string conteudo =
                        await request.Content!
                            .ReadAsStringAsync(token);

                    using var documento =
                        JsonDocument.Parse(conteudo);

                    Assert.Equal(
                        DescricaoA,
                        documento.RootElement
                            .GetProperty("descricao_a")
                            .GetString()
                    );

                    Assert.Equal(
                        DescricaoB,
                        documento.RootElement
                            .GetProperty("descricao_b")
                            .GetString()
                    );

                    return CriarResposta(RespostaValida);
                }
            );

            var servico =
                new MotorEquivalenciaService(cliente);

            var resultado =
                await servico.AvaliarAsync(
                    DescricaoA,
                    DescricaoB
                );

            Assert.True(resultado.PodeConfirmar);
            Assert.Null(resultado.Motivo);
            Assert.Equal("1.0.0", resultado.VersaoMotor);
        }


        // ====================================================
        // 3. Preservacao das descricoes originais
        // ====================================================

        [Fact]
        public async Task DevePreservarDescricaoOriginal()
        {
            const string descricaoOriginal =
                "  ARROZ KICALDO 5KG  ";

            using var cliente = CriarCliente(
                async (request, token) =>
                {
                    var conteudo =
                        await request.Content!
                            .ReadAsStringAsync(token);

                    using var documento =
                        JsonDocument.Parse(conteudo);

                    Assert.Equal(
                        descricaoOriginal,
                        documento.RootElement
                            .GetProperty("descricao_a")
                            .GetString()
                    );

                    return CriarResposta(RespostaValida);
                }
            );

            var servico =
                new MotorEquivalenciaService(cliente);

            var resultado =
                await servico.AvaliarAsync(
                    descricaoOriginal,
                    DescricaoB
                );

            Assert.True(resultado.PodeConfirmar);
        }


        // ====================================================
        // 4. Entradas invalidas
        // ====================================================

        [Theory]
        [InlineData(null, "ARROZ KICALDO 5KG")]
        [InlineData("", "ARROZ KICALDO 5KG")]
        [InlineData("   ", "ARROZ KICALDO 5KG")]
        [InlineData("ARROZ KICALDO 5KG", null)]
        [InlineData("ARROZ KICALDO 5KG", "")]
        [InlineData("ARROZ KICALDO 5KG", "   ")]
        public async Task DeveBloquearDescricoesInvalidas(
            string? descricaoA,
            string? descricaoB
        )
        {
            using var cliente = CriarCliente(
                (_, _) => throw new InvalidOperationException(
                    "O motor nao deveria ser chamado."
                )
            );

            var servico =
                new MotorEquivalenciaService(cliente);

            var resultado =
                await servico.AvaliarAsync(
                    descricaoA,
                    descricaoB
                );

            Assert.False(resultado.PodeConfirmar);

            Assert.Equal(
                "motor_descricao_invalida",
                resultado.Motivo
            );
        }


        [Fact]
        public async Task DeveBloquearDescricaoAcimaDoLimite()
        {
            using var cliente = CriarCliente(
                (_, _) => throw new InvalidOperationException(
                    "O motor nao deveria ser chamado."
                )
            );

            var servico =
                new MotorEquivalenciaService(cliente);

            var resultado =
                await servico.AvaliarAsync(
                    new string('A', 256),
                    DescricaoB
                );

            Assert.False(resultado.PodeConfirmar);

            Assert.Equal(
                "motor_descricao_invalida",
                resultado.Motivo
            );
        }


        // ====================================================
        // 5. Validacao das respostas
        // ====================================================

        [Theory]
        [InlineData(
            "versao_contrato",
            "\"2.0.0\"",
            "motor_versao_incompativel"
        )]
        [InlineData(
            "versao_motor",
            "\"2.0.0\"",
            "motor_versao_incompativel"
        )]
        [InlineData(
            "equivalencia_confirmada",
            "true",
            "motor_confirmacao_indevida"
        )]
        [InlineData(
            "equivalencia_confirmada",
            "\"false\"",
            "motor_resposta_invalida"
        )]
        [InlineData(
            "status",
            "\"confirmado\"",
            "motor_resposta_invalida"
        )]
        [InlineData(
            "nivel_confianca",
            "\"revisao\"",
            "motor_resposta_inconsistente"
        )]
        [InlineData(
            "metodo_confianca",
            "\"atributos\"",
            "motor_resposta_inconsistente"
        )]
        [InlineData(
            "incompatibilidades",
            "[\"marcas_diferentes\"]",
            "motor_resposta_inconsistente"
        )]
        [InlineData(
            "motivos",
            "[]",
            "motor_resposta_inconsistente"
        )]
        [InlineData(
            "motivos",
            "null",
            "motor_resposta_invalida"
        )]
        [InlineData(
            "incompatibilidades",
            "null",
            "motor_resposta_invalida"
        )]
        [InlineData(
            "motivos",
            "[null]",
            "motor_resposta_invalida"
        )]
        public async Task DeveBloquearRespostaInvalida(
            string campo,
            string valorJson,
            string motivoEsperado
        )
        {
            var json =
                JsonNode.Parse(RespostaValida)!.AsObject();

            json[campo] = JsonNode.Parse(valorJson);

            using var cliente = CriarCliente(
                (_, _) => Task.FromResult(
                    CriarResposta(json.ToJsonString())
                )
            );

            var servico =
                new MotorEquivalenciaService(cliente);

            var resultado =
                await servico.AvaliarAsync(
                    DescricaoA,
                    DescricaoB
                );

            Assert.False(resultado.PodeConfirmar);

            Assert.Equal(
                motivoEsperado,
                resultado.Motivo
            );

            Assert.Null(resultado.VersaoMotor);
        }


        // ====================================================
        // 6. Resultado em revisao ou incompatibilidade
        // ====================================================

        [Theory]
        [InlineData(
            "revisao",
            "revisao",
            "motor_revisao_necessaria"
        )]
        [InlineData(
            "diferente",
            "incompativel",
            "motor_produtos_incompativeis"
        )]
        public async Task DeveBloquearProdutosNaoEquivalentes(
            string status,
            string confianca,
            string motivoEsperado
        )
        {
            var json =
                JsonNode.Parse(RespostaValida)!.AsObject();

            json["status"] = status;
            json["nivel_confianca"] = confianca;
            json["metodo_confianca"] = "atributos";

            if (status == "diferente")
            {
                json["incompatibilidades"] =
                    new JsonArray(
                        JsonValue.Create("conteudos_diferentes")
                    );
            }

            using var cliente = CriarCliente(
                (_, _) => Task.FromResult(
                    CriarResposta(json.ToJsonString())
                )
            );

            var servico =
                new MotorEquivalenciaService(cliente);

            var resultado =
                await servico.AvaliarAsync(
                    DescricaoA,
                    DescricaoB
                );

            Assert.False(resultado.PodeConfirmar);

            Assert.Equal(
                motivoEsperado,
                resultado.Motivo
            );
        }


        // ====================================================
        // 7. Campos JSON ausentes, extras e duplicados
        // ====================================================

        [Theory]
        [InlineData("versao_contrato")]
        [InlineData("versao_motor")]
        [InlineData("status")]
        [InlineData("nivel_confianca")]
        [InlineData("metodo_confianca")]
        [InlineData("equivalencia_confirmada")]
        [InlineData("motivos")]
        [InlineData("incompatibilidades")]
        public async Task DeveBloquearCampoObrigatorioAusente(
            string campo
        )
        {
            var json =
                JsonNode.Parse(RespostaValida)!.AsObject();

            json.Remove(campo);

            using var cliente = CriarCliente(
                (_, _) => Task.FromResult(
                    CriarResposta(json.ToJsonString())
                )
            );

            var servico =
                new MotorEquivalenciaService(cliente);

            var resultado =
                await servico.AvaliarAsync(
                    DescricaoA,
                    DescricaoB
                );

            Assert.False(resultado.PodeConfirmar);

            Assert.Equal(
                "motor_resposta_invalida",
                resultado.Motivo
            );
        }


        [Fact]
        public async Task DeveBloquearCampoDesconhecido()
        {
            var json =
                JsonNode.Parse(RespostaValida)!.AsObject();

            json["campo_desconhecido"] = true;

            using var cliente = CriarCliente(
                (_, _) => Task.FromResult(
                    CriarResposta(json.ToJsonString())
                )
            );

            var servico =
                new MotorEquivalenciaService(cliente);

            var resultado =
                await servico.AvaliarAsync(
                    DescricaoA,
                    DescricaoB
                );

            Assert.False(resultado.PodeConfirmar);

            Assert.Equal(
                "motor_resposta_invalida",
                resultado.Motivo
            );
        }


        [Fact]
        public async Task DeveBloquearCampoDuplicado()
        {
            string json =
                RespostaValida.TrimEnd()[..^1]
                + ",\"status\":\"candidato_equivalente\"}";

            using var cliente = CriarCliente(
                (_, _) => Task.FromResult(
                    CriarResposta(json)
                )
            );

            var servico =
                new MotorEquivalenciaService(cliente);

            var resultado =
                await servico.AvaliarAsync(
                    DescricaoA,
                    DescricaoB
                );

            Assert.False(resultado.PodeConfirmar);

            Assert.Equal(
                "motor_resposta_invalida",
                resultado.Motivo
            );
        }


        // ====================================================
        // 8. HTTP e JSON invalidos
        // ====================================================

        [Theory]
        [InlineData(400)]
        [InlineData(401)]
        [InlineData(403)]
        [InlineData(404)]
        [InlineData(422)]
        [InlineData(500)]
        [InlineData(502)]
        [InlineData(503)]
        public async Task DeveBloquearErrosHttp(
            int status
        )
        {
            using var cliente = CriarCliente(
                (_, _) => Task.FromResult(
                    CriarResposta(
                        RespostaValida,
                        (HttpStatusCode)status
                    )
                )
            );

            var servico =
                new MotorEquivalenciaService(cliente);

            var resultado =
                await servico.AvaliarAsync(
                    DescricaoA,
                    DescricaoB
                );

            Assert.False(resultado.PodeConfirmar);

            Assert.Equal(
                "motor_erro_http",
                resultado.Motivo
            );
        }


        [Theory]
        [InlineData("")]
        [InlineData("{")]
        [InlineData("null")]
        [InlineData("[]")]
        [InlineData("\"texto\"")]
        public async Task DeveBloquearJsonInvalido(
            string json
        )
        {
            using var cliente = CriarCliente(
                (_, _) => Task.FromResult(
                    CriarResposta(json)
                )
            );

            var servico =
                new MotorEquivalenciaService(cliente);

            var resultado =
                await servico.AvaliarAsync(
                    DescricaoA,
                    DescricaoB
                );

            Assert.False(resultado.PodeConfirmar);

            Assert.Equal(
                "motor_resposta_invalida",
                resultado.Motivo
            );
        }


        [Fact]
        public async Task DeveBloquearContentTypeInvalido()
        {
            using var cliente = CriarCliente(
                (_, _) => Task.FromResult(
                    CriarResposta(
                        RespostaValida,
                        HttpStatusCode.OK,
                        "text/html"
                    )
                )
            );

            var servico =
                new MotorEquivalenciaService(cliente);

            var resultado =
                await servico.AvaliarAsync(
                    DescricaoA,
                    DescricaoB
                );

            Assert.False(resultado.PodeConfirmar);

            Assert.Equal(
                "motor_resposta_invalida",
                resultado.Motivo
            );
        }


        // ====================================================
        // 9. Indisponibilidade do motor
        // ====================================================

        [Fact]
        public async Task DeveBloquearMotorIndisponivel()
        {
            using var cliente = CriarCliente(
                (_, _) => throw new HttpRequestException(
                    "Falha de conexao simulada."
                )
            );

            var servico =
                new MotorEquivalenciaService(cliente);

            var resultado =
                await servico.AvaliarAsync(
                    DescricaoA,
                    DescricaoB
                );

            Assert.False(resultado.PodeConfirmar);

            Assert.Equal(
                "motor_indisponivel",
                resultado.Motivo
            );
        }


        // ====================================================
        // 10. Timeout
        // ====================================================

        [Fact]
        public async Task DeveBloquearTimeout()
        {
            using var cliente = CriarCliente(
                async (_, token) =>
                {
                    await Task.Delay(
                        Timeout.InfiniteTimeSpan,
                        token
                    );

                    return CriarResposta(RespostaValida);
                }
            );

            cliente.Timeout =
                TimeSpan.FromMilliseconds(100);

            var servico =
                new MotorEquivalenciaService(cliente);

            var resultado =
                await servico.AvaliarAsync(
                    DescricaoA,
                    DescricaoB
                );

            Assert.False(resultado.PodeConfirmar);

            Assert.Equal(
                "motor_timeout",
                resultado.Motivo
            );
        }


        // ====================================================
        // 11. Cancelamento solicitado pelo chamador
        // ====================================================

        [Fact]
        public async Task DevePreservarCancelamento()
        {
            using var cancelamento =
                new CancellationTokenSource();

            using var cliente = CriarCliente(
                (_, token) =>
                {
                    cancelamento.Cancel();

                    token.ThrowIfCancellationRequested();

                    return Task.FromResult(
                        CriarResposta(RespostaValida)
                    );
                }
            );

            var servico =
                new MotorEquivalenciaService(cliente);

            await Assert.ThrowsAnyAsync
                <OperationCanceledException>(
                    () => servico.AvaliarAsync(
                        DescricaoA,
                        DescricaoB,
                        cancelamento.Token
                    )
                );
        }
    }
}