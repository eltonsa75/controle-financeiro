using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

using Financeiro.Api.Models.DTO;
using FinanceiroApi.Services;

using Microsoft.Extensions.Configuration;

using Xunit;

namespace Financeiro.Api.Tests.Financeiro
{
    public class MotorComparacaoPrecosTests
    {
        private const string Usuario = "usuario-ci024-teste";

        private const string Token =
            "token-ficticio-ci024-exclusivo-para-testes";

        private const string CnpjA = "11222333000181";
        private const string CnpjB = "12345678000195";

        // ====================================================
        // 1. Infraestrutura HTTP simulada
        // ====================================================

        private sealed class HandlerSimulado
            : HttpMessageHandler
        {
            private readonly Func<
                HttpRequestMessage,
                CancellationToken,
                Task<HttpResponseMessage>
            > _executar;

            public int TotalChamadas { get; private set; }

            public HandlerSimulado(
                Func<
                    HttpRequestMessage,
                    CancellationToken,
                    Task<HttpResponseMessage>
                > executar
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
                TotalChamadas++;

                return _executar(
                    request,
                    cancellationToken
                );
            }
        }

        private static IConfiguration CriarConfiguracao(
            string? token = Token
        )
        {
            return new ConfigurationBuilder()
                .AddInMemoryCollection(
                    new Dictionary<string, string?>
                    {
                        ["CI024_COMPARACAO_INTERNAL_TOKEN"] =
                            token
                    }
                )
                .Build();
        }

        private static RegistroComparacaoPrecoDto CriarRegistro(
            int id,
            string cnpj,
            string estabelecimento,
            string preco
        )
        {
            return new RegistroComparacaoPrecoDto(
                ItemId: id,
                LancamentoId: id + 100,

                UsuarioId: Usuario,

                Estabelecimento: estabelecimento,
                CnpjEmitente: cnpj,

                DataEmissao: "2026-12-29T10:00:00",

                Descricao: "ARROZ KICALDO 5KG",
                DescricaoNormalizada: "ARROZ KICALDO 5KG",

                CodigoProduto: "00123",
                IdentificadorProduto: $"{cnpj}:00123",

                Quantidade: "1",
                Unidade: "un",

                PrecoUnitario: preco,
                ValorTotal: preco,

                OrigemValor: "fiscal_extraido",
                MetodoExtracao: "total_explicito",

                QuantidadeRefereEmbalagem: false
            );
        }

        private static ComparacaoPrecosRequestDto CriarRequisicao()
        {
            var registroA = CriarRegistro(
                1,
                CnpjA,
                "MERCADO A",
                "29.90"
            );

            var registroB = CriarRegistro(
                2,
                CnpjB,
                "MERCADO B",
                "24.90"
            );

            var confirmacao =
                new ConfirmacaoComparacaoPrecoDto(
                    EquivalenciaId: 1,
                    Versao: 2,

                    UsuarioId: Usuario,

                    IdentificadorA: registroA.IdentificadorProduto!,
                    DescricaoA: registroA.Descricao!,

                    IdentificadorB: registroB.IdentificadorProduto!,
                    DescricaoB: registroB.Descricao!,

                    RevisorId: Usuario,

                    Referencia: "equivalencia:1:versao:2",

                    DataConfirmacao: "2026-12-29T15:00:00",

                    Metodo: "revisao_manual",
                    VersaoMotor: "1.0.0"
                );

            return new ComparacaoPrecosRequestDto(
                VersaoContrato: "1.0.0",

                UsuarioId: Usuario,

                ItemIdReferencia: 1,

                DataReferencia: "2026-12-30",

                Registros: new[]
                {
                    registroA,
                    registroB
                },

                Confirmacoes: new[]
                {
                    confirmacao
                }
            );
        }

        // ====================================================
        // 2. Resposta válida simulada do Python
        // ====================================================

