# ============================================================
# COMPRAS INTELIGENTES
# CI-024 - Extracao de atributos dos produtos
# ============================================================

import re
from decimal import Decimal

from normalizador import normalizar_produto


VERSAO_ATRIBUTOS = "1.0.0"


PADRAO_CONTEUDO = re.compile(
    r"(?<![A-Z0-9.])"
    r"(?:(?P<multiplicador>\d+)\s*X\s*)?"
    r"(?P<valor>\d+(?:\.\d+)?)\s*"
    r"(?P<unidade>KG|MG|ML|LT|G|L)"
    r"(?![A-Z0-9.])"
)


def extrair_conteudo(descricao):

    texto = normalizar_produto(descricao)

    resultado = {
        "identificado": False,
        "dimensao": None,
        "conteudo_individual": None,
        "quantidade_embalagem": None,
        "conteudo_total": None,
        "unidade_base": None,
        "status": "nao_identificado",
    }

    candidatos = list(PADRAO_CONTEUDO.finditer(texto))

    if not candidatos:
        return resultado

    # Nao interpreta automaticamente descricoes
    # que possuem mais de uma medida diferente.
    if len(candidatos) > 1:
        resultado["status"] = "ambiguo"
        return resultado

    match = candidatos[0]

    valor_texto = match.group("valor")
    unidade = match.group("unidade")

# CI-024 - Evita interpretar separadores ambiguos.
# Exemplo: 1.000G pode representar 1g ou 1000g.
    if re.fullmatch(r"[1-9]\d*\.\d{3}", valor_texto):

        resultado["status"] = "ambiguo"
        return resultado


# CI-024 - Dosagens nao representam
# necessariamente o conteudo da embalagem.
    if unidade == "MG" or re.search(
        r"\b(?:POR DOSE|POR PORCAO|CADA DOSE|CADA PORCAO)\b",
        texto
):

        resultado["status"] = "revisao"
        return resultado


    valor = Decimal(valor_texto)

    multiplicador = int(
        match.group("multiplicador") or 1
    )

    if valor <= 0 or multiplicador <= 0:
        resultado["status"] = "invalido"
        return resultado

    if unidade == "KG":
        valor *= Decimal("1000")

    elif unidade == "MG":
        valor /= Decimal("1000")

    elif unidade in ("L", "LT"):
        valor *= Decimal("1000")

    if unidade in ("KG", "G", "MG"):
        dimensao = "massa"
        unidade_base = "g"

    else:
        dimensao = "volume"
        unidade_base = "ml"

    resultado.update({
        "identificado": True,
        "dimensao": dimensao,
        "conteudo_individual": valor,
        "quantidade_embalagem": multiplicador,
        "conteudo_total": valor * multiplicador,
        "unidade_base": unidade_base,
        "status": "identificado",
    })

    return resultado


# ============================================================
# CI-024 - Identificacao de marcas
# ============================================================

MARCAS_REFERENCIA = {
    "KICALDO": ("KICALDO",),
    "CAMIL": ("CAMIL",),
    "TIO JOAO": ("TIO JOAO",),
    "3 CORACOES": ("3 CORACOES", "3CORACOES"),
    "NATIVE": ("NATIVE",),
    "HELLMANNS": ("HELLMANNS", "HELLMANN S"),
    "NISSIN": ("NISSIN",),
    "DONA BENTA": ("DONA BENTA",),
    "QUAKER": ("QUAKER",),
    "NESTLE": ("NESTLE",),
    "DORIANA": ("DORIANA",),
    "TIROLEZ": ("TIROLEZ",),
    "AURORA": ("AURORA",),
    "VIGOR": ("VIGOR",),
    "ITAMBE": ("ITAMBE",),
    "ITALAC": ("ITALAC",),
    "PIRACANJUBA": ("PIRACANJUBA",),
    "BATAVO": ("BATAVO",),
    "DANONE": ("DANONE",),
    "PERDIGAO": ("PERDIGAO",),
    "KIM": ("KIM",),
    "PANCO": ("PANCO",),
    "PULLMAN": ("PULLMAN",),
    "VITARELLA": ("VITARELLA",),
    "DOVE": ("DOVE",),
    "REXONA": ("REXONA",),
    "COLGATE": ("COLGATE",),
    "SENSODYNE": ("SENSODYNE",),
    "OMO": ("OMO",),
    "COMFORT": ("COMFORT",),
    "VANISH": ("VANISH",),
    "PANASONIC": ("PANASONIC",),
    "HAVAIANAS": ("HAVAIANAS",),
    "PEDIGREE": ("PEDIGREE",),
}


