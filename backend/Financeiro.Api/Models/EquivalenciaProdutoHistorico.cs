
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Financeiro.Api.Models
{
    // ========================================================
    // CI-024.06.03.06 - Histórico de equivalência de produtos
    // ========================================================

    public class EquivalenciaProdutoHistorico
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long Id { get; set; }

        // Equivalência associada ao evento.
        public long EquivalenciaProdutoId { get; set; }

        [Required]
        [MaxLength(128)]
        public string UsuarioId { get; set; } = string.Empty;

        // Identidade determinística do par.
        [Required]
        [MaxLength(64)]
        public string ChavePar { get; set; } = string.Empty;

        // Versão da equivalência após o evento.
        public long VersaoEquivalencia { get; set; }

        // ====================================================
        // Registro da transição
        // ====================================================

        [Required]
        [MaxLength(20)]
        public string Acao { get; set; } = string.Empty;

        [MaxLength(20)]
        public string? StatusAnterior { get; set; }

        [Required]
        [MaxLength(20)]
        public string StatusNovo { get; set; } = string.Empty;

        // ====================================================
        // Responsável pela decisão
        // ====================================================

        [Required]
        [MaxLength(128)]
        public string RevisorId { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? MotivoDecisao { get; set; }

        [MaxLength(500)]
        public string? Referencia { get; set; }

        // ====================================================
        // Evidências comerciais do produto A
        // ====================================================

        public int ItemLancamentoIdA { get; set; }

        [Required]
        [MaxLength(115)]
        public string IdentificadorA { get; set; } = string.Empty;

        [Required]
        [MaxLength(255)]
        public string DescricaoA { get; set; } = string.Empty;

        public EquivalenciaProduto? EquivalenciaProduto { get; set; }

        // ====================================================
        // Evidências comerciais do produto B
        // ====================================================

        public int ItemLancamentoIdB { get; set; }

        [Required]
        [MaxLength(115)]
        public string IdentificadorB { get; set; } = string.Empty;

        [Required]
        [MaxLength(255)]
        public string DescricaoB { get; set; } = string.Empty;

        // ====================================================
        // Metadados técnicos e versionamento
        // ====================================================

        [MaxLength(32)]
        public string? Metodo { get; set; }

        [MaxLength(32)]
        public string? VersaoMotor { get; set; }

        [Required]
        [MaxLength(32)]
        public string VersaoPolitica { get; set; } = string.Empty;

        public DateTime DataEventoUtc { get; set; }
            = DateTime.UtcNow;
    }
}