        private static string RespostaValida()
        {
            return """
            {
              "versao_contrato": "1.0.0",
              "versao_motor": "1.0.0",
              "status": "classificado",
              "item_id_referencia": 1,
              "data_referencia": "2026-12-30",
              "ranking_disponivel": true,
              "economia_disponivel": true,
              "preco_atual_confirmado": false,
              "total_registros": 2,
              "total_estabelecimentos": 2,
              "total_comparacoes": 1,
              "unidade_base": "kg",
              "dimensao": "massa",
              "ranking": [
                {
                  "posicao": 1,
                  "cnpj_emitente": "12345678000195",
                  "estabelecimento": "MERCADO B",
                  "identificador_produto": "12345678000195:00123",
                  "descricao": "ARROZ KICALDO 5KG",
                  "item_id": 2,
                  "lancamento_id": 102,
                  "data_emissao": "2026-12-29T10:00:00",
                  "preco_padronizado": "4.98",
                  "unidade_base": "kg",
                  "dimensao": "massa",
                  "idade_preco_dias": 1
                },
                {
                  "posicao": 2,
                  "cnpj_emitente": "11222333000181",
                  "estabelecimento": "MERCADO A",
                  "identificador_produto": "11222333000181:00123",
                  "descricao": "ARROZ KICALDO 5KG",
                  "item_id": 1,
                  "lancamento_id": 101,
                  "data_emissao": "2026-12-29T10:00:00",
                  "preco_padronizado": "5.98",
                  "unidade_base": "kg",
                  "dimensao": "massa",
                  "idade_preco_dias": 1
                }
              ],
              "economia": {
                "status": "economia_identificada",
                "item_id_referencia": 1,
                "item_id_alternativo": 2,
                "estabelecimento_referencia": "MERCADO A",
                "estabelecimento_alternativo": "MERCADO B",
                "quantidade_base": "5",
                "unidade_base": "kg",
                "preco_referencia": "5.98",
                "preco_alternativo": "4.98",
                "valor_compra_referencia": "29.90",
                "valor_compra_estimado": "24.90",
                "diferenca_financeira": "5.00",
                "economia_potencial": "5.00",
                "economia_percentual": "16.72",
                "custo_adicional": "0.00",
                "possui_economia": true
              },
              "motivos": [],
              "limitacoes": [
                "precos_historicos_observados",
                "disponibilidade_nao_verificada",
                "descontos_globais_nao_considerados"
              ]
            }
            """;
        }

        private static HttpResponseMessage CriarResposta(
            string json,
            HttpStatusCode status = HttpStatusCode.OK,
            string mediaType = "application/json"
        )
        {
            return new HttpResponseMessage(status)
            {
                Content = new StringContent(
                    json,
                    Encoding.UTF8,
                    mediaType
                )
            };
        }

        private static async Task<ResultadoMotorComparacaoPrecos>
            ExecutarAsync(
                string json,
                HttpStatusCode status = HttpStatusCode.OK,
                string mediaType = "application/json"
            )
        {
            var handler = new HandlerSimulado(
                (_, _) => Task.FromResult(
                    CriarResposta(
                        json,
                        status,
                        mediaType
                    )
                )
            );

            using var client = new HttpClient(handler)
            {
                BaseAddress =
                    new Uri("http://python-teste:8081/")
            };

            var service =
                new MotorComparacaoPrecosService(
                    client,
                    CriarConfiguracao()
                );

            return await service.AnalisarAsync(
                CriarRequisicao()
            );
        }

        // ====================================================
        // 3. Comunicação HTTP e resposta válida
        // ====================================================

        [Fact]
        public async Task DeveEnviarRequisicaoAutenticada()
        {
            var handler = new HandlerSimulado(
                async (request, cancellationToken) =>
                {
                    Assert.Equal(
                        HttpMethod.Post,
                        request.Method
                    );

                    Assert.Equal(
                        "http://python-teste:8081/interno/comparacao-precos/analisar",
                        request.RequestUri!.AbsoluteUri
                    );

                    Assert.Equal(
                        Token,
                        request.Headers
                            .GetValues("X-Internal-Token")
                            .Single()
                    );

                    string json =
                        await request.Content!
                            .ReadAsStringAsync(cancellationToken);

                    var objeto =
                        JsonNode.Parse(json)!.AsObject();

                    Assert.Equal(
                        "1.0.0",
                        objeto["versao_contrato"]!.GetValue<string>()
                    );

                    Assert.Equal(
                        Usuario,
                        objeto["usuario_id"]!.GetValue<string>()
                    );

                    Assert.Equal(
                        "29.90",
                        objeto["registros"]![0]!["valor_total"]!
                            .GetValue<string>()
                    );

                    Assert.Null(objeto["VersaoContrato"]);

                    return CriarResposta(
                        RespostaValida()
                    );
                }
            );

            using var client = new HttpClient(handler)
            {
                BaseAddress =
                    new Uri("http://python-teste:8081/")
            };

            var service =
                new MotorComparacaoPrecosService(
                    client,
                    CriarConfiguracao()
                );

            var resultado = await service.AnalisarAsync(
                CriarRequisicao()
            );

            Assert.True(resultado.Sucesso);

            Assert.Equal(
                "classificado",
                resultado.Status
            );

            Assert.Equal(1, handler.TotalChamadas);

            Assert.NotNull(resultado.Dados);

            Assert.True(resultado.Dados!.RankingDisponivel);
            Assert.True(resultado.Dados.EconomiaDisponivel);

            Assert.Equal(
                "5.00",
                resultado.Dados.Economia!.EconomiaPotencial
            );
        }

