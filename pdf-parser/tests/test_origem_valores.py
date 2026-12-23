# ============================================================
# COMPRAS INTELIGENTES
# CI-024.03.05 - Rastreabilidade dos valores financeiros
# ============================================================

import pytest

from main import (
    extrair_valor_total_item,
    extrair_valor_total_item_detalhado,
)


# ============================================================
# 1. IDENTIFICACAO DA ORIGEM E METODO DE EXTRACAO
# ============================================================

@pytest.mark.parametrize(
    "linha,qtd,preco,esperado,origem,metodo",
    [
        (
            "Qtde.:0,925 UN: KG "
            "Vl. Unit.: 8,99 Vl. Total: 8,31",
            0.925,
            8.99,
            8.31,
            "fiscal_extraido",
            "total_explicito",
        ),
        (
            "Qtde.:1,830 UN: KG "
            "Vl. Unit.: 9,90 Vl. Total: 18,11",
            1.830,
            9.90,
            18.11,
            "fiscal_extraido",
            "total_explicito",
        ),
        (
            "Vl. Total: 1.234,56",
            1,
            1234.56,
            1234.56,
            "fiscal_extraido",
            "total_explicito",
        ),
        (
            "Valor Total: R$ 25,90",
            2,
            13.00,
            25.90,
            "fiscal_extraido",
            "total_explicito",
        ),
        (
            "Qtde.:0,925 UN: Kg Vl. Unit.: 8,99 8,31",
            0.925,
            8.99,
            8.31,
            "fiscal_extraido",
            "total_pos_unitario",
        ),
        (
            "Qtde.:1,83 UN: Kg Vl. Unit.: 9,9 18,11",
            1.83,
            9.9,
            18.11,
            "fiscal_extraido",
            "total_pos_unitario",
        ),
        (
            "Qtde.:0,840 UN: KG Vl. Unit.: 3,99",
            0.840,
            3.99,
            3.35,
            "calculado",
            "quantidade_x_preco",
        ),
        (
            "Qtde.:2 UN: UN Vl. Unit.: 10,00",
            2,
            10.00,
            20.00,
            "calculado",
            "quantidade_x_preco",
        ),
    ]
)
def test_identificar_origem_valor(
    linha,
    qtd,
    preco,
    esperado,
    origem,
    metodo
):

    resultado = extrair_valor_total_item_detalhado(
        linha,
        qtd,
        preco
    )

    assert resultado["valorTotal"] == esperado
    assert resultado["origemValorTotal"] == origem

    assert (
        resultado["metodoExtracaoValorTotal"]
        == metodo
    )


# ============================================================
# 2. PRIORIDADE DO TOTAL EXPLICITO
# ============================================================

def test_priorizar_total_explicito():

    linha = (
        "Vl. Total: 19,50 "
        "Vl. Unit.: 10,00 20,00"
    )

    resultado = extrair_valor_total_item_detalhado(
        linha,
        2,
        10.00
    )

    assert resultado["valorTotal"] == 19.50
    assert resultado["origemValorTotal"] == "fiscal_extraido"

    assert (
        resultado["metodoExtracaoValorTotal"]
        == "total_explicito"
    )


# ============================================================
# 3. COMPATIBILIDADE COM A CI-023
# ============================================================

@pytest.mark.parametrize(
    "linha,qtd,preco",
    [
        ("Vl. Total: 19,99", 2, 10.00),
        ("Vl. Unit.: 10,00 19,99", 2, 10.00),
        ("Vl. Unit.: 10,00", 2, 10.00),
    ]
)
def test_compatibilidade_funcao_anterior(
    linha,
    qtd,
    preco
):

    resultado_original = extrair_valor_total_item(
        linha,
        qtd,
        preco
    )

    resultado_detalhado = (
        extrair_valor_total_item_detalhado(
            linha,
            qtd,
            preco
        )
    )

    assert isinstance(resultado_original, float)

    assert (
        resultado_original
        == resultado_detalhado["valorTotal"]
    )


# ============================================================
# 4. EVITA CAPTURA MONETARIA PARCIAL
# ============================================================

def test_nao_capturar_total_com_casas_excedentes():

    resultado = extrair_valor_total_item_detalhado(
        "Vl. Total: 19,999",
        2,
        10.00
    )

    assert resultado["valorTotal"] == 20.00
    assert resultado["origemValorTotal"] == "calculado"

    assert (
        resultado["metodoExtracaoValorTotal"]
        == "quantidade_x_preco"
    )


# ============================================================
# 5. PRESERVACAO DA ORIGEM DO VALOR ZERO
# ============================================================

def test_preservar_origem_total_zero():

    resultado = extrair_valor_total_item_detalhado(
        "Vl. Total: 0,00",
        1,
        10.00
    )

    assert resultado["valorTotal"] == 0.00
    assert resultado["origemValorTotal"] == "fiscal_extraido"

    assert (
        resultado["metodoExtracaoValorTotal"]
        == "total_explicito"
    )