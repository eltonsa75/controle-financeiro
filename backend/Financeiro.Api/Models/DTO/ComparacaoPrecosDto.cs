using System;
using System.Collections.Generic;

namespace Financeiro.Api.Models.DTO
{
    // ========================================================
    // CI-024.06.06 - Registro enviado ao motor Python
    // ========================================================

    public sealed record RegistroComparacaoPrecoDto(
        int ItemId,
        int LancamentoId,
        string UsuarioId,
        string? Estabelecimento,
        string? CnpjEmitente,
        string DataEmissao,
        string? Descricao,
        string? DescricaoNormalizada,
        string? CodigoProduto,
        string? IdentificadorProduto,
        string Quantidade,
        string? Unidade,
        string PrecoUnitario,
        string? ValorTotal,
        string? OrigemValor,
        string? MetodoExtracao,
        bool QuantidadeRefereEmbalagem = false
    );

    // ========================================================
    // Confirmação de equivalência auditada
    // ========================================================

    public sealed record ConfirmacaoComparacaoPrecoDto(
        long EquivalenciaId,
        long Versao,
        string UsuarioId,
        string IdentificadorA,
        string DescricaoA,
        string IdentificadorB,
        string DescricaoB,
        string RevisorId,
        string Referencia,
        string DataConfirmacao,
        string Metodo,
        string VersaoMotor
    );

    // ========================================================
    // Requisição interna
    // ========================================================

    public sealed record ComparacaoPrecosRequestDto(
        string VersaoContrato,
        string UsuarioId,
        int ItemIdReferencia,
        string DataReferencia,
        IReadOnlyList<RegistroComparacaoPrecoDto> Registros,
        IReadOnlyList<ConfirmacaoComparacaoPrecoDto> Confirmacoes
    );

    // ========================================================
    // Registro do ranking
    // ========================================================

    public sealed class RankingPrecoDto
    {
        public required int Posicao { get; init; }

        public required string CnpjEmitente { get; init; }

        public required string? Estabelecimento { get; init; }

        public required string IdentificadorProduto { get; init; }

        public required string? Descricao { get; init; }

        public required int ItemId { get; init; }

        public required int LancamentoId { get; init; }

        public required string DataEmissao { get; init; }

        public required string PrecoPadronizado { get; init; }

        public required string UnidadeBase { get; init; }

        public required string Dimensao { get; init; }

        public required int IdadePrecoDias { get; init; }
    }

    // ========================================================
    // Economia potencial
    // ========================================================

    public sealed class EconomiaPotencialDto
    {
        public required string Status { get; init; }

        public required int ItemIdReferencia { get; init; }

        public required int ItemIdAlternativo { get; init; }

        public required string? EstabelecimentoReferencia
        {
            get; init;
        }

        public required string? EstabelecimentoAlternativo
        {
            get; init;
        }

        public required string QuantidadeBase { get; init; }

        public required string UnidadeBase { get; init; }

        public required string PrecoReferencia { get; init; }

        public required string PrecoAlternativo { get; init; }

        public required string ValorCompraReferencia { get; init; }

        public required string ValorCompraEstimado { get; init; }

        public required string DiferencaFinanceira { get; init; }

        public required string EconomiaPotencial { get; init; }

        public required string EconomiaPercentual { get; init; }

        public required string CustoAdicional { get; init; }

        public required bool PossuiEconomia { get; init; }
    }

    // ========================================================
    // Resposta interna do motor Python
    // ========================================================

    public sealed class ComparacaoPrecosResponseDto
    {
        public required string VersaoContrato { get; init; }

        public required string VersaoMotor { get; init; }

        public required string Status { get; init; }

        public required int ItemIdReferencia { get; init; }

        public required string DataReferencia { get; init; }

        public required bool RankingDisponivel { get; init; }

        public required bool EconomiaDisponivel { get; init; }

        public required bool PrecoAtualConfirmado { get; init; }

        public required int TotalRegistros { get; init; }

        public required int TotalEstabelecimentos { get; init; }

        public required int TotalComparacoes { get; init; }

        public required string? UnidadeBase { get; init; }

        public required string? Dimensao { get; init; }

        public required List<RankingPrecoDto> Ranking { get; init; }

        public required EconomiaPotencialDto? Economia { get; init; }

        public required List<string> Motivos { get; init; }

        public required List<string> Limitacoes { get; init; }
    }

    // ========================================================
    // Resultado da chamada ao motor
    // ========================================================

    public sealed record ResultadoMotorComparacaoPrecos(
        bool Sucesso,
        string Status,
        string? Motivo,
        ComparacaoPrecosResponseDto? Dados
    );
}