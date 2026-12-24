# ============================================================
# COMPRAS INTELIGENTES
# CI-024 - Testes de confiabilidade dos precos
# ============================================================

from decimal import Decimal

import pytest

from confianca_precos import avaliar_confianca_preco


# ============================================================
# 1. POLITICA DE CONFIABILIDADE E ORIGEM
# ============================================================

@pytest.mark.parametrize(
    "origem,metodo,nivel,status,elegivel,motivo",
    [
        (
            "fiscal_extraido", "total_explicito",
            "alta", "validado", True, None
        ),
        (
            "fiscal_extraido", "total_pos_unitario",
            "alta", "validado", True, None
        ),
        (
            "calculado", "quantidade_x_preco",
            "media", "revisao", False, "valor_calculado"
        ),
        (
            "calculado", None,
            "media", "revisao", False, "valor_calculado"
        ),
        (
            None, None,
            "indeterminada", "revisao", False,
            "origem_nao_verificada"
        ),
        (
            "total_informado_origem_nao_verificada", None,
            "indeterminada", "revisao", False,
            "origem_nao_verificada"
        ),
        (
            "fiscal_extraido", None,
            "indeterminada", "revisao", False,
            "metodo_fiscal_nao_confirmado"
        ),
        (
            "fiscal_extraido", "quantidade_x_preco",
            "indeterminada", "revisao", False,
            "metodo_fiscal_nao_confirmado"
        ),
        (
            "calculado", "total_explicito",
            "indeterminada", "revisao", False,
            "metodo_incompativel"
        ),
    ]
)
def test_politica_confiabilidade(
    origem,
    metodo,
    nivel,
    status,
    elegivel,
    motivo
):

    resultado = avaliar_confianca_preco(
        quantidade="2",
        preco_unitario="10.00",
        valor_total="20.00",
        origem_valor=origem,
        metodo_extracao=metodo
    )

    assert resultado["nivel_confianca"] == nivel
    assert resultado["status"] == status
    assert resultado["motivo"] == motivo

    assert (
        resultado["elegivel_comparacao_financeira"]
        is elegivel
    )

    assert resultado["consistencia_financeira"] is True


# ============================================================
# 2. TOLERANCIA E DIVERGENCIAS FINANCEIRAS
# ============================================================

@pytest.mark.parametrize(
    "quantidade,preco,total,calculado,diferenca,consistente",
    [
        ("0.925", "8.99", "8.31", "8.32", "0.01", True),
        ("1.830", "9.90", "18.11", "18.12", "0.01", True),
        ("2", "10.00", "19.99", "20.00", "0.01", True),
        ("2", "10.00", "20.01", "20.00", "0.01", True),
        ("2", "10.00", "19.98", "20.00", "0.02", False),
        ("2", "10.00", "20.02", "20.00", "0.02", False),
    ]
)
def test_tolerancia_financeira(
    quantidade,
    preco,
    total,
    calculado,
    diferenca,
    consistente
):

    resultado = avaliar_confianca_preco(
        quantidade=quantidade,
        preco_unitario=preco,
        valor_total=total,
        origem_valor="fiscal_extraido",
        metodo_extracao="total_explicito"
    )

    assert (
        resultado["valor_total_informado"]
        == Decimal(total)
    )

    assert (
        resultado["valor_total_calculado"]
        == Decimal(calculado)
    )

    assert (
        resultado["diferenca_financeira"]
        == Decimal(diferenca)
    )

    assert resultado["tolerancia"] == Decimal("0.01")

    assert (
        resultado["consistencia_financeira"]
        is consistente
    )

    assert (
        resultado["elegivel_comparacao_financeira"]
        is consistente
    )

    if consistente:

        assert resultado["nivel_confianca"] == "alta"
        assert resultado["status"] == "validado"

    else:

        assert resultado["nivel_confianca"] == "baixa"
        assert resultado["status"] == "revisao"
        assert resultado["motivo"] == "divergencia_financeira"


# ============================================================
# 3. VALORES AUSENTES OU IGUAIS A ZERO
# ============================================================

@pytest.mark.parametrize(
    "preco,total,motivo",
    [
        ("10.00", None, "valor_total_ausente"),
        ("10.00", "0.00", "valor_total_zero"),
        ("0.00", "20.00", "preco_unitario_zero"),
    ]
)
def test_valores_ausentes_ou_zero(
    preco,
    total,
    motivo
):

    resultado = avaliar_confianca_preco(
        quantidade="2",
        preco_unitario=preco,
        valor_total=total,
        origem_valor="fiscal_extraido",
        metodo_extracao="total_explicito"
    )

    assert resultado["status"] == "revisao"
    assert resultado["motivo"] == motivo

    assert (
        resultado["elegivel_comparacao_financeira"]
        is False
    )


# ============================================================
# 4. DADOS FINANCEIROS INVALIDOS
# ============================================================

@pytest.mark.parametrize(
    "quantidade,preco,total,motivo",
    [
        ("0", "10", "20", "quantidade_invalida"),
        ("-1", "10", "20", "quantidade_invalida"),
        ("NaN", "10", "20", "quantidade_invalida"),
        ("Infinity", "10", "20", "quantidade_invalida"),
        ("abc", "10", "20", "dados_financeiros_invalidos"),

        ("2", "-10", "20", "preco_unitario_invalido"),
        ("2", "NaN", "20", "preco_unitario_invalido"),
        ("2", "Infinity", "20", "preco_unitario_invalido"),
        ("2", "abc", "20", "dados_financeiros_invalidos"),

        ("2", "10", "-20", "valor_total_invalido"),
        ("2", "10", "NaN", "valor_total_invalido"),
        ("2", "10", "Infinity", "valor_total_invalido"),
        ("2", "10", "abc", "valor_total_invalido"),

        (
            "2", "10", "20.001",
            "valor_total_precisao_invalida"
        ),
    ]
)
def test_dados_financeiros_invalidos(
    quantidade,
    preco,
    total,
    motivo
):

    resultado = avaliar_confianca_preco(
        quantidade=quantidade,
        preco_unitario=preco,
        valor_total=total,
        origem_valor="fiscal_extraido",
        metodo_extracao="total_explicito"
    )

    assert resultado["status"] == "invalido"
    assert resultado["nivel_confianca"] == "nenhuma"
    assert resultado["motivo"] == motivo

    assert (
        resultado["elegivel_comparacao_financeira"]
        is False
    )