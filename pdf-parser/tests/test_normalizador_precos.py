# ============================================================
# COMPRAS INTELIGENTES
# CI-024 - Testes de normalizacao de precos
# ============================================================

from decimal import Decimal

import pytest

from normalizador_precos import normalizar_quantidade


# ============================================================
# 1. CONVERSOES VALIDAS
# ============================================================

@pytest.mark.parametrize(
    "quantidade,unidade,esperado,unidade_base,dimensao",
    [
        ("500", "g", "0.5", "kg", "massa"),
        ("2500", "g", "2.5", "kg", "massa"),
        ("1000", "g", "1", "kg", "massa"),
        ("1.350", "kg", "1.350", "kg", "massa"),
        ("0.234", "kg", "0.234", "kg", "massa"),
        ("350", "ml", "0.35", "lt", "volume"),
        ("1500", "ml", "1.5", "lt", "volume"),
        ("1000", "ml", "1", "lt", "volume"),
        ("2", "lt", "2", "lt", "volume"),
        ("1.5", "L", "1.5", "lt", "volume"),
        ("3", "un", "3", "un", "contagem_comercial"),
        ("2", "dz", "24", "un", "contagem_comercial"),
        ("1", "dz", "12", "un", "contagem_comercial"),
    ]
)
def test_normalizar_quantidade_valida(
    quantidade,
    unidade,
    esperado,
    unidade_base,
    dimensao
):

    resultado = normalizar_quantidade(
        quantidade,
        unidade
    )

    assert resultado["identificado"] is True
    assert resultado["status"] == "identificado"
    assert resultado["quantidade_base"] == Decimal(esperado)
    assert resultado["unidade_base"] == unidade_base
    assert resultado["dimensao"] == dimensao
    assert resultado["motivo"] is None


# ============================================================
# 2. ALIASES DE UNIDADES
# ============================================================

@pytest.mark.parametrize(
    "unidade",
    ["UN", "UN9", "UND", "UND9", "UNID", "AM", "BDJ"]
)
def test_normalizar_aliases_unidade(unidade):

    resultado = normalizar_quantidade(2, unidade)

    assert resultado["identificado"] is True
    assert resultado["quantidade_base"] == Decimal("2")
    assert resultado["unidade_base"] == "un"


# ============================================================
# 3. QUANTIDADES INVALIDAS
# ============================================================

@pytest.mark.parametrize(
    "quantidade",
    [
        None,
        "",
        "abc",
        0,
        -1,
        "NaN",
        "Infinity",
        "-Infinity",
    ]
)
def test_rejeitar_quantidade_invalida(quantidade):

    resultado = normalizar_quantidade(
        quantidade,
        "kg"
    )

    assert resultado["identificado"] is False
    assert resultado["status"] == "invalido"
    assert resultado["motivo"] == "quantidade_invalida"
    assert resultado["quantidade_base"] is None


# ============================================================
# 4. UNIDADES DESCONHECIDAS
# ============================================================

@pytest.mark.parametrize(
    "unidade",
    [None, "", "XYZ", "XX", 123]
)
def test_rejeitar_unidade_desconhecida(unidade):

    resultado = normalizar_quantidade(1, unidade)

    assert resultado["identificado"] is False
    assert resultado["status"] == "invalido"
    assert resultado["motivo"] == "unidade_desconhecida"


# ============================================================
# 5. QUANTIDADES COMERCIAIS FRACIONARIAS
# ============================================================

@pytest.mark.parametrize(
    "quantidade,unidade",
    [
        ("0.310", "un"),
        ("1.295", "un"),
        ("2.4", "un"),
        ("1.5", "pc"),
        ("0.5", "pct"),
        ("1.5", "cx"),
        ("0.5", "dz"),
    ]
)
def test_quantidade_comercial_fracionaria(
    quantidade,
    unidade
):

    resultado = normalizar_quantidade(
        quantidade,
        unidade
    )

    assert resultado["identificado"] is False
    assert resultado["status"] == "revisao"

    assert (
        resultado["motivo"]
        == "quantidade_comercial_fracionaria"
    )

    assert resultado["quantidade_base"] is None


# ============================================================
# 6. EMBALAGENS SEM CONTEUDO IDENTIFICADO
# ============================================================

@pytest.mark.parametrize(
    "unidade",
    ["pc", "pct", "cx"]
)
def test_embalagem_exige_conteudo(unidade):

    resultado = normalizar_quantidade(2, unidade)

    assert resultado["identificado"] is False
    assert resultado["status"] == "revisao"
    assert resultado["motivo"] == "conteudo_embalagem_necessario"
    assert resultado["quantidade_base"] is None