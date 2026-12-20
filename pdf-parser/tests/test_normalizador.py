
# ============================================================
# COMPRAS INTELIGENTES
# CI-023 - Testes automatizados de normalização
# ============================================================

import unittest

from normalizador import (
    remover_acentos,
    normalizar_texto,
    normalizar_produto,
)


class TestNormalizador(unittest.TestCase):

    def test_remover_acentos(self):
        casos = [
            ("AÇÚCAR", "ACUCAR"),
            ("PÃO", "PAO"),
            ("CAFÉ", "CAFE"),
            ("FEIJÃO", "FEIJAO"),
            ("MAÇÃ", "MACA"),
        ]

        for entrada, esperado in casos:
            with self.subTest(entrada=entrada):
                self.assertEqual(
                    remover_acentos(entrada),
                    esperado
                )

    def test_normalizar_texto(self):
        casos = [
            ("  pão   de   queijo  ", "PAO DE QUEIJO"),
            ("MAION.HELLMANNS", "MAION HELLMANNS"),
            ("Açúcar Orgânico", "ACUCAR ORGANICO"),
            ("cafe", "CAFE"),
            ("ARROZ---INTEGRAL", "ARROZ INTEGRAL"),
        ]

        for entrada, esperado in casos:
            with self.subTest(entrada=entrada):
                self.assertEqual(
                    normalizar_texto(entrada),
                    esperado
                )

    def test_produtos_reais(self):
        casos = [
            (
                "MAION.HELLMANNS",
                "MAIONESE HELLMANNS"
            ),
            (
                "AMAC.ROUPA COMFORT",
                "AMACIANTE DE ROUPA COMFORT"
            ),
            (
                "BISC.CLUB SOCIAL PRESUNTO",
                "BISCOITO CLUB SOCIAL PRESUNTO"
            ),
            (
                "TOM.TRITURADO BULNEZ",
                "TOMATE TRITURADO BULNEZ"
            ),
            (
                "PAO QJO MASSA LEVE",
                "PAO DE QUEIJO MASSA LEVE"
            ),
            (
                "ACU.DEMER.ORG.NATIVE",
                "ACUCAR DEMERARA ORGANICO NATIVE"
            ),
            (
                "SH.INF.JOHNSON BABY",
                "SHAMPOO INFANTIL JOHNSON BABY"
            ),
            (
                "REQ.VIGOR TRAD",
                "REQUEIJAO VIGOR TRADICIONAL"
            ),
            (
                "MUSS.SOLANA FAT",
                "MUSSARELA SOLANA FAT"
            ),
            (
                "DET.PO MINUANO AMAR",
                "DETERGENTE EM PO MINUANO AMAR"
            ),
            (
                "CHIN MASC HAV TOP AT",
                "CHINELO MASCULINO HAV TOP AT"
            ),
            (
                "SORV TENTAZIONE NOBR",
                "SORVETE TENTAZIONE NOBR"
            ),
        ]

        for entrada, esperado in casos:
            with self.subTest(entrada=entrada):
                self.assertEqual(
                    normalizar_produto(entrada),
                    esperado
                )

    def test_evitar_substituicoes_parciais(self):
        produtos = [
            "SALAME",
            "CAPSULA",
            "MARGARINA",
            "ORGANICO",
            "TRADICIONAL",
            "BISCOITO",
            "LIMPEZA",
            "REQUISICAO",
            "MACARRAO",
            "OLEO MOTOR 5W30",
            "LEITE 1L",
            "CAFE 3CORACOES",
        ]

        for produto in produtos:
            with self.subTest(produto=produto):
                self.assertEqual(
                    normalizar_produto(produto),
                    produto
                )

    def test_preservar_decimais(self):
        casos = [
            (
                "CAP 3COR 10X10,5G CH",
                "CAP 3COR 10X10.5G CH"
            ),
            ("ARROZ 1,5KG", "ARROZ 1.5KG"),
            ("ARROZ 1.5KG", "ARROZ 1.5KG"),
            ("AZEITE 0,5L", "AZEITE 0.5L"),
            (
                "IOG DANONE 1,25KG",
                "IOGURTE DANONE 1.25KG"
            ),
        ]

        for entrada, esperado in casos:
            with self.subTest(entrada=entrada):
                self.assertEqual(
                    normalizar_produto(entrada),
                    esperado
                )

    def test_valores_vazios(self):
        for entrada in ["", None, "   "]:
            with self.subTest(entrada=entrada):
                self.assertEqual(
                    normalizar_produto(entrada),
                    ""
                )

    def test_idempotencia(self):
        produtos = [
            "MAION.HELLMANNS",
            "ACU.DEMER.ORG.NATIVE",
            "PAO QJO MASSA LEVE",
            "ARROZ 1,5KG",
            "AMAC.ROUPA COMFORT",
        ]

        for produto in produtos:
            with self.subTest(produto=produto):

                primeira = normalizar_produto(produto)
                segunda = normalizar_produto(primeira)

                self.assertEqual(primeira, segunda)


if __name__ == "__main__":
    unittest.main()
