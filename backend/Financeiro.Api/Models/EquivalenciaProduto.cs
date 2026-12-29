using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Financeiro.Api.Models
{
    /// <summary>
    /// CI-024 - Equivalencia comercial entre produtos
    /// de estabelecimentos diferentes.
    /// </summary>
    public class EquivalenciaProduto
    {
        public const string StatusPendente = "pendente";
        public const string StatusConfirmada = "confirmada";
        public const string StatusRejeitada = "rejeitada";
        public const string StatusRevogada = "revogada";

        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long Id { get; set; }

        // Usuario proprietario da equivalencia.
        [Required]
        [MaxLength(128)]
        public string UsuarioId { get; set; } = string.Empty;

        // SHA-256 do par comercial canonico.
        [Required]
        [MaxLength(64)]
        public string ChavePar { get; set; } = string.Empty;

        // ====================================================
        // PRODUTO A
        // ====================================================

        public int ItemLancamentoIdA { get; set; }

        [Required]
        [MaxLength(115)]
        public string IdentificadorA { get; set; } = string.Empty;

        [Required]
        [MaxLength(255)]
        public string DescricaoA { get; set; } = string.Empty;

        // ====================================================
        // PRODUTO B
        // ====================================================

        public int ItemLancamentoIdB { get; set; }

        [Required]
        [MaxLength(115)]
        public string IdentificadorB { get; set; } = string.Empty;

        [Required]
        [MaxLength(255)]
        public string DescricaoB { get; set; } = string.Empty;

        // ====================================================
        // REVISAO E RASTREABILIDADE
        // ====================================================

        [Required]
        [MaxLength(20)]
        public string Status { get; set; } = StatusPendente;

        [MaxLength(128)]
        public string? RevisorId { get; set; }

        [MaxLength(500)]
        public string? Referencia { get; set; }

        [MaxLength(32)]
        public string? Metodo { get; set; }

        [MaxLength(32)]
        public string? VersaoMotor { get; set; }

        [MaxLength(500)]
        public string? MotivoDecisao { get; set; }

        // ====================================================
        // CONTROLE TEMPORAL
        // ====================================================

        public DateTime CriadoEmUtc { get; set; } =
            DateTime.UtcNow;

        public DateTime AtualizadoEmUtc { get; set; } =
            DateTime.UtcNow;

        public DateTime? DataDecisaoUtc { get; set; }

        public DateTime? DataConfirmacaoUtc { get; set; }

        // Controle de concorrencia otimista.
        [ConcurrencyCheck]
        public long Versao { get; set; } = 1;
    }
}