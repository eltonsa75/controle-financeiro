# ============================================================
# COMPRAS INTELIGENTES
# CI-024 - Testes do motor de equivalencia
# ============================================================

import pytest

from equivalencia_produto import comparar_produtos


# ============================================================
# 1. CANDIDATOS EQUIVALENTES
# ============================================================

@pytest.mark.parametrize(
    "descricao_a, descricao_b",
    [
        (
            "ARROZ KICALDO 5KG",
            "ARROZ KICALDO 5KG",
        ),
        (
            "arroz kicaldo 5kg",
            "ARROZ KICALDO 5KG",
        ),
        (
            "LEITE ITALAC INTEGRAL 1L",
            "LEITE ITALAC INTEGRAL 1L",
        ),
        (
            "MN HELLM 2X500G L+P-",
            "MAIONESE HELLMANNS 2X500G L P",
        ),
        (
            "IOGURTE BATAVO 450G MOR",
            "IOGURTE BATAVO 450G MOR",
        ),
    ]
)
def test_candidatos_equivalentes(
    descricao_a,
    descricao_b
):

    resultado = comparar_produtos(
        descricao_a,
        descricao_b
    )

    assert resultado["status"] == "candidato_equivalente"
    assert resultado["similaridade"] == 100.0
    assert resultado["incompatibilidades"] == []

    # Igualdade textual ainda nao confirma identidade.
    assert resultado["equivalencia_confirmada"] is False


# ============================================================
# 2. PRODUTOS DIFERENTES
# ============================================================

@pytest.mark.parametrize(
    "descricao_a, descricao_b, motivo",
    [
        (
            "ARROZ KICALDO 5KG",
            "ARROZ CAMIL 5KG",
            "marcas_diferentes",
        ),
        (
            "ARROZ KICALDO 5KG",
            "ARROZ KICALDO 1KG",
            "conteudos_diferentes",
        ),
        (
            "LEITE ITALAC INTEGRAL 1L",
            "LEITE ITALAC DESNATADO 1L",
            "variantes_diferentes:teor_gordura",
        ),
        (
            "MAIONESE HELLMANNS 2X500G",
            "MAIONESE HELLMANNS 1KG",
            "embalagens_diferentes",
        ),
        (
            "IOGURTE BATAVO 450G MORANGO",
            "IOGURTE BATAVO 450G COCO",
            "variantes_diferentes:sabor",
        ),
        (
            "LEITE ITALAC 1L",
            "LEITE ITALAC 1KG",
            "dimensoes_diferentes",
        ),
    ]
)
def test_produtos_diferentes(
    descricao_a,
    descricao_b,
    motivo
):

    resultado = comparar_produtos(
        descricao_a,
        descricao_b
    )

    assert resultado["status"] == "diferente"
    assert resultado["equivalencia_confirmada"] is False
    assert motivo in resultado["incompatibilidades"]


# ============================================================
# 3. PRODUTOS QUE NECESSITAM REVISAO
# ============================================================

@pytest.mark.parametrize(
    "descricao_a, descricao_b, motivo",
    [
        (
            "ARROZ KICALDO",
            "ARROZ KICALDO 5KG",
            "conteudo_ausente_ou_ambiguo",
        ),
        (
            "ARROZ 5KG",
            "ARROZ 5KG",
            "marca_ausente_ou_ambigua",
        ),
        (
            "LEITE ITALAC INTEGRAL 1L",
            "LEITE ITALAC 1L",
            "variante_ausente:teor_gordura",
        ),
        (
            "LEITE ITALAC INTEGRAL DESNATADO 1L",
            "LEITE ITALAC INTEGRAL 1L",
            "variantes_ambiguas",
        ),
        (
            "",
            "ARROZ KICALDO 5KG",
            "descricao_ausente",
        ),
        (
            None,
            "ARROZ KICALDO 5KG",
            "descricao_ausente",
        ),
        (
            "CAFE 3 CORACOES 500G",
            "CAFE 3CORACOES 500G",
            "descricao_normalizada_diferente",
        ),
        (
            "MAIONESE HELLMANNS 1KG",
            "MAIONESE HELLMANNS 1000G",
            "descricao_normalizada_diferente",
        ),
    ]
)
def test_produtos_em_revisao(
    descricao_a,
    descricao_b,
    motivo
):

    resultado = comparar_produtos(
        descricao_a,
        descricao_b
    )

    assert resultado["status"] == "revisao"
    assert resultado["equivalencia_confirmada"] is False
    assert motivo in resultado["motivos"]
    assert resultado["incompatibilidades"] == []


# ============================================================
# 4. REGRESSAO - CASO REAL WMS E ATACADAO
# ============================================================

def test_regressao_arroz_kicaldo_notas_reais():

    resultado = comparar_produtos(
        "ARROZ KICALDO AG.T.1",
        "ARROZ KICALDO AGULHINHA T.1"
    )

    assert resultado["similaridade"] == 100.0
    assert resultado["status"] == "revisao"
    assert resultado["equivalencia_confirmada"] is False

    assert (
        "conteudo_ausente_ou_ambiguo"
        in resultado["motivos"]
    )


# ============================================================
# 5. SIMETRIA DA COMPARACAO
# ============================================================

@pytest.mark.parametrize(
    "descricao_a, descricao_b",
    [
        (
            "ARROZ KICALDO 5KG",
            "ARROZ CAMIL 5KG",
        ),
        (
            "ARROZ KICALDO",
            "ARROZ KICALDO 5KG",
        ),
        (
            "ARROZ KICALDO 5KG",
            "ARROZ KICALDO 5KG",
        ),
    ]
)
def test_simetria_da_comparacao(
    descricao_a,
    descricao_b
):

    resultado_ab = comparar_produtos(
        descricao_a,
        descricao_b
    )

    resultado_ba = comparar_produtos(
        descricao_b,
        descricao_a
    )

    assert resultado_ab["status"] == resultado_ba["status"]

    assert (
        resultado_ab["similaridade"]
        == resultado_ba["similaridade"]
    )

    assert (
        resultado_ab["incompatibilidades"]
        == resultado_ba["incompatibilidades"]
    )

    assert (
        resultado_ab["motivos"]
        == resultado_ba["motivos"]
    )