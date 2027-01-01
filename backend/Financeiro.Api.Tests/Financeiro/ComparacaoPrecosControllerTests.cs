using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Nodes;
using System.IdentityModel.Tokens.Jwt;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.IdentityModel.Tokens;

using Financeiro.Api.Controllers;
using Financeiro.Api.Models.DTO;
using FinanceiroApi.Data;
using FinanceiroApi.Services;

using Xunit;

namespace Financeiro.Api.Tests.Financeiro
{
    public partial class ComparacaoPrecosTests
    {
        private const string EndpointComparacao =
            "/api/comparacao-precos/analisar";

        private const string IssuerTeste =
            "ci024-emissor-teste";

        private const string AudienceTeste =
            "ci024-api-teste";

        private const string ChaveJwtTeste =
            "chave-ficticia-ci024-testes-automatizados-2026";
       

        // CI-024 - Raiz compartilhada dos bancos de testes.
        private static readonly InMemoryDatabaseRoot RaizBancoApiTeste =
            new InMemoryDatabaseRoot();

        // ====================================================
        // 1. Emissao de JWT exclusivo para testes
        // ====================================================

        private static string CriarJwtTeste(
            string usuario = UsuarioA,
            bool expirado = false,
            bool assinaturaInvalida = false
        )
        {
            var chave = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(
                    assinaturaInvalida
                        ? ChaveJwtTeste + "-invalida"
                        : ChaveJwtTeste
                )
            );

            var agora = DateTime.UtcNow;

            var token = new JwtSecurityToken(

                issuer: IssuerTeste,

                audience: AudienceTeste,

                claims: new[]
                {
                    new Claim(
                        ClaimTypes.NameIdentifier,
                        usuario
                    )
                },

                notBefore: agora.AddMinutes(
                    expirado ? -10 : -1
                ),

                expires: agora.AddMinutes(
                    expirado ? -5 : 5
                ),

                signingCredentials:
                    new SigningCredentials(
                        chave,
                        SecurityAlgorithms.HmacSha256
                    )
            );

            return new JwtSecurityTokenHandler()
                .WriteToken(token);
        }

        // ====================================================
        // 2. Motor de comparacao simulado
        // ====================================================

        private sealed class MotorApiSimulado
            : IMotorComparacaoPrecosService
        {
            private readonly bool _indisponivel;

            public int TotalChamadas { get; private set; }

            public MotorApiSimulado(
                bool indisponivel = false
            )
            {
                _indisponivel = indisponivel;
            }

            public Task<ResultadoMotorComparacaoPrecos>
                AnalisarAsync(
                    ComparacaoPrecosRequestDto requisicao,
                    CancellationToken cancellationToken = default
                )
            {
                cancellationToken.ThrowIfCancellationRequested();

                TotalChamadas++;

                if (_indisponivel)
                {
                    return Task.FromResult(
                        new ResultadoMotorComparacaoPrecos(
                            false,
                            "revisao",
                            "motor_indisponivel",
                            null
                        )
                    );
                }

                var registroA =
                    requisicao.Registros.Single(
                        r => r.ItemId == 1
                    );

                var registroB =
                    requisicao.Registros.Single(
                        r => r.ItemId == 2
                    );

                var resposta =
                    new ComparacaoPrecosResponseDto
                    {
                        VersaoContrato = "1.0.0",

                        VersaoMotor = "1.0.0",

                        Status = "classificado",

                        ItemIdReferencia = 1,

                        DataReferencia =
                            requisicao.DataReferencia,

                        RankingDisponivel = true,

                        EconomiaDisponivel = true,

                        PrecoAtualConfirmado = false,

                        TotalRegistros = 2,

                        TotalEstabelecimentos = 2,

                        TotalComparacoes = 1,

                        UnidadeBase = "kg",

                        Dimensao = "massa",

                        Ranking = new()
                        {
                            CriarRankingApi(
                                registroB, 1, "4.98"
                            ),

                            CriarRankingApi(
                                registroA, 2, "5.98"
                            )
                        },

                        Economia = new EconomiaPotencialDto
                        {
                            Status =
                                "economia_identificada",

                            ItemIdReferencia = 1,

                            ItemIdAlternativo = 2,

                            EstabelecimentoReferencia =
                                registroA.Estabelecimento,

                            EstabelecimentoAlternativo =
                                registroB.Estabelecimento,

                            QuantidadeBase = "5",

                            UnidadeBase = "kg",

                            PrecoReferencia = "5.98",

                            PrecoAlternativo = "4.98",

                            ValorCompraReferencia =
                                "29.90",

                            ValorCompraEstimado =
                                "24.90",

                            DiferencaFinanceira = "5.00",

                            EconomiaPotencial = "5.00",

                            EconomiaPercentual = "16.72",

                            CustoAdicional = "0.00",

                            PossuiEconomia = true
                        },

                        Motivos = new()
                        {
                            "detalhe_interno_nao_publicavel"
                        },

                        Limitacoes = new()
                        {
                            "precos_historicos_observados",
                            "disponibilidade_nao_verificada",
                            "descontos_globais_nao_considerados"
                        }
                    };

                return Task.FromResult(
                    new ResultadoMotorComparacaoPrecos(
                        true,
                        "classificado",
                        null,
                        resposta
                    )
                );
            }
        }

