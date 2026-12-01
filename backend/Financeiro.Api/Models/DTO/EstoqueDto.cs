using System.ComponentModel.DataAnnotations;

namespace Financeiro.Api.Models.DTO
{
    public class EstoqueDto : IValidatableObject
    {
        private const decimal QuantidadeMaxima = 999999999.999m;

        [Required(ErrorMessage = "O nome é obrigatório.")]
        [StringLength(100)]
        public string Nome { get; set; } = string.Empty;

        public decimal QuantidadeAtual { get; set; }

        public decimal QuantidadeMinima { get; set; }

        [Required(ErrorMessage = "A unidade é obrigatória.")]
        [StringLength(10)]
        [RegularExpression(
            @"^(un|kg|g|lt|ml|pc|cx|pct|dz)$",
            ErrorMessage = "Unidade de medida inválida.")]
        public string UnidadeMedida { get; set; } = "un";

        [Range(1, int.MaxValue,
            ErrorMessage = "Selecione uma categoria válida.")]
        public int CategoriaId { get; set; }

        public IEnumerable<ValidationResult> Validate(
            ValidationContext validationContext)
        {
            if (QuantidadeAtual < 0 ||
                QuantidadeAtual > QuantidadeMaxima)
            {
                yield return new ValidationResult(
                    "Quantidade atual fora do limite permitido.",
                    new[] { nameof(QuantidadeAtual) });
            }

            if (QuantidadeMinima < 0 ||
                QuantidadeMinima > QuantidadeMaxima)
            {
                yield return new ValidationResult(
                    "Quantidade mínima fora do limite permitido.",
                    new[] { nameof(QuantidadeMinima) });
            }

            if (QuantidadeAtual != Math.Round(QuantidadeAtual, 3))
            {
                yield return new ValidationResult(
                    "A quantidade atual deve possuir até três casas decimais.",
                    new[] { nameof(QuantidadeAtual) });
            }

            if (QuantidadeMinima != Math.Round(QuantidadeMinima, 3))
            {
                yield return new ValidationResult(
                    "A quantidade mínima deve possuir até três casas decimais.",
                    new[] { nameof(QuantidadeMinima) });
            }
        }
    }
}