        // ====================================================
        // 4. Configuração obrigatória
        // ====================================================

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("token-curto")]
        public async Task DeveBloquearTokenNaoConfigurado(
            string? token
        )
        {
            var handler = new HandlerSimulado(
                (_, _) => Task.FromResult(
                    CriarResposta(RespostaValida())
                )
            );

            using var client = new HttpClient(handler)
            {
                BaseAddress =
                    new Uri("http://python-teste:8081/")
            };

            var service =
                new MotorComparacaoPrecosService(
                    client,
                    CriarConfiguracao(token)
                );

            var resultado = await service.AnalisarAsync(
                CriarRequisicao()
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "motor_nao_configurado",
                resultado.Motivo
            );

            Assert.Equal(0, handler.TotalChamadas);

            Assert.Null(resultado.Dados);
        }

        [Fact]
        public async Task DeveBloquearUrlNaoConfigurada()
        {
            var handler = new HandlerSimulado(
                (_, _) => Task.FromResult(
                    CriarResposta(RespostaValida())
                )
            );

            using var client = new HttpClient(handler);

            var service =
                new MotorComparacaoPrecosService(
                    client,
                    CriarConfiguracao()
                );

            var resultado = await service.AnalisarAsync(
                CriarRequisicao()
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "motor_nao_configurado",
                resultado.Motivo
            );

            Assert.Equal(0, handler.TotalChamadas);
        }

        // ====================================================
        // 5. Falhas HTTP
        // ====================================================

        [Theory]
        [InlineData(401)]
        [InlineData(403)]
        [InlineData(422)]
        [InlineData(500)]
        [InlineData(503)]
        [InlineData(302)]
        public async Task DeveBloquearStatusHttpInvalido(
            int status
        )
        {
            var resultado = await ExecutarAsync(
                RespostaValida(),
                (HttpStatusCode)status
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "motor_resposta_http_invalida",
                resultado.Motivo
            );

            Assert.Null(resultado.Dados);
        }

        [Fact]
        public async Task DeveBloquearContentTypeInvalido()
        {
            var resultado = await ExecutarAsync(
                RespostaValida(),
                mediaType: "text/html"
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "motor_tipo_resposta_invalido",
                resultado.Motivo
            );
        }

        [Fact]
        public async Task DeveTratarMotorIndisponivel()
        {
            var handler = new HandlerSimulado(
                (_, _) =>
                    throw new HttpRequestException()
            );

            using var client = new HttpClient(handler)
            {
                BaseAddress =
                    new Uri("http://python-teste:8081/")
            };

            var service =
                new MotorComparacaoPrecosService(
                    client,
                    CriarConfiguracao()
                );

            var resultado = await service.AnalisarAsync(
                CriarRequisicao()
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "motor_indisponivel",
                resultado.Motivo
            );
        }

        [Fact]
        public async Task DeveTratarTimeout()
        {
            var handler = new HandlerSimulado(
                async (_, cancellationToken) =>
                {
                    await Task.Delay(
                        Timeout.Infinite,
                        cancellationToken
                    );

                    return CriarResposta(
                        RespostaValida()
                    );
                }
            );

            using var client = new HttpClient(handler)
            {
                BaseAddress =
                    new Uri("http://python-teste:8081/"),

                Timeout = TimeSpan.FromMilliseconds(100)
            };

            var service =
                new MotorComparacaoPrecosService(
                    client,
                    CriarConfiguracao()
                );

            var resultado = await service.AnalisarAsync(
                CriarRequisicao()
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "motor_timeout",
                resultado.Motivo
            );
        }

        // ====================================================
        // 6. Validação do formato JSON
        // ====================================================

