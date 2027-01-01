using System;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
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
        private const string EndpointEquivalencias =
            "/api/equivalencias-produtos";

        // ====================================================
        // 1. Infraestrutura
        // ====================================================

        private static async Task<HttpResponseMessage>
            EnviarEquivalenciaAsync(
                AmbienteApiTeste ambiente,
                HttpMethod metodo,
                string endpoint,
                string? token,
                string? json = null
            )
        {
            using var request = new HttpRequestMessage(
                metodo,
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

            if (json is not null)
            {
                request.Content = new StringContent(
                    json,
                    Encoding.UTF8,
                    "application/json"
                );
            }

            return await ambiente.Client.SendAsync(
                request
            );
        }

        private static async Task<string>
            CriarEquivalenciaApiAsync(
                AmbienteApiTeste ambiente
            )
        {
            using var resposta =
                await EnviarEquivalenciaAsync(
                    ambiente,
                    HttpMethod.Post,
                    EndpointEquivalencias,
                    CriarJwtTeste(UsuarioA),
                    """
                    {
                        "itemIdA": 1,
                        "itemIdB": 2
                    }
                    """
                );

            Assert.Equal(
                HttpStatusCode.Created,
                resposta.StatusCode
            );

            using var json = JsonDocument.Parse(
                await resposta.Content.ReadAsStringAsync()
            );

            Assert.Equal(
                "pendente",
                json.RootElement
                    .GetProperty("statusEquivalencia")
                    .GetString()
            );

            Assert.Equal(
                "1",
                json.RootElement
                    .GetProperty("versao")
                    .GetString()
            );

            return json.RootElement
                .GetProperty("equivalenciaId")
                .GetString()!;
        }

        private static async Task<HttpResponseMessage>
            RegistrarDecisaoApiAsync(
                AmbienteApiTeste ambiente,
                string id,
                string acao,
                string versao,
                string usuario = UsuarioA
            )
        {
            string json = JsonSerializer.Serialize(new
            {
                versaoEsperada = versao,

                acao,

                motivoDecisao =
                    "Revisao manual exclusiva para teste"
            });

            return await EnviarEquivalenciaAsync(
                ambiente,
                HttpMethod.Post,
                $"{EndpointEquivalencias}/{id}/decisao",
                CriarJwtTeste(usuario),
                json
            );
        }

        // ====================================================
        // 2. Autenticacao
        // ====================================================

        [Fact]
        public async Task
            EquivalenciaApi_DeveBloquearOperacoesSemToken()
        {
            await using var ambiente =
                await CriarAmbienteApiAsync(
                    confirmarEquivalencia: false
                );

            using var consulta =
                await EnviarEquivalenciaAsync(
                    ambiente,
                    HttpMethod.Get,
                    EndpointEquivalencias,
                    null
                );

            using var criacao =
                await EnviarEquivalenciaAsync(
                    ambiente,
                    HttpMethod.Post,
                    EndpointEquivalencias,
                    null,
                    """
                    {
                        "itemIdA": 1,
                        "itemIdB": 2
                    }
                    """
                );

            using var decisao =
                await EnviarEquivalenciaAsync(
                    ambiente,
                    HttpMethod.Post,
                    $"{EndpointEquivalencias}/1/decisao",
                    null,
                    """
                    {
                        "versaoEsperada": "1",
                        "acao": "confirmar"
                    }
                    """
                );

            Assert.Equal(
                HttpStatusCode.Unauthorized,
                consulta.StatusCode
            );

            Assert.Equal(
                HttpStatusCode.Unauthorized,
                criacao.StatusCode
            );

            Assert.Equal(
                HttpStatusCode.Unauthorized,
                decisao.StatusCode
            );
        }

        // ====================================================
        // 3. Criacao e duplicidade
        // ====================================================

        [Fact]
        public async Task
            EquivalenciaApi_DeveCriarEquivalenciaPendente()
        {
            await using var ambiente =
                await CriarAmbienteApiAsync(
                    confirmarEquivalencia: false
                );

            string id =
                await CriarEquivalenciaApiAsync(ambiente);

            using var scope =
                ambiente.App.Services.CreateScope();

            var context = scope.ServiceProvider
                .GetRequiredService<AppDbContext>();

            var equivalencia = await context
                .EquivalenciasProdutos
                .AsNoTracking()
                .SingleAsync();

            Assert.Equal(
                id,
                equivalencia.Id.ToString()
            );

            Assert.Equal("pendente", equivalencia.Status);
            Assert.Equal(1L, equivalencia.Versao);
            Assert.Equal(UsuarioA, equivalencia.UsuarioId);

            Assert.Equal(
                1,
                await context
                    .EquivalenciasProdutosHistorico
                    .CountAsync()
            );
        }

        [Fact]
        public async Task
            EquivalenciaApi_DeveBloquearParDuplicado()
        {
            await using var ambiente =
                await CriarAmbienteApiAsync(
                    confirmarEquivalencia: false
                );

            string id =
                await CriarEquivalenciaApiAsync(ambiente);

            using var resposta =
                await EnviarEquivalenciaAsync(
                    ambiente,
                    HttpMethod.Post,
                    EndpointEquivalencias,
                    CriarJwtTeste(UsuarioA),
                    """
                    {
                        "itemIdA": 2,
                        "itemIdB": 1
                    }
                    """
                );

            Assert.Equal(
                HttpStatusCode.Conflict,
                resposta.StatusCode
            );

            using var json = JsonDocument.Parse(
                await resposta.Content.ReadAsStringAsync()
            );

            Assert.Equal(
                "equivalencia_ja_existente",
                json.RootElement
                    .GetProperty("motivo")
                    .GetString()
            );

            Assert.Equal(
                id,
                json.RootElement
                    .GetProperty("equivalenciaId")
                    .GetString()
            );

            using var scope =
                ambiente.App.Services.CreateScope();

            var context = scope.ServiceProvider
                .GetRequiredService<AppDbContext>();

            Assert.Equal(
                1,
                await context.EquivalenciasProdutos.CountAsync()
            );

            Assert.Equal(
                1,
                await context
                    .EquivalenciasProdutosHistorico.CountAsync()
            );
        }

        // ====================================================
        // 4. Isolamento entre usuarios
        // ====================================================

        [Fact]
        public async Task
            EquivalenciaApi_DeveBloquearProdutoDeTerceiro()
        {
            await using var ambiente =
                await CriarAmbienteApiAsync(
                    confirmarEquivalencia: false
                );

            using var resposta =
                await EnviarEquivalenciaAsync(
                    ambiente,
                    HttpMethod.Post,
                    EndpointEquivalencias,
                    CriarJwtTeste(UsuarioA),
                    """
                    {
                        "itemIdA": 1,
                        "itemIdB": 3
                    }
                    """
                );

            Assert.Equal(
                HttpStatusCode.NotFound,
                resposta.StatusCode
            );

            using var json = JsonDocument.Parse(
                await resposta.Content.ReadAsStringAsync()
            );

            Assert.Equal(
                "recurso_nao_encontrado",
                json.RootElement
                    .GetProperty("motivo")
                    .GetString()
            );
        }

        [Fact]
        public async Task
            EquivalenciaApi_DeveIsolarConsultaPorUsuario()
        {
            await using var ambiente =
                await CriarAmbienteApiAsync(
                    confirmarEquivalencia: false
                );

            await CriarEquivalenciaApiAsync(ambiente);

            using var respostaA =
                await EnviarEquivalenciaAsync(
                    ambiente,
                    HttpMethod.Get,
                    EndpointEquivalencias,
                    CriarJwtTeste(UsuarioA)
                );

            using var respostaB =
                await EnviarEquivalenciaAsync(
                    ambiente,
                    HttpMethod.Get,
                    EndpointEquivalencias,
                    CriarJwtTeste(UsuarioB)
                );

            Assert.Equal(
                HttpStatusCode.OK,
                respostaA.StatusCode
            );

            Assert.Equal(
                HttpStatusCode.OK,
                respostaB.StatusCode
            );

            using var jsonA = JsonDocument.Parse(
                await respostaA.Content.ReadAsStringAsync()
            );

            using var jsonB = JsonDocument.Parse(
                await respostaB.Content.ReadAsStringAsync()
            );

            Assert.Equal(
                1,
                jsonA.RootElement
                    .GetProperty("totalRegistros")
                    .GetInt32()
            );

            Assert.Equal(
                0,
                jsonB.RootElement
                    .GetProperty("totalRegistros")
                    .GetInt32()
            );
        }

        [Fact]
        public async Task
            EquivalenciaApi_DeveBloquearDecisaoDeTerceiro()
        {
            await using var ambiente =
                await CriarAmbienteApiAsync(
                    confirmarEquivalencia: false
                );

            string id =
                await CriarEquivalenciaApiAsync(ambiente);

            using var resposta =
                await RegistrarDecisaoApiAsync(
                    ambiente,
                    id,
                    "confirmar",
                    "1",
                    UsuarioB
                );

            Assert.Equal(
                HttpStatusCode.NotFound,
                resposta.StatusCode
            );

            using var scope =
                ambiente.App.Services.CreateScope();

            var context = scope.ServiceProvider
                .GetRequiredService<AppDbContext>();

            var equivalencia = await context
                .EquivalenciasProdutos
                .AsNoTracking()
                .SingleAsync();

            Assert.Equal("pendente", equivalencia.Status);
            Assert.Equal(1L, equivalencia.Versao);
        }

        // ====================================================
        // 5. Confirmacao, revogacao e versao
        // ====================================================

        [Fact]
        public async Task
            EquivalenciaApi_DeveConfirmarERevogar()
        {
            await using var ambiente =
                await CriarAmbienteApiAsync(
                    confirmarEquivalencia: false
                );

            string id =
                await CriarEquivalenciaApiAsync(ambiente);

            using var confirmacao =
                await RegistrarDecisaoApiAsync(
                    ambiente,
                    id,
                    "confirmar",
                    "1"
                );

            Assert.Equal(
                HttpStatusCode.OK,
                confirmacao.StatusCode
            );

            using var json = JsonDocument.Parse(
                await confirmacao.Content.ReadAsStringAsync()
            );

            Assert.Equal(
                "confirmada",
                json.RootElement
                    .GetProperty("statusEquivalencia")
                    .GetString()
            );

            Assert.Equal(
                "2",
                json.RootElement
                    .GetProperty("versao")
                    .GetString()
            );

            // Versao antiga deve ser bloqueada.

            using var conflito =
                await RegistrarDecisaoApiAsync(
                    ambiente,
                    id,
                    "revogar",
                    "1"
                );

            Assert.Equal(
                HttpStatusCode.Conflict,
                conflito.StatusCode
            );

            // Revogacao com versao atual.

            using var revogacao =
                await RegistrarDecisaoApiAsync(
                    ambiente,
                    id,
                    "revogar",
                    "2"
                );

            Assert.Equal(
                HttpStatusCode.OK,
                revogacao.StatusCode
            );

            using var scope =
                ambiente.App.Services.CreateScope();

            var context = scope.ServiceProvider
                .GetRequiredService<AppDbContext>();

            var equivalencia = await context
                .EquivalenciasProdutos
                .AsNoTracking()
                .SingleAsync();

            Assert.Equal("revogada", equivalencia.Status);
            Assert.Equal(3L, equivalencia.Versao);

            Assert.Equal(
                3,
                await context
                    .EquivalenciasProdutosHistorico
                    .CountAsync()
            );
        }

        [Fact]
        public async Task
            EquivalenciaApi_DeveRejeitarEquivalencia()
        {
            await using var ambiente =
                await CriarAmbienteApiAsync(
                    confirmarEquivalencia: false
                );

            string id =
                await CriarEquivalenciaApiAsync(ambiente);

            using var resposta =
                await RegistrarDecisaoApiAsync(
                    ambiente,
                    id,
                    "rejeitar",
                    "1"
                );

            Assert.Equal(
                HttpStatusCode.OK,
                resposta.StatusCode
            );

            using var json = JsonDocument.Parse(
                await resposta.Content.ReadAsStringAsync()
            );

            Assert.Equal(
                "rejeitada",
                json.RootElement
                    .GetProperty("statusEquivalencia")
                    .GetString()
            );

            Assert.Equal(
                "2",
                json.RootElement
                    .GetProperty("versao")
                    .GetString()
            );

            using var scope =
                ambiente.App.Services.CreateScope();

            var context = scope.ServiceProvider
                .GetRequiredService<AppDbContext>();

            Assert.Equal(
                2,
                await context
                    .EquivalenciasProdutosHistorico.CountAsync()
            );
        }

        // ====================================================
        // 6. Bloqueio de requisicoes invalidas
        // ====================================================

        [Theory]
        [InlineData(
            "{\"itemIdA\":1,\"itemIdB\":1}"
        )]
        [InlineData(
            "{\"itemIdA\":0,\"itemIdB\":2}"
        )]
        [InlineData(
            "{\"itemIdA\":1}"
        )]
        [InlineData(
            "{\"itemIdA\":1,\"itemIdB\":2,\"usuarioId\":\"outro\"}"
        )]
        public async Task
            EquivalenciaApi_DeveBloquearCriacaoInvalida(
                string json
            )
        {
            await using var ambiente =
                await CriarAmbienteApiAsync(
                    confirmarEquivalencia: false
                );

            using var resposta =
                await EnviarEquivalenciaAsync(
                    ambiente,
                    HttpMethod.Post,
                    EndpointEquivalencias,
                    CriarJwtTeste(UsuarioA),
                    json
                );

            Assert.Equal(
                HttpStatusCode.BadRequest,
                resposta.StatusCode
            );

            using var scope =
                ambiente.App.Services.CreateScope();

            var context = scope.ServiceProvider
                .GetRequiredService<AppDbContext>();

            Assert.Equal(
                0,
                await context.EquivalenciasProdutos.CountAsync()
            );
        }

        [Theory]
        [InlineData("confirmar", "0")]
        [InlineData("acao-inexistente", "1")]
        [InlineData("revogar", "1")]
        public async Task
            EquivalenciaApi_DeveBloquearDecisaoInvalida(
                string acao,
                string versao
            )
        {
            await using var ambiente =
                await CriarAmbienteApiAsync(
                    confirmarEquivalencia: false
                );

            string id =
                await CriarEquivalenciaApiAsync(ambiente);

            using var resposta =
                await RegistrarDecisaoApiAsync(
                    ambiente,
                    id,
                    acao,
                    versao
                );

            Assert.Equal(
                HttpStatusCode.BadRequest,
                resposta.StatusCode
            );
        }

        // ====================================================
        // 7. Protecao dos dados internos
        // ====================================================

        [Fact]
        public async Task
            EquivalenciaApi_NaoDeveExporMetadadosInternos()
        {
            await using var ambiente =
                await CriarAmbienteApiAsync(
                    confirmarEquivalencia: false
                );

            await CriarEquivalenciaApiAsync(ambiente);

            using var resposta =
                await EnviarEquivalenciaAsync(
                    ambiente,
                    HttpMethod.Get,
                    EndpointEquivalencias,
                    CriarJwtTeste(UsuarioA)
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

            var item = Assert.Single(
                json.RootElement
                    .GetProperty("equivalencias")
                    .EnumerateArray()
            );

            Assert.False(
                item.TryGetProperty("usuarioId", out _)
            );

            Assert.False(
                item.TryGetProperty("revisorId", out _)
            );

            Assert.False(
                item.TryGetProperty("chavePar", out _)
            );

            Assert.False(
                item.TryGetProperty("referencia", out _)
            );

            Assert.Equal(
                JsonValueKind.String,
                item.GetProperty("versao").ValueKind
            );

            Assert.Equal(
                JsonValueKind.String,
                item.GetProperty("id").ValueKind
            );

            Assert.DoesNotContain(UsuarioA, conteudo);
            Assert.DoesNotContain(UsuarioB, conteudo);
        }

        // ====================================================
        // 8. Falhas do motor de equivalencia
        // ====================================================

        [Theory]
        [InlineData(
            "motor_indisponivel",
            503,
            "motor_indisponivel"
        )]
        [InlineData(
            "detalhe_interno_produtos_incompativeis",
            422,
            "equivalencia_nao_validada"
        )]
        public async Task
            EquivalenciaApi_DeveTratarFalhaDoMotor(
                string motivoMotor,
                int statusEsperado,
                string motivoPublico
            )
        {
            await using var ambiente =
                await CriarAmbienteApiAsync(
                    confirmarEquivalencia: false,
                    motivoMotorEquivalencia: motivoMotor
                );

            string id =
                await CriarEquivalenciaApiAsync(ambiente);

            using var resposta =
                await RegistrarDecisaoApiAsync(
                    ambiente,
                    id,
                    "confirmar",
                    "1"
                );

            Assert.Equal(
                (HttpStatusCode)statusEsperado,
                resposta.StatusCode
            );

            using var json = JsonDocument.Parse(
                await resposta.Content.ReadAsStringAsync()
            );

            Assert.Equal(
                motivoPublico,
                json.RootElement
                    .GetProperty("motivo")
                    .GetString()
            );

            using var scope =
                ambiente.App.Services.CreateScope();

            var context = scope.ServiceProvider
                .GetRequiredService<AppDbContext>();

            var equivalencia = await context
                .EquivalenciasProdutos
                .AsNoTracking()
                .SingleAsync();

            Assert.Equal("pendente", equivalencia.Status);
            Assert.Equal(1L, equivalencia.Versao);
            Assert.Null(equivalencia.DataConfirmacaoUtc);

            Assert.Equal(
                1,
                await context
                    .EquivalenciasProdutosHistorico.CountAsync()
            );
        }

        // ====================================================
        // 9. Filtros e paginacao
        // ====================================================

        [Fact]
        public async Task
            EquivalenciaApi_DeveFiltrarEPaginar()
        {
            await using var ambiente =
                await CriarAmbienteApiAsync(
                    confirmarEquivalencia: false
                );

            // Adiciona um terceiro produto do usuario A
            // em outro estabelecimento ficticio.

            using (var scope =
                ambiente.App.Services.CreateScope())
            {
                var context = scope.ServiceProvider
                    .GetRequiredService<AppDbContext>();

                AdicionarProduto(
                    context,
                    4,
                    "04252011000110",
                    UsuarioA,
                    21.90m
                );

                await context.SaveChangesAsync();
            }

            string id =
                await CriarEquivalenciaApiAsync(ambiente);

            using var criacao =
                await EnviarEquivalenciaAsync(
                    ambiente,
                    HttpMethod.Post,
                    EndpointEquivalencias,
                    CriarJwtTeste(UsuarioA),
                    """
            {
                "itemIdA": 1,
                "itemIdB": 4
            }
            """
                );

            Assert.Equal(
                HttpStatusCode.Created,
                criacao.StatusCode
            );

            using var rejeicao =
                await RegistrarDecisaoApiAsync(
                    ambiente,
                    id,
                    "rejeitar",
                    "1"
                );

            Assert.Equal(
                HttpStatusCode.OK,
                rejeicao.StatusCode
            );

            // Consulta somente equivalencias pendentes.

            using var pendentes =
                await EnviarEquivalenciaAsync(
                    ambiente,
                    HttpMethod.Get,
                    $"{EndpointEquivalencias}?status=pendente",
                    CriarJwtTeste(UsuarioA)
                );

            Assert.Equal(
                HttpStatusCode.OK,
                pendentes.StatusCode
            );

            using var jsonPendentes = JsonDocument.Parse(
                await pendentes.Content.ReadAsStringAsync()
            );

            Assert.Equal(
                1,
                jsonPendentes.RootElement
                    .GetProperty("totalRegistros")
                    .GetInt32()
            );

            var itemPendente = Assert.Single(
                jsonPendentes.RootElement
                    .GetProperty("equivalencias")
                    .EnumerateArray()
            );

            Assert.Equal(
                "pendente",
                itemPendente.GetProperty("status").GetString()
            );

            // Consulta primeira pagina.

            using var primeira =
                await EnviarEquivalenciaAsync(
                    ambiente,
                    HttpMethod.Get,
                    $"{EndpointEquivalencias}?pagina=1&tamanhoPagina=1",
                    CriarJwtTeste(UsuarioA)
                );

            // Consulta segunda pagina.

            using var segunda =
                await EnviarEquivalenciaAsync(
                    ambiente,
                    HttpMethod.Get,
                    $"{EndpointEquivalencias}?pagina=2&tamanhoPagina=1",
                    CriarJwtTeste(UsuarioA)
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
                    .GetProperty("equivalencias")
                    .EnumerateArray()
            );

            var itemB = Assert.Single(
                jsonB.RootElement
                    .GetProperty("equivalencias")
                    .EnumerateArray()
            );

            Assert.NotEqual(
                itemA.GetProperty("id").GetString(),
                itemB.GetProperty("id").GetString()
            );
        }

        // ====================================================
        // 10. Validacao dos filtros publicos
        // ====================================================

        [Theory]
        [InlineData("?status=inexistente")]
        [InlineData("?pagina=0")]
        [InlineData("?tamanhoPagina=101")]
        public async Task
            EquivalenciaApi_DeveBloquearConsultaInvalida(
                string filtro
            )
        {
            await using var ambiente =
                await CriarAmbienteApiAsync(
                    confirmarEquivalencia: false
                );

            using var resposta =
                await EnviarEquivalenciaAsync(
                    ambiente,
                    HttpMethod.Get,
                    EndpointEquivalencias + filtro,
                    CriarJwtTeste(UsuarioA)
                );

            Assert.Equal(
                HttpStatusCode.BadRequest,
                resposta.StatusCode
            );
        }

        // ====================================================
        // 11. Bloqueio de manipulacao da decisao
        // ====================================================

        [Theory]
        [InlineData(
            "{\"acao\":\"confirmar\"}"
        )]
        [InlineData(
            "{\"versaoEsperada\":\"1\",\"acao\":\"confirmar\",\"usuarioId\":\"outro\"}"
        )]
        [InlineData(
            "{\"versaoEsperada\":\"1\",\"acao\":\"confirmar\",\"status\":\"confirmada\"}"
        )]
        public async Task
            EquivalenciaApi_DeveBloquearManipulacaoDaDecisao(
                string json
            )
        {
            await using var ambiente =
                await CriarAmbienteApiAsync(
                    confirmarEquivalencia: false
                );

            string id =
                await CriarEquivalenciaApiAsync(ambiente);

            using var resposta =
                await EnviarEquivalenciaAsync(
                    ambiente,
                    HttpMethod.Post,
                    $"{EndpointEquivalencias}/{id}/decisao",
                    CriarJwtTeste(UsuarioA),
                    json
                );

            Assert.Equal(
                HttpStatusCode.BadRequest,
                resposta.StatusCode
            );

            using var scope =
                ambiente.App.Services.CreateScope();

            var context = scope.ServiceProvider
                .GetRequiredService<AppDbContext>();

            var equivalencia = await context
                .EquivalenciasProdutos
                .AsNoTracking()
                .SingleAsync();

            Assert.Equal("pendente", equivalencia.Status);
            Assert.Equal(1L, equivalencia.Versao);

            Assert.Equal(
                1,
                await context
                    .EquivalenciasProdutosHistorico.CountAsync()
            );
        }
    }
}