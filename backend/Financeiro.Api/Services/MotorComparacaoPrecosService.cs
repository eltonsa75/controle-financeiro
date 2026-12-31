using System;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Financeiro.Api.Models.DTO;
using Microsoft.Extensions.Configuration;
using System.Numerics;
using System.Text.RegularExpressions;

namespace FinanceiroApi.Services
{
    public interface IMotorComparacaoPrecosService
    {
        Task<ResultadoMotorComparacaoPrecos> AnalisarAsync(
            ComparacaoPrecosRequestDto requisicao,
            CancellationToken cancellationToken = default
        );
    }

    public sealed class MotorComparacaoPrecosService
        : IMotorComparacaoPrecosService
    {
        private const string VersaoContrato = "1.0.0";
        private const string VersaoMotor = "1.0.0";

        private const int LimiteRegistros = 20;
        private const int LimiteConfirmacoes = 190;

        private const string Endpoint =
            "interno/comparacao-precos/analisar";

        private readonly HttpClient _httpClient;

        private readonly IConfiguration _configuration;

        private static readonly JsonSerializerOptions JsonOptions =
            new()
            {
                PropertyNamingPolicy =
                    JsonNamingPolicy.SnakeCaseLower,

                PropertyNameCaseInsensitive = false,

                UnmappedMemberHandling =
                    JsonUnmappedMemberHandling.Disallow
            };

        public MotorComparacaoPrecosService(
            HttpClient httpClient,
            IConfiguration configuration
        )
        {
            _httpClient = httpClient;

            _configuration = configuration;
        }

        // ====================================================
        // 1. Comunicação com o motor Python
        // ====================================================

        public async Task<ResultadoMotorComparacaoPrecos>
            AnalisarAsync(
                ComparacaoPrecosRequestDto requisicao,
                CancellationToken cancellationToken = default
            )
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!ValidarRequisicao(requisicao))
            {
                return Falha(
                    "invalido",
                    "requisicao_interna_invalida"
                );
            }

            var token = _configuration[
                "CI024_COMPARACAO_INTERNAL_TOKEN"
            ];

            if (
                _httpClient.BaseAddress is null
                || !TokenValido(token)
            )
            {
                return Falha(
                    "revisao",
                    "motor_nao_configurado"
                );
            }