        private static RankingPrecoDto CriarRankingApi(
            RegistroComparacaoPrecoDto registro,
            int posicao,
            string preco
        )
        {
            return new RankingPrecoDto
            {
                Posicao = posicao,

                ItemId = registro.ItemId,

                LancamentoId = registro.LancamentoId,

                CnpjEmitente = registro.CnpjEmitente!,

                Estabelecimento = registro.Estabelecimento,

                IdentificadorProduto =
                    registro.IdentificadorProduto!,

                Descricao = registro.Descricao,

                DataEmissao = registro.DataEmissao,

                PrecoPadronizado = preco,

                UnidadeBase = "kg",

                Dimensao = "massa",

                IdadePrecoDias = 1
            };
        }

        // ====================================================
        // 3. Hospedagem HTTP isolada
        // ====================================================

        private sealed class AmbienteApiTeste
            : IAsyncDisposable
        {
            public WebApplication App { get; }

            public HttpClient Client { get; }

            public MotorApiSimulado Motor { get; }

            public AmbienteApiTeste(
                WebApplication app,
                HttpClient client,
                MotorApiSimulado motor
            )
            {
                App = app;
                Client = client;
                Motor = motor;
            }

            public async ValueTask DisposeAsync()
            {
                Client.Dispose();

                try
                {
                    await App.StopAsync();
                }
                finally
                {
                    await App.DisposeAsync();
                }
            }
        }

        private static async Task<AmbienteApiTeste>
    CriarAmbienteApiAsync(
        bool confirmarEquivalencia = true,
        bool motorIndisponivel = false,
        string? motivoMotorEquivalencia = null
    )
        {
            var builder =
                WebApplication.CreateBuilder(
                    new WebApplicationOptions
                    {
                        EnvironmentName = "Testing"
                    }
                );

            builder.WebHost.UseUrls(
                "http://127.0.0.1:0"
            );

            builder.Logging.ClearProviders();

            string banco = Guid.NewGuid().ToString();

            builder.Services.AddDbContext<AppDbContext>(
                options =>
                    options.UseInMemoryDatabase(
                        banco,
                        RaizBancoApiTeste
                    )
            );

            builder.Services

                .AddControllers()

                .AddApplicationPart(
                    typeof(ComparacaoPrecosController)
                        .Assembly
                );

            builder.Services

                .AddAuthentication(
                    JwtBearerDefaults.AuthenticationScheme
                )

                .AddJwtBearer(options =>
                {
                    options.MapInboundClaims = false;

                    options.TokenValidationParameters =
                        new TokenValidationParameters
                        {
                            ValidateIssuer = true,

                            ValidIssuer = IssuerTeste,

                            ValidateAudience = true,

                            ValidAudience = AudienceTeste,

                            ValidateLifetime = true,

                            ValidateIssuerSigningKey = true,

                            ClockSkew = TimeSpan.Zero,

                            IssuerSigningKey =
                                new SymmetricSecurityKey(
                                    Encoding.UTF8.GetBytes(
                                        ChaveJwtTeste
                                    )
                                )
                        };
                });

            builder.Services.AddAuthorization();

            builder.Services
                .AddScoped<AutorizacaoEquivalenciaService>();

            // CI-024 - Motor de equivalencia simulado
            // exclusivamente para os testes HTTP.

            builder.Services
     .AddSingleton<IMotorEquivalenciaService>(
         new global::Financeiro.Api.Tests.Infrastructure
             .MotorEquivalenciaSimulado(
                 (_, _, _) => Task.FromResult(
                     new ResultadoMotorEquivalencia(
                         motivoMotorEquivalencia is null,
                         motivoMotorEquivalencia,
                         "1.0.0"
                     )
                 )
             )
     );

            builder.Services
                .AddScoped<PersistenciaEquivalenciaService>();

            builder.Services
                .AddScoped<HistoricoPrecosService>();

            builder.Services
                .AddScoped<ConsultaEquivalenciasHistoricoService>();

            builder.Services
                .AddScoped<ComparacaoPrecosService>();

            var motor = new MotorApiSimulado(
                motorIndisponivel
            );

            builder.Services
                .AddSingleton<IMotorComparacaoPrecosService>(
                    motor
                );

            var app = builder.Build();

            try
            {
                // Banco isolado criado exclusivamente
                // para esta instancia de teste.

                using (var scope =
                    app.Services.CreateScope())
                {
                    var context =
                        scope.ServiceProvider
                            .GetRequiredService<AppDbContext>();

                    AdicionarProduto(
                        context, 1, CnpjA, UsuarioA, 29.90m
                    );

                    AdicionarProduto(
                        context, 2, CnpjB, UsuarioA, 24.90m
                    );

                    AdicionarProduto(
                        context, 3, CnpjA, UsuarioB, 19.90m
                    );

                    await context.SaveChangesAsync();

                    context.ChangeTracker.Clear();

                    if (confirmarEquivalencia)
                    {
                        await ConfirmarAsync(context);
                    }
                }

                app.UseAuthentication();

                app.UseAuthorization();

                app.MapControllers();

                await app.StartAsync();

                var client = new HttpClient(
                    new HttpClientHandler
                    {
                        AllowAutoRedirect = false,
                        UseProxy = false,
                        UseCookies = false
                    }
                )
                {
                    BaseAddress = new Uri(
                        app.Urls.Single()
                    ),

                    Timeout = TimeSpan.FromSeconds(10)
                };

                return new AmbienteApiTeste(
                    app,
                    client,
                    motor
                );
            }
            catch
            {
                await app.DisposeAsync();

                throw;
            }
        }