def extrair_marca(descricao):

    texto = normalizar_produto(descricao)

    resultado = {
        "identificado": False,
        "marca": None,
        "candidatos": [],
        "status": "nao_identificado",
    }

    if not texto:
        return resultado

    marcas_encontradas = set()

    for marca, aliases in MARCAS_REFERENCIA.items():

        for alias in aliases:

            padrao = (
                r"\b" + re.escape(alias) + r"\b"
            )

            if re.search(padrao, texto):
                marcas_encontradas.add(marca)
                break

    resultado["candidatos"] = sorted(
        marcas_encontradas
    )

    if len(marcas_encontradas) > 1:

        resultado["status"] = "ambiguo"
        return resultado

    if len(marcas_encontradas) == 1:

        resultado["marca"] = next(
            iter(marcas_encontradas)
        )

        resultado["identificado"] = True
        resultado["status"] = "identificado"

    return resultado

# ============================================================
# CI-024 - Identificacao de variantes
# ============================================================

VARIANTES_REFERENCIA = {
    "teor_gordura": {
        "INTEGRAL": ("INTEGRAL",),
        "SEMIDESNATADO": (
            "SEMIDESNATADO",
            "SEMI DESNATADO",
        ),
        "DESNATADO": ("DESNATADO",),
    },

    "acucar": {
        "SEM ACUCAR": (
            "ZERO ACUCAR",
            "SEM ACUCAR",
        ),
        "COM ACUCAR": ("COM ACUCAR",),
    },

    "lactose": {
        "SEM LACTOSE": (
            "ZERO LACTOSE",
            "SEM LACTOSE",
        ),
        "COM LACTOSE": ("COM LACTOSE",),
    },

    "intensidade": {
        "TRADICIONAL": ("TRADICIONAL",),
        "EXTRAFORTE": (
            "EXTRAFORTE",
            "EXTRA FORTE",
        ),
        "FORTE": ("FORTE",),
    },

    "sabor": {
        "MORANGO": ("MORANGO",),
        "COCO": ("COCO",),
        "CHOCOLATE": ("CHOCOLATE",),
        "BAUNILHA": ("BAUNILHA",),
    },

    "tipo_acucar": {
        "CRISTAL": ("CRISTAL",),
        "REFINADO": ("REFINADO",),
        "DEMERARA": ("DEMERARA",),
        "MASCAVO": ("MASCAVO",),
    },

    "organico": {
        "ORGANICO": ("ORGANICO",),
        "CONVENCIONAL": ("CONVENCIONAL",),
    },
}


def extrair_variantes(descricao):

    texto = normalizar_produto(descricao)

    resultado = {
        "identificado": False,
        "variantes": {},
        "ambiguidades": {},
        "status": "nao_identificado",
    }

    if not texto:
        return resultado

    for grupo, variantes in VARIANTES_REFERENCIA.items():

        mapa_aliases = {
            alias: variante
            for variante, aliases in variantes.items()
            for alias in aliases
        }

        # Abreviacao contextual encontrada na Nota 8.
        if grupo == "sabor" and re.search(
            r"\bIOGURTE\b", texto
        ):
            mapa_aliases["MOR"] = "MORANGO"

        # Prioriza expressoes completas para evitar
        # conflitos como SEMI DESNATADO e DESNATADO.
        aliases_ordenados = sorted(
            mapa_aliases,
            key=len,
            reverse=True
        )

        padrao = (
            r"\b(?:"
            + "|".join(
                re.escape(alias)
                for alias in aliases_ordenados
            )
            + r")\b"
        )

        encontradas = {
            mapa_aliases[match.group(0)]
            for match in re.finditer(padrao, texto)
        }

        if len(encontradas) == 1:

            resultado["variantes"][grupo] = next(
                iter(encontradas)
            )

        elif len(encontradas) > 1:

            resultado["ambiguidades"][grupo] = sorted(
                encontradas
            )

    if resultado["ambiguidades"]:

        resultado["status"] = "ambiguo"

    elif resultado["variantes"]:

        resultado["identificado"] = True
        resultado["status"] = "identificado"

    return resultado

