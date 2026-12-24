# ============================================================
# COMPRAS INTELIGENTES
# CI-024.03.05.05 - Avaliacao integrada de precos
# ============================================================

from normalizador_precos import calcular_preco_embalagem
from confianca_precos import avaliar_confianca_preco


VERSAO_AVALIADOR_PRECOS = "1.0.0"


def avaliar_preco_para_comparacao(
    descricao,
    quantidade,
    unidade,
    preco_unitario=None,
    valor_total=None,
    origem_valor=None,
    metodo_extracao=None,
    quantidade_refere_embalagem=False
):

    resultado = {
        "versao": VERSAO_AVALIADOR_PRECOS,
        "status": "revisao",
        "elegivel_comparacao": False,
        "nivel_confianca": "nenhuma",
        "preco_padronizado": None,
        "quantidade_base": None,
        "unidade_base": None,
        "dimensao": None,
        "origem_valor_informada": origem_valor,
        "metodo_extracao_informado": metodo_extracao,
        "origem_valor": None,
        "motivos": [],
        "normalizacao": None,
        "confianca": None,
    }

    motivos = []

    # ========================================================
    # 1. Valida os metadados da origem financeira
    # ========================================================

    metadados_validos = (
        (origem_valor is None or isinstance(origem_valor, str))
        and
        (metodo_extracao is None or isinstance(metodo_extracao, str))
    )

    if not metadados_validos:

        motivos.append("metadados_origem_invalidos")

    origem_avaliada = (
        origem_valor if metadados_validos else None
    )

    metodo_avaliado = (
        metodo_extracao if metadados_validos else None
    )

    # ========================================================
    # 2. Avalia a consistencia financeira original
    #
    # Utiliza quantidade e preco originais da nota.
    # Nunca utiliza a quantidade convertida nesta etapa.
    # ========================================================

    confianca = avaliar_confianca_preco(
        quantidade=quantidade,
        preco_unitario=preco_unitario,
        valor_total=valor_total,
        origem_valor=origem_avaliada,
        metodo_extracao=metodo_avaliado
    )

    # ========================================================
    # 3. Normaliza o preco e o conteudo da embalagem
    # ========================================================

    normalizacao = calcular_preco_embalagem(
        descricao=descricao,
        quantidade=quantidade,
        unidade=unidade,
        preco_unitario=preco_unitario,
        valor_total=valor_total,
        quantidade_refere_embalagem=quantidade_refere_embalagem
    )

    # ========================================================
    # 4. Preserva a origem de valores calculados
    #
    # Um valor calculado nunca deve ser promovido
    # automaticamente para valor fiscal extraido.
    # ========================================================

    if (
        valor_total is None
        and normalizacao["origem_valor"] == "calculado"
        and normalizacao["valor_total_utilizado"] is not None
    ):

        if (
            origem_avaliada not in (None, "calculado")
            or metodo_avaliado not in (
                None,
                "quantidade_x_preco"
            )
        ):

            motivos.append(
                "origem_incompativel_com_total_ausente"
            )

        confianca = avaliar_confianca_preco(
            quantidade=quantidade,
            preco_unitario=preco_unitario,
            valor_total=normalizacao["valor_total_utilizado"],
            origem_valor="calculado",
            metodo_extracao="quantidade_x_preco"
        )

    # ========================================================
    # 5. Consolida os resultados
    # ========================================================

    resultado.update({
        "normalizacao": normalizacao,
        "confianca": confianca,
        "nivel_confianca": confianca["nivel_confianca"],
        "origem_valor": confianca["origem_valor"],
        "preco_padronizado": normalizacao["preco_padronizado"],
        "quantidade_base": normalizacao["quantidade_base"],
        "unidade_base": normalizacao["unidade_base"],
        "dimensao": normalizacao["dimensao"],
    })

    # ========================================================
    # 6. Registra os motivos de bloqueio
    # ========================================================

    for avaliacao in (normalizacao, confianca):

        motivo = avaliacao.get("motivo")

        if motivo and motivo not in motivos:

            motivos.append(motivo)

    if confianca["valor_total_calculado"] == 0:

        motivos.append("valor_calculado_zero")

    resultado["motivos"] = motivos

    # ========================================================
    # 7. Bloqueia dados invalidos
    # ========================================================

    if (
        normalizacao["status"] == "invalido"
        or confianca["status"] == "invalido"
    ):

        resultado["status"] = "invalido"

        return resultado

    # ========================================================
    # 8. Valida a elegibilidade tecnica
    #
    # A normalizacao e a confianca financeira precisam
    # ser aprovadas simultaneamente.
    # ========================================================

    if (
        normalizacao["identificado"]
        and confianca["elegivel_comparacao_financeira"]
        and not motivos
    ):

        resultado["status"] = "validado"

        resultado["elegivel_comparacao"] = True

        return resultado

    # ========================================================
    # 9. Encaminha os demais casos para revisao
    # ========================================================

    resultado["status"] = "revisao"

    return resultado