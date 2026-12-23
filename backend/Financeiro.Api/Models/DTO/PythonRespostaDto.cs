using System.Text.Json.Serialization;

namespace Financeiro.Api.Models.DTO
{
    public class ItemPythonDto
    {
        [JsonPropertyName("descricao")]
        public string Descricao { get; set; }

        // CI-023 - Descricao normalizada do produto
        [JsonPropertyName("descricao_normalizada")]
        public string? DescricaoNormalizada { get; set; }

        // CI-023 - Codigo comercial do produto
        [JsonPropertyName("codigo_produto")]
        public string? CodigoProduto { get; set; }

        // CI-023 - Identificador composto por CNPJ e codigo
        [JsonPropertyName("identificador_produto")]
        public string? IdentificadorProduto { get; set; }

        [JsonPropertyName("quantidade")]
        public double Quantidade { get; set; }

        // CI-022 - Unidade de medida padronizada
        [JsonPropertyName("unidade")]
        public string? Unidade { get; set; }

        // CI-022 - Unidade original da nota fiscal
        [JsonPropertyName("unidade_original")]
        public string? UnidadeOriginal { get; set; }

        [JsonPropertyName("preco")]
        public decimal Preco { get; set; }

        // CI-023 - Valor total fiscal do produto
        [JsonPropertyName("valorTotal")]
        public decimal? ValorTotal { get; set; }

        // CI-024 - Origem do valor total do produto
        [JsonPropertyName("origemValorTotal")]
        public string? OrigemValorTotal { get; set; }

        // CI-024 - Metodo de extracao do valor total
        [JsonPropertyName("metodoExtracaoValorTotal")]
        public string? MetodoExtracaoValorTotal { get; set; }

        [JsonPropertyName("categoria")]
        public string Categoria { get; set; }
    }

    public class PythonRespostaDto
    {
        [JsonPropertyName("estabelecimento")]
        public string Estabelecimento { get; set; }

        // CI-023 - CNPJ do estabelecimento emitente
        [JsonPropertyName("cnpj_emitente")]
        public string? CnpjEmitente { get; set; }

        [JsonPropertyName("categoria_principal")]
        public string CategoriaPrincipal { get; set; }

        [JsonPropertyName("dataEmissao")]
        public string DataEmissao { get; set; }

        [JsonPropertyName("subtotal")]
        public decimal? Subtotal { get; set; }

        [JsonPropertyName("desconto")]
        public decimal? Desconto { get; set; }

        [JsonPropertyName("valorPago")]
        public decimal? ValorPago { get; set; }

        [JsonPropertyName("textoBruto")]
        public string TextoBruto { get; set; }

        [JsonPropertyName("itens")]
        public List<ItemPythonDto> Itens { get; set; }
    }
}