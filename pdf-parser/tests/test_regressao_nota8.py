import unittest

from normalizador import normalizar_produto
from classificador import classificar_produto
from unidades import extrair_unidade


class TestRegressaoNota8(unittest.TestCase):

    def test_classificacao_produtos_nota8(self):

        produtos = [
            ("BISNAG KIM 300G", "Padaria"),
            ("PAO FORMA KIM 400G", "Padaria"),
            ("C CRA VITARELLA 350G", "Snacks e Doces"),
            ("BISC DELICITA 414G", "Snacks e Doces"),
            ("IOG DANONE 1250G VIT", "Laticínios e Frios"),
            ("IOG DANONE 1250G MOR", "Laticínios e Frios"),
            ("LTE PIRACANJ ZERO 1L", "Laticínios e Frios"),
            ("BEB ITALAC 250ML FRU", "Laticínios e Frios"),
            ("IOG BATAVO 450G MOR", "Laticínios e Frios"),
            ("SAC ASSAI 58X70 VDE", "Utilidades"),
            ("REQ ITAMBE 400G", "Laticínios e Frios"),
            ("BISC GAMEL COQ 400G", "Snacks e Doces"),
            ("CLUB ORIG 288G", "Snacks e Doces"),
            ("SUCR L800 P690G ORIG", "Mercearia"),
            ("MN HELLM 2X500G L+P-", "Mercearia"),
            ("CAF BR POUCH 500G TR", "Mercearia"),
            ("SALSA/CEBOLINHA", "Hortifruti"),
            ("AC DEMER NATIVE 1kg", "Mercearia"),
            ("CAPS ESPR BRAS 10X8G", "Mercearia"),
            ("CAPS 3COR 10X11G CLA", "Mercearia"),
            ("MAION HEL 335G Q", "Mercearia"),
            ("MOST CEPERA 400G C/M", "Mercearia"),
            ("QJ MUSS VALE ITA FT", "Laticínios e Frios"),
            ("PEPINO COMUM kg", "Hortifruti"),
            ("M TOM QUERO 2kg TRAD", "Mercearia"),
            ("CEBOLA NAC kg", "Hortifruti"),
            ("LIMAO THAITI kg", "Hortifruti"),
            ("CENOURA kg", "Hortifruti"),
            ("BANANA PRATA kg", "Hortifruti"),
            ("ABOBR ITALIANA kg", "Hortifruti"),
        ]

        for descricao, categoria in produtos:
            with self.subTest(produto=descricao):
                self.assertEqual(
                    classificar_produto(descricao),
                    categoria
                )

    def test_normalizacao_produtos_nota8(self):

        produtos = [
            ("BISNAG KIM 300G", "BISNAGUINHA"),
            ("LTE PIRACANJ ZERO 1L", "LEITE PIRACANJUBA"),
            ("MN HELLM 2X500G L+P-", "MAIONESE HELLMANNS"),
            ("AC DEMER NATIVE 1kg", "ACUCAR DEMERARA"),
            ("ABOBR ITALIANA kg", "ABOBRINHA ITALIANA"),
        ]

        for descricao, esperado in produtos:
            with self.subTest(produto=descricao):
                self.assertIn(
                    esperado,
                    normalizar_produto(descricao)
                )

    def test_unidade_comercial_am(self):

        original, normalizada = extrair_unidade(
            "Qtde.:1 UN: Am Vl. Unit.: 19,9"
        )

        self.assertEqual(original, "AM")
        self.assertEqual(normalizada, "un")


if __name__ == "__main__":
    unittest.main()