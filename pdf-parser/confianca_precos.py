# ============================================================
# COMPRAS INTELIGENTES
# CI-024 - Politica de confiabilidade dos precos
# ============================================================

from decimal import (
    Decimal,
    DecimalException,
    ROUND_HALF_UP,
    localcontext,
)


VERSAO_CONFIANCA_PRECOS = "1.0.0"

TOLERANCIA_ARREDONDAMENTO = Decimal("0.01")

CENTAVO = Decimal("0.01")

METODOS_FISCAIS = {
    "total_explicito",
    "total_pos_unitario",
}


def avaliar_confianca_preco(
    quantidade,
    preco_unitario,
    valor_total,
    origem_valor=None,
    metodo_extracao=None
):

    resultado = {
        "nivel_confianca": "nenhuma",
        "status": "invalido",
        "origem_valor": origem_valor,
        "metodo_extracao": metodo_extracao,
        "valor_total_informado": None,
        "valor_total_calculado": None,
        "diferenca_financeira": None,
        "tolerancia": TOLERANCIA_ARREDONDAMENTO,
        "consistencia_financeira": None,
        "elegivel_comparacao_financeira": False,
        "motivo": None,
    }

    # ========================================================
    # 1. Valida os valores numericos
    # ========================================================

    try:

        qtd = Decimal(str(quantidade))
        preco = Decimal(str(preco_unitario))

    except (DecimalException, ValueError, TypeError):

        resultado["motivo"] = "dados_financeiros_invalidos"

        return resultado

    if not qtd.is_finite() or qtd <= 0:

        resultado["motivo"] = "quantidade_invalida"

        return resultado

    if not preco.is_finite() or preco < 0:

        resultado["motivo"] = "preco_unitario_invalido"

        return resultado

    # ========================================================
    # 2. Verifica o valor total informado
    # ========================================================

    if valor_total is None:

        resultado["status"] = "revisao"
        resultado["nivel_confianca"] = "indeterminada"
        resultado["motivo"] = "valor_total_ausente"

        return resultado

    try:

        total = Decimal(str(valor_total))

    except (DecimalException, ValueError, TypeError):

        resultado["motivo"] = "valor_total_invalido"

        return resultado

    if not total.is_finite() or total < 0:

        resultado["motivo"] = "valor_total_invalido"

        return resultado

    resultado["valor_total_informado"] = total

    if total == 0:

        resultado["status"] = "revisao"
        resultado["motivo"] = "valor_total_zero"

        return resultado

    if preco == 0:

        resultado["status"] = "revisao"
        resultado["motivo"] = "preco_unitario_zero"

        return resultado

    # ========================================================
    # 3. Calcula o total esperado e a diferenca financeira
    # ========================================================

    try:

        with localcontext() as contexto:

            contexto.prec = 34

            if total != total.quantize(CENTAVO):

                resultado["motivo"] = (
                    "valor_total_precisao_invalida"
                )

                return resultado

            total_calculado = (
                qtd * preco
            ).quantize(
                CENTAVO,
                rounding=ROUND_HALF_UP
            )

            diferenca = abs(
                total - total_calculado
            )

    except (DecimalException, ValueError, TypeError):

        resultado["motivo"] = (
            "calculo_financeiro_invalido"
        )

        return resultado

    resultado.update({
        "valor_total_calculado": total_calculado,
        "diferenca_financeira": diferenca,
        "consistencia_financeira": (
            diferenca <= TOLERANCIA_ARREDONDAMENTO
        ),
    })

    # ========================================================
    # 4. Trata divergencias financeiras
    # ========================================================

    if diferenca > TOLERANCIA_ARREDONDAMENTO:

        resultado["nivel_confianca"] = "baixa"
        resultado["status"] = "revisao"
        resultado["motivo"] = "divergencia_financeira"

        return resultado

    # ========================================================
    # 5. Avalia a origem fiscal
    # ========================================================

    if origem_valor == "fiscal_extraido":

        if metodo_extracao not in METODOS_FISCAIS:

            resultado["nivel_confianca"] = "indeterminada"
            resultado["status"] = "revisao"
            resultado["motivo"] = "metodo_fiscal_nao_confirmado"

            return resultado

        resultado["nivel_confianca"] = "alta"
        resultado["status"] = "validado"

        resultado[
            "elegivel_comparacao_financeira"
        ] = True

        return resultado

    # ========================================================
    # 6. Avalia valores calculados
    # ========================================================

    if origem_valor == "calculado":

        if metodo_extracao not in (
            None,
            "quantidade_x_preco"
        ):

            resultado["nivel_confianca"] = "indeterminada"
            resultado["status"] = "revisao"
            resultado["motivo"] = "metodo_incompativel"

            return resultado

        resultado["nivel_confianca"] = "media"
        resultado["status"] = "revisao"
        resultado["motivo"] = "valor_calculado"

        return resultado

    # ========================================================
    # 7. Valores historicos sem origem comprovada
    # ========================================================

    resultado["nivel_confianca"] = "indeterminada"
    resultado["status"] = "revisao"
    resultado["motivo"] = "origem_nao_verificada"

    return resultado