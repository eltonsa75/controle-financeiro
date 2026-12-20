import unittest
from classificador import classificar_produto


class TestRegressaoNota7(unittest.TestCase):

    def test_classificacao_nova_nota(self):
        produtos = [
            ("BACON PDC D.FRIMESA", "Açougue"),
            ("HF.UVA THOMPSON BDJ", "Hortifruti"),
            ("LING.T.CALAB.CERATTI", "Açougue"),
            ("ROCAMBOLE MILLA", "Padaria"),
            ("KIWI", "Hortifruti"),
            ("S.INTEGRALMED CREAT.", "Suplementos"),
            ("BEB.LAC.WHEY ITALAC", "Laticínios e Frios"),
            ("BOV.MOIDA CHULETAO", "Açougue"),
        ]

        for descricao, categoria_esperada in produtos:
            with self.subTest(produto=descricao):
                self.assertEqual(
                    classificar_produto(descricao),
                    categoria_esperada
                )

    def test_prioridade_farinha_mandioca(self):
        produtos = [
            ("FARINHA MAND.YOKI", "Mercearia"),
            ("FARINHA DE MANDIOCA", "Mercearia"),
            ("FARINHA MANDIOCA", "Mercearia"),
            ("MANDIOCA", "Hortifruti"),
            ("MANDIOCA FRESCA", "Hortifruti"),
        ]

        for descricao, categoria_esperada in produtos:
            with self.subTest(produto=descricao):
                self.assertEqual(
                    classificar_produto(descricao),
                    categoria_esperada
            )


if __name__ == "__main__":
    unittest.main()