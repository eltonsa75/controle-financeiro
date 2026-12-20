
import re

from normalizador import normalizar_produto
from similaridade import classificar_por_similaridade


VERSAO_CLASSIFICADOR = "1.3.2"

# Níveis operacionais de confiança
CONFIANCA_ALTA = "alta"
CONFIANCA_MEDIA = "media"
CONFIANCA_BAIXA = "baixa"
CONFIANCA_INDETERMINADA = "indeterminada"

# Métodos de classificação
METODO_REGRA = "regra_prioridade"
METODO_SIMILARIDADE = "similaridade"
METODO_NAO_IDENTIFICADO = "nao_identificado"

# A ordem das regras determina a prioridade.
REGRAS_PRIORIDADE = [

    # 01 - Estacionamento
    ("Estacionamento", [
        "ESTACIONAMENTO",
        "ZONA AZUL",
        "VALET",
        "PARKING",
    ]),

    # 02 - Automóvel
    ("Automóvel", [
        "OLEO MOTOR",
        "OLEO DE MOTOR",
        "OLEO AUTOMOTIVO",
        "OLEO PARA MOTOR",
        "FILTRO DE OLEO",
        "FILTRO DE MOTOR",
        "BATERIA AUTOMOTIVA",
        "PASTILHA DE FREIO",
        "SHAMPOO AUTOMOTIVO",
        "REVISAO VEICULAR",
        "MANUTENCAO VEICULAR",
        "MULTA DE TRANSITO",
        "PEDAGIO",
        "PNEU",
        "GASOLINA",
        "ETANOL",
        "DIESEL",
        "IPVA",
        "LICENCIAMENTO VEICULAR",
        "SEGURO VEICULAR",
    ]),

    # 03 - Calçados
    ("Calçados", [
        "CHINELO",
        "CHINELOS",
        "TENIS",
        "SAPATO",
        "SAPATOS",
        "SANDALIA",
        "SANDALIAS",
    ]),

    # 04 - Higiene e Saúde
    ("Higiene e Saúde", [
        "PAPEL HIGIENICO",
        "CREME DENTAL",
        "ESCOVA DENTAL",
        "SABONETE",
        "SHAMPOO",
        "CONDICIONADOR",
        "DESODORANTE",
        "FIO DENTAL",
        "ABSORVENTE",
        "FRALDA",
        "DESODORANTE OLD SPICE",
    ]),


    # 05 - Limpeza
    ("Limpeza", [
        "AMACIANTE",
        "TIRA MANCHAS",
        "DETERGENTE",
        "DESINFETANTE",
        "LIMPADOR",
        "AGUA SANITARIA",
        "SABAO EM PO",
        "SABAO LIQUIDO",
        "SABAO EM BARRA",
        "ESPONJA",
        "SACO DE LIXO",
        "LUSTRA MOVEIS",
        "DESODORIZADOR BOM AR",
        "DESODORIZADOR SECAR",
        "DESODORIZADOR DE AMBIENTE",
        "ODORIZADOR DE AMBIENTE",
    ]),


    # 06 - Padaria
    ("Padaria", [
        "PAO DE QUEIJO",
        "PAO FRANCES",
        "PAO DE FORMA",
        "PAO FORMA",
        "PAO INTEGRAL",
        "BISNAGUINHA",
        "BISNAGUITO",
        "CROISSANT",
        "TORRADA",
        "ROCAMBOLE",
    ]),

    # 07 - Snacks e Doces
    ("Snacks e Doces", [
        "BISCOITO",
        "BOLACHA",
        "CRACKER",
        "SALGADINHO",
        "CHOCOLATE",
        "BOMBOM",
        "TRUFA",
        "TRUFAS",
        "SORVETE",
        "PICOLE",
        "DORITOS",
        "CHIPS",
        "GOMA DE MASCAR",
    ]),


    # 07.1 - Congelados: refeições específicas
    ("Congelados", [
        "PIZZA CONGELADA",
        "LASANHA CONGELADA",
        "HAMBURGUER CONGELADO",
        "REFEICAO CONGELADA",
        "NUGGETS",
    ]),


    # 08 - Mercearia: produtos específicos
    ("Mercearia", [
        "LEITE DE COCO",
        "TOMATE TRITURADO",
        "MOLHO DE TOMATE",
        "EXTRATO DE TOMATE",
        "ALHO FRITO",
        "ALHO TRITURADO",
        "ALHO RAINHA TRITUR",
        "PASTA DE AMENDOIM",
        "PASTA AMENDOIM",
        "CEREAL MATINAL",
        "CEREAL MAT",
        "CAPSULA DE CAFE",
        "CAPSULAS DE CAFE",
        "MACARRAO",
        "RAVIOLI",
        "RAVIOLLI",
        "FAGOTTINI",
        "MAIONESE",
        "GOMA MANDIOCA",
        "MOLHO DE ALHO",
        "MOLHO DE PIMENTA",
        "MOLHO DE CEBOLA",
        "MOLHO DE LIMAO",
        "MOLHO DE SALADA",
        "MOLHO PARA SALADA",
        "MOLHO SHOYU",
        "MOLHO INGLES",
        "MOLHO BARBECUE",
        "MOLHO YAKISSOBA",
        "FARINHA DE MANDIOCA",
        "FARINHA MANDIOCA",
        "MOSTARDA",
        "SUCRILHOS",
    ]),

    # 09 - Laticínios e Frios
    ("Laticínios e Frios", [
        "BEBIDA LACTEA",
        "BEB LAC",
        "LEITE FERMENTADO",
        "CREME DE LEITE",
        "CREME DE RICOTA",
        "REQUEIJAO",
        "MARGARINA",
        "MANTEIGA",
        "MUSSARELA",
        "MUC A RELA",
        "QUEIJO",
        "IOGURTE",
        "PRESUNTO",
        "APRESUNTADO",
        "SALAME",
        "MORTADELA",
        "RICOTA",
        "LEITE",
    ]),

    # 10 - Suplementos
    ("Suplementos", [
        "WHEY PROTEIN",
        "WHEY",
        "CREATINA",
        "GLUTAMINA",
        "PRE TREINO",
        "BCAA",
        "OMEGA 3",
        "COENZIMA Q10",
        "CREATINA",
    ]),

       # 10.1 - Açougue
    ("Açougue", [
        "CARNE BOVINA",
        "CARNE MOIDA",
        "CARNE SUINA",
        "CARNE DE FRANGO",
        "BOV MOIDA",
        "BIFE BOVINO",
        "FILE MIGNON",
        "PICANHA",
        "ALCATRA",
        "PATINHO",
        "ACEM",
        "CONTRA FILE",
        "BACON",
        "LINGUICA CALABRESA",
        "LINGUICA TIPO CALABRESA",
    ]),


    # 11 - Congelados: produtos gerais
    ("Congelados", [
        "CONGELADO",
        "CONGELADA",
        "CONGELADOS",
    ]),


    # 12 - Utilidades
    ("Utilidades", [
        "PILHA",
        "PILHAS",
        "BATERIA ALCALINA",
        "SACOLA REUTILIZAVEL",
        "SACOLA RET",
        "LAMPADA",
        "EXTENSAO ELETRICA",
        "UTENSILIO",
        "PANELA",
        "TALHER",
        "COLA INSTANTANEA",
        "SUPER BONDER",
        "SACOLA INSTITUCIONAL",
        "SACOLA ASSAI",
    ]),

    # 13 - Bebidas
    ("Bebidas", [
        "REFRIGERANTE",
        "AGUA MINERAL",
        "AGUA DE COCO",
        "AGUA COCO",
        "SUCO",
        "CERVEJA",
        "VINHO",
        "ENERGETICO",
        "ISOTONICO",
    ]),

    # 14 - Pet Shop
    ("Pet Shop", [
        "RACAO",
        "AREIA SANITARIA",
        "PETISCO CANINO",
        "PETISCO FELINO",
    ]),

    # 15 - Farmácia
    ("Farmácia", [
        "MEDICAMENTO",
        "ANALGESICO",
        "ANTIBIOTICO",
        "ANTITERMICO",
        "DIPIRONA",
        "PARACETAMOL",
        "IBUPROFENO",
    ]),

    # 16 - Hortifruti
    ("Hortifruti", [
        "BANANA",
        "MACA",
        "MAMAO",
        "ABACATE",
        "LARANJA",
        "LIMAO",
        "MELANCIA",
        "MELAO",
        "BATATA",
        "CEBOLA",
        "ALHO",
        "TOMATE",
        "CENOURA",
        "ABOBORA",
        "PEPINO",
        "REPOLHO",
        "ALFACE",
        "MANDIOCA",
        "PESSEGO",
        "UVA",
        "KIWI",
        "ABOBRINHA",
        "SALSA",
        "CEBOLINHA",
    ]),

    # 17 - Mercearia: produtos gerais
    ("Mercearia", [
        "ARROZ",
        "FEIJAO",
        "ACUCAR",
        "CAFE",
        "OLEO DE SOJA",
        "OLEO SOJA",
        "OLEO",
        "AZEITE",
        "AZEITONA",
        "FARINHA",
        "AVEIA",
        "SAL",
        "MOLHO",
        "TEMPERO",
        "SARDINHA",
        "ATUM",
        "GELEIA",
        "CHA",
        "CEREAL",
        "MIX FRUTAS SECAS",
        "FRUTAS SECAS",
    ]),

    # 18 - Roupas
    ("Roupas", [
        "CAMISETA",
        "CAMISA",
        "CALCA",
        "BERMUDA",
        "MEIA",
        "VESTIDO",
    ]),

    # 19 - Educação
    ("Educação", [
        "MENSALIDADE ESCOLAR",
        "MATERIAL ESCOLAR",
        "CURSO",
        "CADERNO",
    ]),

    # 20 - Lazer
    ("Lazer", [
        "CINEMA",
        "TEATRO",
        "SHOW MUSICAL",
        "PARQUE DE DIVERSOES",
    ]),
]


