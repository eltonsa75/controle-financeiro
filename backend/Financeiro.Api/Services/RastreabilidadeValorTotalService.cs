namespace FinanceiroApi.Services
{
    /// <summary>
    /// CI-024 - Valida os metadados de origem
    /// e extracao do valor total dos produtos.
    /// </summary>
    public static class RastreabilidadeValorTotalService
    {
        public const string OrigemFiscalExtraido =
            "fiscal_extraido";

        public const string OrigemCalculado =
            "calculado";

        public const string MetodoTotalExplicito =
            "total_explicito";

        public const string MetodoTotalPosUnitario =
            "total_pos_unitario";

        public const string MetodoQuantidadePreco =
            "quantidade_x_preco";

        public static (
            string? OrigemValorTotal,
            string? MetodoExtracaoValorTotal
        ) Validar(
            decimal? valorTotal,
            string? origem,
            string? metodo
        )
        {
            // 1. Valida a existencia do valor total.
            if (!valorTotal.HasValue)
            {
                return (null, null);
            }

            // 2. Valida o valor monetario.
            if (valorTotal.Value < 0 ||
                valorTotal.Value != Math.Round(
                    valorTotal.Value,
                    2,
                    MidpointRounding.AwayFromZero
                ))
            {
                return (null, null);
            }

            // 3. Valida a origem fiscal extraida.
            if (origem == OrigemFiscalExtraido)
            {
                if (metodo == MetodoTotalExplicito ||
                    metodo == MetodoTotalPosUnitario)
                {
                    return (origem, metodo);
                }

                return (null, null);
            }

            // 4. Valida a origem calculada.
            if (origem == OrigemCalculado)
            {
                if (metodo == MetodoQuantidadePreco)
                {
                    return (origem, metodo);
                }

                return (null, null);
            }

            // 5. Origem desconhecida ou nao comprovada.
            return (null, null);
        }
    }
}
