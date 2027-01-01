using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Financeiro.Api.Models.DTO
{
    // ========================================================
    // CI-024.07.02.04 - Contratos publicos de equivalencia
    // ========================================================

    [JsonUnmappedMemberHandling(
        JsonUnmappedMemberHandling.Disallow
    )]
    public sealed record CriarEquivalenciaProdutoDto(

        [property: JsonRequired]
        int ItemIdA,

        [property: JsonRequired]
        int ItemIdB

    );

    [JsonUnmappedMemberHandling(
        JsonUnmappedMemberHandling.Disallow
    )]
    public sealed record DecisaoEquivalenciaProdutoDto(

        [property: JsonRequired]
        string VersaoEsperada,

        [property: JsonRequired]
        string Acao,

        string? MotivoDecisao = null

    );

    public sealed record EquivalenciaProdutoPublicaDto(

        string Id,

        int ItemIdA,
        string IdentificadorA,
        string DescricaoA,

        int ItemIdB,
        string IdentificadorB,
        string DescricaoB,

        string Status,
        string Versao,

        DateTime CriadoEmUtc,
        DateTime AtualizadoEmUtc,

        DateTime? DataConfirmacaoUtc

    );

    public sealed record ConsultaEquivalenciasProdutosDto(

        string Status,

        int Pagina,
        int TamanhoPagina,
        int TotalRegistros,
        int TotalPaginas,

        IReadOnlyList<EquivalenciaProdutoPublicaDto>
            Equivalencias

    );

    public sealed record ResultadoEquivalenciaPublicaDto(

        bool Sucesso,

        string Status,
        string? Motivo,

        string? EquivalenciaId,
        string? StatusEquivalencia,
        string? Versao

    );
}