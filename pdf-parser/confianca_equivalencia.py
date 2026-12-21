# ============================================================
# COMPRAS INTELIGENTES
# CI-024 - Politica de confianca na equivalencia
# ============================================================

import re

from atributos_produto import (
    MARCAS_REFERENCIA,
    PADRAO_CONTEUDO,
)

from equivalencia_produto import comparar_produtos


VERSAO_CONFIANCA_EQUIVALENCIA = "1.0.0"


def padronizar_descricao_comparacao(produto):

    texto = produto["descricao_normalizada"]

    marca = produto["marca"]
    conteudo = produto["conteudo"]

    # ========================================================
    # 1. PADRONIZA A MARCA
    # ========================================================

    if marca["identificado"]:

        nome_marca = marca["marca"]

        aliases = MARCAS_REFERENCIA.get(
            nome_marca,
            ()
        )

        for alias in sorted(
            aliases,
            key=len,
            reverse=True
        ):

            padrao = (
                r"\b" + re.escape(alias) + r"\b"
            )

            texto = re.sub(
                padrao,
                nome_marca,
                texto
            )

    # ========================================================
    # 2. PADRONIZA O CONTEUDO
    # ========================================================

    if conteudo["identificado"]:

        candidatos = list(
            PADRAO_CONTEUDO.finditer(texto)
        )

        if len(candidatos) == 1:

            valor = format(
                conteudo["conteudo_individual"].normalize(),
                "f"
            )

            unidade = conteudo["unidade_base"]

            quantidade = conteudo[
                "quantidade_embalagem"
            ]

            representacao = (
                f"{quantidade}X{valor}{unidade.upper()}"
            )

            texto = PADRAO_CONTEUDO.sub(
                representacao,
                texto,
                count=1
            )

    return texto


def avaliar_equivalencia(descricao_a, descricao_b):

    resultado = comparar_produtos(
        descricao_a,
        descricao_b
    )

    resultado["nivel_confianca"] = "revisao"
    resultado["metodo_confianca"] = "atributos"

    resultado["descricao_comparacao_a"] = (
        padronizar_descricao_comparacao(
            resultado["produto_a"]
        )
    )

    resultado["descricao_comparacao_b"] = (
        padronizar_descricao_comparacao(
            resultado["produto_b"]
        )
    )

    # ========================================================
    # 3. INCOMPATIBILIDADES TEM PRIORIDADE
    # ========================================================

    if resultado["incompatibilidades"]:

        resultado["nivel_confianca"] = "incompativel"

        return resultado

    # ========================================================
    # 4. CANDIDATOS JA IDENTIFICADOS
    # ========================================================

    if resultado["status"] == "candidato_equivalente":

        resultado["nivel_confianca"] = "alta"

        resultado["metodo_confianca"] = (
            "descricao_normalizada"
        )

        return resultado

    # ========================================================
    # 5. COMPARACAO DA DESCRICAO PADRONIZADA
    # ========================================================

    motivos = resultado["motivos"]

    if (
        motivos == ["descricao_normalizada_diferente"]
        and resultado["descricao_comparacao_a"]
        == resultado["descricao_comparacao_b"]
    ):

        resultado["status"] = "candidato_equivalente"
        resultado["nivel_confianca"] = "alta"

        resultado["metodo_confianca"] = (
            "descricao_padronizada"
        )

        resultado["motivos"].append(
            "atributos_e_descricao_padronizada_compativeis"
        )

    return resultado