using Financeiro.Api.Models.DTO;
using System.Globalization;

namespace FinanceiroApi.Services;

public class NotaFiscalValidationService
{
    private readonly CultureInfo _culturaBr = new("pt-BR");

    public (bool Valido, string Mensagem) Validar(
        PythonRespostaDto? nota)
    {
        // 1. Valida o retorno do Python.
        if (nota == null)
        {
            return (
                false,
                "Não foi possível extrair os dados da nota fiscal."
            );
        }

        // 2. Valida o estabelecimento.
        if (string.IsNullOrWhiteSpace(nota.Estabelecimento))
        {
            return (
                false,
                "Não foi possível identificar o estabelecimento."
            );
        }

        var estabelecimento = nota.Estabelecimento
            .Trim()
            .ToUpperInvariant();

        string[] estabelecimentosInvalidos =
        {
            "NOTA FISCAL",
            "NOTA FISCAL ELETRÔNICA",
            "DOCUMENTO AUXILIAR",
            "DANFE",
            "NFC-E",
            "NF-E",
            "DESCONHECIDO",
            "LANÇAMENTO IMPORTADO"
        };

        if (estabelecimentosInvalidos.Contains(estabelecimento))
        {
            return (
                false,
                "O estabelecimento da nota fiscal não foi identificado corretamente."
            );
        }

        // 3. Valida a data de emissão.
        if (!DateTime.TryParse(
                nota.DataEmissao,
                _culturaBr,
                DateTimeStyles.None,
                out DateTime dataEmissao))
        {
            return (
                false,
                "A data de emissão da nota fiscal é inválida."
            );
        }

        // 4. Valida a existência de produtos.
        if (nota.Itens == null || nota.Itens.Count == 0)
        {
            return (
                false,
                "O documento não contém produtos identificados."
            );
        }


        decimal totalItens = 0;

        // CI-022 - Unidades de medida permitidas
        var unidadesPermitidas = new HashSet<string>(
            StringComparer.OrdinalIgnoreCase)
{
    "un",
    "kg",
    "g",
    "lt",
    "ml",
    "pc",
    "cx",
    "pct",
    "dz"
};

        // 5. Valida individualmente os produtos.
        foreach (var item in nota.Itens)

        {
            if (item == null ||
                string.IsNullOrWhiteSpace(item.Descricao))
            {
                return (
                    false,
                    "A nota contém um produto sem descrição."
                );
            }

            if (!double.IsFinite(item.Quantidade) ||
                item.Quantidade <= 0)
            {
                return (
                    false,
                    $"Quantidade inválida no produto: {item.Descricao}."
                );
            }


            // CI-022 - Valida a unidade de medida
            if (string.IsNullOrWhiteSpace(item.Unidade) ||
                !unidadesPermitidas.Contains(item.Unidade.Trim()))
            {
                var unidadeOriginal =
                    string.IsNullOrWhiteSpace(item.UnidadeOriginal)
                        ? "Não identificada"
                        : item.UnidadeOriginal;

                return (
                    false,
                    $"Unidade de medida inválida no produto: " +
                    $"{item.Descricao}. Unidade original: {unidadeOriginal}."
                );
            }


            if (item.Preco < 0)
            {
                return (
                    false,
                    $"Preço inválido no produto: {item.Descricao}."
                );
            }

            try
            {
                // CI-023 - Prioriza o valor fiscal do produto.
                decimal valorCalculado = Math.Round(
                    (decimal)item.Quantidade * item.Preco,
                    2,
                    MidpointRounding.AwayFromZero
                );

                decimal valorItem =
                    item.ValorTotal ?? valorCalculado;

                if (valorItem < 0 ||
                    valorItem != Math.Round(valorItem, 2))
                {
                    return (
                        false,
                        $"Valor total inválido no produto: {item.Descricao}."
                    );
                }

                totalItens += valorItem;
            }
            catch (OverflowException)
            {
                return (
                    false,
                    "A nota contém valores fora dos limites permitidos."
                );
            }
        }

        // 6. Valida o total dos produtos.
        if (totalItens <= 0)
        {
            return (
                false,
                "O valor total dos produtos deve ser maior que zero."
            );
        }

        // 7. Valida o subtotal, quando informado.
        if (nota.Subtotal.HasValue &&
            nota.Subtotal.Value <= 0)
        {
            return (
                false,
                "O subtotal da nota fiscal é inválido."
            );
        }

        // CI-023 - Consistência entre produtos e subtotal.
        if (nota.Subtotal.HasValue)
        {
            const decimal tolerancia = 0.05m;

            decimal diferenca = Math.Abs(
                nota.Subtotal.Value - totalItens
            );

            if (diferenca > tolerancia)
            {
                return (
                    false,
                    "O total dos produtos extraídos não corresponde " +
                    "ao subtotal informado na nota fiscal."
                );
            }
        }

        // 8. Valida o desconto.
        if (nota.Desconto.HasValue &&
            nota.Desconto.Value < 0)
        {
            return (
                false,
                "O desconto da nota fiscal é inválido."
            );
        }

        // 9. Valida o valor pago, quando informado.
        if (nota.ValorPago.HasValue &&
            nota.ValorPago.Value <= 0)
        {
            return (
                false,
                "O valor pago deve ser maior que zero."
            );
        }

        // 10. Valida a existência de conteúdo extraído.
        if (string.IsNullOrWhiteSpace(nota.TextoBruto))
        {
            return (
                false,
                "Não foi possível identificar o conteúdo do documento."
            );
        }

        return (
            true,
            "Dados da nota fiscal aprovados na validação inicial."
        );
    }
}