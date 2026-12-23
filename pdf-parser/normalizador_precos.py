# ============================================================
# COMPRAS INTELIGENTES
# CI-024 - Normalizacao de precos e unidades de medida
# ============================================================

from decimal import Decimal, DecimalException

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