
import unittest

from identificador import (
    normalizar_cnpj,
    validar_cnpj,
    extrair_codigo_produto,
    extrair_cnpj_emitente
)


class TestIdentificador(unittest.TestCase):

    def test_normalizar_cnpj(self):
        casos = [
            ("11.222.333/0001-81", "11222333000181"),
            ("11222333000181", "11222333000181"),
            ("12.ABC.345/01DE-35", "12ABC34501DE35"),
            ("12.abc.345/01de-35", "12ABC34501DE35"),
            ("", ""),
            (None, "")
        ]

        for entrada, esperado in casos:
            with self.subTest(entrada=entrada):
                self.assertEqual(
                    normalizar_cnpj(entrada),
                    esperado
                )

    def test_cnpj_numerico_valido(self):
        casos = [
            "11.222.333/0001-81",
            "11222333000181",
            "12.345.678/0001-95"
        ]

        for cnpj in casos:
            with self.subTest(cnpj=cnpj):
                self.assertTrue(validar_cnpj(cnpj))

    def test_cnpj_alfanumerico_valido(self):
        casos = [
            "12.ABC.345/01DE-35",
            "12ABC34501DE35",
            "12.abc.345/01de-35"
        ]

        for cnpj in casos:
            with self.subTest(cnpj=cnpj):
                self.assertTrue(validar_cnpj(cnpj))

    def test_cnpj_invalido(self):
        casos = [
            "11.222.333/0001-82",
            "12.ABC.345/01DE-36",
            "12ABC34501DEAB",
            "00.000.000/0000-00",
            "11.111.111/1111-11",
            "123456789",
            "ABCDEFGHIJKLMN",
            "",
            None
        ]

        for cnpj in casos:
            with self.subTest(cnpj=cnpj):
                self.assertFalse(validar_cnpj(cnpj))

    def test_extrair_codigo_produto(self):
        casos = [
            ("BANANA NANICA (Código: 1643)", "1643"),
            ("MAION.HELLMANNS (Código: 68004)", "68004"),
            ("CHIN MASC HAV TOP AT (Código: SS038495)", "SS038495"),
            ("CHIN MASC HAV TOP AT (Código: SS038487)", "SS038487"),
            ("PRODUTO (Código: 000123)", "000123"),
            ("PRODUTO (Codigo: AB-123)", "AB-123"),
            ("PRODUTO (Código: AB.123)", "AB.123"),
            ("PRODUTO (Código: AB/123)", "AB/123"),
            ("PRODUTO (Código: AB_123)", "AB_123"),
            ("PRODUTO SEM CODIGO", None),
            ("PRODUTO (Código: )", None),
            ("PRODUTO (Código: 123", None),
            ("", None),
            (None, None)
        ]

        for entrada, esperado in casos:
            with self.subTest(entrada=entrada):
                self.assertEqual(
                    extrair_codigo_produto(entrada),
                    esperado
                )

    def test_extrair_cnpj_emitente(self):
        casos = [
            (
                ["CNPJ: 11.222.333/0001-81"],
                "11222333000181"
            ),
            (
                ["CNPJ: 12.ABC.345/01DE-35"],
                "12ABC34501DE35"
            ),
            (
                ["CNPJ: 12ABC34501DE35"],
                "12ABC34501DE35"
            ),
            (
                ["cnpj: 12.abc.345/01de-35"],
                "12ABC34501DE35"
            ),
            (
                ["CNPJ: 12.ABC.345/01DE-36"],
                None
            ),
            (
                [
                    "CNPJ: 12.ABC.345/01DE-35",
                    "CONSUMIDOR",
                    "CNPJ: 11.222.333/0001-81"
                ],
                "12ABC34501DE35"
            ),
            (
                [
                    "CONSUMIDOR",
                    "CNPJ: 11.222.333/0001-81"
                ],
                None
            ),
            (
                [
                    "CNPJ: 11.222.333/0001-81",
                    "CNPJ: 12.ABC.345/01DE-35"
                ],
                None
            ),
            (
                [
                    "CNPJ: 11.222.333/0001-81 "
                    "CNPJ: 12.ABC.345/01DE-35"
                ],
                None
            ),
            (
                [
                    "CNPJ: 12.ABC.345/01DE-35",
                    "CNPJ: 12ABC34501DE35"
                ],
                "12ABC34501DE35"
            ),
            (
                ["SUPERMERCADO TESTE"],
                None
            ),
            (
                [
                    "ARROZ (Codigo: 123)",
                    "CNPJ: 11.222.333/0001-81"
                ],
                None
            ),
            ([], None),
            (None, None)
        ]

        for linhas, esperado in casos:
            with self.subTest(linhas=linhas):
                self.assertEqual(
                    extrair_cnpj_emitente(linhas),
                    esperado
                )


    def test_cabecalhos_nota_fiscal(self):
        casos = [
            (
                "Cabecalho NFC-e",
                [
                    "Documento Auxiliar da Nota Fiscal de Consumidor Eletronica",
                    "SUPERMERCADO TESTE",
                    "CNPJ: 11.222.333/0001-81"
                ],
                "11222333000181"
            ),
            (
                "Emitente antes do cabecalho",
                [
                    "SUPERMERCADO TESTE",
                    "CNPJ: 11.222.333/0001-81",
                    "Nota Fiscal de Consumidor Eletronica"
                ],
                "11222333000181"
            ),
            (
                "Consumidor na mesma linha",
                ["CONSUMIDOR CNPJ: 11.222.333/0001-81"],
                None
            ),
            (
                "CNPJ repetido",
                [
                    "CNPJ: 11.222.333/0001-81",
                    "CNPJ: 11222333000181"
                ],
                "11222333000181"
            ),
            (
                "Destinatario",
                [
                    "DESTINATARIO",
                    "CNPJ: 11.222.333/0001-81"
                ],
                None
            ),
            (
                "CNPJ com sufixo invalido",
                ["CNPJ: 11222333000181ABC"],
                None
            ),
            (
                "Titulo acentuado",
                [
                    "Nota Fiscal de Consumidor Eletrônica",
                    "CNPJ: 11.222.333/0001-81"
                ],
                "11222333000181"
            ),
            (
                "Titulo dividido 1",
                [
                    "Documento Auxiliar da Nota Fiscal de",
                    "Consumidor Eletronica",
                    "CNPJ: 11.222.333/0001-81"
                ],
                "11222333000181"
            ),
            (
                "Titulo dividido 2",
                [
                    "Nota Fiscal de Consumidor",
                    "Eletronica",
                    "CNPJ: 11.222.333/0001-81"
                ],
                "11222333000181"
            ),
            (
                "Titulo e consumidor real",
                [
                    "Nota Fiscal de Consumidor Eletronica",
                    "CONSUMIDOR",
                    "CNPJ: 11.222.333/0001-81"
                ],
                None
            ),
            (
                "Titulo e CNPJ alfanumerico",
                [
                    "Nota Fiscal de Consumidor Eletronica",
                    "CNPJ: 12.ABC.345/01DE-35"
                ],
                "12ABC34501DE35"
            ),
            (
                "Titulo e CNPJs ambiguos",
                [
                    "Nota Fiscal de Consumidor Eletronica",
                    "CNPJ: 11.222.333/0001-81",
                    "CNPJ: 12.ABC.345/01DE-35"
                ],
                None
            )
        ]

        for nome, linhas, esperado in casos:
            with self.subTest(cenario=nome):
                self.assertEqual(
                    extrair_cnpj_emitente(linhas),
                    esperado
                )



if __name__ == "__main__":
    unittest.main()
