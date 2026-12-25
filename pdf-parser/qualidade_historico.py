# ============================================================
# COMPRAS INTELIGENTES
# CI-024.04.05 - Qualidade e confiabilidade historica
# ============================================================

from datetime import date, datetime

from estatisticas_precos import calcular_indicadores_historicos


VERSAO_QUALIDADE_HISTORICO = "1.0.0"


# ============================================================
# Parametros da politica de qualidade
# ============================================================

MIN_COMPRAS_ALTA = 3

MIN_DATAS_ALTA = 3

MIN_DATAS_MEDIA = 2

LIMITE_DIAS_RECENTE = 30

LIMITE_DIAS_HISTORICO = 90

TIPOS_SERIE_PERMITIDOS = {
    "validado",
    "estimado",
    "origem_nao_verificada",
}


# ============================================================
# CI-024.04.05 - Avaliacao da qualidade da serie historica
# ============================================================

def avaliar_qualidade_historica(
    indicadores,
    data_referencia
):

    resultado = {
        "versao": VERSAO_QUALIDADE_HISTORICO,
        "status": "invalido",
        "nivel_qualidade": "nenhuma",
        "tipo_serie": None,
        "total_compras": None,
        "total_datas_distintas": None,
        "dias_desde_ultima_compra": None,
        "atualidade": None,
        "possui_evolucao_temporal": False,
        "apto_analise_temporal_validada": False,
        "apto_referencia_historica": False,
        "motivos": [],
    }

    motivos = resultado["motivos"]

    # ========================================================
    # 1. Valida os parametros
    # ========================================================

    if not isinstance(indicadores, dict):

        motivos.append("indicadores_invalidos")

        return resultado

    if type(data_referencia) is not date:

        motivos.append("data_referencia_invalida")

        return resultado

    tipo_serie = indicadores.get("tipo_serie")

    total_compras = indicadores.get("total_compras")

    total_datas = indicadores.get(
        "total_datas_distintas"
    )

    primeira_compra = indicadores.get(
        "primeira_compra"
    )

    ultima_compra = indicadores.get(
        "ultima_compra"
    )

    ultimo_preco_ambiguo = indicadores.get(
        "ultimo_preco_ambiguo"
    )

    # ========================================================
    # 2. Valida o tipo da serie
    # ========================================================

    if (
        not isinstance(tipo_serie, str)
        or tipo_serie not in TIPOS_SERIE_PERMITIDOS
    ):

        motivos.append("tipo_serie_invalido")

        return resultado

    # ========================================================
    # 3. Valida a cobertura historica
    # ========================================================

    if (
        type(total_compras) is not int
        or type(total_datas) is not int
        or total_compras <= 0
        or total_datas <= 0
        or total_datas > total_compras
    ):

        motivos.append("cobertura_historica_invalida")

        return resultado

    # ========================================================
    # 4. Valida as datas
    # ========================================================

    if (
        not isinstance(primeira_compra, datetime)
        or not isinstance(ultima_compra, datetime)
    ):

        motivos.append("datas_historicas_invalidas")

        return resultado

    if (
        primeira_compra.tzinfo is not None
        or ultima_compra.tzinfo is not None
        or primeira_compra > ultima_compra
        or ultima_compra.date() > data_referencia
    ):

        motivos.append("datas_historicas_inconsistentes")

        return resultado

    dias_periodo = (
        ultima_compra.date()
        - primeira_compra.date()
    ).days

    if (
        total_datas > dias_periodo + 1
        or (total_datas == 1 and dias_periodo != 0)
    ):

        motivos.append("cobertura_temporal_inconsistente")

        return resultado

    if type(ultimo_preco_ambiguo) is not bool:

        motivos.append("ambiguidade_preco_invalida")

        return resultado

    # ========================================================
    # 5. Calcula a atualidade
    # ========================================================

    dias = (
        data_referencia
        - ultima_compra.date()
    ).days

    if dias <= LIMITE_DIAS_RECENTE:

        atualidade = "recente"

    elif dias <= LIMITE_DIAS_HISTORICO:

        atualidade = "intermediaria"

    else:

        atualidade = "desatualizada"

    # ========================================================
    # 6. Consolida os dados da avaliacao
    # ========================================================

    resultado.update({
        "status": "classificado",
        "nivel_qualidade": "baixa",
        "tipo_serie": tipo_serie,
        "total_compras": total_compras,
        "total_datas_distintas": total_datas,
        "dias_desde_ultima_compra": dias,
        "atualidade": atualidade,
        "possui_evolucao_temporal": total_datas >= 2,
    })

    # ========================================================
    # 7. Registra as limitacoes
    # ========================================================

    if tipo_serie != "validado":

        motivos.append("serie_nao_validada")

    if total_datas < MIN_DATAS_MEDIA:

        motivos.append("historico_sem_evolucao")

    if (
        total_compras < MIN_COMPRAS_ALTA
        or total_datas < MIN_DATAS_ALTA
    ):

        motivos.append("amostra_limitada")

    if atualidade == "intermediaria":

        motivos.append("preco_nao_recente")

    if atualidade == "desatualizada":

        motivos.append("preco_desatualizado")

    if ultimo_preco_ambiguo:

        motivos.append("ultimo_preco_ambiguo")

    # ========================================================
    # 8. Classifica a qualidade alta
    # ========================================================

    if (
        tipo_serie == "validado"
        and total_compras >= MIN_COMPRAS_ALTA
        and total_datas >= MIN_DATAS_ALTA
        and dias <= LIMITE_DIAS_RECENTE
        and not ultimo_preco_ambiguo
    ):

        resultado["nivel_qualidade"] = "alta"

        resultado[
            "apto_analise_temporal_validada"
        ] = True

        resultado[
            "apto_referencia_historica"
        ] = True

        return resultado

    # ========================================================
    # 9. Classifica a qualidade media
    # ========================================================

    if (
        tipo_serie == "validado"
        and total_datas >= MIN_DATAS_MEDIA
        and dias <= LIMITE_DIAS_HISTORICO
        and not ultimo_preco_ambiguo
    ):

        resultado["nivel_qualidade"] = "media"

        resultado[
            "apto_analise_temporal_validada"
        ] = True

        return resultado

    # ========================================================
    # 10. Historicos de qualidade baixa
    # ========================================================

    return resultado

