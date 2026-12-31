using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Financeiro.Api.Models.DTO
{
    // ========================================================
    // CI-024 - Contrato publico da consulta de comparacao
    // ========================================================

    [JsonUnmappedMemberHandling(
        JsonUnmappedMemberHandling.Disallow
    )]
    public sealed record ConsultaComparacaoPrecosDto(

        [property: JsonRequired]
        int ItemIdReferencia,

        [property: JsonRequired]
        IReadOnlyList<int> ItensIds

    );
}