            try
            {
                using var request = new HttpRequestMessage(
                    HttpMethod.Post,
                    Endpoint
                );

                request.Headers.Add(
                    "X-Internal-Token",
                    token!
                );

                request.Content = JsonContent.Create(
                    requisicao,
                    options: JsonOptions
                );

                using var response =
                    await _httpClient.SendAsync(
                        request,
                        HttpCompletionOption.ResponseContentRead,
                        cancellationToken
                    );

                if (response.StatusCode != HttpStatusCode.OK)
                {
                    return Falha(
                        "revisao",
                        "motor_resposta_http_invalida"
                    );
                }

                var mediaType =
                    response.Content.Headers.ContentType?.MediaType;

                if (!string.Equals(
                    mediaType,
                    "application/json",
                    StringComparison.OrdinalIgnoreCase
                ))
                {
                    return Falha(
                        "revisao",
                        "motor_tipo_resposta_invalido"
                    );
                }

                using var stream =
                    await response.Content.ReadAsStreamAsync(
                        cancellationToken
                    );

                using var documento =
                    await JsonDocument.ParseAsync(
                        stream,
                        cancellationToken: cancellationToken
                    );

                if (
                    documento.RootElement.ValueKind
                        != JsonValueKind.Object
                    || PossuiPropriedadesDuplicadas(
                        documento.RootElement
                    )
                )
                {
                    return Falha(
                        "revisao",
                        "motor_json_invalido"
                    );
                }

                var dados =
                    documento.RootElement.Deserialize<
                        ComparacaoPrecosResponseDto
                    >(JsonOptions);

                if (
                    dados is null
                    || !ValidarResposta(requisicao, dados)
                )
                {
                    return Falha(
                        "revisao",
                        "motor_resposta_inconsistente"
                    );
                }

                return new ResultadoMotorComparacaoPrecos(
                    true,
                    dados.Status,
                    null,
                    dados
                );
            }
            catch (OperationCanceledException)
                when (!cancellationToken.IsCancellationRequested)
            {
                return Falha(
                    "revisao",
                    "motor_timeout"
                );
            }
            catch (HttpRequestException)
            {
                return Falha(
                    "revisao",
                    "motor_indisponivel"
                );
            }
            catch (JsonException)
            {
                return Falha(
                    "revisao",
                    "motor_json_invalido"
                );
            }
            catch (OverflowException)
            {
                return Falha(
                    "revisao",
                    "motor_valor_financeiro_invalido"
                );
            }
        }

        // ====================================================
        // 2. Validação da requisição interna
        // ====================================================

        private static bool ValidarRequisicao(
            ComparacaoPrecosRequestDto? requisicao
        )
        {
            if (
                requisicao is null
                || requisicao.VersaoContrato != VersaoContrato
                || string.IsNullOrWhiteSpace(requisicao.UsuarioId)
                || requisicao.UsuarioId.Length > 128
                || requisicao.UsuarioId != requisicao.UsuarioId.Trim()
                || requisicao.ItemIdReferencia <= 0
                || requisicao.Registros is null
                || requisicao.Confirmacoes is null
                || requisicao.Registros.Count < 1
                || requisicao.Registros.Count > LimiteRegistros
                || requisicao.Confirmacoes.Count > LimiteConfirmacoes
            )
            {
                return false;
            }

            if (!DateOnly.TryParseExact(
                requisicao.DataReferencia,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out _
            ))
            {
                return false;
            }

            if (requisicao.Registros.Any(r =>
                r is null
                || r.ItemId <= 0
                || r.LancamentoId <= 0
                || r.UsuarioId != requisicao.UsuarioId
                || r.QuantidadeRefereEmbalagem
            ))
            {
                return false;
            }

            if (
                requisicao.Registros
                    .Select(r => r.ItemId)
                    .Distinct()
                    .Count() != requisicao.Registros.Count
            )
            {
                return false;
            }

            if (!requisicao.Registros.Any(
                r => r.ItemId == requisicao.ItemIdReferencia
            ))
            {
                return false;
            }

            if (requisicao.Confirmacoes.Any(c =>
                c is null
                || c.UsuarioId != requisicao.UsuarioId
                || c.RevisorId != requisicao.UsuarioId
                || c.EquivalenciaId <= 0
                || c.Versao < 2
                || c.Metodo != "revisao_manual"
                || c.VersaoMotor != VersaoMotor
                || c.Referencia != FormattableString.Invariant(
                    $"equivalencia:{c.EquivalenciaId}:versao:{c.Versao}"
                )
            ))
            {
                return false;
            }

            return true;
        }

        // ====================================================
        // 3. Validação estrutural da resposta
        // ====================================================

        private static bool ValidarResposta(
            ComparacaoPrecosRequestDto requisicao,
            ComparacaoPrecosResponseDto resposta
        )
        {
            if (
                resposta.VersaoContrato != VersaoContrato
                || resposta.VersaoMotor != VersaoMotor
                || resposta.ItemIdReferencia
                    != requisicao.ItemIdReferencia
                || resposta.DataReferencia
                    != requisicao.DataReferencia
                || resposta.PrecoAtualConfirmado
                || resposta.TotalRegistros
                    != requisicao.Registros.Count
                || resposta.TotalEstabelecimentos < 0
                || resposta.TotalEstabelecimentos
                    > resposta.TotalRegistros
                || resposta.TotalComparacoes < 0
                || resposta.Ranking is null
                || resposta.Motivos is null
                || resposta.Limitacoes is null
            )
            {
                return false;
            }

            int totalPares =
                resposta.TotalRegistros
                * (resposta.TotalRegistros - 1) / 2;

            if (resposta.TotalComparacoes > totalPares)
            {
                return false;
            }

            if (
                resposta.Motivos.Any(string.IsNullOrWhiteSpace)
                || resposta.Limitacoes.Any(string.IsNullOrWhiteSpace)
                || !resposta.Limitacoes.Contains(
                    "precos_historicos_observados"
                )
                || !resposta.Limitacoes.Contains(
                    "disponibilidade_nao_verificada"
                )
                || !resposta.Limitacoes.Contains(
                    "descontos_globais_nao_considerados"
                )
            )
            {
                return false;
            }

            if (!resposta.RankingDisponivel)
            {
                return
                    resposta.Status is "revisao" or "invalido"
                    && !resposta.EconomiaDisponivel
                    && resposta.Economia is null
                    && resposta.Ranking.Count == 0
                    && resposta.Motivos.Count > 0;
            }

            if (
                resposta.Status != "classificado"
                || resposta.TotalRegistros < 2
                || resposta.TotalEstabelecimentos
                    != resposta.TotalRegistros
                || resposta.TotalComparacoes != totalPares
                || resposta.Ranking.Count
                    != resposta.TotalEstabelecimentos
                || string.IsNullOrWhiteSpace(resposta.UnidadeBase)
                || string.IsNullOrWhiteSpace(resposta.Dimensao)
            )
            {
                return false;
            }

            if (!ValidarRanking(requisicao, resposta))
            {
                return false;
            }

            if (!resposta.EconomiaDisponivel)
            {
                return
                    resposta.Economia is null
                    && resposta.Motivos.Count > 0;
            }

            return ValidarEconomia(
                requisicao,
                resposta
            );
        }

        // ====================================================
        // 4. Validação do ranking
        // ====================================================

        private static bool ValidarRanking(
            ComparacaoPrecosRequestDto requisicao,
            ComparacaoPrecosResponseDto resposta
        )
        {
            if (resposta.Ranking.Any(r => r is null))
            {
                return false;
            }

            if (
                resposta.Ranking
                    .Select(r => r.ItemId)
                    .Distinct()
                    .Count() != resposta.Ranking.Count

                || resposta.Ranking
                    .Select(r => r.CnpjEmitente)
                    .Distinct(StringComparer.Ordinal)
                    .Count() != resposta.Ranking.Count
            )
            {
                return false;
            }

            var dataReferencia = DateOnly.ParseExact(
                requisicao.DataReferencia,
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture
            );

            decimal? precoAnterior = null;

            string? cnpjAnterior = null;

            int posicaoEsperada = 0;

            foreach (var item in resposta.Ranking)
            {
                var original =
                    requisicao.Registros.SingleOrDefault(
                        r => r.ItemId == item.ItemId
                    );

                if (
                    original is null
                    || item.LancamentoId != original.LancamentoId
                    || item.CnpjEmitente != original.CnpjEmitente
                    || item.Estabelecimento != original.Estabelecimento
                    || item.IdentificadorProduto
                        != original.IdentificadorProduto
                    || item.Descricao != original.Descricao
                    || item.UnidadeBase != resposta.UnidadeBase
                    || item.Dimensao != resposta.Dimensao
                )
                {
                    return false;
                }

                if (
                    !TryDataHora(
                        item.DataEmissao,
                        out var dataItem
                    )
                    || !TryDataHora(
                        original.DataEmissao,
                        out var dataOriginal
                    )
                    || dataItem != dataOriginal
                )
                {
                    return false;
                }

                int idade =
                    dataReferencia.DayNumber
                    - DateOnly.FromDateTime(dataItem).DayNumber;

                if (
                    idade < 0
                    || idade > 30
                    || item.IdadePrecoDias != idade
                )
                {
                    return false;
                }

                if (
                    !TryDecimal(
                        item.PrecoPadronizado,
                        out var preco
                    )
                    || preco <= 0
                    || string.IsNullOrWhiteSpace(item.CnpjEmitente)
                    || string.IsNullOrWhiteSpace(item.IdentificadorProduto)
                )
                {
                    return false;
                }

                if (
                    precoAnterior.HasValue
                    && preco < precoAnterior.Value
                )
                {
                    return false;
                }

                if (
                    precoAnterior.HasValue
                    && preco == precoAnterior.Value
                    && string.CompareOrdinal(
                        item.CnpjEmitente,
                        cnpjAnterior
                    ) < 0
                )
                {
                    return false;
                }

                if (
                    !precoAnterior.HasValue
                    || preco != precoAnterior.Value
                )
                {
                    posicaoEsperada++;
                }

                if (item.Posicao != posicaoEsperada)
                {
                    return false;
                }

                precoAnterior = preco;

                cnpjAnterior = item.CnpjEmitente;
            }

            return true;
        }

        // ====================================================
        // 5. Validação da economia potencial
        // ====================================================

        private static bool ValidarEconomia(
            ComparacaoPrecosRequestDto requisicao,
            ComparacaoPrecosResponseDto resposta
        )
        {
            var economia = resposta.Economia;

            if (
                economia is null
                || economia.ItemIdReferencia
                    != requisicao.ItemIdReferencia
                || economia.ItemIdAlternativo
                    == economia.ItemIdReferencia
                || economia.UnidadeBase != resposta.UnidadeBase
            )
            {
                return false;
            }

            var referencia =
                resposta.Ranking.SingleOrDefault(r =>
                    r.ItemId == economia.ItemIdReferencia
                );

            var alternativa =
                resposta.Ranking.FirstOrDefault(r =>
                    r.ItemId != economia.ItemIdReferencia
                );

            if (
                referencia is null
                || alternativa is null
                || alternativa.ItemId != economia.ItemIdAlternativo
                || economia.EstabelecimentoReferencia
                    != referencia.Estabelecimento
                || economia.EstabelecimentoAlternativo
                    != alternativa.Estabelecimento
            )
            {
                return false;
            }

            if (
                !TryDecimal(
                    economia.QuantidadeBase,
                    out var quantidade
                )
                || !TryDecimal(
                    economia.PrecoReferencia,
                    out var precoReferencia
                )
                || !TryDecimal(
                    economia.PrecoAlternativo,
                    out var precoAlternativo
                )
                || !TryDecimal(
                    economia.ValorCompraReferencia,
                    out var valorReferencia
                )
                || !TryDecimal(
                    economia.ValorCompraEstimado,
                    out var valorEstimado
                )
                || !TryDecimal(
                    economia.DiferencaFinanceira,
                    out var diferenca
                )
                || !TryDecimal(
                    economia.EconomiaPotencial,
                    out var valorEconomia
                )
                || !TryDecimal(
                    economia.EconomiaPercentual,
                    out var percentual
                )
                || !TryDecimal(
                    economia.CustoAdicional,
                    out var custoAdicional
                )
            )
            {
                return false;
            }

            if (
                quantidade <= 0
                || precoReferencia <= 0
                || precoAlternativo <= 0
                || valorReferencia <= 0
                || valorEstimado < 0
                || valorEconomia < 0
                || custoAdicional < 0
                || percentual < 0
                || percentual > 100
            )
            {
                return false;
            }

            var original =
                requisicao.Registros.Single(r =>
                    r.ItemId == economia.ItemIdReferencia
                );

            if (
                !TryDecimal(
                    original.ValorTotal,
                    out var valorFiscal
                )
                || valorFiscal != valorReferencia

                || !TryDecimal(
                    referencia.PrecoPadronizado,
                    out var precoRankingReferencia
                )
                || precoRankingReferencia != precoReferencia

                || !TryDecimal(
                    alternativa.PrecoPadronizado,
                    out var precoRankingAlternativo
                )
                || precoRankingAlternativo != precoAlternativo
            )
            {
                return false;
            }

            var estimadoEsperado = Arredondar(
                quantidade * precoAlternativo
            );

            var diferencaEsperada = Arredondar(
                valorReferencia - estimadoEsperado
            );

            var economiaEsperada = Math.Max(
                diferencaEsperada,
                0m
            );

            var custoEsperado = Math.Max(
                -diferencaEsperada,
                0m
            );

            var percentualEsperado = Arredondar(
                economiaEsperada / valorReferencia * 100m
            );

            string statusEsperado =
                diferencaEsperada > 0
                    ? "economia_identificada"
                    : diferencaEsperada < 0
                        ? "custo_adicional"
                        : "precos_equivalentes";

            return
                valorEstimado == estimadoEsperado
                && diferenca == diferencaEsperada
                && valorEconomia == economiaEsperada
                && custoAdicional == custoEsperado
                && percentual == percentualEsperado
                && economia.Status == statusEsperado
                && economia.PossuiEconomia
                    == (economiaEsperada > 0);
        }

        // ====================================================
        // 6. Funções auxiliares
        // ====================================================

        private static decimal Arredondar(decimal valor)
        {
            return decimal.Round(
                valor,
                2,
                MidpointRounding.AwayFromZero
            );
        }

        private static bool TryDecimal(
       string? texto,
       out decimal valor
   )
        {
            valor = 0m;

            if (
                string.IsNullOrWhiteSpace(texto)
                || texto.Length > 64
                || texto != texto.Trim()
            )
            {
                return false;
            }

            var correspondencia = Regex.Match(
                texto,
                @"\A(?<s>[+-]?)(?<i>[0-9]+)(?:\.(?<f>[0-9]+))?(?:[eE](?<e>[+-]?[0-9]{1,3}))?\z",
                RegexOptions.CultureInvariant
            );

            if (!correspondencia.Success)
            {
                return false;
            }

            if (!decimal.TryParse(
                texto,
                NumberStyles.AllowLeadingSign
                    | NumberStyles.AllowDecimalPoint
                    | NumberStyles.AllowExponent,
                CultureInfo.InvariantCulture,
                out var convertido
            ))
            {
                return false;
            }

            string parteInteira =
                correspondencia.Groups["i"].Value;

            string parteFracionaria =
                correspondencia.Groups["f"].Value;

            int expoente = 0;

            if (correspondencia.Groups["e"].Success)
            {
                if (!int.TryParse(
                    correspondencia.Groups["e"].Value,
                    NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture,
                    out expoente
                ))
                {
                    return false;
                }
            }

            if (expoente < -64 || expoente > 64)
            {
                return false;
            }

            var coeficienteOriginal = BigInteger.Parse(
                parteInteira + parteFracionaria,
                CultureInfo.InvariantCulture
            );

            if (correspondencia.Groups["s"].Value == "-")
            {
                coeficienteOriginal = -coeficienteOriginal;
            }

            int escalaOriginal =
                parteFracionaria.Length - expoente;

            // Recupera a representação exata do decimal .NET.

            int[] bits = decimal.GetBits(convertido);

            BigInteger coeficienteConvertido =
                new BigInteger((uint)bits[0])
                + (new BigInteger((uint)bits[1]) << 32)
                + (new BigInteger((uint)bits[2]) << 64);

            int escalaConvertida =
                (bits[3] >> 16) & 0xFF;

            bool negativo =
                (bits[3] & int.MinValue) != 0;

            if (negativo)
            {
                coeficienteConvertido =
                    -coeficienteConvertido;
            }

            // Compara os dois números usando a mesma escala.

            int escalaComum = Math.Max(
                escalaOriginal,
                escalaConvertida
            );

            BigInteger originalExato =
                coeficienteOriginal
                * BigInteger.Pow(
                    10,
                    escalaComum - escalaOriginal
                );

            BigInteger convertidoExato =
                coeficienteConvertido
                * BigInteger.Pow(
                    10,
                    escalaComum - escalaConvertida
                );

            if (originalExato != convertidoExato)
            {
                return false;
            }

            valor = convertido;

            return true;
        }

        private static bool TryDataHora(
            string? texto,
            out DateTime data
        )
        {
            return DateTime.TryParseExact(
                texto,
                new[]
                {
                    "yyyy-MM-dd'T'HH:mm:ss",
                    "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF"
                },
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out data
            );
        }

        private static bool TokenValido(string? token)
        {
            return
                !string.IsNullOrWhiteSpace(token)
                && token.Length >= 32
                && token.Length <= 256
                && token.All(c =>
                    c >= '!' && c <= '~'
                );
        }

        private static bool PossuiPropriedadesDuplicadas(
            JsonElement elemento
        )
        {
            if (elemento.ValueKind == JsonValueKind.Object)
            {
                var nomes =
                    new System.Collections.Generic.HashSet<string>(
                        StringComparer.Ordinal
                    );

                foreach (
                    var propriedade in elemento.EnumerateObject()
                )
                {
                    if (
                        !nomes.Add(propriedade.Name)
                        || PossuiPropriedadesDuplicadas(
                            propriedade.Value
                        )
                    )
                    {
                        return true;
                    }
                }
            }
            else if (elemento.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in elemento.EnumerateArray())
                {
                    if (PossuiPropriedadesDuplicadas(item))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static ResultadoMotorComparacaoPrecos Falha(
            string status,
            string motivo
        )
        {
            return new ResultadoMotorComparacaoPrecos(
                false,
                status,
                motivo,
                null
            );
        }
    }
}