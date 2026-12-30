using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

using Financeiro.Api.Models.DTO;

namespace FinanceiroApi.Services
{
    // ========================================================
    // CI-024.06.04.03 - Integracao com o motor Python
    // ========================================================

    public sealed record ResultadoMotorEquivalencia(
        bool PodeConfirmar,
        string? Motivo,
        string? VersaoMotor
    );


    public interface IMotorEquivalenciaService
    {
        Task<ResultadoMotorEquivalencia> AvaliarAsync(
            string? descricaoA,
            string? descricaoB,
            CancellationToken cancellationToken = default
        );
    }


    public sealed class MotorEquivalenciaService
        : IMotorEquivalenciaService
    {
        public const string VersaoContratoSuportada = "1.0.0";

        public const string VersaoMotorSuportada = "1.0.0";

        private const string Rota =
            "interno/equivalencias/avaliar";

        private readonly HttpClient _httpClient;

        private static readonly JsonSerializerOptions
            OpcoesJson = new()
            {
                PropertyNameCaseInsensitive = false,

                UnmappedMemberHandling =
                    JsonUnmappedMemberHandling.Disallow
            };


        public MotorEquivalenciaService(
            HttpClient httpClient
        )
        {
            _httpClient = httpClient;
        }


        // ====================================================
        // 1. Avaliacao de equivalencia
        // ====================================================

        public async Task<ResultadoMotorEquivalencia>
            AvaliarAsync(
                string? descricaoA,
                string? descricaoB,
                CancellationToken cancellationToken = default
            )
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (string.IsNullOrWhiteSpace(descricaoA)
                || string.IsNullOrWhiteSpace(descricaoB)
                || descricaoA.Length > 255
                || descricaoB.Length > 255)
            {
                return Falha("motor_descricao_invalida");
            }

            var requisicao =
                new AvaliacaoEquivalenciaRequestDto
                {
                    DescricaoA = descricaoA,
                    DescricaoB = descricaoB
                };

            try
            {
                // ============================================
                // 2. Envio da requisicao ao Python
                // ============================================

                using var resposta =
                    await _httpClient.PostAsJsonAsync(
                        Rota,
                        requisicao,
                        cancellationToken
                    );

                if (resposta.StatusCode != HttpStatusCode.OK)
                {
                    return Falha("motor_erro_http");
                }

                if (!string.Equals(
                    resposta.Content.Headers.ContentType?.MediaType,
                    "application/json",
                    StringComparison.OrdinalIgnoreCase))
                {
                    return Falha("motor_resposta_invalida");
                }

                // ============================================
                // 3. Validacao estrutural do JSON
                // ============================================

                string conteudo =
                    await resposta.Content.ReadAsStringAsync(
                        cancellationToken
                    );

                using var documento =
                    JsonDocument.Parse(conteudo);

                if (documento.RootElement.ValueKind
                    != JsonValueKind.Object)
                {
                    return Falha("motor_resposta_invalida");
                }

                var propriedades = new HashSet<string>(
                    StringComparer.Ordinal
                );

                foreach (var propriedade in
                    documento.RootElement.EnumerateObject())
                {
                    if (!propriedades.Add(propriedade.Name))
                    {
                        return Falha(
                            "motor_resposta_invalida"
                        );
                    }
                }

                var dados =
                    documento.RootElement.Deserialize
                        <AvaliacaoEquivalenciaResponseDto>(
                            OpcoesJson
                        );

                if (dados is null)
                {
                    return Falha("motor_resposta_invalida");
                }

                cancellationToken.ThrowIfCancellationRequested();

                return ValidarResposta(dados);
            }

            // ================================================
            // 4. Tratamento de indisponibilidade e timeout
            // ================================================

            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            catch (OperationCanceledException)
            {
                return Falha("motor_timeout");
            }

            catch (HttpRequestException)
            {
                return Falha("motor_indisponivel");
            }

            catch (IOException)
            {
                return Falha("motor_indisponivel");
            }

            catch (JsonException)
            {
                return Falha("motor_resposta_invalida");
            }
        }


        // ====================================================
        // 5. Validacao da resposta do motor
        // ====================================================

        private static ResultadoMotorEquivalencia
            ValidarResposta(
                AvaliacaoEquivalenciaResponseDto dados
            )
        {
            if (dados.VersaoContrato
                    != VersaoContratoSuportada
                || dados.VersaoMotor
                    != VersaoMotorSuportada)
            {
                return Falha(
                    "motor_versao_incompativel"
                );
            }

            if (dados.EquivalenciaConfirmada)
            {
                return Falha(
                    "motor_confirmacao_indevida"
                );
            }

            if (string.IsNullOrWhiteSpace(dados.Status)
                || string.IsNullOrWhiteSpace(
                    dados.NivelConfianca
                )
                || string.IsNullOrWhiteSpace(
                    dados.MetodoConfianca
                )
                || dados.Motivos is null
                || dados.Incompatibilidades is null
                || dados.Motivos.Any(
                    string.IsNullOrWhiteSpace
                )
                || dados.Incompatibilidades.Any(
                    string.IsNullOrWhiteSpace
                ))
            {
                return Falha(
                    "motor_resposta_invalida"
                );
            }

            // ================================================
            // 6. Candidato com alta confianca
            // ================================================

            if (dados.Status == "candidato_equivalente")
            {
                bool metodoValido =
                    dados.MetodoConfianca
                        == "descricao_normalizada"
                    || dados.MetodoConfianca
                        == "descricao_padronizada";

                if (dados.NivelConfianca != "alta"
                    || !metodoValido
                    || dados.Incompatibilidades.Length != 0
                    || dados.Motivos.Length == 0)
                {
                    return Falha(
                        "motor_resposta_inconsistente"
                    );
                }

                return new ResultadoMotorEquivalencia(
                    true,
                    null,
                    dados.VersaoMotor
                );
            }

            // ================================================
            // 7. Produtos diferentes
            // ================================================

            if (dados.Status == "diferente")
            {
                if (dados.NivelConfianca != "incompativel"
                    || dados.MetodoConfianca != "atributos"
                    || dados.Incompatibilidades.Length == 0)
                {
                    return Falha(
                        "motor_resposta_inconsistente"
                    );
                }

                return Falha("motor_produtos_incompativeis");
            }

            // ================================================
            // 8. Produtos em revisao
            // ================================================

            if (dados.Status == "revisao")
            {
                if (dados.NivelConfianca != "revisao"
                    || dados.MetodoConfianca != "atributos"
                    || dados.Incompatibilidades.Length != 0
                    || dados.Motivos.Length == 0)
                {
                    return Falha(
                        "motor_resposta_inconsistente"
                    );
                }

                return Falha("motor_revisao_necessaria");
            }

            return Falha("motor_resposta_invalida");
        }


        // ====================================================
        // 9. Retorno seguro
        // ====================================================

        private static ResultadoMotorEquivalencia Falha(
            string motivo
        )
        {
            return new ResultadoMotorEquivalencia(
                false,
                motivo,
                null
            );
        }
    }
}