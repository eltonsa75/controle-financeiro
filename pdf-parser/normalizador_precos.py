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
from atributos_produto import extrair_conteudo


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


# ============================================================
# CI-024.03.04 - Preco por conteudo de embalagens
# ============================================================

def calcular_preco_embalagem(
    descricao,
    quantidade,
    unidade,
    preco_unitario=None,
    valor_total=None,
    quantidade_refere_embalagem=False
):

    unidade_normalizada = (
        normalizar_unidade(unidade)
        if isinstance(unidade, str)
        else None
    )

    # ========================================================
    # 1. Produtos vendidos diretamente por massa ou volume
    #
    # A quantidade fiscal ja representa o conteudo comprado.
    # Nao devemos multiplicar novamente pelo peso da descricao.
    # ========================================================

    if unidade_normalizada in ("kg", "g", "lt", "ml", "dz"):

        resultado = calcular_preco_padronizado(
            quantidade=quantidade,
            unidade=unidade,
            preco_unitario=preco_unitario,
            valor_total=valor_total
        )

        resultado["origem_quantidade"] = "unidade_informada"

        return resultado

    # ========================================================
    # 2. Valida as unidades comerciais de embalagem
    # ========================================================

    if unidade_normalizada not in ("un", "pc", "pct", "cx"):

        resultado = calcular_preco_padronizado(
            quantidade=quantidade,
            unidade=unidade,
            preco_unitario=preco_unitario,
            valor_total=valor_total
        )

        resultado["origem_quantidade"] = None

        return resultado

    # ========================================================
    # 3. Calcula o valor financeiro da compra
    #
    # O preco unitario corresponde a unidade comercial
    # vendida, antes da conversao para kg ou litro.
    # ========================================================

    resultado = calcular_preco_padronizado(
        quantidade=quantidade,
        unidade="un",
        preco_unitario=preco_unitario,
        valor_total=valor_total
    )

    resultado["origem_quantidade"] = None

    if not resultado["identificado"]:

        return resultado

    # Funcao auxiliar para impedir comparacao
    # quando o conteudo nao for confiavel.

    def solicitar_revisao(motivo):

        resultado.update({
            "identificado": False,
            "quantidade_base": None,
            "unidade_base": None,
            "dimensao": None,
            "preco_padronizado": None,
            "status": "revisao",
            "motivo": motivo,
        })

        return resultado

    # ========================================================
    # 4. Extrai o conteudo da descricao
    # ========================================================

    try:

        conteudo = extrair_conteudo(
            descricao if isinstance(descricao, str) else ""
        )

    except (DecimalException, ValueError, TypeError):

        return solicitar_revisao(
            "conteudo_embalagem_invalido"
        )

    if not conteudo["identificado"]:

        return solicitar_revisao(
            "conteudo_embalagem_" + conteudo["status"]
        )

    # ========================================================
    # 5. Valida embalagens multiplas
    # ========================================================

    multiplicador = conteudo["quantidade_embalagem"]

    if (
        multiplicador > 1
        and quantidade_refere_embalagem is not True
    ):

        return solicitar_revisao(
            "quantidade_embalagem_nao_confirmada"
        )

    # ========================================================
    # 6. Calcula o conteudo total comprado
    #
    # Exemplo:
    # 2 embalagens de 2 x 500g = 2000g
    # ========================================================

    try:

        with localcontext() as contexto:

            contexto.prec = 34

            quantidade_total = (
                Decimal(str(quantidade))
                * conteudo["conteudo_total"]
            )

    except (DecimalException, ValueError, TypeError):

        return solicitar_revisao(
            "quantidade_embalagem_invalida"
        )

    # ========================================================
    # 7. Calcula o preco por kg ou litro
    # ========================================================

    resultado_padronizado = calcular_preco_padronizado(
        quantidade=quantidade_total,
        unidade=conteudo["unidade_base"],
        valor_total=resultado["valor_total_utilizado"]
    )

    # Preserva a origem financeira original.
    # Um valor calculado nao se torna fiscal
    # apenas por ter sido convertido.

    resultado_padronizado["origem_valor"] = (
        resultado["origem_valor"]
    )

    resultado_padronizado.update({
        "origem_quantidade": "conteudo_descricao",
        "conteudo_individual": conteudo["conteudo_individual"],
        "quantidade_embalagem": multiplicador,
        "conteudo_embalagem": conteudo["conteudo_total"],
        "unidade_conteudo": conteudo["unidade_base"],
        "quantidade_comercial": Decimal(str(quantidade)),
        "quantidade_embalagem_confirmada": (
            quantidade_refere_embalagem is True
        ),
    })

    return resultado_padronizado
