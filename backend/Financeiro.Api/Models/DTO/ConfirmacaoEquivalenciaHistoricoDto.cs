
using System;
using System.Collections.Generic;

namespace Financeiro.Api.Models.DTO
{
    // ========================================================
    // COMPRAS INTELIGENTES
    // CI-024.06.05.05 - Confirmacoes para historico de precos
    // ========================================================

    public sealed record ConfirmacaoEquivalenciaHistoricoDto(

        // Identificacao e versao do registro persistido
        long EquivalenciaId,
        long Versao,

        // Proprietario da confirmacao
        string UsuarioId,

        // Identidade comercial do produto A
        string IdentificadorA,
        string DescricaoA,

        // Identidade comercial do produto B
        string IdentificadorB,
        string DescricaoB,

        // Evidencia da revisao
        string RevisorId,
        string Referencia,

        // Momento da confirmacao
        DateTime DataConfirmacaoUtc,

        // Metodo e motor utilizados
        string Metodo,
        string VersaoMotor
    );

    // ========================================================
    // Resultado da consulta de equivalencias
    // ========================================================

    public sealed record ResultadoConsultaEquivalenciasDto(
        bool Sucesso,
        string Status,
        string? Motivo,
        IReadOnlyList<ConfirmacaoEquivalenciaHistoricoDto>
            Confirmacoes
    )
    {
        public int TotalConfirmacoes =>
            Confirmacoes.Count;
    }
}
