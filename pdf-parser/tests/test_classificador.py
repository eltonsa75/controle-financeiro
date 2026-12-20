
import unittest

from classificador import (
    classificar_produto,
    contem_palavra_completa,
)


class TestClassificador(unittest.TestCase):

    def verificar_classificacoes(self, casos):
        for descricao, esperado in casos:
            with self.subTest(produto=descricao):
                self.assertEqual(
                    classificar_produto(descricao),
                    esperado
                )

    def test_produtos_referencia(self):
        casos = [
            ("BISC.CLUB SOCIAL PRESUNTO", "Snacks e Doces"),
            ("TOM.TRITURADO BULNEZ", "Mercearia"),
            ("TOMATE TRITURADO", "Mercearia"),
            ("AMAC.ROUPA AMACITEL", "Limpeza"),
            ("T.MANCHAS GEL VANISH", "Limpeza"),
            ("SALG.ELMA CHIPS", "Snacks e Doces"),
            ("PAO QJO MASSA LEVE", "Padaria"),
            ("P QJ DUDUXO 2KG COQ", "Padaria"),
            ("MAION.HELLMANNS", "Mercearia"),
            ("MARG.DORIANA", "Laticínios e Frios"),
            ("REQ.VIGOR TRAD", "Laticínios e Frios"),
            ("ACU.DEMER.ORG.NATIVE", "Mercearia"),
            ("ALHO FRITO", "Mercearia"),
            ("FAGOTTINI MASSA LEVE", "Mercearia"),
            ("CEREAL MAT.NESTLE", "Mercearia"),
            ("PASTA AMENDOIM", "Mercearia"),
            ("SALAME", "Laticínios e Frios"),
            ("OLEO MOTOR", "Automóvel"),
            ("PAPEL HIGIENICO", "Higiene e Saúde"),
            ("CAPSULA DE CAFE", "Mercearia"),
        ]

        self.verificar_classificacoes(casos)

    def test_automovel(self):
        casos = [
            ("OLEO MOTOR 5W30", "Automóvel"),
            ("PEDAGIO RODOVIA", "Automóvel"),
            ("MULTA DE TRANSITO", "Automóvel"),
            ("REVISAO VEICULAR", "Automóvel"),
            ("BATERIA AUTOMOTIVA MOURA", "Automóvel"),
            ("SHAMPOO AUTOMOTIVO", "Automóvel"),
        ]

        self.verificar_classificacoes(casos)

    def test_estacionamento(self):
        casos = [
            ("ESTACIONAMENTO SHOPPING", "Estacionamento"),
            ("ESTACIONAMENTO AEROPORTO", "Estacionamento"),
            ("ZONA AZUL", "Estacionamento"),
        ]

        self.verificar_classificacoes(casos)

    def test_novas_categorias(self):
        casos = [
            ("PILHA PANASON.PQL8P", "Utilidades"),
            ("SACOLA RET.ATACADAO", "Utilidades"),
            ("CHIN MASC HAV TOP AT", "Calçados"),
            ("PIZZA CONGELADA", "Congelados"),
            ("LASANHA CONGELADA 4 QUEIJOS", "Congelados"),
        ]

        self.verificar_classificacoes(casos)

    def test_conflitos_prioridade(self):
        casos = [
            ("OLEO SOJA SOYA", "Mercearia"),
            ("PAO DE QUEIJO CONGELADO", "Padaria"),
            ("SORV TENTAZIONE NOBR", "Snacks e Doces"),
            ("BEB.LAC.WHEY ITALAC", "Laticínios e Frios"),
            ("WHEY PROTEIN GROWTH", "Suplementos"),
            ("SH.INF.JOHNSON BABY", "Higiene e Saúde"),
            ("SUCO DE LARANJA", "Bebidas"),
            ("MOLHO DE ALHO", "Mercearia"),
            ("CHOCOLATE AO LEITE", "Snacks e Doces"),
            ("RACAO PEDIGREE", "Pet Shop"),
        ]

        self.verificar_classificacoes(casos)

    def test_molhos_industrializados(self):
        casos = [
            ("MOLHO DE ALHO", "Mercearia"),
            ("MOLHO DE CEBOLA", "Mercearia"),
            ("MOLHO DE LIMAO", "Mercearia"),
            ("MOLHO DE PIMENTA", "Mercearia"),
            ("MOLHO DE SALADA", "Mercearia"),
            ("MOLHO PARA SALADA", "Mercearia"),
            ("MOLHO SHOYU", "Mercearia"),
            ("MOLHO INGLES", "Mercearia"),
            ("MOLHO BARBECUE", "Mercearia"),
            ("MOLHO YAKISSOBA", "Mercearia"),
            ("TOMATE TRITURADO", "Mercearia"),
        ]

        self.verificar_classificacoes(casos)

    def test_hortifruti_natural(self):
        casos = [
            ("ALHO", "Hortifruti"),
            ("CEBOLA", "Hortifruti"),
            ("LIMAO", "Hortifruti"),
            ("TOMATE", "Hortifruti"),
        ]

        self.verificar_classificacoes(casos)

    def test_produtos_desconhecidos(self):
        casos = [
            ("PRODUTO XYZ", "Outros"),
            ("", "Outros"),
            ("   ", "Outros"),
            (None, "Outros"),
            ("123456789", "Outros"),
            ("@@@", "Outros"),
        ]

        self.verificar_classificacoes(casos)

    def test_normalizacao_integrada(self):
        casos = [
            ("  café  ", "Mercearia"),
            ("pão de queijo", "Padaria"),
            ("óleo de motor", "Automóvel"),
            ("papel higiênico", "Higiene e Saúde"),
            ("biscoito club social", "Snacks e Doces"),
            ("requeijão tradicional", "Laticínios e Frios"),
        ]

        self.verificar_classificacoes(casos)


    def test_palavras_completas(self):
        casos = [
            ("SAL REFINADO", "SAL", True),
            ("SALAME", "SAL", False),
            ("OLEO MOTOR", "OLEO", True),
            ("OLEOSO", "OLEO", False),
            ("PAO DE QUEIJO", "PAO DE QUEIJO", True),
            ("PAPEL HIGIENICO", "PAPEL", True),
            ("CAPSULA DE CAFE", "CAPS", False),
            ("", "SAL", False),
            ("SAL", "", False),
            (None, "SAL", False),
        ]

        for texto, palavra, esperado in casos:
            with self.subTest(texto=texto, palavra=palavra):
                self.assertEqual(
                    contem_palavra_completa(texto, palavra),
                    esperado
                )

    def test_regressoes_nota_wms(self):
        casos = [
            ("SAB.REXONA ANTIBAC", "Higiene e Saúde"),
            ("SAB REXONA", "Higiene e Saúde"),
            ("SABONETE REXONA", "Higiene e Saúde"),
            ("DESODORANTE REXONA", "Higiene e Saúde"),
            ("SAB LIQ DOVE", "Higiene e Saúde"),
            ("SAC INST.BIO 60X70", "Limpeza"),
            ("SAC INST BIO 60X70", "Limpeza"),
            ("SACO DE LIXO 60X70", "Limpeza"),
            ("SACO DE LIXO 100L", "Limpeza"),
            ("SACOLA RET.ATACADAO", "Utilidades"),
            ("SABAO EM PO OMO", "Limpeza"),
        ]

        self.verificar_classificacoes(casos)


    def test_regressoes_classificacao_inteligente(self):
        casos = [
            # 01 - Normalizacao de biscoitos
            ("BISCOTO PRESUNTO", "Snacks e Doces"),
            ("BISCOTO CHOCOLATE", "Snacks e Doces"),
            ("BISCOTO CLUB SOCIAL", "Snacks e Doces"),
            ("BISCOITO PRESUNTO", "Snacks e Doces"),
            ("BISC. PRESUNTO", "Snacks e Doces"),
            ("PRESUNTO PERDIGAO", "Laticínios e Frios"),

            # 02 - Leite de coco
            ("LEITE DE COCO", "Mercearia"),
            ("LEITE DE COCO SOCOCO", "Mercearia"),
            ("LEITE DE COCO INTEGRAL", "Mercearia"),
            ("LEITE INTEGRAL", "Laticínios e Frios"),
            ("LEITE ITALAC", "Laticínios e Frios"),
            ("AGUA DE COCO", "Bebidas"),
            ("CREME DE LEITE", "Laticínios e Frios"),
            ("LEITE CONDENSADO", "Laticínios e Frios"),

            # 03 - Refeicoes congeladas
            ("LASANHA CONGELADA 4 QUEIJO", "Congelados"),
            ("LASANHA CONGELADA PRESUNTO", "Congelados"),
            ("PIZZA CONGELADA MUSSARELA", "Congelados"),
            ("HAMBURGUER CONGELADO", "Congelados"),
            ("NUGGETS DE FRANGO", "Congelados"),
            ("PAO DE QUEIJO CONGELADO", "Padaria"),
            ("QUEIJO MUSSARELA", "Laticínios e Frios"),
            ("MACARRAO DONA BENTA", "Mercearia"),
            ("LASANHA CONGELADA MOLHO DE TOMATE", "Congelados"),
            ("REFEICAO CONGELADA ARROZ", "Congelados"),

            # 04 - Oleos automotivos e alimenticios
            ("OLEO PARA MOTOR", "Automóvel"),
            ("OLEO PARA MOTOR 5W30", "Automóvel"),
            ("OLEO MOTOR", "Automóvel"),
            ("OLEO DE MOTOR", "Automóvel"),
            ("OLEO AUTOMOTIVO", "Automóvel"),
            ("OLEO DE SOJA", "Mercearia"),
            ("OLEO SOJA VITALIV", "Mercearia"),
            ("OLEO DE GIRASSOL", "Mercearia"),
            ("FILTRO DE OLEO", "Automóvel"),
            ("OLEO DE COCO", "Mercearia"),
            ("AZEITE DE OLIVA", "Mercearia"),
            ("OLEO DE CANOLA", "Mercearia"),

            # 05 - Limpeza e higiene pessoal
            ("SABAO EM BARRA", "Limpeza"),
            ("SABAO EM BARRA YPE", "Limpeza"),
            ("SABAO EM BARRA NEUTRO", "Limpeza"),
            ("SABAO EM PO OMO", "Limpeza"),
            ("SABAO LIQUIDO", "Limpeza"),
            ("SABONETE EM BARRA", "Higiene e Saúde"),
            ("SABONETE REXONA", "Higiene e Saúde"),
            ("SABONETE LIQUIDO DOVE", "Higiene e Saúde"),
            ("SABONTE REXONA ANTIBAC", "Higiene e Saúde"),
            ("SAB LIQ DOVE", "Higiene e Saúde"),
            ("SAB REXONA", "Higiene e Saúde"),
            ("DETERGENTE YPE", "Limpeza"),
        ]

        for descricao, esperado in casos:
            with self.subTest(descricao=descricao):
                self.assertEqual(
                    classificar_produto(descricao),
                    esperado
                )



if __name__ == "__main__":
    unittest.main()
