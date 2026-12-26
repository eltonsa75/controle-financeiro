
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace Financeiro.Api.Models
{
    public class ItemLancamento
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        public string Descricao { get; set; } = string.Empty;

        // CI-023 - Descrição normalizada do produto
        [MaxLength(255)]
        public string? DescricaoNormalizada { get; set; }


        // CI-023 - Código comercial do produto
        [MaxLength(100)]
        public string? CodigoProduto { get; set; }

        // CI-023 - Identificador composto por CNPJ e código
        [MaxLength(115)]
        public string? IdentificadorProduto { get; set; }

        public decimal Preco { get; set; }

        public double Quantidade { get; set; }

        // CI-023 - Valor total fiscal do produto
        public decimal? ValorTotal { get; set; }

        // CI-024 - Origem do valor total do produto
        [MaxLength(32)]
        [JsonIgnore]
        public string? OrigemValorTotal { get; set; }

        // CI-024 - Metodo de extracao do valor total
        [MaxLength(40)]
        [JsonIgnore]
        public string? MetodoExtracaoValorTotal { get; set; }

        public string Categoria { get; set; } = "Geral";
        public string Unidade { get; set; } = "un";
        public bool Comprado { get; set; }

        [Column("CategoriaId")]
        public int CategoriaId { get; set; }

        [ForeignKey("Lancamento")]
        public int LancamentoId { get; set; }

        public string? UsuarioId { get; set; }

        // Mantemos a navegação apenas para leitura futura,
        // mas sem forçar rastreamento na escrita
        [JsonIgnore]
        [ForeignKey("CategoriaId")]
        public virtual Categoria? CategoriaRef { get; set; }

        [JsonIgnore]
        public virtual Lancamento? Lancamento { get; set; }
    }
}
