using System;
using System.Collections.Generic;

namespace Financeiro.Api.Models.DTO
{
    // ========================================================
    // CI-024.07.02.01 - Contrato publico de consulta de produtos
    // ========================================================

    public sealed record ItemInteligenciaPrecosDto(
        int ItemId,
        int LancamentoId,

        string? Descricao,
        string? DescricaoNormalizada,
        string? IdentificadorProduto,

        string? Estabelecimento,
        string? CnpjEmitente,

        DateTime DataEmissao,

        string? Quantidade,
        string? Unidade,

        string PrecoUnitario,
        string? ValorTotal,

        bool PossuiRastreabilidadeFiscal
    );

    public sealed record ConsultaItensInteligenciaPrecosDto(
        string Status,

        string DataInicio,
        string DataFimExclusiva,

        int Pagina,
        int TamanhoPagina,
        int TotalRegistros,
        int TotalPaginas,

        IReadOnlyList<ItemInteligenciaPrecosDto> Itens
    );
}