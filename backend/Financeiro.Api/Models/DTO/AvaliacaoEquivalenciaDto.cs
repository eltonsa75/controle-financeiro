using System.Text.Json.Serialization;

namespace Financeiro.Api.Models.DTO
{
    public sealed class AvaliacaoEquivalenciaRequestDto
    {
        [JsonPropertyName("descricao_a")]
        public required string DescricaoA { get; init; }

        [JsonPropertyName("descricao_b")]
        public required string DescricaoB { get; init; }
    }

    public sealed class AvaliacaoEquivalenciaResponseDto
    {
        [JsonPropertyName("versao_contrato")]
        public required string VersaoContrato { get; init; }

        [JsonPropertyName("versao_motor")]
        public required string VersaoMotor { get; init; }

        [JsonPropertyName("status")]
        public required string Status { get; init; }

        [JsonPropertyName("nivel_confianca")]
        public required string NivelConfianca { get; init; }

        [JsonPropertyName("metodo_confianca")]
        public required string MetodoConfianca { get; init; }

        [JsonPropertyName("equivalencia_confirmada")]
        public required bool EquivalenciaConfirmada { get; init; }

        [JsonPropertyName("motivos")]
        public required string[] Motivos { get; init; }

        [JsonPropertyName("incompatibilidades")]
        public required string[] Incompatibilidades { get; init; }
    }
}