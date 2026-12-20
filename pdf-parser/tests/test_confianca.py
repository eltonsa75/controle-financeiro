import unittest
from unittest.mock import patch

from classificador import (
    classificar_produto,
    classificar_produto_detalhado,
    VERSAO_CLASSIFICADOR,
)


class TestConfianca(unittest.TestCase):

    def test_estrutura_resultado(self):
        campos = {
            "categoria",
            "categoria_sugerida",
            "descricao_normalizada",
            "metodo",
            "confianca",
            "similaridade",
            "margem",
            "referencia",
            "palavra_chave",
            "categoria_concorrente",
            "similaridade_concorrente",
            "status",
            "justificativa",
            "versao_classificador",
        }

        for descricao in [
            "ARROZ KICALDO",
            "NASOAR 30 ENVELO FRASC",
            "PRODUTO XYZ 500MG",
            None,
        ]:
            with self.subTest(descricao=descricao):
                resultado = classificar_produto_detalhado(descricao)

                self.assertEqual(set(resultado.keys()), campos)
                self.assertEqual(
                    resultado["versao_classificador"],
                    VERSAO_CLASSIFICADOR
                )
                self.assertTrue(resultado["justificativa"])

    def test_confianca_alta_regra(self):
        casos = [
            ("ARROZ KICALDO", "Mercearia", "ARROZ"),
            ("DIPIRONA 500MG", "Farmácia", "DIPIRONA"),
            ("OLEO PARA MOTOR 5W30", "Automóvel", "OLEO PARA MOTOR"),
            ("BISCOTO PRESUNTO", "Snacks e Doces", "BISCOITO"),
            ("LEITE DE COCO", "Mercearia", "LEITE DE COCO"),
            ("LASANHA CONGELADA 4 QUEIJO", "Congelados", "LASANHA CONGELADA"),
        ]

        for descricao, categoria, palavra in casos:
            with self.subTest(descricao=descricao):
                resultado = classificar_produto_detalhado(descricao)

                self.assertEqual(resultado["categoria"], categoria)
                self.assertEqual(resultado["metodo"], "regra_prioridade")
                self.assertEqual(resultado["confianca"], "alta")
                self.assertEqual(resultado["palavra_chave"], palavra)
                self.assertEqual(resultado["status"], "automatico")
                self.assertIsNone(resultado["similaridade"])
                self.assertIsNone(resultado["margem"])

    def test_confianca_alta_similaridade(self):
        casos = [
            ("BWELL MAG 500MG 100 S", "Suplementos"),
            ("BWELL MAG 500MG 100S", "Suplementos"),
            ("NASOAR 30 ENVELO FRASC", "Farmácia"),
            ("NASOAR 30 ENVELO FRASCO", "Farmácia"),
            ("MACARAO DONA BENTA OVO", "Mercearia"),
            ("SABONTE REXONA ANTIBAC", "Higiene e Saúde"),
        ]

        for descricao, categoria in casos:
            with self.subTest(descricao=descricao):
                resultado = classificar_produto_detalhado(descricao)

                self.assertEqual(resultado["categoria"], categoria)
                self.assertEqual(resultado["categoria_sugerida"], categoria)
                self.assertEqual(resultado["metodo"], "similaridade")
                self.assertEqual(resultado["confianca"], "alta")
                self.assertEqual(resultado["status"], "automatico")
                self.assertGreaterEqual(resultado["similaridade"], 95.0)
                self.assertGreaterEqual(resultado["margem"], 10.0)
                self.assertIsNone(resultado["palavra_chave"])
                self.assertTrue(resultado["referencia"])

    def test_confianca_media(self):
        resultado = classificar_produto_detalhado(
            "MACARAO DONA BENTA"
        )

        self.assertEqual(resultado["categoria"], "Outros")
        self.assertEqual(resultado["categoria_sugerida"], "Mercearia")
        self.assertEqual(resultado["confianca"], "media")
        self.assertEqual(resultado["status"], "revisao")
        self.assertGreaterEqual(resultado["similaridade"], 85.0)
        self.assertLess(resultado["similaridade"], 95.0)
        self.assertGreaterEqual(resultado["margem"], 10.0)

    def test_confianca_baixa_ambiguidade(self):
        referencias = [
            {
                "categoria": "Mercearia",
                "descricao": "TESTE A",
                "descricao_normalizada": "TESTE A",
            },
            {
                "categoria": "Limpeza",
                "descricao": "TESTE B",
                "descricao_normalizada": "TESTE B",
            },
        ]

        with patch("similaridade.REFERENCIAS", referencias):
            with patch(
                "similaridade.calcular_similaridade",
                side_effect=[98.0, 95.0]
            ):
                resultado = classificar_produto_detalhado(
                    "PRODUTO TESTE"
                )

        self.assertEqual(resultado["categoria"], "Outros")
        self.assertEqual(resultado["categoria_sugerida"], "Mercearia")
        self.assertEqual(resultado["categoria_concorrente"], "Limpeza")
        self.assertEqual(resultado["confianca"], "baixa")
        self.assertEqual(resultado["status"], "ambiguo")
        self.assertEqual(resultado["similaridade"], 98.0)
        self.assertEqual(resultado["similaridade_concorrente"], 95.0)
        self.assertEqual(resultado["margem"], 3.0)

    def test_confianca_indeterminada(self):
        produtos = [
            "PRODUTO XYZ 500MG",
            "BWELL",
            "NASOAR",
            "BWELL MAG 500MG",
        ]

        for descricao in produtos:
            with self.subTest(descricao=descricao):
                resultado = classificar_produto_detalhado(descricao)

                self.assertEqual(resultado["categoria"], "Outros")
                self.assertEqual(resultado["confianca"], "indeterminada")
                self.assertEqual(resultado["status"], "nao_identificado")
                self.assertEqual(resultado["metodo"], "similaridade")
                self.assertIsNone(resultado["categoria_sugerida"])
                self.assertLess(resultado["similaridade"], 85.0)

    def test_descricoes_invalidas(self):
        for descricao in ["", None, "@@@", "   "]:
            with self.subTest(descricao=descricao):
                resultado = classificar_produto_detalhado(descricao)

                self.assertEqual(resultado["categoria"], "Outros")
                self.assertEqual(resultado["descricao_normalizada"], "")
                self.assertEqual(resultado["confianca"], "indeterminada")
                self.assertEqual(resultado["metodo"], "nao_identificado")
                self.assertEqual(resultado["status"], "nao_identificado")
                self.assertIsNone(resultado["similaridade"])
                self.assertIsNone(resultado["margem"])

    def test_compatibilidade_classificador(self):
        produtos = [
            "ARROZ KICALDO",
            "DIPIRONA 500MG",
            "BWELL MAG 500MG 100S",
            "NASOAR 30 ENVELO FRASC",
            "MACARAO DONA BENTA",
            "PRODUTO XYZ 500MG",
            "",
            None,
        ]

        for descricao in produtos:
            with self.subTest(descricao=descricao):
                detalhado = classificar_produto_detalhado(descricao)

                self.assertEqual(
                    classificar_produto(descricao),
                    detalhado["categoria"]
                )


if __name__ == "__main__":
    unittest.main()