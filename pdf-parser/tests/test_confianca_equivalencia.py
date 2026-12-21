# ============================================================
# COMPRAS INTELIGENTES
# CI-024 - Testes de confianca na equivalencia
# ============================================================

import pytest

from confianca_equivalencia import avaliar_equivalencia


# ============================================================
# 1. DESCRICOES PADRONIZADAS EQUIVALENTES
# ============================================================

@pytest.mark.parametrize(
    "descricao_a, descricao_b, descricao_esperada",
    [
        (
            "MAIONESE HELLMANNS 1KG",
            "MAIONESE HELLMANNS 1000G",
            "MAIONESE HELLMANNS 1X1000G",
        ),
        (
            "LEITE ITALAC 1L",
            "LEITE ITALAC 1000ML",
            "LEITE ITALAC 1X1000ML",
        ),
        (
            "CAFE 3CORACOES 500G",
            "CAFE 3 CORACOES 500G",
            "CAFE 3 CORACOES 1X500G",
        ),
        (
            "LEITE ITALAC 1,5L",
            "LEITE ITALAC 1500ML",
            "LEITE ITALAC 1X1500ML",
        ),
        (
            "MAIONESE HELLMANNS 2X500G",
            "MAIONESE HELLMANNS 2 X 0.5KG",
            "MAIONESE HELLMANNS 2X500G",
        ),
    ]
)
def test_equivalencia_descricao_padronizada(
    descricao_a,
    descricao_b,
    descricao_esperada
):

    resultado = avaliar_equivalencia(
        descricao_a,
        descricao_b
    )

    assert resultado["status"] == "candidato_equivalente"
    assert resultado["nivel_confianca"] == "alta"

    assert (
        resultado["metodo_confianca"]
        == "descricao_padronizada"
    )

    assert (
        resultado["descricao_comparacao_a"]
        == descricao_esperada
    )

    assert (
        resultado["descricao_comparacao_b"]
        == descricao_esperada
    )

    assert resultado["equivalencia_confirmada"] is False


# ============================================================
# 2. DESCRICOES NORMALIZADAS IGUAIS
# ============================================================

@pytest.mark.parametrize(
    "descricao_a, descricao_b",
    [
        (
            "ARROZ KICALDO 5KG",
            "ARROZ KICALDO 5KG",
        ),
        (
            "leite italac integral 1l",
            "LEITE ITALAC INTEGRAL 1L",
        ),
    ]
)
def test_confianca_alta_descricao_normalizada(
    descricao_a,
    descricao_b
):

    resultado = avaliar_equivalencia(
        descricao_a,
        descricao_b
    )

    assert resultado["status"] == "candidato_equivalente"
    assert resultado["nivel_confianca"] == "alta"

    assert (
        resultado["metodo_confianca"]
        == "descricao_normalizada"
    )

    assert resultado["equivalencia_confirmada"] is False


# ============================================================
# 3. INCOMPATIBILIDADES IMPEDEM EQUIVALENCIA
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
            "MAIONESE HELLMANNS 2X500G",
            "MAIONESE HELLMANNS 1KG",
            "embalagens_diferentes",
        ),
        (
            "LEITE ITALAC INTEGRAL 1L",
            "LEITE ITALAC DESNATADO 1000ML",
            "variantes_diferentes:teor_gordura",
        ),
        (
            "IOGURTE BATAVO 450G MORANGO",
            "IOGURTE BATAVO 450G COCO",
            "variantes_diferentes:sabor",
        ),
    ]
)
def test_incompatibilidades_preservadas(
    descricao_a,
    descricao_b,
    motivo
):

    resultado = avaliar_equivalencia(
        descricao_a,
        descricao_b
    )

    assert resultado["status"] == "diferente"
    assert resultado["nivel_confianca"] == "incompativel"
    assert resultado["equivalencia_confirmada"] is False

    assert motivo in resultado["incompatibilidades"]


# ============================================================
# 4. CASOS QUE DEVEM PERMANECER EM REVISAO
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
            "ARROZ 5000G",
            "marca_ausente_ou_ambigua",
        ),
        (
            "LEITE ITALAC INTEGRAL 1L",
            "LEITE ITALAC 1000ML",
            "variante_ausente:teor_gordura",
        ),
        (
            "CAFE 3CORACOES 1.000G",
            "CAFE 3 CORACOES 1KG",
            "conteudo_ausente_ou_ambiguo",
        ),
        (
            "ARROZ KICALDO 5KG",
            "FEIJAO KICALDO 5KG",
            "descricao_normalizada_diferente",
        ),
        (
            "ARROZ KICALDO AG.T.1",
            "ARROZ KICALDO AGULHINHA T.1",
            "conteudo_ausente_ou_ambiguo",
        ),
    ]
)
def test_preservar_revisao(
    descricao_a,
    descricao_b,
    motivo
):

    resultado = avaliar_equivalencia(
        descricao_a,
        descricao_b
    )

    assert resultado["status"] == "revisao"
    assert resultado["nivel_confianca"] == "revisao"
    assert resultado["equivalencia_confirmada"] is False

    assert motivo in resultado["motivos"]


# ============================================================
# 5. SIMETRIA DA POLITICA DE CONFIANCA
# ============================================================

@pytest.mark.parametrize(
    "descricao_a, descricao_b",
    [
        (
            "LEITE ITALAC 1L",
            "LEITE ITALAC 1000ML",
        ),
        (
            "MAIONESE HELLMANNS 2X500G",
            "MAIONESE HELLMANNS 1KG",
        ),
    ]
)
def test_simetria_confianca(
    descricao_a,
    descricao_b
):

    resultado_ab = avaliar_equivalencia(
        descricao_a,
        descricao_b
    )

    resultado_ba = avaliar_equivalencia(
        descricao_b,
        descricao_a
    )

    assert resultado_ab["status"] == resultado_ba["status"]

    assert (
        resultado_ab["nivel_confianca"]
        == resultado_ba["nivel_confianca"]
    )

    assert (
        resultado_ab["metodo_confianca"]
        == resultado_ba["metodo_confianca"]
    )

    assert (
        resultado_ab["equivalencia_confirmada"]
        is False
    )

    # ============================================================
# CI-024 - REGRESSAO DA AUDITORIA COM DADOS REAIS
# ============================================================

@pytest.mark.parametrize(
    "descricao_a, descricao_b, motivo",
    [
        (
            "RF.BOV.MOIDA CHULETAO CONG.",
            "BOV.MOIDA CHULETAO",
            "conteudo_ausente_ou_ambiguo",
        ),
        (
            "BISNAGUINHA KIM",
            "BISNAG KIM 300G",
            "conteudo_ausente_ou_ambiguo",
        ),
    ]
)
def test_regressao_auditoria_dados_reais(
    descricao_a,
    descricao_b,
    motivo
):

    resultado = avaliar_equivalencia(
        descricao_a,
        descricao_b
    )

    assert resultado["status"] == "revisao"

    assert resultado["nivel_confianca"] == "revisao"

    assert resultado["equivalencia_confirmada"] is False

    assert motivo in resultado["motivos"]