def contem_palavra_completa(texto: str, palavra: str) -> bool:
    """
    Verifica palavras ou expressões completas,
    evitando correspondências parciais indevidas.
    """
    if not texto or not palavra:
        return False

    padrao = r"\b" + re.escape(palavra) + r"\b"

    return re.search(padrao, texto) is not None



def classificar_produto_detalhado(descricao: str) -> dict:
    """
    Classifica o produto e retorna informações detalhadas
    sobre o método, confiança e justificativa da decisão.
    """

    descricao_normalizada = (
        normalizar_produto(descricao) if descricao else ""
    )

    # 01 - Estrutura padrão do resultado
    resultado = {
        "categoria": "Outros",
        "categoria_sugerida": None,
        "descricao_normalizada": descricao_normalizada,
        "metodo": METODO_NAO_IDENTIFICADO,
        "confianca": CONFIANCA_INDETERMINADA,
        "similaridade": None,
        "margem": None,
        "referencia": None,
        "palavra_chave": None,
        "categoria_concorrente": None,
        "similaridade_concorrente": None,
        "status": "nao_identificado",
        "justificativa": "",
        "versao_classificador": VERSAO_CLASSIFICADOR,
    }

    # 02 - Validação da descrição
    if not descricao_normalizada:
        resultado["justificativa"] = (
            "Descrição vazia ou inválida."
        )

        return resultado

    # 03 - Classificação por regras de prioridade
    for categoria, palavras_chave in REGRAS_PRIORIDADE:
        for palavra in palavras_chave:

            if contem_palavra_completa(
                descricao_normalizada,
                palavra
            ):
                resultado.update({
                    "categoria": categoria,
                    "metodo": METODO_REGRA,
                    "confianca": CONFIANCA_ALTA,
                    "palavra_chave": palavra,
                    "status": "automatico",
                    "justificativa": (
                        f"Regra de prioridade identificada: {palavra}."
                    ),
                })

                return resultado

    # 04 - Classificação por similaridade
    similaridade = classificar_por_similaridade(descricao)

    resultado.update({
        "categoria_sugerida": similaridade["categoria_sugerida"],
        "metodo": METODO_SIMILARIDADE,
        "similaridade": similaridade["similaridade"],
        "margem": similaridade["margem"],
        "referencia": similaridade["referencia"],
        "categoria_concorrente": (
            similaridade["categoria_concorrente"]
        ),
        "similaridade_concorrente": (
            similaridade["similaridade_concorrente"]
        ),
        "status": similaridade["status"],
    })

    # 05 - Definição do nível de confiança
    status = similaridade["status"]

    if status == "automatico":

        resultado["categoria"] = similaridade["categoria"]
        resultado["confianca"] = CONFIANCA_ALTA
        resultado["justificativa"] = (
            "Similaridade e margem atendem aos "
            "critérios de classificação automática."
        )

    elif status == "revisao":

        resultado["confianca"] = CONFIANCA_MEDIA
        resultado["justificativa"] = (
            "Categoria sugerida requer revisão."
        )

    elif status == "ambiguo":

        resultado["confianca"] = CONFIANCA_BAIXA
        resultado["justificativa"] = (
            "Margem insuficiente entre as "
            "categorias concorrentes."
        )

    else:

        resultado["confianca"] = CONFIANCA_INDETERMINADA
        resultado["justificativa"] = (
            "Nenhuma referência atingiu os "
            "critérios mínimos de classificação."
        )

    return resultado


def classificar_produto(descricao: str) -> str:
    """
    Mantém a compatibilidade com a integração existente,
    retornando somente a categoria final.
    """

    resultado = classificar_produto_detalhado(descricao)

    return resultado["categoria"]
