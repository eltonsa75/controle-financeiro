
import unittest

from unidades import (
    MAPA_UNIDADES,
    normalizar_unidade,
    extrair_unidade
)


class TestUnidades(unittest.TestCase):

    def test_unidades_comerciais(self):
        unidades = {
            "UN": "un",
            "UN9": "un",
            "UND": "un",
            "UND9": "un",
            "UNID": "un",
            "KG": "kg",
            "KG9": "kg",
            "G": "g",
            "GR": "g",
            "L": "lt",
            "LT": "lt",
            "ML": "ml",
            "PC": "pc",
            "PÇ": "pc",
            "CX": "cx",
            "CXA1": "cx",
            "PCT": "pct",
            "PCT9": "pct",
            "PTE": "un",
            "PTE9": "un",
            "LTA9": "un",
            "FRC9": "un",
            "DZ": "dz",
        }

        for original, esperado in unidades.items():
            with self.subTest(unidade=original):
                self.assertEqual(
                    normalizar_unidade(original),
                    esperado
                )

    def test_maiusculas_minusculas(self):
        self.assertEqual(normalizar_unidade("kg"), "kg")
        self.assertEqual(normalizar_unidade("pte9"), "un")
        self.assertEqual(normalizar_unidade("pÇ"), "pc")

    def test_espacos(self):
        self.assertEqual(normalizar_unidade(" KG "), "kg")
        self.assertEqual(normalizar_unidade(" PTE9 "), "un")

    def test_unidades_desconhecidas(self):
        self.assertIsNone(normalizar_unidade("XYZ"))
        self.assertIsNone(normalizar_unidade("ABC9"))
        self.assertIsNone(normalizar_unidade("KG99"))

    def test_valores_vazios(self):
        self.assertIsNone(normalizar_unidade(None))
        self.assertIsNone(normalizar_unidade(""))
        self.assertIsNone(normalizar_unidade("   "))

    def test_extrair_unidade(self):
        self.assertEqual(
            extrair_unidade("Qtde.: 0,588 UN: KG9"),
            ("KG9", "kg")
        )

        self.assertEqual(
            extrair_unidade("Qtde.: 1 UN: PCT9"),
            ("PCT9", "pct")
        )

    def test_regressao_pte9_atacadao(self):
        self.assertEqual(
            extrair_unidade(
                "Qtde.: 1 UN: PTE9 Vl. Unit.: 21,90"
            ),
            ("PTE9", "un")
        )

    def test_extrair_unidade_desconhecida(self):
        self.assertEqual(
            extrair_unidade("Qtde.: 1 UN: XYZ"),
            ("XYZ", None)
        )

    def test_extrair_sem_unidade(self):
        self.assertEqual(
            extrair_unidade("Qtde.: 1 Vl. Unit.: 10,00"),
            (None, None)
        )

        self.assertEqual(
            extrair_unidade(""),
            (None, None)
        )

    def test_compatibilidade_backend(self):
        unidades_permitidas = {
            "un", "kg", "g", "lt", "ml",
            "pc", "cx", "pct", "dz"
        }

        self.assertEqual(
            set(MAPA_UNIDADES.values()),
            unidades_permitidas
        )

    def test_regressao_bdj9_atacadao(self):
        linha = "Qtde.: 1 UN: BDJ9 Vl. Unit.: 12,90"

        unidade_original, unidade = extrair_unidade(linha)

        self.assertEqual(unidade_original, "BDJ9")
        self.assertEqual(unidade, "un")

    def test_normalizar_unidade_am(self):
        self.assertEqual(normalizar_unidade("AM"), "un")

    def test_extrair_unidade_am(self):
        linha = "Qtde.:1 UN: Am Vl. Unit.: 19,9"

        unidade_original, unidade = extrair_unidade(linha)

        self.assertEqual(unidade_original, "AM")
        self.assertEqual(unidade, "un")


if __name__ == "__main__":
    unittest.main()
