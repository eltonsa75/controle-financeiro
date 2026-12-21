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