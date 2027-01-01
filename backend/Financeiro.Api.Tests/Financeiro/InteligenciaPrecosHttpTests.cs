using System;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Threading.Tasks;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using FinanceiroApi.Data;

using Xunit;

namespace Financeiro.Api.Tests.Financeiro
{
    public partial class ComparacaoPrecosTests
    {
        private const string EndpointInteligencia =
            "/api/inteligencia-precos/itens";

        // ====================================================
        // 1. Infraestrutura HTTP reutilizada
        // ====================================================

        private static async Task<string>
            ObterEndpointInteligenciaAsync(
                AmbienteApiTeste ambiente
            )
        {
            using var scope =
                ambiente.App.Services.CreateScope();

            var context = scope.ServiceProvider
                .GetRequiredService<AppDbContext>();

            var datas = await context.Lancamentos
                .AsNoTracking()
                .Select(l => l.DataEmissao)
                .ToListAsync();

            string inicio = datas.Min().Date.ToString(
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture
            );

            string fim = datas.Max().Date.AddDays(1).ToString(
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture
            );

            return
                $"{EndpointInteligencia}" +
                $"?dataInicio={inicio}" +
                $"&dataFimExclusiva={fim}";
        }

        private static async Task<HttpResponseMessage>
            EnviarConsultaInteligenciaAsync(
                AmbienteApiTeste ambiente,
                string endpoint,
                string? token
            )
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                endpoint
            );

            if (token is not null)
            {
                request.Headers.Authorization =
                    new AuthenticationHeaderValue(
                        "Bearer",
                        token
                    );
            }