        // ====================================================
        // 4. Requisicao HTTP
        // ====================================================

        private static async Task<HttpResponseMessage>
            EnviarComparacaoAsync(
                AmbienteApiTeste ambiente,
                string json,
                string? token
            )
        {
            using var request =
                new HttpRequestMessage(
                    HttpMethod.Post,
                    EndpointComparacao
                );

            if (token is not null)
            {
                request.Headers.Authorization =
                    new AuthenticationHeaderValue(
                        "Bearer",
                        token
                    );
            }

            request.Content = new StringContent(
                json,
                Encoding.UTF8,
                "application/json"
            );

            return await ambiente.Client.SendAsync(
                request
            );
        }

        private const string ConsultaJsonValida =
            """
            {
              "itemIdReferencia": 1,
              "itensIds": [1, 2]
            }
            """;

        // ====================================================
        // 5. Autenticacao real do middleware JWT
        // ====================================================

        [Theory]
        [InlineData("sem_token")]
        [InlineData("expirado")]
        [InlineData("assinatura_invalida")]
        public async Task Api_DeveBloquearJwtInvalido(
            string cenario
        )
        {
            await using var ambiente =
                await CriarAmbienteApiAsync();

            string? token = cenario switch
            {
                "sem_token" => null,

                "expirado" =>
                    CriarJwtTeste(expirado: true),

                "assinatura_invalida" =>
                    CriarJwtTeste(
                        assinaturaInvalida: true
                    ),

                _ => throw new ArgumentException()
            };

            using var resposta =
                await EnviarComparacaoAsync(
                    ambiente,
                    ConsultaJsonValida,
                    token
                );

            Assert.Equal(
                HttpStatusCode.Unauthorized,
                resposta.StatusCode
            );

            Assert.Equal(
                0,
                ambiente.Motor.TotalChamadas
            );
        }

        // ====================================================
        // 6. Comparacao autorizada
        // ====================================================

        [Fact]
        public async Task Api_DeveRetornarComparacaoAutorizada()
        {
            await using var ambiente =
                await CriarAmbienteApiAsync();

            using var resposta =
                await EnviarComparacaoAsync(
                    ambiente,
                    ConsultaJsonValida,
                    CriarJwtTeste()
                );

            Assert.Equal(
                HttpStatusCode.OK,
                resposta.StatusCode
            );

            Assert.True(
                resposta.Headers.CacheControl?.NoStore == true
            );

            string json =
                await resposta.Content.ReadAsStringAsync();

            var dados =
                JsonNode.Parse(json)!.AsObject();

            Assert.Equal(
                "classificado",
                dados["status"]!.GetValue<string>()
            );

            Assert.True(
                dados["rankingDisponivel"]!.GetValue<bool>()
            );

            Assert.True(
                dados["economiaDisponivel"]!.GetValue<bool>()
            );

            Assert.False(
                dados["precoAtualConfirmado"]!.GetValue<bool>()
            );

            Assert.Equal(
                "5.00",

                dados["economia"]!["economiaPotencial"]!
                    .GetValue<string>()
            );

            Assert.Equal(
                1,
                ambiente.Motor.TotalChamadas
            );

            // Nenhum detalhe interno deve ser publicado.

            Assert.DoesNotContain(
                "detalhe_interno_nao_publicavel",
                json
            );

            Assert.DoesNotContain(
                "usuarioId",
                json
            );

            Assert.DoesNotContain(
                "revisorId",
                json
            );

            Assert.DoesNotContain(
                "versaoMotor",
                json
            );

            Assert.DoesNotContain(
                "identificadorProduto",
                json
            );

            Assert.DoesNotContain(
                "lancamentoId",
                json
            );
        }

