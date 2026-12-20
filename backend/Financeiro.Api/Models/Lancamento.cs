
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Financeiro.Api.Models
{
    public class Lancamento
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        public string Descricao { get; set; } = string.Empty;

        // CI-023 - CNPJ do estabelecimento emitente
        [MaxLength(14)]
        public string? CnpjEmitente { get; set; }

        public decimal Valor { get; set; }

        public decimal? Subtotal { get; set; }

        public decimal? Desconto { get; set; }
        public string Tipo { get; set; } = "Despesa";

        public DateTime Data { get; set; }
        public DateTime DataEmissao { get; set; }
        public DateTime DataImportacao { get; set; } = DateTime.Now;

        public string? UsuarioId { get; set; }

        [Column("CategoriaID")]
        public int CategoriaId { get; set; }

        [ForeignKey("CategoriaId")]
        public virtual Categoria? CategoriaRef { get; set; }

        public virtual ICollection<ItemLancamento> Itens { get; set; }
            = new List<ItemLancamento>();
    }
}
