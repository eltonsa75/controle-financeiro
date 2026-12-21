# ============================================================
# COMPRAS INTELIGENTES
# CI-024 - Testes de identificacao de variantes
# ============================================================

import pytest

from atributos_produto import extrair_variantes


# ============================================================
# 1. IDENTIFICACAO DE VARIANTES
# ============================================================

@pytest.mark.parametrize(
    "descricao, grupo, variante",
    [
        ("LEITE INTEGRAL 1L", "teor_gordura", "INTEGRAL"),
        ("LEITE DESNATADO 1L", "teor_gordura", "DESNATADO"),
        (
            "LEITE SEMIDESNATADO",
            "teor_gordura",
            "SEMIDESNATADO"
        ),
        (
            "LEITE SEMI DESNATADO",
            "teor_gordura",
            "SEMIDESNATADO"
        ),
        ("LEITE ZERO LACTOSE", "lactose", "SEM LACTOSE"),
        ("LEITE SEM LACTOSE", "lactose", "SEM LACTOSE"),
        ("LEITE COM LACTOSE", "lactose", "COM LACTOSE"),
        ("REFRIGERANTE ZERO ACUCAR", "acucar", "SEM ACUCAR"),
        ("SUCO SEM ACUCAR", "acucar", "SEM ACUCAR"),
        ("SUCO COM ACUCAR", "acucar", "COM ACUCAR"),
        ("CAFE TRADICIONAL", "intensidade", "TRADICIONAL"),
        ("CAFE EXTRAFORTE", "intensidade", "EXTRAFORTE"),
        ("CAFE EXTRA FORTE", "intensidade", "EXTRAFORTE"),
        ("CAFE FORTE", "intensidade", "FORTE"),
        ("IOGURTE MORANGO", "sabor", "MORANGO"),
        ("IOGURTE BATAVO 450G MOR", "sabor", "MORANGO"),
        ("IOGURTE COCO", "sabor", "COCO"),
        ("IOGURTE CHOCOLATE", "sabor", "CHOCOLATE"),
        ("IOGURTE BAUNILHA", "sabor", "BAUNILHA"),
        ("ACUCAR CRISTAL", "tipo_acucar", "CRISTAL"),
        ("ACUCAR REFINADO", "tipo_acucar", "REFINADO"),
        ("ACUCAR DEMERARA", "tipo_acucar", "DEMERARA"),
        ("ACUCAR MASCAVO", "tipo_acucar", "MASCAVO"),
        ("CAFE ORGANICO", "organico", "ORGANICO"),
        ("CAFE CONVENCIONAL", "organico", "CONVENCIONAL"),
    ]
)
def test_identificar_variante(
    descricao,
    grupo,
    variante
):

    resultado = extrair_variantes(descricao)

    assert resultado["identificado"] is True
    assert resultado["status"] == "identificado"
    assert resultado["variantes"][grupo] == variante
    assert resultado["ambiguidades"] == {}


# ============================================================
# 2. VARIANTES SIMULTANEAS COMPATIVEIS
# ============================================================

@pytest.mark.parametrize(
    "descricao, variantes_esperadas",
    [
        (
            "LEITE INTEGRAL SEM LACTOSE",
            {
                "teor_gordura": "INTEGRAL",
                "lactose": "SEM LACTOSE",
            }
        ),
        (
            "ACUCAR DEMERARA ORGANICO NATIVE",
            {
                "tipo_acucar": "DEMERARA",
                "organico": "ORGANICO",
            }
        ),
        (
            "CAFE EXTRAFORTE ORGANICO",
            {
                "intensidade": "EXTRAFORTE",
                "organico": "ORGANICO",
            }
        ),
    ]
)
def test_variantes_compativeis(
    descricao,
    variantes_esperadas
):

    resultado = extrair_variantes(descricao)

    assert resultado["identificado"] is True
    assert resultado["status"] == "identificado"
    assert resultado["variantes"] == variantes_esperadas


# ============================================================
# 3. VARIANTES CONFLITANTES
# ============================================================

@pytest.mark.parametrize(
    "descricao, grupo, variantes_esperadas",
    [
        (
            "LEITE INTEGRAL DESNATADO",
            "teor_gordura",
            ["DESNATADO", "INTEGRAL"],
        ),
        (
            "CAFE TRADICIONAL EXTRAFORTE",
            "intensidade",
            ["EXTRAFORTE", "TRADICIONAL"],
        ),
        (
            "LEITE COM LACTOSE SEM LACTOSE",
            "lactose",
            ["COM LACTOSE", "SEM LACTOSE"],
        ),
        (
            "SUCO COM ACUCAR SEM ACUCAR",
            "acucar",
            ["COM ACUCAR", "SEM ACUCAR"],
        ),
    ]
)
def test_variantes_ambiguas(
    descricao,
    grupo,
    variantes_esperadas
):

    resultado = extrair_variantes(descricao)

    assert resultado["identificado"] is False
    assert resultado["status"] == "ambiguo"

    assert (
        resultado["ambiguidades"][grupo]
        == variantes_esperadas
    )

    assert grupo not in resultado["variantes"]


# ============================================================
# 4. VARIANTES NAO IDENTIFICADAS
# ============================================================

@pytest.mark.parametrize(
    "descricao",
    [
        None,
        "",
        "ARROZ KICALDO 5KG",
        "BANANA NANICA",
        "SACO DE LIXO MOR",
    ]
)
def test_nao_inventar_variantes(descricao):

    resultado = extrair_variantes(descricao)

    assert resultado["identificado"] is False
    assert resultado["status"] == "nao_identificado"
    assert resultado["variantes"] == {}
    assert resultado["ambiguidades"] == {}


# ============================================================
# 5. NORMALIZACAO E REPETICAO
# ============================================================

def test_normalizar_variante_acentuada():

    resultado = extrair_variantes(
        "Açúcar orgânico demerara"
    )

    assert resultado["status"] == "identificado"

    assert resultado["variantes"] == {
        "tipo_acucar": "DEMERARA",
        "organico": "ORGANICO",
    }


def test_nao_duplicar_variante():

    resultado = extrair_variantes(
        "LEITE SEM LACTOSE ZERO LACTOSE"
    )

    assert resultado["status"] == "identificado"

    assert resultado["variantes"] == {
        "lactose": "SEM LACTOSE"
    }

    assert resultado["ambiguidades"] == {}