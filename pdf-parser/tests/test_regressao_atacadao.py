
import unittest

from classificador import classificar_produto


class TestRegressaoAtacadao(unittest.TestCase):

    def test_classificacao_nota_atacadao(self):

        produtos = [
            ("PA.PAO FRANCES MARQUESPAN", "Padaria"),
            ("FEIJAO KICALDO CARIOCA T.1", "Mercearia"),
            ("FEIJAO KICALDO CARIOCA T.1", "Mercearia"),
            ("COLA INST.SUPER BONDER", "Utilidades"),
            ("FR.QJO.MUSSARELA PRESIDENT FAT", "Laticínios e Frios"),
            ("BISNAGUINHA PANCO", "Padaria"),
            ("BISNAGUINHA PANCO", "Padaria"),
            ("PAPEL HIG.PERSONAL VIP FTAQ L24P22", "Higiene e Saúde"),
            ("DESOD.BOM AR AERO LIMAO SICILIANO", "Limpeza"),
            ("DES.OLD SPICE AERO VIP PROM.", "Higiene e Saúde"),
            ("DESOD.SECAR AERO BAMBOO", "Limpeza"),
            ("SACOLA INSTITUCIONAL CINZA 60X70", "Utilidades"),
            ("HF.PESSEGO NACIONAL", "Hortifruti"),
            ("ARROZ KICALDO AGULHINHA T.1", "Mercearia"),
            ("RF.BOV.MOIDA CHULETAO CONG.", "Açougue"),
            ("RF.BOV.MOIDA CHULETAO CONG.", "Açougue"),
            ("HF.MIX FRUTAS SECAS FAZENDA", "Mercearia"),
        ]

        for descricao, categoria_esperada in produtos:
            with self.subTest(produto=descricao):

                categoria = classificar_produto(descricao)

                self.assertEqual(
                    categoria,
                    categoria_esperada,
                    f"Classificacao incorreta: {descricao}"
                )


if __name__ == "__main__":
    unittest.main()
