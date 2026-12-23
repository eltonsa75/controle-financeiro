# ============================================================
# COMPRAS INTELIGENTES
# CI-024 - Normalizacao de precos e unidades de medida
# ============================================================

from decimal import (
    Decimal,
    DecimalException,
    ROUND_HALF_UP,
    localcontext,
)

from unidades import normalizar_unidade


VERSAO_NORMALIZADOR_PRECOS = "1.0.0"


FATORES_CONVERSAO = {
    "kg": (Decimal("1"), "kg", "massa"),
    "g": (Decimal("0.001"), "kg", "massa"),

    "lt": (Decimal("1"), "lt", "volume"),
    "ml": (Decimal("0.001"), "lt", "volume"),

    "un": (Decimal("1"), "un", "contagem_comercial"),
    "dz": (Decimal("12"), "un", "contagem_comercial"),
}


def normalizar_quantidade(quantidade, unidade):

    resultado = {
        "identificado": False,
        "quantidade_base": None,
        "unidade_base": None,
        "dimensao": None,
        "status": "nao_identificado",
        "motivo": None,
    }

    # ========================================================
    # 1. Valida a quantidade
    # ========================================================

    try:
        quantidade = Decimal(str(quantidade))

    except (DecimalException, ValueError, TypeError):

        resultado["status"] = "invalido"
        resultado["motivo"] = "quantidade_invalida"

        return resultado

    if not quantidade.is_finite() or quantidade <= 0:

        resultado["status"] = "invalido"
        resultado["motivo"] = "quantidade_invalida"

        return resultado

    # ========================================================
    # 2. Normaliza a unidade comercial
    # ========================================================

    unidade_normalizada = (
        normalizar_unidade(unidade)
        if isinstance(unidade, str)
        else None
    )

    if unidade_normalizada is None:

        resultado["status"] = "invalido"
        resultado["motivo"] = "unidade_desconhecida"

        return resultado

    # ========================================================
    # 3. Valida unidades comerciais fracionarias
    # ========================================================

    if unidade_normalizada in ("un", "pc", "pct", "cx", "dz"):

        if quantidade != quantidade.to_integral_value():

            resultado["status"] = "revisao"
            resultado["motivo"] = "quantidade_comercial_fracionaria"

            return resultado

    # ========================================================
    # 4. Embalagens que exigem identificacao de conteudo
    # ========================================================

    if unidade_normalizada in ("pc", "pct", "cx"):

        resultado["status"] = "revisao"
        resultado["motivo"] = "conteudo_embalagem_necessario"

        return resultado

    # ========================================================
    # 5. Converte para a unidade padrao
    # ========================================================

    fator, unidade_base, dimensao = FATORES_CONVERSAO[
        unidade_normalizada
    ]

    try:

        quantidade_base = quantidade * fator

    except DecimalException:

        resultado["status"] = "invalido"
        resultado["motivo"] = "quantidade_fora_dos_limites"

        return resultado

    if not quantidade_base.is_finite() or quantidade_base <= 0:

        resultado["status"] = "invalido"
        resultado["motivo"] = "quantidade_fora_dos_limites"

        return resultado

    resultado.update({
        "identificado": True,
        "quantidade_base": quantidade_base,
        "unidade_base": unidade_base,
        "dimensao": dimensao,
        "status": "identificado",
    })

    return resultado

# ============================================================
# CI-024.03.03 - Calculo do preco por unidade padronizada
# ============================================================

def calcular_preco_padronizado(
    quantidade,
    unidade,
    preco_unitario=None,
    valor_total=None
):

    resultado = {
        "identificado": False,
        "quantidade_base": None,
        "unidade_base": None,
        "dimensao": None,
        "valor_total_utilizado": None,
        "preco_padronizado": None,
        "origem_valor": None,
        "status": "nao_identificado",
        "motivo": None,
    }

    # ========================================================
    # 1. Normaliza a quantidade
    # ========================================================

    conversao = normalizar_quantidade(
        quantidade,
        unidade
    )

    if not conversao["identificado"]:

        resultado["status"] = conversao["status"]
        resultado["motivo"] = conversao["motivo"]

        return resultado

    quantidade_base = conversao["quantidade_base"]

    resultado.update({
        "quantidade_base": quantidade_base,
        "unidade_base": conversao["unidade_base"],
        "dimensao": conversao["dimensao"],
    })

    # ========================================================
    # 2. Determina o valor total utilizado
    # ========================================================

    try:

        with localcontext() as contexto:

            contexto.prec = 34

            if valor_total is not None:

                total = Decimal(str(valor_total))

                resultado["origem_valor"] = (
                    "total_informado_origem_nao_verificada"
                )

            else:

                if preco_unitario is None:

                    resultado["status"] = "invalido"
                    resultado["motivo"] = "preco_ausente"

                    return resultado

                preco = Decimal(str(preco_unitario))

                if not preco.is_finite() or preco < 0:

                    resultado["status"] = "invalido"
                    resultado["motivo"] = "preco_invalido"

                    return resultado

                total = (
                    Decimal(str(quantidade)) * preco
                ).quantize(
                    Decimal("0.01"),
                    rounding=ROUND_HALF_UP
                )

                resultado["origem_valor"] = "calculado"

            # ================================================
            # 3. Valida o valor total
            # ================================================

            if not total.is_finite() or total < 0:

                resultado["status"] = "invalido"
                resultado["motivo"] = "valor_total_invalido"

                return resultado

            resultado["valor_total_utilizado"] = total

            # Valor zero nao representa necessariamente
            # um preco real comparavel.

            if total == 0:

                resultado["status"] = "revisao"
                resultado["motivo"] = "valor_total_zero"

                return resultado

            # ================================================
            # 4. Calcula o preco padronizado
            # ================================================

            preco_padronizado = total / quantidade_base

            if (
                not preco_padronizado.is_finite()
                or preco_padronizado <= 0
            ):

                resultado["status"] = "invalido"
                resultado["motivo"] = "preco_padronizado_invalido"

                return resultado

    except (DecimalException, ValueError, TypeError):

        resultado["status"] = "invalido"
        resultado["motivo"] = "valor_financeiro_invalido"

        return resultado

    # ========================================================
    # 5. Retorna o resultado
    # ========================================================

    resultado.update({
        "identificado": True,
        "preco_padronizado": preco_padronizado,
        "status": "identificado",
        "motivo": None,
    })

    return resultado