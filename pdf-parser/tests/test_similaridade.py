
import unittest

from collections import Counter
from unittest.mock import patch

import similaridade as s

from referencias import obter_referencias
from classificador import classificar_produto


class TestSimilaridade(unittest.TestCase):

    # 01 - Integridade da base de referencias
    def test_integridade_referencias(self):
        referencias = obter_referencias()

        self.assertGreater(len(referencias), 0)

        descricoes = []

        for referencia in referencias:
            self.assertTrue(referencia["descricao"])
            self.assertTrue(
                referencia["descricao_normalizada"]
            )
            self.assertTrue(referencia["categoria"])

            self.assertNotEqual(
                referencia["categoria"],
                "Outros"
            )

            descricoes.append(
                referencia["descricao_normalizada"]
            )

        duplicidades = {
            descricao: quantidade
            for descricao, quantidade
            in Counter(descricoes).items()
            if quantidade > 1
        }

        self.assertEqual(duplicidades, {})

    # 02 - Comparacao textual
    def test_calcular_similaridade(self):
        casos = [
            ("CAFE", "CAFE", 100.0),
            ("CAFE 3 CORACOES", "3 CORACOES CAFE", 100.0),
            ("", "CAFE", 0.0),
            ("CAFE", "", 0.0),
            (None, "CAFE", 0.0),
        ]

        for descricao, referencia, esperado in casos:
            with self.subTest(descricao=descricao):
                self.assertAlmostEqual(
                    s.calcular_similaridade(
                        descricao,
                        referencia
                    ),
                    esperado,
                    places=2
                )

    # 03 - Classificacao automatica
    def test_classificacao_automatica(self):
        casos = [
            ("MACARAO DONA BENTA OVO", "Mercearia"),
            ("BISCOITO CLUB SOCAL", "Snacks e Doces"),
            ("3 CORACOES CAFE", "Mercearia"),
            ("SABONTE REXONA ANTIBAC", "Higiene e Saúde"),
            ("DETERGENTE EM PO OMO", "Limpeza"),
            ("ARROZ KICALD", "Mercearia"),
        ]

        for descricao, esperado in casos:
            with self.subTest(descricao=descricao):
                resultado = s.classificar_por_similaridade(
                    descricao
                )

                self.assertEqual(
                    resultado["categoria"],
                    esperado
                )

                self.assertEqual(
                    resultado["status"],
                    "automatico"
                )

                self.assertGreaterEqual(
                    resultado["similaridade"],
                    s.LIMITE_AUTOMATICO
                )

                self.assertGreaterEqual(
                    resultado["margem"],
                    s.MARGEM_MINIMA
                )

    # 04 - Produtos que precisam de revisao
    def test_classificacao_revisao(self):
        casos = [
            ("MUSSARELA TIROLES", "Laticínios e Frios"),
            ("MACARAO DONA BENTA", "Mercearia"),
        ]

        for descricao, esperado in casos:
            with self.subTest(descricao=descricao):
                resultado = s.classificar_por_similaridade(
                    descricao
                )

                self.assertEqual(
                    resultado["categoria"],
                    "Outros"
                )

                self.assertEqual(
                    resultado["categoria_sugerida"],
                    esperado
                )

                self.assertEqual(
                    resultado["status"],
                    "revisao"
                )

    # 05 - Produtos desconhecidos
    def test_produtos_desconhecidos(self):
        casos = [
            "PRODUTO XYZ",
            "OLEO SOJA MOTOR",
            "CAFE MOTOR",
            "CREME DENTAL LEITE",
            "SABAO REXONA",
            "BISCOITO PRESUNTO",
            "OLEO MOTOR",
        ]

        for descricao in casos:
            with self.subTest(descricao=descricao):
                resultado = s.classificar_por_similaridade(
                    descricao
                )

                self.assertEqual(
                    resultado["categoria"],
                    "Outros"
                )

                self.assertEqual(
                    resultado["status"],
                    "nao_identificado"
                )

                self.assertIsNone(
                    resultado["categoria_sugerida"]
                )

    # 06 - Valores vazios e nulos
    def test_valores_vazios(self):
        casos = [
            "",
            None,
            "   ",
            "@@@",
        ]

        for descricao in casos:
            with self.subTest(descricao=descricao):
                resultado = s.classificar_por_similaridade(
                    descricao
                )

                self.assertEqual(
                    resultado,
                    s.resultado_vazio()
                )

    # 07 - Limites e ambiguidades
    def test_limites_e_ambiguidades(self):
        casos = [
            (98, 95, "ambiguo"),
            (95, 85, "automatico"),
            (95, 86, "ambiguo"),
            (94, 80, "revisao"),
            (85, 75, "revisao"),
            (85, 76, "ambiguo"),
            (84.99, 60, "nao_identificado"),
            (100, 100, "ambiguo"),
        ]

        referencias = [
            {
                "descricao": "REF A",
                "descricao_normalizada": "REF A",
                "categoria": "Mercearia",
            },
            {
                "descricao": "REF B",
                "descricao_normalizada": "REF B",
                "categoria": "Limpeza",
            },
        ]

        with patch.object(s, "REFERENCIAS", referencias):

            for melhor, concorrente, esperado in casos:

                with self.subTest(
                    melhor=melhor,
                    concorrente=concorrente
                ):

                    with patch.object(
                        s,
                        "calcular_similaridade",
                        side_effect=[melhor, concorrente]
                    ):
                        resultado = (
                            s.classificar_por_similaridade(
                                "PRODUTO TESTE"
                            )
                        )

                        self.assertEqual(
                            resultado["status"],
                            esperado
                        )

                        categoria_esperada = (
                            "Mercearia"
                            if esperado == "automatico"
                            else "Outros"
                        )

                        self.assertEqual(
                            resultado["categoria"],
                            categoria_esperada
                        )

                        self.assertAlmostEqual(
                            resultado["margem"],
                            melhor - concorrente,
                            places=2
                        )

    # 08 - Referencias da mesma categoria
    def test_referencias_mesma_categoria(self):
        referencias = [
            {
                "descricao": "REF A",
                "descricao_normalizada": "REF A",
                "categoria": "Mercearia",
            },
            {
                "descricao": "REF B",
                "descricao_normalizada": "REF B",
                "categoria": "Mercearia",
            },
            {
                "descricao": "REF C",
                "descricao_normalizada": "REF C",
                "categoria": "Limpeza",
            },
        ]

        with patch.object(s, "REFERENCIAS", referencias):
            with patch.object(
                s,
                "calcular_similaridade",
                side_effect=[98, 97, 70]
            ):
                resultado = s.classificar_por_similaridade(
                    "PRODUTO TESTE"
                )

        self.assertEqual(
            resultado["categoria"],
            "Mercearia"
        )

        self.assertEqual(
            resultado["status"],
            "automatico"
        )

        self.assertEqual(
            resultado["categoria_concorrente"],
            "Limpeza"
        )

        self.assertEqual(resultado["margem"], 28.0)

    # 09 - Base de referencias vazia
    def test_base_referencias_vazia(self):
        with patch.object(s, "REFERENCIAS", []):
            resultado = s.classificar_por_similaridade(
                "ARROZ KICALDO"
            )

        self.assertEqual(
            resultado,
            s.resultado_vazio()
        )

    # 10 - Preservacao das regras de prioridade
    def test_preservar_regras_prioridade(self):
        casos = [
            ("BISCOITO PRESUNTO", "Snacks e Doces"),
            ("OLEO MOTOR", "Automóvel"),
            ("SHAMPOO AUTOMOTIVO", "Automóvel"),
            ("MUSSARELA TIROLES", "Laticínios e Frios"),
            ("SAC INST.BIO 60X70", "Limpeza"),
            ("PAO DE QUEIJO", "Padaria"),
        ]

        with patch(
            "classificador.classificar_por_similaridade"
        ) as similaridade_mock:

            for descricao, esperado in casos:
                with self.subTest(descricao=descricao):
                    self.assertEqual(
                        classificar_produto(descricao),
                        esperado
                    )

            similaridade_mock.assert_not_called()

    # 11 - Integracao dos classificadores
    def test_integracao_classificadores(self):
        casos = [
            ("MACARAO DONA BENTA OVO", "Mercearia"),
            ("SABONTE REXONA ANTIBAC", "Higiene e Saúde"),
            ("MACARAO DONA BENTA", "Outros"),
            ("BISCOITO CLUB SOCAL", "Snacks e Doces"),
            ("MUSSARELA TIROLES", "Laticínios e Frios"),
            ("BISCOITO PRESUNTO", "Snacks e Doces"),
            ("OLEO MOTOR", "Automóvel"),
            ("SHAMPOO AUTOMOTIVO", "Automóvel"),
            ("SAC INST.BIO 60X70", "Limpeza"),
            ("PRODUTO XYZ", "Outros"),
            ("", "Outros"),
            (None, "Outros"),
        ]

        for descricao, esperado in casos:
            with self.subTest(descricao=descricao):
                self.assertEqual(
                    classificar_produto(descricao),
                    esperado
                )

    def test_regressoes_nota_raidrogasil(self):
        from similaridade import classificar_por_similaridade

        casos = [
                ("BWELL MAG 500MG 100'S", "Suplementos"),
                ("BWELL MAG 500MG 100 S", "Suplementos"),
                ("BWELL MAG 500MG 100S", "Suplementos"),
                ("BWELL MAG 500MG", "Outros"),
                ("NASOAR 30 ENVELO FRASC", "Farmácia"),
                ("NASOAR 30 ENVELO FRASCO", "Farmácia"),
                ("NASOAR", "Outros"),
                ("BWELL", "Outros"),
                ("MAG 500MG", "Outros"),
                ("DIPIRONA 500MG", "Farmácia"),
                ("PARACETAMOL 500MG", "Farmácia"),
                ("CREATINA 300G", "Suplementos"),
                ("WHEY PROTEIN", "Suplementos"),
                ("SABONETE DOVE", "Higiene e Saúde"),
                ("SHAMPOO INFANTIL", "Higiene e Saúde"),
                ("SACO DE LIXO 60X70", "Limpeza"),
                ("PRODUTO XYZ 500MG", "Outros"),
            ]

        for descricao, esperado in casos:
            with self.subTest(produto=descricao):
                self.assertEqual(
                    classificar_produto(descricao),
                    esperado
                )

        casos_similaridade = [
            ("BWELL MAG 500MG 100'S", "Suplementos"),
            ("BWELL MAG 500MG 100S", "Suplementos"),
            ("NASOAR 30 ENVELO FRASC", "Farmácia"),
            ("NASOAR 30 ENVELO FRASCO", "Farmácia"),
        ]

        for descricao, esperado in casos_similaridade:
            with self.subTest(similaridade=descricao):
                resultado = classificar_por_similaridade(
                    descricao
                )

                self.assertEqual(
                    resultado["categoria"], esperado
                )

                self.assertEqual(
                    resultado["status"], "automatico"
                )

                self.assertGreaterEqual(
                    resultado["similaridade"], 95.0
                )

                self.assertGreaterEqual(
                    resultado["margem"], 10.0
                )


if __name__ == "__main__":
    unittest.main()