        [Theory]
        [InlineData("{")]
        [InlineData("[]")]
        [InlineData("null")]
        [InlineData("{}")]
        public async Task DeveBloquearJsonInvalido(
            string json
        )
        {
            var resultado = await ExecutarAsync(json);

            Assert.False(resultado.Sucesso);
            Assert.Null(resultado.Dados);
        }

        [Fact]
        public async Task DeveBloquearCampoDesconhecido()
        {
            var json =
                JsonNode.Parse(RespostaValida())!.AsObject();

            json["campo_desconhecido"] = true;

            var resultado = await ExecutarAsync(
                json.ToJsonString()
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "motor_json_invalido",
                resultado.Motivo
            );
        }

        [Fact]
        public async Task DeveBloquearPropriedadeDuplicada()
        {
            string json = RespostaValida().Replace(
                "\"posicao\": 1,",
                "\"posicao\": 1, \"posicao\": 2,"
            );

            var resultado = await ExecutarAsync(json);

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "motor_json_invalido",
                resultado.Motivo
            );
        }

        // ====================================================
        // 7. Consistência da resposta
        // ====================================================

        [Theory]
        [InlineData("versao_contrato")]
        [InlineData("versao_motor")]
        [InlineData("preco_atual")]
        [InlineData("referencia")]
        [InlineData("quantidade_registros")]
        [InlineData("quantidade_comparacoes")]
        [InlineData("posicao")]
        [InlineData("item_duplicado")]
        [InlineData("estabelecimento")]
        [InlineData("data_alterada")]
        [InlineData("valor_fiscal")]
        [InlineData("economia_fabricada")]
        [InlineData("percentual_fabricado")]
        [InlineData("custo_adicional")]
        [InlineData("possui_economia")]
        [InlineData("ranking_incompatibilidade")]
        [InlineData("limitacoes")]
        public async Task DeveBloquearRespostaInconsistente(
            string alteracao
        )
        {
            var json =
                JsonNode.Parse(RespostaValida())!.AsObject();

            switch (alteracao)
            {
                case "versao_contrato":
                    json["versao_contrato"] = "2.0.0";
                    break;

                case "versao_motor":
                    json["versao_motor"] = "2.0.0";
                    break;

                case "preco_atual":
                    json["preco_atual_confirmado"] = true;
                    break;

                case "referencia":
                    json["item_id_referencia"] = 999;
                    break;

                case "quantidade_registros":
                    json["total_registros"] = 10;
                    break;

                case "quantidade_comparacoes":
                    json["total_comparacoes"] = 0;
                    break;

                case "posicao":
                    json["ranking"]![0]!["posicao"] = 2;
                    break;

                case "item_duplicado":
                    json["ranking"]![0]!["item_id"] = 1;
                    break;

                case "estabelecimento":
                    json["ranking"]![0]!["estabelecimento"] =
                        "MERCADO DESCONHECIDO";
                    break;

                case "data_alterada":
                    json["ranking"]![0]!["data_emissao"] =
                        "2026-12-30T10:00:00";
                    break;

                case "valor_fiscal":
                    json["economia"]!["valor_compra_referencia"] =
                        "39.90";
                    break;

                case "economia_fabricada":
                    json["economia"]!["economia_potencial"] =
                        "8.00";
                    break;

                case "percentual_fabricado":
                    json["economia"]!["economia_percentual"] =
                        "50.00";
                    break;

                case "custo_adicional":
                    json["economia"]!["custo_adicional"] =
                        "5.00";
                    break;

                case "possui_economia":
                    json["economia"]!["possui_economia"] = false;
                    break;

                case "ranking_incompatibilidade":
                    json["ranking_disponivel"] = false;
                    break;

                case "limitacoes":
                    json["limitacoes"] = new JsonArray();
                    break;
            }

            var resultado = await ExecutarAsync(
                json.ToJsonString()
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "motor_resposta_inconsistente",
                resultado.Motivo
            );

            Assert.Null(resultado.Dados);
        }

        // ====================================================
        // 8. Precisão financeira
        // ====================================================

        [Theory]
        [InlineData("NaN")]
        [InlineData("Infinity")]
        [InlineData("4,98")]
        [InlineData("-4.98")]
        [InlineData("0")]
        [InlineData("1E-29")]
        [InlineData("1E+40")]
        [InlineData("4.98000000000000000000000000001")]
        public async Task DeveBloquearDecimalInvalido(
            string valor
        )
        {
            var json =
                JsonNode.Parse(RespostaValida())!.AsObject();

            json["ranking"]![0]!["preco_padronizado"] =
                valor;

            var resultado = await ExecutarAsync(
                json.ToJsonString()
            );

            Assert.False(resultado.Sucesso);
            Assert.Null(resultado.Dados);
        }

        [Fact]
        public async Task DeveBloquearValorMonetarioJsonNumerico()
        {
            var json =
                JsonNode.Parse(RespostaValida())!.AsObject();

            json["economia"]!["economia_potencial"] = 5.00m;

            var resultado = await ExecutarAsync(
                json.ToJsonString()
            );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "motor_json_invalido",
                resultado.Motivo
            );
        }

        [Fact]
        public async Task DeveAceitarNotacaoCientificaExata()
        {
            var json =
                JsonNode.Parse(RespostaValida())!.AsObject();

            json["ranking"]![0]!["preco_padronizado"] =
                "4.98E+0";

            var resultado = await ExecutarAsync(
                json.ToJsonString()
            );

            Assert.True(resultado.Sucesso);
        }

        // ====================================================
        // 9. Resposta de negócio sem ranking
        // ====================================================

        [Fact]
        public async Task DeveAceitarRevisaoSemEconomia()
        {
            var json =
                JsonNode.Parse(RespostaValida())!.AsObject();

            json["status"] = "revisao";

            json["ranking_disponivel"] = false;
            json["economia_disponivel"] = false;

            json["ranking"] = new JsonArray();
            json["economia"] = null;

            json["unidade_base"] = null;
            json["dimensao"] = null;

            json["total_comparacoes"] = 0;

            json["motivos"] = JsonNode.Parse(
                "[\"confirmacao_ausente_ou_ambigua\"]"
            );

            var resultado = await ExecutarAsync(
                json.ToJsonString()
            );

            Assert.True(resultado.Sucesso);

            Assert.Equal("revisao", resultado.Status);

            Assert.NotNull(resultado.Dados);

            Assert.False(
                resultado.Dados!.RankingDisponivel
            );

            Assert.False(
                resultado.Dados.EconomiaDisponivel
            );

            Assert.Null(resultado.Dados.Economia);
        }

        // ============================================================
        // 10. Integração com o motor Python real
        // ============================================================

        public sealed class Ci024ComparacaoPythonFactAttribute
            : FactAttribute
        {
            public Ci024ComparacaoPythonFactAttribute()
            {
                if (
                    string.IsNullOrWhiteSpace(
                        Environment.GetEnvironmentVariable(
                            "CI024_PYTHON_HML_URL"
                        )
                    )
                    || string.IsNullOrWhiteSpace(
                        Environment.GetEnvironmentVariable(
                            "CI024_COMPARACAO_INTERNAL_TOKEN"
                        )
                    )
                )
                {
                    Skip =
                        "Motor Python de comparacao de homologacao nao configurado.";
                }
            }
        }

        private static async Task<ResultadoMotorComparacaoPrecos>
            ExecutarMotorRealAsync(
                ComparacaoPrecosRequestDto requisicao,
                bool tokenInvalido = false
            )
        {
            string? url =
                Environment.GetEnvironmentVariable(
                    "CI024_PYTHON_HML_URL"
                );

            string? token =
                Environment.GetEnvironmentVariable(
                    "CI024_COMPARACAO_INTERNAL_TOKEN"
                );

            // Garante execução exclusiva no ambiente local de testes.

            if (
                !Uri.TryCreate(
                    url,
                    UriKind.Absolute,
                    out var uri
                )
                || uri.Scheme != Uri.UriSchemeHttp
                || uri.Host != "127.0.0.1"
                || uri.Port != 8082
                || uri.AbsolutePath != "/"
                || !string.IsNullOrEmpty(uri.UserInfo)
                || !string.IsNullOrEmpty(uri.Query)
                || !string.IsNullOrEmpty(uri.Fragment)
            )
            {
                throw new InvalidOperationException(
                    "URL de homologacao da comparacao invalida."
                );
            }

            if (string.IsNullOrWhiteSpace(token))
            {
                throw new InvalidOperationException(
                    "Token de homologacao nao configurado."
                );
            }

            using var handler = new HttpClientHandler
            {
                AllowAutoRedirect = false,

                UseCookies = false,

                UseProxy = false
            };

            using var client = new HttpClient(
                handler,
                disposeHandler: false
            )
            {
                BaseAddress = uri,

                Timeout = TimeSpan.FromSeconds(10),

                MaxResponseContentBufferSize = 256 * 1024
            };

            var configuration = CriarConfiguracao(
                tokenInvalido
                    ? "token-deliberadamente-invalido-ci024-teste"
                    : token
            );

            var service =
                new MotorComparacaoPrecosService(
                    client,
                    configuration
                );

            return await service.AnalisarAsync(
                requisicao
            );
        }

        // ============================================================
        // T26 - Comparação real com economia
        // ============================================================

        [Ci024ComparacaoPythonFact]
        public async Task T26_DeveCalcularEconomiaComPythonReal()
        {
            var resultado = await ExecutarMotorRealAsync(
                CriarRequisicao()
            );

            Assert.True(
                resultado.Sucesso,
                resultado.Motivo
            );

            Assert.Equal(
                "classificado",
                resultado.Status
            );

            Assert.NotNull(resultado.Dados);

            var dados = resultado.Dados!;

            Assert.True(dados.RankingDisponivel);

            Assert.True(dados.EconomiaDisponivel);

            Assert.False(dados.PrecoAtualConfirmado);

            Assert.Equal(2, dados.Ranking.Count);

            Assert.Equal(2, dados.Ranking[0].ItemId);

            Assert.Equal(1, dados.Ranking[0].Posicao);

            Assert.NotNull(dados.Economia);

            Assert.Equal(
                "5.00",
                dados.Economia!.EconomiaPotencial
            );

            Assert.Equal(
                "16.72",
                dados.Economia.EconomiaPercentual
            );

            Assert.Equal(
                "29.90",
                dados.Economia.ValorCompraReferencia
            );

            Assert.Equal(
                "24.90",
                dados.Economia.ValorCompraEstimado
            );
        }

        // ============================================================
        // T27 - Comparação real com custo adicional
        // ============================================================

        [Ci024ComparacaoPythonFact]
        public async Task T27_DeveCalcularCustoAdicionalComPythonReal()
        {
            var requisicao = CriarRequisicao() with
            {
                ItemIdReferencia = 2
            };

            var resultado =
                await ExecutarMotorRealAsync(
                    requisicao
                );

            Assert.True(
                resultado.Sucesso,
                resultado.Motivo
            );

            Assert.NotNull(resultado.Dados);

            Assert.True(
                resultado.Dados!.EconomiaDisponivel
            );

            var economia =
                resultado.Dados.Economia;

            Assert.NotNull(economia);

            Assert.Equal(
                "custo_adicional",
                economia!.Status
            );

            Assert.False(economia.PossuiEconomia);

            Assert.Equal(
                "0.00",
                economia.EconomiaPotencial
            );

            Assert.Equal(
                "5.00",
                economia.CustoAdicional
            );
        }

        // ============================================================
        // T28 - Bloqueio sem equivalência confirmada
        // ============================================================

        [Ci024ComparacaoPythonFact]
        public async Task T28_DeveBloquearComparacaoSemConfirmacaoReal()
        {
            var requisicao = CriarRequisicao() with
            {
                Confirmacoes =
                    Array.Empty<ConfirmacaoComparacaoPrecoDto>()
            };

            var resultado =
                await ExecutarMotorRealAsync(
                    requisicao
                );

            Assert.True(
                resultado.Sucesso,
                resultado.Motivo
            );

            Assert.Equal(
                "revisao",
                resultado.Status
            );

            Assert.NotNull(resultado.Dados);

            Assert.False(
                resultado.Dados!.RankingDisponivel
            );

            Assert.False(
                resultado.Dados.EconomiaDisponivel
            );

            Assert.Empty(resultado.Dados.Ranking);

            Assert.Null(resultado.Dados.Economia);
        }

        // ============================================================
        // T29 - Bloqueio de autenticação inválida
        // ============================================================

        [Ci024ComparacaoPythonFact]
        public async Task T29_DeveBloquearTokenInvalidoNoPythonReal()
        {
            var resultado =
                await ExecutarMotorRealAsync(
                    CriarRequisicao(),
                    tokenInvalido: true
                );

            Assert.False(resultado.Sucesso);

            Assert.Equal(
                "motor_resposta_http_invalida",
                resultado.Motivo
            );

            Assert.Null(resultado.Dados);
        }
    }
}