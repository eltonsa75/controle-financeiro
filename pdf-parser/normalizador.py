
# ============================================================
# COMPRAS INTELIGENTES
# CI-023 - Normalização de produtos
# ============================================================

import re
import unicodedata


# Dicionário de abreviações comerciais
ABREVIACOES = {
    "ACU DEMER": "ACUCAR DEMERARA",
    "ACUC": "ACUCAR",
    "MAION": "MAIONESE",
    "MARG": "MARGARINA",
    "REQ": "REQUEIJAO",
    "SH INF": "SHAMPOO INFANTIL",
    "LIMP": "LIMPADOR",
    "SARD": "SARDINHA",
    "CHIN MASC": "CHINELO MASCULINO",
    "REPOLHO BCO": "REPOLHO BRANCO",
    "SORV": "SORVETE",
    "ORG": "ORGANICO",
    "TRAD": "TRADICIONAL",
    "AMAC ROUPA": "AMACIANTE DE ROUPA",
    "T MANCHAS": "TIRA MANCHAS",
    "TOM TRITURADO": "TOMATE TRITURADO",
    "DET PO": "DETERGENTE EM PO",
    "CR DENTAL": "CREME DENTAL",
    "CR D": "CREME DENTAL",
    "CR LEITE": "CREME DE LEITE",
    "SAB LIQ": "SABONETE LIQUIDO",
    "MUSS": "MUSSARELA",
    "BISC": "BISCOITO",
    "BISCOTO": "BISCOITO",
    "SALG": "SALGADINHO",
    "MAC INST": "MACARRAO INSTANTANEO",
    "MAC D BENTA": "MACARRAO DONA BENTA",
    "PAO QJO": "PAO DE QUEIJO",
    "P QJ": "PAO DE QUEIJO",
    "DESINF": "DESINFETANTE",
    "IOG": "IOGURTE",
    "QJO": "QUEIJO",
    "QJOS": "QUEIJOS",
    "REF SPRITE": "REFRIGERANTE SPRITE",
    "SAB REXONA": "SABONETE REXONA",
    "SAC INST BIO": "SACO DE LIXO",
        # CI-023 - Nota fiscal Atacadao
    "PAPEL HIG": "PAPEL HIGIENICO",
    "COLA INST": "COLA INSTANTANEA",
    "DES OLD SPICE": "DESODORANTE OLD SPICE",
    "DESOD BOM AR": "DESODORIZADOR BOM AR",
    "DESOD SECAR": "DESODORIZADOR SECAR",
    "BOV MOIDA": "CARNE BOVINA MOIDA",
    "AERO": "AEROSSOL",
    # CI-023 - Regressão Nova Nota 7
    "FARINHA MAND": "FARINHA DE MANDIOCA",
    "ACUC C ORGAN": "ACUCAR CRISTAL ORGANICO",
    "CEREAL MAT": "CEREAL MATINAL",
    "LING T CALAB": "LINGUICA TIPO CALABRESA",
    "CREAT": "CREATINA",
    "BEB LAC": "BEBIDA LACTEA",
    "ARROZ KICALDO AG": "ARROZ KICALDO AGULHINHA",
        # CI-023 - Regressao Nova Nota 8
    "BISNAG": "BISNAGUINHA",
    "C CRA VITARELLA": "CREAM CRACKER VITARELLA",
    "LTE PIRACANJ": "LEITE PIRACANJUBA",
    "BEB ITALAC": "BEBIDA LACTEA ITALAC",
    "SAC ASSAI": "SACOLA ASSAI",
    "CLUB ORIG": "BISCOITO CLUB ORIGINAL",
    "SUCR": "SUCRILHOS",
    "MN HELLM": "MAIONESE HELLMANNS",
    "CAF BR POUCH": "CAFE BR POUCH",
    "AC DEMER": "ACUCAR DEMERARA",
    "CAPS ESPR BRAS": "CAPSULAS DE CAFE ESPRESSO BRAS",
    "CAPS 3COR": "CAPSULAS DE CAFE 3CORACOES",
    "MOST CEPERA": "MOSTARDA CEPERA",
    "M TOM QUERO": "MOLHO DE TOMATE QUERO",
    "ABOBR ITALIANA": "ABOBRINHA ITALIANA",
    "QJ MUSS": "QUEIJO MUSSARELA",


}


def remover_acentos(texto: str) -> str:
    """Remove acentos utilizando normalização Unicode."""

    if not texto:
        return ""

    return "".join(
        caractere
        for caractere in unicodedata.normalize("NFD", texto)
        if unicodedata.category(caractere) != "Mn"
    )



def normalizar_texto(texto: str) -> str:
    """Padroniza caracteres e preserva separadores decimais."""

    if not texto:
        return ""

    texto = remover_acentos(texto)
    texto = texto.upper()

    # Padroniza vírgulas entre números para ponto.
    texto = re.sub(r"(?<=\d),(?=\d)", ".", texto)

    # Preserva pontos somente quando estiverem entre números.
    texto = re.sub(r"(?<!\d)\.|\.(?!\d)", " ", texto)

    # Substitui as demais pontuações por espaços.
    texto = re.sub(r"[^A-Z0-9.\s]", " ", texto)

    # Remove espaços duplicados.
    texto = re.sub(r"\s+", " ", texto)

    return texto.strip()



def expandir_abreviacoes(texto: str) -> str:
    """Expande abreviações respeitando palavras completas."""

    if not texto:
        return ""

    # Prioriza expressões mais específicas.
    abreviacoes_ordenadas = sorted(
        ABREVIACOES,
        key=len,
        reverse=True
    )

    for abreviacao in abreviacoes_ordenadas:

        padrao = r"\b" + re.escape(abreviacao) + r"\b"

        texto = re.sub(
            padrao,
            ABREVIACOES[abreviacao],
            texto
        )

    return texto



def normalizar_produto(descricao: str) -> str:
    """Executa a normalização para classificação."""

    if not descricao:
        return ""

    texto = normalizar_texto(descricao)
    texto = expandir_abreviacoes(texto)

    return normalizar_texto(texto)
