# ============================================================
# COMPRAS INTELIGENTES
# CI-024 - Testes de normalizacao de precos
# ============================================================

from decimal import Decimal

import pytest

from normalizador_precos import (
    normalizar_quantidade,
    calcular_preco_padronizado,
)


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

# ============================================================
# CI-024.03.03 - Calculo do preco padronizado
# ============================================================


# ============================================================
# 7. CALCULO COM VALOR TOTAL INFORMADO
# ============================================================

@pytest.mark.parametrize(
    "quantidade,unidade,total,esperado,unidade_base",
    [
        ("1.350", "kg", "8.10", "6.00", "kg"),
        ("500", "g", "22.50", "45.00", "kg"),
        ("2500", "g", "30.00", "12.00", "kg"),
        ("350", "ml", "3.50", "10.00", "lt"),
        ("1500", "ml", "9.00", "6.00", "lt"),
        ("2", "lt", "14.00", "7.00", "lt"),
        ("3", "un", "12.00", "4.00", "un"),
        ("2", "dz", "24.00", "1.00", "un"),
    ]
)
def test_calcular_preco_com_valor_total(
    quantidade,
    unidade,
    total,
    esperado,
    unidade_base
):

    resultado = calcular_preco_padronizado(
        quantidade=quantidade,
        unidade=unidade,
        valor_total=total
    )

    assert resultado["identificado"] is True
    assert resultado["status"] == "identificado"

    assert (
        resultado["preco_padronizado"]
        == Decimal(esperado)
    )

    assert resultado["unidade_base"] == unidade_base

    assert (
        resultado["valor_total_utilizado"]
        == Decimal(total)
    )

    assert (
        resultado["origem_valor"]
        == "total_informado_origem_nao_verificada"
    )


# ============================================================
# 8. CALCULO SEM VALOR TOTAL INFORMADO
# ============================================================

@pytest.mark.parametrize(
    "quantidade,unidade,preco,total,esperado",
    [
        ("1.350", "kg", "6.00", "8.10", "6.00"),
        ("2", "un", "4.50", "9.00", "4.50"),
        ("500", "g", "0.045", "22.50", "45.00"),
        ("2", "dz", "12.00", "24.00", "1.00"),
        ("0.125", "kg", "10.04", "1.26", "10.08"),
    ]
)
def test_calcular_preco_sem_valor_total(
    quantidade,
    unidade,
    preco,
    total,
    esperado
):

    resultado = calcular_preco_padronizado(
        quantidade=quantidade,
        unidade=unidade,
        preco_unitario=preco
    )

    assert resultado["identificado"] is True
    assert resultado["status"] == "identificado"
    assert resultado["origem_valor"] == "calculado"

    assert (
        resultado["valor_total_utilizado"]
        == Decimal(total)
    )

    assert (
        resultado["preco_padronizado"]
        == Decimal(esperado)
    )


# ============================================================
# 9. PRIORIDADE DO VALOR TOTAL
# ============================================================

def test_priorizar_valor_total_informado():

    resultado = calcular_preco_padronizado(
        quantidade="2",
        unidade="kg",
        preco_unitario="10.00",
        valor_total="19.50"
    )

    assert resultado["identificado"] is True

    assert (
        resultado["valor_total_utilizado"]
        == Decimal("19.50")
    )

    assert (
        resultado["preco_padronizado"]
        == Decimal("9.75")
    )

    assert (
        resultado["origem_valor"]
        == "total_informado_origem_nao_verificada"
    )


# ============================================================
# 10. VALORES FINANCEIROS INVALIDOS
# ============================================================

@pytest.mark.parametrize(
    "preco,total,motivo",
    [
        (None, None, "preco_ausente"),
        ("-10", None, "preco_invalido"),
        ("NaN", None, "preco_invalido"),
        ("Infinity", None, "preco_invalido"),
        ("10", "-20", "valor_total_invalido"),
        ("10", "NaN", "valor_total_invalido"),
        ("10", "Infinity", "valor_total_invalido"),
        ("10", "abc", "valor_financeiro_invalido"),
    ]
)
def test_rejeitar_valores_financeiros_invalidos(
    preco,
    total,
    motivo
):

    resultado = calcular_preco_padronizado(
        quantidade="2",
        unidade="kg",
        preco_unitario=preco,
        valor_total=total
    )

    assert resultado["identificado"] is False
    assert resultado["status"] == "invalido"
    assert resultado["motivo"] == motivo
    assert resultado["preco_padronizado"] is None


# ============================================================
# 11. VALOR TOTAL ZERO
# ============================================================

@pytest.mark.parametrize(
    "preco,total",
    [
        ("10.00", "0"),
        ("0", None),
        (None, "0.00"),
    ]
)
def test_valor_total_zero_requer_revisao(
    preco,
    total
):

    resultado = calcular_preco_padronizado(
        quantidade="2",
        unidade="un",
        preco_unitario=preco,
        valor_total=total
    )

    assert resultado["identificado"] is False
    assert resultado["status"] == "revisao"
    assert resultado["motivo"] == "valor_total_zero"
    assert resultado["preco_padronizado"] is None


# ============================================================
# 12. PROPAGACAO DAS VALIDACOES DE UNIDADES
# ============================================================

@pytest.mark.parametrize(
    "quantidade,unidade,status,motivo",
    [
        ("0", "kg", "invalido", "quantidade_invalida"),
        ("-1", "kg", "invalido", "quantidade_invalida"),
        ("1", "XYZ", "invalido", "unidade_desconhecida"),
        (
            "0.310",
            "un",
            "revisao",
            "quantidade_comercial_fracionaria"
        ),
        (
            "2",
            "cx",
            "revisao",
            "conteudo_embalagem_necessario"
        ),
    ]
)
def test_preco_respeita_validacao_unidades(
    quantidade,
    unidade,
    status,
    motivo
):

    resultado = calcular_preco_padronizado(
        quantidade=quantidade,
        unidade=unidade,
        valor_total="10.00"
    )

    assert resultado["identificado"] is False
    assert resultado["status"] == status
    assert resultado["motivo"] == motivo
    assert resultado["preco_padronizado"] is None


# ============================================================
# 13. PRESERVACAO DA PRECISAO MONETARIA
# ============================================================

def test_preservar_precisao_preco_padronizado():

    resultado = calcular_preco_padronizado(
        quantidade="750",
        unidade="g",
        valor_total="10.00"
    )

    preco = resultado["preco_padronizado"]

    assert resultado["identificado"] is True
    assert isinstance(preco, Decimal)

    assert preco.quantize(
        Decimal("0.000001")
    ) == Decimal("13.333333")

    # Nao deve arredondar para duas casas decimais
    # durante a comparacao interna.

    assert preco != Decimal("13.33")