# ============================================================
# CI-024.04.05 - Qualidade de todas as series historicas
# ============================================================

def avaliar_qualidade_historicos(
    registros,
    data_referencia
):

    if type(data_referencia) is not date:

        raise ValueError(
            "Data de referencia invalida."
        )

    historico = calcular_indicadores_historicos(
        registros
    )

    resultado = {
        "versao": VERSAO_QUALIDADE_HISTORICO,

        "data_referencia": data_referencia,

        "historico": historico,

        "total_series_avaliadas": 0,

        "total_qualidade_alta": 0,

        "total_qualidade_media": 0,

        "total_qualidade_baixa": 0,

        "total_invalidas": 0,

        "total_aptas_analise_temporal": 0,

        "total_aptas_referencia_historica": 0,

        "qualidade_series": {},
    }

    for chave, indicadores in historico[
        "indicadores"
    ].items():

        qualidade = avaliar_qualidade_historica(
            indicadores,
            data_referencia
        )

        resultado["qualidade_series"][chave] = (
            qualidade
        )

        resultado["total_series_avaliadas"] += 1

        if qualidade["status"] == "invalido":

            resultado["total_invalidas"] += 1

            continue

        nivel = qualidade["nivel_qualidade"]

        resultado[
            f"total_qualidade_{nivel}"
        ] += 1

        if qualidade[
            "apto_analise_temporal_validada"
        ]:

            resultado[
                "total_aptas_analise_temporal"
            ] += 1

        if qualidade[
            "apto_referencia_historica"
        ]:

            resultado[
                "total_aptas_referencia_historica"
            ] += 1

    return resultado