            return await ambiente.Client.SendAsync(
                request
            );
        }

        // ====================================================
        // 2. Autenticacao HTTP
        // ====================================================

        [Theory]
        [InlineData("ausente")]
        [InlineData("malformado")]
        [InlineData("expirado")]
        [InlineData("assinatura_invalida")]
        public async Task
            InteligenciaApi_DeveBloquearTokenInvalido(
                string cenario
            )
        {
            await using var ambiente =
                await CriarAmbienteApiAsync(
                    confirmarEquivalencia: false
                );

            string endpoint =
                await ObterEndpointInteligenciaAsync(
                    ambiente
                );

            string? token = cenario switch
            {
                "ausente" => null,

                "malformado" => "token-invalido",

                "expirado" => CriarJwtTeste(
                    expirado: true
                ),

                "assinatura_invalida" => CriarJwtTeste(
                    assinaturaInvalida: true
                ),

                _ => throw new ArgumentException(
                    "Cenario invalido."
                )
            };

            using var resposta =
                await EnviarConsultaInteligenciaAsync(
                    ambiente,
                    endpoint,
                    token
                );

            Assert.Equal(
                HttpStatusCode.Unauthorized,
                resposta.StatusCode
            );

            Assert.Equal(0, ambiente.Motor.TotalChamadas);
        }

        // ====================================================
        // 3. Isolamento entre usuarios pela API
        // ====================================================

        [Fact]
        public async Task
            InteligenciaApi_DeveIsolarDadosPorUsuario()
        {
            await using var ambiente =
                await CriarAmbienteApiAsync(
                    confirmarEquivalencia: false
                );

            string endpoint =
                await ObterEndpointInteligenciaAsync(
                    ambiente
                );

            // Usuario A.

            using var respostaA =
                await EnviarConsultaInteligenciaAsync(
                    ambiente,
                    endpoint,
                    CriarJwtTeste(UsuarioA)
                );

            Assert.Equal(
                HttpStatusCode.OK,
                respostaA.StatusCode
            );

            using var jsonA = JsonDocument.Parse(
                await respostaA.Content.ReadAsStringAsync()
            );

            var idsA = jsonA.RootElement
                .GetProperty("itens")
                .EnumerateArray()
                .Select(i => i.GetProperty("itemId").GetInt32())
                .OrderBy(id => id)
                .ToArray();

            Assert.Equal(new[] { 1, 2 }, idsA);

            // Usuario B.

            using var respostaB =
                await EnviarConsultaInteligenciaAsync(
                    ambiente,
                    endpoint,
                    CriarJwtTeste(UsuarioB)
                );

            Assert.Equal(
                HttpStatusCode.OK,
                respostaB.StatusCode
            );

            using var jsonB = JsonDocument.Parse(
                await respostaB.Content.ReadAsStringAsync()
            );

            var idsB = jsonB.RootElement
                .GetProperty("itens")
                .EnumerateArray()
                .Select(i => i.GetProperty("itemId").GetInt32())
                .ToArray();

            Assert.Equal(new[] { 3 }, idsB);

            Assert.Equal(0, ambiente.Motor.TotalChamadas);
        }

        // ====================================================
        // 4. Validacao do periodo via HTTP
        // ====================================================

        [Theory]
        [InlineData(
            "?dataInicio=invalida&dataFimExclusiva=2026-12-22"
        )]
        [InlineData(
            "?dataInicio=2026-12-22&dataFimExclusiva=2026-12-20"
        )]
        [InlineData(
            "?dataInicio=2026-12-20"
        )]
        public async Task
            InteligenciaApi_DeveBloquearPeriodoInvalido(
                string filtro
            )
        {
            await using var ambiente =
                await CriarAmbienteApiAsync(
                    confirmarEquivalencia: false
                );

            using var resposta =
                await EnviarConsultaInteligenciaAsync(
                    ambiente,
                    EndpointInteligencia + filtro,
                    CriarJwtTeste()
                );

            Assert.Equal(
                HttpStatusCode.BadRequest,
                resposta.StatusCode
            );
        }

        // ====================================================
        // 5. Validacao da paginacao via HTTP
        // ====================================================

        [Theory]
        [InlineData("pagina=0")]
        [InlineData("tamanhoPagina=101")]
        [InlineData("pagina=invalida")]
        public async Task
            InteligenciaApi_DeveBloquearPaginacaoInvalida(
                string filtro
            )
        {
            await using var ambiente =
                await CriarAmbienteApiAsync(
                    confirmarEquivalencia: false
                );

            string endpoint =
                await ObterEndpointInteligenciaAsync(
                    ambiente
                );

            using var resposta =
                await EnviarConsultaInteligenciaAsync(
                    ambiente,
                    $"{endpoint}&{filtro}",
                    CriarJwtTeste()
                );

            Assert.Equal(
                HttpStatusCode.BadRequest,
                resposta.StatusCode
            );
        }

        [Fact]
        public async Task
            InteligenciaApi_DevePaginarProdutos()
        {
            await using var ambiente =
                await CriarAmbienteApiAsync(
                    confirmarEquivalencia: false
                );

            string endpoint =
                await ObterEndpointInteligenciaAsync(
                    ambiente
                );

            using var primeira =
                await EnviarConsultaInteligenciaAsync(
                    ambiente,
                    $"{endpoint}&pagina=1&tamanhoPagina=1",
                    CriarJwtTeste()
                );

            using var segunda =
                await EnviarConsultaInteligenciaAsync(
                    ambiente,
                    $"{endpoint}&pagina=2&tamanhoPagina=1",
                    CriarJwtTeste()
                );

            Assert.Equal(
                HttpStatusCode.OK,
                primeira.StatusCode
            );

            Assert.Equal(
                HttpStatusCode.OK,
                segunda.StatusCode
            );

            using var jsonA = JsonDocument.Parse(
                await primeira.Content.ReadAsStringAsync()
            );

            using var jsonB = JsonDocument.Parse(
                await segunda.Content.ReadAsStringAsync()
            );

            Assert.Equal(
                2,
                jsonA.RootElement
                    .GetProperty("totalRegistros")
                    .GetInt32()
            );

            Assert.Equal(
                2,
                jsonA.RootElement
                    .GetProperty("totalPaginas")
                    .GetInt32()
            );

            var itemA = Assert.Single(
                jsonA.RootElement
                    .GetProperty("itens")
                    .EnumerateArray()
            );

            var itemB = Assert.Single(
                jsonB.RootElement
                    .GetProperty("itens")
                    .EnumerateArray()
            );

            Assert.NotEqual(
                itemA.GetProperty("itemId").GetInt32(),

                itemB.GetProperty("itemId").GetInt32()
            );
        }

        // ====================================================
        // 6. Protecao da resposta publica
        // ====================================================

        [Fact]
        public async Task
            InteligenciaApi_NaoDeveExporMetadadosInternos()
        {
            await using var ambiente =
                await CriarAmbienteApiAsync(
                    confirmarEquivalencia: false
                );

            string endpoint =
                await ObterEndpointInteligenciaAsync(
                    ambiente
                );

            using var resposta =
                await EnviarConsultaInteligenciaAsync(
                    ambiente,
                    endpoint,
                    CriarJwtTeste()
                );

            Assert.Equal(
                HttpStatusCode.OK,
                resposta.StatusCode
            );

            Assert.True(
                resposta.Headers.CacheControl?.NoStore == true
            );

            string conteudo =
                await resposta.Content.ReadAsStringAsync();

            using var json = JsonDocument.Parse(conteudo);

            Assert.Equal(
                "ok",
                json.RootElement
                    .GetProperty("status")
                    .GetString()
            );

            var itens = json.RootElement.GetProperty("itens");

            Assert.Equal(2, itens.GetArrayLength());

            foreach (var item in itens.EnumerateArray())
            {
                Assert.False(
                    item.TryGetProperty("usuarioId", out _)
                );

                Assert.False(
                    item.TryGetProperty("origemValor", out _)
                );

                Assert.False(
                    item.TryGetProperty("metodoExtracao", out _)
                );

                Assert.True(
                    item.TryGetProperty(
                        "possuiRastreabilidadeFiscal",
                        out _
                    )
                );
            }

            Assert.DoesNotContain(UsuarioA, conteudo);
            Assert.DoesNotContain(UsuarioB, conteudo);
            Assert.DoesNotContain(ChaveJwtTeste, conteudo);

            Assert.Equal(0, ambiente.Motor.TotalChamadas);
        }
    }
}