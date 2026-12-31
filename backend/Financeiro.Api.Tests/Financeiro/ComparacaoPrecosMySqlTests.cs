using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.IdentityModel.Tokens.Jwt;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Authentication.JwtBearer;

using Microsoft.EntityFrameworkCore;

using Microsoft.Extensions.Configuration;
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
    public partial class PersistenciaEquivalenciaMySqlTests
    {
        private const string ComparacaoHmlIssuer =
            "ci024-comparacao-hml";

        private const string ComparacaoHmlAudience =
            "ci024-comparacao-api-hml";

        private const string ComparacaoHmlChaveJwt =
            "chave-ficticia-ci024-integracao-mysql-python-2026";

        // ====================================================
        // 1. Controle de execucao em homologacao
        // ====================================================

        public sealed class Ci024ComparacaoCompletaFactAttribute
            : FactAttribute
        {
            public Ci024ComparacaoCompletaFactAttribute()
            {
                string[] variaveis =
                {
                    "CI024_MYSQL_HML_CONNECTION",
                    "CI024_PYTHON_HML_URL",
                    "CI024_COMPARACAO_INTERNAL_TOKEN"
                };

                if (variaveis.Any(v =>
                    string.IsNullOrWhiteSpace(
                        Environment.GetEnvironmentVariable(v)
                    )))
                {
                    Skip =
                        "Ambiente MySQL/Python de comparacao nao configurado.";
                }
            }
        }

        // ====================================================
        // 2. Autenticacao JWT de homologacao
        // ====================================================

        private static string CriarJwtComparacaoHml(
            string usuario
        )
        {
            var chave = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(
                    ComparacaoHmlChaveJwt
                )
            );

            var agora = DateTime.UtcNow;

            var token = new JwtSecurityToken(
                issuer: ComparacaoHmlIssuer,

                audience: ComparacaoHmlAudience,

                claims: new[]
                {
                    new Claim(
                        ClaimTypes.NameIdentifier,
                        usuario
                    )
                },

                notBefore: agora.AddMinutes(-1),

                expires: agora.AddMinutes(5),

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
        // 3. Controle da chamada ao motor
        // ====================================================

        private sealed class ControleMotorComparacaoHml
        {
            public int TotalChamadas;

            public bool TransacaoEncerrada;
        }

        private sealed class MotorComparacaoMonitoradoHml
            : IMotorComparacaoPrecosService
        {
            private readonly AppDbContext _context;

            private readonly MotorComparacaoPrecosService _motor;

            private readonly ControleMotorComparacaoHml _controle;

            public MotorComparacaoMonitoradoHml(
                AppDbContext context,
                MotorComparacaoPrecosService motor,
                ControleMotorComparacaoHml controle
            )
            {
                _context = context;

                _motor = motor;

                _controle = controle;
            }

            public async Task<ResultadoMotorComparacaoPrecos>
                AnalisarAsync(
                    ComparacaoPrecosRequestDto requisicao,
                    CancellationToken cancellationToken = default
                )
            {
                Interlocked.Increment(
                    ref _controle.TotalChamadas
                );

                _controle.TransacaoEncerrada =
                    _context.Database.CurrentTransaction is null

                    && System.Transactions.Transaction.Current
                        is null;

                if (!_controle.TransacaoEncerrada)
                {
                    throw new InvalidOperationException(
                        "O motor nao pode executar dentro da transacao."
                    );
                }

                return await _motor.AnalisarAsync(
                    requisicao,
                    cancellationToken
                );
            }
        }

        // ====================================================
        // 4. Simulacao controlada de falha de transporte
        // ====================================================

        private sealed class FalhaTransporteComparacaoHml
            : HttpMessageHandler
        {
            protected override Task<HttpResponseMessage>
                SendAsync(
                    HttpRequestMessage request,
                    CancellationToken cancellationToken
                )
            {
                cancellationToken.ThrowIfCancellationRequested();

                return Task.FromException<HttpResponseMessage>(
                    new HttpRequestException(
                        "Falha controlada de transporte HML"
                    )
                );
            }
        }

        // ====================================================
        // 5. Preparacao dos dados fiscais de teste
        // ====================================================

        private static async Task AtualizarComprasComparacaoHmlAsync(
            string usuario,
            int itemA,
            int itemB
        )
        {
            await using var context =
                CriarContextoConfirmacao();

            TimeZoneInfo fuso;

            try
            {
                fuso = TimeZoneInfo.FindSystemTimeZoneById(
                    "America/Sao_Paulo"
                );
            }
            catch (TimeZoneNotFoundException)
            {
                fuso = TimeZoneInfo.FindSystemTimeZoneById(
                    "E. South America Standard Time"
                );
            }

            DateTime dataNota =
                TimeZoneInfo.ConvertTimeFromUtc(
                    DateTime.UtcNow,
                    fuso
                )
                .Date
                .AddDays(-1);

            var precos = new Dictionary<int, decimal>
            {
                [itemA] = 29.90m,
                [itemB] = 24.90m
            };

            foreach (var par in precos)
            {
                var item =
                    await context.ItensLancamento.SingleAsync(
                        i => i.Id == par.Key
                            && i.UsuarioId == usuario
                    );

                item.Quantidade = 1;

                item.Unidade = "un";

                item.Preco = par.Value;

                item.ValorTotal = par.Value;

                item.OrigemValorTotal = "fiscal_extraido";

                item.MetodoExtracaoValorTotal =
                    "total_explicito";

                var lancamento =
                    await context.Lancamentos.SingleAsync(
                        l => l.Id == item.LancamentoId
                            && l.UsuarioId == usuario
                    );

                lancamento.Data = dataNota;

                lancamento.DataEmissao = dataNota;

                lancamento.Valor = -par.Value;

                lancamento.Subtotal = par.Value;

                lancamento.Desconto = null;
            }

            await context.SaveChangesAsync();
        }

        // ====================================================
        // 6. Cria uma equivalencia auditada
        // ====================================================

        private static async Task<long>
            ConfirmarComparacaoHmlAsync(
                string usuario,
                int itemA,
                int itemB
            )
        {
            await using var context =
                CriarContextoConfirmacao();

            var service =
                CriarServicoConfirmacao(context);

            var pendente =
                await service.CriarPendenteAsync(
                    CriarPrincipal(usuario),
                    itemA,
                    itemB
                );

            Assert.True(
                pendente.Sucesso,
                pendente.Motivo
            );

            Assert.NotNull(pendente.EquivalenciaId);

            long id = pendente.EquivalenciaId!.Value;

            var confirmado =
                await service.RegistrarDecisaoAsync(
                    CriarPrincipal(usuario),
                    id,
                    1L,
                    "confirmar",
                    "Confirmacao de homologacao"
                );

            Assert.True(
                confirmado.Sucesso,
                confirmado.Motivo
            );

            return id;
        }

        // ====================================================
        // 7. Snapshot dos dados persistidos
        // ====================================================

        private static async Task<string>
            ObterSnapshotComparacaoHmlAsync(
                string usuario
            )
        {
            await using var context =
                CriarContextoConfirmacao();

            var itens =
                await context.ItensLancamento

                    .AsNoTracking()

                    .Where(i =>
                        i.UsuarioId == usuario
                    )

                    .OrderBy(i => i.Id)

                    .Select(i => new
                    {
                        i.Id,
                        i.LancamentoId,
                        i.Descricao,
                        i.DescricaoNormalizada,
                        i.CodigoProduto,
                        i.IdentificadorProduto,
                        i.Quantidade,
                        i.Unidade,
                        i.Preco,
                        i.ValorTotal,
                        i.OrigemValorTotal,
                        i.MetodoExtracaoValorTotal
                    })

                    .ToListAsync();

            var lancamentos =
                await context.Lancamentos

                    .AsNoTracking()

                    .Where(l =>
                        l.UsuarioId == usuario
                    )

                    .OrderBy(l => l.Id)

                    .Select(l => new
                    {
                        l.Id,
                        l.Descricao,
                        l.CnpjEmitente,
                        l.DataEmissao,
                        l.Valor,
                        l.Subtotal,
                        l.Desconto
                    })

                    .ToListAsync();

            var equivalencias =
                await context.EquivalenciasProdutos

                    .AsNoTracking()

                    .Where(e =>
                        e.UsuarioId == usuario
                    )

                    .OrderBy(e => e.Id)

                    .Select(e => new
                    {
                        e.Id,
                        e.Status,
                        e.Versao,
                        e.DataConfirmacaoUtc
                    })

                    .ToListAsync();

            int eventos =
                await context.EquivalenciasProdutosHistorico
                    .CountAsync(e =>
                        e.UsuarioId == usuario
                    );

            return JsonSerializer.Serialize(
                new
                {
                    itens,
                    lancamentos,
                    equivalencias,
                    eventos
                }
            );
        }

        // ====================================================
        // 8. Hospedagem HTTP com MySQL e Python reais
        // ====================================================

        private static async Task<WebApplication>
            CriarApiComparacaoHmlAsync(
                ControleMotorComparacaoHml controle,
                bool simularIndisponibilidade
            )
        {
            // Reutiliza a validacao de seguranca da conexao HML.

            string conexao = ObterConexao();

            string? pythonUrl =
                Environment.GetEnvironmentVariable(
                    "CI024_PYTHON_HML_URL"
                );

            string? token =
                Environment.GetEnvironmentVariable(
                    "CI024_COMPARACAO_INTERNAL_TOKEN"
                );

            if (
                !Uri.TryCreate(
                    pythonUrl,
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
                    "URL Python de homologacao invalida."
                );
            }

            if (string.IsNullOrWhiteSpace(token))
            {
                throw new InvalidOperationException(
                    "Token interno nao configurado."
                );
            }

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

            builder.Configuration.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["CI024_COMPARACAO_INTERNAL_TOKEN"] =
                        token
                }
            );

            var versaoServidor =
                ServerVersion.AutoDetect(conexao);

            builder.Services.AddDbContext<AppDbContext>(
                options => options.UseMySql(
                    conexao,
                    versaoServidor,
                    mysql => mysql.EnableRetryOnFailure()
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

                            ValidIssuer =
                                ComparacaoHmlIssuer,

                            ValidateAudience = true,

                            ValidAudience =
                                ComparacaoHmlAudience,

                            ValidateLifetime = true,

                            ValidateIssuerSigningKey = true,

                            ClockSkew = TimeSpan.Zero,

                            IssuerSigningKey =
                                new SymmetricSecurityKey(
                                    Encoding.UTF8.GetBytes(
                                        ComparacaoHmlChaveJwt
                                    )
                                )
                        };
                });

            builder.Services.AddAuthorization();

            builder.Services
                .AddScoped<AutorizacaoEquivalenciaService>();

            builder.Services
                .AddScoped<HistoricoPrecosService>();

            builder.Services
                .AddScoped<ConsultaEquivalenciasHistoricoService>();

            builder.Services
                .AddScoped<ComparacaoPrecosService>();

            builder.Services.AddSingleton(controle);

            builder.Services

                .AddHttpClient<MotorComparacaoPrecosService>(
                    client =>
                    {
                        client.BaseAddress = uri;

                        client.Timeout =
                            TimeSpan.FromSeconds(10);

                        client.MaxResponseContentBufferSize =
                            256 * 1024;
                    }
                )

                .ConfigurePrimaryHttpMessageHandler(
                    () => simularIndisponibilidade

                        ? (HttpMessageHandler)
                            new FalhaTransporteComparacaoHml()

                        : new HttpClientHandler
                        {
                            AllowAutoRedirect = false,

                            UseCookies = false,

                            UseProxy = false
                        }
                )

                .RedactLoggedHeaders(
                    new[] { "X-Internal-Token" }
                );

            builder.Services.AddScoped<
                IMotorComparacaoPrecosService,
                MotorComparacaoMonitoradoHml
            >();

            var app = builder.Build();

            try
            {
                app.UseAuthentication();

                app.UseAuthorization();

                app.MapControllers();

                await app.StartAsync();

                return app;
            }
            catch
            {
                await app.DisposeAsync();

                throw;
            }
        }

        // ====================================================
        // 9. Execucao dos cenarios integrados
        // ====================================================

        private static async Task
            ExecutarCenarioComparacaoHmlAsync(
                int cenario
            )
        {
            // Impede operacoes fora do banco de homologacao.

            _ = ObterConexao();

            string usuario =
                $"ci024-t{cenario}-{Guid.NewGuid():N}";

            string? usuarioOutro = null;

            try
            {
                var dados =
                    await PrepararDadosAsync(usuario);

                await AtualizarComprasComparacaoHmlAsync(
                    usuario,
                    dados.ItemA,
                    dados.ItemB
                );

                long equivalenciaId =
                    await ConfirmarComparacaoHmlAsync(
                        usuario,
                        dados.ItemA,
                        dados.ItemB
                    );

                int itemAlternativo = dados.ItemB;

                // T31 - Selecao de item pertencente
                // a outro usuario.

                if (cenario == 31)
                {
                    usuarioOutro =
                        $"ci024-t31-outro-{Guid.NewGuid():N}";

                    var outro =
                        await PrepararDadosAsync(
                            usuarioOutro
                        );

                    await AtualizarComprasComparacaoHmlAsync(
                        usuarioOutro,
                        outro.ItemA,
                        outro.ItemB
                    );

                    itemAlternativo = outro.ItemA;
                }

                // T32 - Revoga a equivalencia.

                if (cenario == 32)
                {
                    await using var context =
                        CriarContextoConfirmacao();

                    var service =
                        CriarServicoConfirmacao(context);

                    var revogacao =
                        await service.RegistrarDecisaoAsync(
                            CriarPrincipal(usuario),
                            equivalenciaId,
                            2L,
                            "revogar",
                            "Revogacao de homologacao"
                        );

                    Assert.True(
                        revogacao.Sucesso,
                        revogacao.Motivo
                    );
                }

                string snapshotAntes =
                    await ObterSnapshotComparacaoHmlAsync(
                        usuario
                    );

                var controle =
                    new ControleMotorComparacaoHml();

                await using (
                    var app =
                        await CriarApiComparacaoHmlAsync(
                            controle,
                            simularIndisponibilidade:
                                cenario == 35
                        )
                )
                {
                    try
                    {
                        using var client = new HttpClient(
                            new HttpClientHandler
                            {
                                AllowAutoRedirect = false,

                                UseProxy = false,

                                UseCookies = false
                            }
                        )
                        {
                            BaseAddress =
                                new Uri(app.Urls.Single()),

                            Timeout =
                                TimeSpan.FromSeconds(30)
                        };

                        using var request =
                            new HttpRequestMessage(
                                HttpMethod.Post,

                                "/api/comparacao-precos/analisar"
                            );

                        request.Headers.Authorization =
                            new AuthenticationHeaderValue(
                                "Bearer",
                                CriarJwtComparacaoHml(usuario)
                            );

                        string json =
                            JsonSerializer.Serialize(
                                new
                                {
                                    itemIdReferencia =
                                        dados.ItemA,

                                    itensIds = new[]
                                    {
                                        dados.ItemA,
                                        itemAlternativo
                                    }
                                }
                            );

                        request.Content =
                            new StringContent(
                                json,
                                Encoding.UTF8,
                                "application/json"
                            );

                        using var resposta =
                            await client.SendAsync(request);

                        string conteudo =
                            await resposta.Content
                                .ReadAsStringAsync();

                        var resultado =
                            JsonNode.Parse(conteudo)!;

                        switch (cenario)
                        {
                            case 31:

                                Assert.Equal(
                                    HttpStatusCode.NotFound,
                                    resposta.StatusCode
                                );

                                Assert.Equal(
                                    "itens_indisponiveis",
                                    resultado["motivo"]!
                                        .GetValue<string>()
                                );

                                Assert.Equal(
                                    0,
                                    controle.TotalChamadas
                                );

                                break;

                            case 32:

                                Assert.Equal(
                                    HttpStatusCode.OK,
                                    resposta.StatusCode
                                );

                                Assert.Equal(
                                    "revisao",
                                    resultado["status"]!
                                        .GetValue<string>()
                                );

                                Assert.False(
                                    resultado["rankingDisponivel"]!
                                        .GetValue<bool>()
                                );

                                Assert.Null(
                                    resultado["economia"]
                                );

                                Assert.Equal(
                                    0,
                                    controle.TotalChamadas
                                );

                                break;

                            case 35:

                                Assert.Equal(
                                    HttpStatusCode.ServiceUnavailable,
                                    resposta.StatusCode
                                );

                                Assert.Equal(
                                    "comparacao_indisponivel",
                                    resultado["motivo"]!
                                        .GetValue<string>()
                                );

                                Assert.Equal(
                                    1,
                                    controle.TotalChamadas
                                );

                                Assert.True(
                                    controle.TransacaoEncerrada
                                );

                                break;

                            default:

                                Assert.Equal(
                                    HttpStatusCode.OK,
                                    resposta.StatusCode
                                );

                                Assert.Equal(
                                    "classificado",
                                    resultado["status"]!
                                        .GetValue<string>()
                                );

                                Assert.True(
                                    resultado["rankingDisponivel"]!
                                        .GetValue<bool>()
                                );

                                Assert.True(
                                    resultado["economiaDisponivel"]!
                                        .GetValue<bool>()
                                );

                                Assert.False(
                                    resultado["precoAtualConfirmado"]!
                                        .GetValue<bool>()
                                );

                                Assert.Equal(
                                    dados.ItemB,

                                    resultado["ranking"]![0]!["itemId"]!
                                        .GetValue<int>()
                                );

                                Assert.Equal(
                                    "5.00",

                                    resultado["economia"]!["economiaPotencial"]!
                                        .GetValue<string>()
                                );

                                Assert.Equal(
                                    "16.72",

                                    resultado["economia"]!["economiaPercentual"]!
                                        .GetValue<string>()
                                );

                                Assert.Equal(
                                    1,
                                    controle.TotalChamadas
                                );

                                Assert.True(
                                    controle.TransacaoEncerrada
                                );

                                break;
                        }
                    }
                    finally
                    {
                        await app.StopAsync();
                    }
                }

                // A comparacao nao pode modificar os dados.

                string snapshotDepois =
                    await ObterSnapshotComparacaoHmlAsync(
                        usuario
                    );

                Assert.Equal(
                    snapshotAntes,
                    snapshotDepois
                );
            }
            finally
            {
                try
                {
                    if (usuarioOutro is not null)
                    {
                        await LimparAsync(usuarioOutro);
                    }
                }
                finally
                {
                    await LimparAsync(usuario);
                }
            }
        }

        // ====================================================
        // 10. Testes finais T30 a T35
        // ====================================================

        [Ci024ComparacaoCompletaFact]
        public Task T30_DeveCompararComMySqlEPythonReais()
        {
            return ExecutarCenarioComparacaoHmlAsync(30);
        }

        [Ci024ComparacaoCompletaFact]
        public Task T31_DeveBloquearOutroUsuarioNaApi()
        {
            return ExecutarCenarioComparacaoHmlAsync(31);
        }

        [Ci024ComparacaoCompletaFact]
        public Task T32_DeveBloquearEquivalenciaRevogadaNaApi()
        {
            return ExecutarCenarioComparacaoHmlAsync(32);
        }

        [Ci024ComparacaoCompletaFact]
        public Task T33_DeveEncerrarTransacaoAntesDoMotor()
        {
            return ExecutarCenarioComparacaoHmlAsync(33);
        }

        [Ci024ComparacaoCompletaFact]
        public Task T34_DevePreservarDadosFiscaisNaComparacao()
        {
            return ExecutarCenarioComparacaoHmlAsync(34);
        }

        [Ci024ComparacaoCompletaFact]
        public Task T35_DeveTratarFalhaDoMotorNaApi()
        {
            return ExecutarCenarioComparacaoHmlAsync(35);
        }
    }
}