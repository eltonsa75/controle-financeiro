# ============================================================
# COMPRAS INTELIGENTES
# CI-024 - Motor de equivalencia de produtos
# ============================================================

from normalizador import normalizar_produto
from similaridade import calcular_similaridade

from atributos_produto import (
    extrair_conteudo,
    extrair_marca,
    extrair_variantes,
)


VERSAO_EQUIVALENCIA = "1.0.0"


def obter_atributos_produto(descricao):

    return {
        "descricao_normalizada": normalizar_produto(descricao),
        "marca": extrair_marca(descricao),
        "conteudo": extrair_conteudo(descricao),
        "variantes": extrair_variantes(descricao),
    }


def comparar_produtos(descricao_a, descricao_b):

    produto_a = obter_atributos_produto(descricao_a)
    produto_b = obter_atributos_produto(descricao_b)

    texto_a = produto_a["descricao_normalizada"]
    texto_b = produto_b["descricao_normalizada"]

    similaridade = calcular_similaridade(
        texto_a,
        texto_b
    )

    resultado = {
        "status": "revisao",
        "equivalencia_confirmada": False,
        "similaridade": round(similaridade, 2),
        "motivos": [],
        "incompatibilidades": [],
        "produto_a": produto_a,
        "produto_b": produto_b,
    }

    motivos = resultado["motivos"]
    incompatibilidades = resultado["incompatibilidades"]

    # ========================================================
    # 1. VALIDACAO DAS DESCRICOES
    # ========================================================

    if not texto_a or not texto_b:

        motivos.append("descricao_ausente")
        return resultado

    # ========================================================
    # 2. VALIDACAO DAS MARCAS
    # ========================================================

    marca_a = produto_a["marca"]
    marca_b = produto_b["marca"]

    if marca_a["identificado"] and marca_b["identificado"]:

        if marca_a["marca"] != marca_b["marca"]:

            incompatibilidades.append(
                "marcas_diferentes"
            )

    else:

        motivos.append(
            "marca_ausente_ou_ambigua"
        )

    # ========================================================
    # 3. VALIDACAO DO CONTEUDO
    # ========================================================

    conteudo_a = produto_a["conteudo"]
    conteudo_b = produto_b["conteudo"]

    if (
        conteudo_a["identificado"]
        and conteudo_b["identificado"]
    ):

        if conteudo_a["dimensao"] != conteudo_b["dimensao"]:

            incompatibilidades.append(
                "dimensoes_diferentes"
            )

        else:

            if (
                conteudo_a["conteudo_total"]
                != conteudo_b["conteudo_total"]
            ):

                incompatibilidades.append(
                    "conteudos_diferentes"
                )

            if (
                conteudo_a["quantidade_embalagem"]
                != conteudo_b["quantidade_embalagem"]
            ):

                incompatibilidades.append(
                    "embalagens_diferentes"
                )

    else:

        motivos.append(
            "conteudo_ausente_ou_ambiguo"
        )

    # ========================================================
    # 4. VALIDACAO DAS VARIANTES
    # ========================================================

    dados_variantes_a = produto_a["variantes"]
    dados_variantes_b = produto_b["variantes"]

    variantes_a = dados_variantes_a["variantes"]
    variantes_b = dados_variantes_b["variantes"]

    if (
        dados_variantes_a["ambiguidades"]
        or dados_variantes_b["ambiguidades"]
    ):

        motivos.append("variantes_ambiguas")

    grupos = set(variantes_a) | set(variantes_b)

    for grupo in sorted(grupos):

        variante_a = variantes_a.get(grupo)
        variante_b = variantes_b.get(grupo)

        if variante_a is None or variante_b is None:

            motivos.append(
                f"variante_ausente:{grupo}"
            )

        elif variante_a != variante_b:

            incompatibilidades.append(
                f"variantes_diferentes:{grupo}"
            )

    # ========================================================
    # 5. DECISAO FINAL
    # ========================================================

    if incompatibilidades:

        resultado["status"] = "diferente"
        return resultado

    if motivos:

        resultado["status"] = "revisao"
        return resultado

    if texto_a == texto_b:

        resultado["status"] = "candidato_equivalente"

        motivos.append(
            "descricao_e_atributos_compativeis"
        )

    else:

        resultado["status"] = "revisao"

        motivos.append(
            "descricao_normalizada_diferente"
        )

    return resultado