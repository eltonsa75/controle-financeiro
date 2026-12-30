
using System;
using System.Collections.Generic;

namespace Financeiro.Api.Models.DTO
{
    // ========================================================
    // COMPRAS INTELIGENTES
    // CI-024.06.05.02 - Contratos do historico de precos
    // ========================================================

    // ========================================================
    // 1. Filtros da consulta
    // ========================================================

    public sealed record FiltroHistoricoPrecosDto(
        DateTime DataInicio,
        DateTime DataFimExclusiva,
        string? CnpjEmitente = null,
        string? IdentificadorProduto = null
    );

    // ========================================================
    // 2. Registro historico original
    //
    // Contrato interno alinhado ao RegistroHistoricoPreco
    // existente no motor Python.
    //
    // Nao representa um preco normalizado ou uma
    // equivalencia confirmada.
    // ========================================================

    public sealed record RegistroHistoricoPrecoDto(

        // Identificacao do registro
        int ItemId,
        int LancamentoId,
        string UsuarioId,

        // Identificacao do estabelecimento
        string? Estabelecimento,
        string? CnpjEmitente,
        DateTime DataEmissao,

        // Identificacao do produto
        string? Descricao,
        string? DescricaoNormalizada,
        string? CodigoProduto,
        string? IdentificadorProduto,

        // Dados financeiros originais
        double Quantidade,
        string? Unidade,
        decimal PrecoUnitario,
        decimal? ValorTotal,

        // Rastreabilidade fiscal
        string? OrigemValor,
        string? MetodoExtracao,

        // Evidencia de embalagem
        bool QuantidadeRefereEmbalagem = false
    );

    // ========================================================
    // 3. Resultado interno da consulta
    // ========================================================

    public sealed record ResultadoConsultaHistoricoDto(
        bool Sucesso,
        string Status,
        string? Motivo,
        IReadOnlyList<RegistroHistoricoPrecoDto> Registros
    )
    {
        public int TotalRegistros => Registros.Count;
    }
}
