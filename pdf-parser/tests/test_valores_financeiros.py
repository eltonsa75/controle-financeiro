import unittest

from main import extrair_valor_total_item


class TestValoresFinanceiros(unittest.TestCase):

    def test_preservar_total_fiscal_cebola(self):

        linha = (
            "Qtde.:0,925 UN: KG "
            "Vl. Unit.: 8,99 Vl. Total: 8,31"
        )

        resultado = extrair_valor_total_item(
            linha, 0.925, 8.99
        )

        self.assertEqual(resultado, 8.31)

    def test_preservar_total_fiscal_banana(self):

        linha = (
            "Qtde.:1,830 UN: KG "
            "Vl. Unit.: 9,90 Vl. Total: 18,11"
        )

        resultado = extrair_valor_total_item(
            linha, 1.830, 9.90
        )

        self.assertEqual(resultado, 18.11)

    def test_total_com_separador_milhar(self):

        resultado = extrair_valor_total_item(
            "Vl. Total: 1.234,56",
            1,
            1234.56
        )

        self.assertEqual(resultado, 1234.56)

    def test_calculo_sem_total_fiscal(self):

        resultado = extrair_valor_total_item(
            "Qtde.:0,840 UN: KG Vl. Unit.: 3,99",
            0.840,
            3.99
        )

        self.assertEqual(resultado, 3.35)

    def test_total_fiscal_formato_sefaz_cebola(self):

        linha = "Qtde.:0,925 UN: Kg Vl. Unit.: 8,99 8,31"

        self.assertEqual(
            extrair_valor_total_item(linha, 0.925, 8.99),
            8.31
        )

    def test_total_fiscal_formato_sefaz_banana(self):

        linha = "Qtde.:1,83 UN: Kg Vl. Unit.: 9,9 18,11"

        self.assertEqual(
            extrair_valor_total_item(linha, 1.83, 9.9),
            18.11
        )

if __name__ == "__main__":
    unittest.main()