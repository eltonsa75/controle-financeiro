
using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Security.Cryptography;

using Financeiro.Api.Models;

namespace FinanceiroApi.Services
{
    // ========================================================
    // CI-024.06.03.03 - Identidade comercial e chave de equivalência
    // ========================================================

    public static class IdentidadeEquivalenciaService
    {
        public const string VersaoIdentidade = "1.0.0";

        private static readonly Regex PadraoCnpj = new(
            @"\A[A-Z0-9]{12}[0-9]{2}\z",
            RegexOptions.CultureInvariant
        );

        private static readonly Regex PadraoCodigo = new(
            @"\A[A-Za-z0-9._/\-]{1,100}\z",
            RegexOptions.CultureInvariant
        );

        private static readonly UTF8Encoding Utf8Estrito =
            new UTF8Encoding(false, true);

        public sealed record IdentidadeComercial(
            int ItemLancamentoId,
            string Cnpj,
            string CodigoProduto,
            string IdentificadorProduto,
            string Descricao
        );

        public sealed record ResultadoValidacao(
            bool Valido,
            string? Motivo,
            string? ChavePar,
            IdentidadeComercial? ProdutoA,
            IdentidadeComercial? ProdutoB
        );

        // ====================================================
        // 1. Normalização do CNPJ
        // ====================================================

        public static string NormalizarCnpj(string? cnpj)
        {
            if (string.IsNullOrWhiteSpace(cnpj))
                return string.Empty;

            return Regex.Replace(
                cnpj,
                @"[.\s/\-]",
                string.Empty
            ).ToUpperInvariant();
        }

        // ====================================================
        // 2. Validação de CNPJ numérico e alfanumérico
        // ====================================================

        public static bool ValidarCnpj(string? cnpj)
        {
            string normalizado = NormalizarCnpj(cnpj);

            if (!PadraoCnpj.IsMatch(normalizado))
                return false;

            bool caracteresIguais = true;

            foreach (char caractere in normalizado)
            {
                if (caractere != normalizado[0])
                {
                    caracteresIguais = false;
                    break;
                }
            }

            if (caracteresIguais)
                return false;

            int[] pesosPrimeiro =
            {
                5, 4, 3, 2, 9, 8,
                7, 6, 5, 4, 3, 2
            };

            int[] pesosSegundo =
            {
                6, 5, 4, 3, 2, 9, 8,
                7, 6, 5, 4, 3, 2
            };

            int primeiro = CalcularDigito(
                normalizado[..12],
                pesosPrimeiro
            );

            int segundo = CalcularDigito(
                normalizado[..12] + (char)('0' + primeiro),
                pesosSegundo
            );

            return normalizado[12] == (char)('0' + primeiro)
                && normalizado[13] == (char)('0' + segundo);
        }

        private static int CalcularDigito(
            string caracteres,
            int[] pesos
        )
        {
            int soma = 0;

            for (int i = 0; i < pesos.Length; i++)
            {
                soma += (caracteres[i] - 48) * pesos[i];
            }

            int resto = soma % 11;

            return resto < 2 ? 0 : 11 - resto;
        }

        // ====================================================
        // 3. Validação estrutural da identidade comercial
        // ====================================================

        public static IdentidadeComercial? ObterIdentidade(
            string usuarioId,
            ItemLancamento? item,
            Lancamento? lancamento
        )
        {
            if (string.IsNullOrWhiteSpace(usuarioId)
                || usuarioId.Length > 128)
            {
                return null;
            }

            if (item is null || lancamento is null)
                return null;

            if (item.Id <= 0 || lancamento.Id <= 0)
                return null;

            if (item.LancamentoId != lancamento.Id)
                return null;

            // Comparação exata da identidade do usuário
            if (!string.Equals(
                    item.UsuarioId,
                    usuarioId,
                    StringComparison.Ordinal)
                || !string.Equals(
                    lancamento.UsuarioId,
                    usuarioId,
                    StringComparison.Ordinal))
            {
                return null;
            }

            if (!string.Equals(
                    lancamento.Tipo?.Trim(),
                    "despesa",
                    StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            string cnpj = NormalizarCnpj(
                lancamento.CnpjEmitente
            );

            if (!ValidarCnpj(cnpj))
                return null;

            string? codigo = item.CodigoProduto;

            if (string.IsNullOrEmpty(codigo)
                || !PadraoCodigo.IsMatch(codigo))
            {
                return null;
            }

            string identificadorEsperado =
                $"{cnpj}:{codigo}";

            if (!string.Equals(
                    item.IdentificadorProduto,
                    identificadorEsperado,
                    StringComparison.Ordinal))
            {
                return null;
            }

            if (string.IsNullOrWhiteSpace(item.Descricao)
                || item.Descricao.Length > 255)
            {
                return null;
            }

            // Não altera nem trunca a descrição original.
            return new IdentidadeComercial(
                item.Id,
                cnpj,
                codigo,
                identificadorEsperado,
                item.Descricao
            );
        }

        // ====================================================
        // 4. Validação do par de produtos
        // ====================================================

        public static ResultadoValidacao ValidarPar(
            string usuarioId,
            ItemLancamento? itemA,
            Lancamento? lancamentoA,
            ItemLancamento? itemB,
            Lancamento? lancamentoB
        )
        {
            var produtoA = ObterIdentidade(
                usuarioId,
                itemA,
                lancamentoA
            );

            var produtoB = ObterIdentidade(
                usuarioId,
                itemB,
                lancamentoB
            );

            if (produtoA is null || produtoB is null)
            {
                return Falha("identidade_comercial_invalida");
            }

            if (produtoA.ItemLancamentoId ==
                produtoB.ItemLancamentoId)
            {
                return Falha("mesmo_item");
            }

            if (string.Equals(
                    produtoA.Cnpj,
                    produtoB.Cnpj,
                    StringComparison.Ordinal))
            {
                return Falha("mesmo_estabelecimento");
            }

            // Garante a mesma ordem para A+B e B+A.
            if (string.CompareOrdinal(
                    produtoA.IdentificadorProduto,
                    produtoB.IdentificadorProduto) > 0)
            {
                (produtoA, produtoB) = (produtoB, produtoA);
            }

            string chavePar;

            try
            {
                chavePar = GerarChavePar(produtoA, produtoB);
            }
            catch (EncoderFallbackException)
            {
                return Falha("descricao_codificacao_invalida");
            }

            return new ResultadoValidacao(
                true,
                null,
                chavePar,
                produtoA,
                produtoB
            );
        }

        // ====================================================
        // 5. Geração determinística da chave SHA-256
        // ====================================================

        private static string GerarChavePar(
            IdentidadeComercial produtoA,
            IdentidadeComercial produtoB
        )
        {
            using var memoria = new MemoryStream();

            using (var escritor = new BinaryWriter(
                memoria,
                Utf8Estrito,
                leaveOpen: true))
            {
                // Identifica a versão do formato da chave.
                escritor.Write("CI024-EQUIVALENCIA-V1");

                escritor.Write(produtoA.IdentificadorProduto);
                escritor.Write(produtoA.Descricao);

                escritor.Write(produtoB.IdentificadorProduto);
                escritor.Write(produtoB.Descricao);

                escritor.Flush();
            }

            byte[] hash = SHA256.HashData(
                memoria.ToArray()
            );

            return Convert.ToHexString(hash);
        }

        private static ResultadoValidacao Falha(string motivo)
        {
            return new ResultadoValidacao(
                false,
                motivo,
                null,
                null,
                null
            );
        }
    }
}

