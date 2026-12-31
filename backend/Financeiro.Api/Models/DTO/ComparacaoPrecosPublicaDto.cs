using System.Collections.Generic;

namespace Financeiro.Api.Models.DTO
{
    // ========================================================
    // CI-024 - Resposta publica para o frontend
    // ========================================================

    public sealed record RankingPrecoPublicoDto(
        int Posicao,
        int ItemId,
        string CnpjEmitente,
        string? Estabelecimento,
        string? Descricao,
        string DataEmissao,
        string PrecoPadronizado,
        string UnidadeBase,
        string Dimensao,
        int IdadePrecoDias
    );

    public sealed record EconomiaPotencialPublicaDto(
        string Status,
        int ItemIdReferencia,
        int ItemIdAlternativo,
        string? EstabelecimentoReferencia,
        string? EstabelecimentoAlternativo,
        string QuantidadeBase,
        string UnidadeBase,
        string PrecoReferencia,
        string PrecoAlternativo,
        string ValorCompraReferencia,
        string ValorCompraEstimado,
        string DiferencaFinanceira,
        string EconomiaPotencial,
        string EconomiaPercentual,
        string CustoAdicional,
        bool PossuiEconomia
    );

    public sealed record ComparacaoPrecosPublicaDto(
        string Status,
        int ItemIdReferencia,
        string? DataReferencia,
        bool RankingDisponivel,
        bool EconomiaDisponivel,
        bool PrecoAtualConfirmado,
        int TotalEstabelecimentos,
        int TotalComparacoes,
        string? UnidadeBase,
        string? Dimensao,
        IReadOnlyList<RankingPrecoPublicoDto> Ranking,
        EconomiaPotencialPublicaDto? Economia,
        IReadOnlyList<string> Motivos,
        IReadOnlyList<string> Limitacoes
    );
}