        // ====================================================
        // 7. Isolamento entre usuarios
        // ====================================================

        [Theory]
        [InlineData(3)]
        [InlineData(999)]
        public async Task Api_DeveRetornar404ParaItemIndisponivel(
            int itemId
        )
        {
            await using var ambiente =
                await CriarAmbienteApiAsync();

            string json =
                $$"""
                {
                  "itemIdReferencia": 1,
                  "itensIds": [1, {{itemId}}]
                }
                """;

            using var resposta =
                await EnviarComparacaoAsync(
                    ambiente,
                    json,
                    CriarJwtTeste()
                );

            Assert.Equal(
                HttpStatusCode.NotFound,
                resposta.StatusCode
            );

            var dados = JsonNode.Parse(
                await resposta.Content.ReadAsStringAsync()
            )!;

            Assert.Equal(
                "itens_indisponiveis",
                dados["motivo"]!.GetValue<string>()
            );

            Assert.Equal(
                0,
                ambiente.Motor.TotalChamadas
            );
        }

        // ====================================================
        // 8. Validacao do contrato HTTP
        // ====================================================

        [Theory]
        [InlineData(
            "{\"itemIdReferencia\":1,\"itensIds\":[1,2],\"usuarioId\":\"outro-usuario\"}"
        )]
        [InlineData(
            "{\"itemIdReferencia\":1,\"itensIds\":[1,2],\"preco\":0.01}"
        )]
        [InlineData(
            "{\"itemIdReferencia\":1,\"itensIds\":[1,2],\"valorTotal\":0.01}"
        )]
        [InlineData(
            "{\"itemIdReferencia\":1}"
        )]
        [InlineData(
            "{\"itensIds\":[1,2]}"
        )]
        [InlineData(
            "{\"itemIdReferencia\":1,\"itensIds\":[1,1]}"
        )]
        public async Task Api_DeveBloquearContratoInvalido(
            string json
        )
        {
            await using var ambiente =
                await CriarAmbienteApiAsync();

            using var resposta =
                await EnviarComparacaoAsync(
                    ambiente,
                    json,
                    CriarJwtTeste()
                );

            Assert.Equal(
                HttpStatusCode.BadRequest,
                resposta.StatusCode
            );

            Assert.Equal(
                0,
                ambiente.Motor.TotalChamadas
            );
        }

        // ====================================================
        // 9. Revisao sem equivalencia auditada
        // ====================================================

        [Fact]
        public async Task Api_DeveRetornarRevisaoSemEquivalencia()
        {
            await using var ambiente =
                await CriarAmbienteApiAsync(
                    confirmarEquivalencia: false
                );

            using var resposta =
                await EnviarComparacaoAsync(
                    ambiente,
                    ConsultaJsonValida,
                    CriarJwtTeste()
                );

            Assert.Equal(
                HttpStatusCode.OK,
                resposta.StatusCode
            );

            var dados = JsonNode.Parse(
                await resposta.Content.ReadAsStringAsync()
            )!;

            Assert.Equal(
                "revisao",
                dados["status"]!.GetValue<string>()
            );

            Assert.False(
                dados["rankingDisponivel"]!.GetValue<bool>()
            );

            Assert.False(
                dados["economiaDisponivel"]!.GetValue<bool>()
            );

            Assert.Null(dados["economia"]);

            Assert.Equal(
                0,
                ambiente.Motor.TotalChamadas
            );
        }

        // ====================================================
        // 10. Falha segura do motor
        // ====================================================

        [Fact]
        public async Task Api_DeveRetornar503SemExporDetalhes()
        {
            await using var ambiente =
                await CriarAmbienteApiAsync(
                    motorIndisponivel: true
                );

            using var resposta =
                await EnviarComparacaoAsync(
                    ambiente,
                    ConsultaJsonValida,
                    CriarJwtTeste()
                );

            Assert.Equal(
                HttpStatusCode.ServiceUnavailable,
                resposta.StatusCode
            );

            string json =
                await resposta.Content.ReadAsStringAsync();

            var dados = JsonNode.Parse(json)!;

            Assert.Equal(
                "comparacao_indisponivel",
                dados["motivo"]!.GetValue<string>()
            );

            Assert.DoesNotContain(
                "motor_indisponivel",
                json
            );

            Assert.Equal(
                1,
                ambiente.Motor.TotalChamadas
            );
        }
    }
}