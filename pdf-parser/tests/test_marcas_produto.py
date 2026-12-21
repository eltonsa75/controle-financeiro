# ============================================================
# COMPRAS INTELIGENTES
# CI-024 - Testes de identificacao de marcas
# ============================================================

import pytest

from atributos_produto import extrair_marca


# ============================================================
# 1. IDENTIFICACAO DE MARCAS CONHECIDAS
# ============================================================

@pytest.mark.parametrize(
    "descricao, marca_esperada",
    [
        ("ARROZ KICALDO 5KG", "KICALDO"),
        ("FEIJAO CAMIL 1KG", "CAMIL"),
        ("LEITE PIRACANJUBA 1L", "PIRACANJUBA"),
        ("IOGURTE BATAVO 450G MOR", "BATAVO"),
        ("PAO FORMA KIM 400G", "KIM"),
        ("BISNAGUINHA PANCO", "PANCO"),
        ("ACUCAR DEMERARA NATIVE", "NATIVE"),
        ("MUSSARELA AURORA FT", "AURORA"),
        ("CAFE TIO JOAO", "TIO JOAO"),
        ("DETERGENTE EM PO OMO", "OMO"),
    ]
)
def test_identificar_marca_conhecida(
    descricao,
    marca_esperada
):

    resultado = extrair_marca(descricao)

    assert resultado["identificado"] is True
    assert resultado["marca"] == marca_esperada
    assert resultado["status"] == "identificado"
    assert resultado["candidatos"] == [marca_esperada]


# ============================================================
# 2. NORMALIZACAO E ALIASES
# ============================================================

@pytest.mark.parametrize(
    "descricao, marca_esperada",
    [
        ("CAFE 3 CORACOES", "3 CORACOES"),
        ("CAFE 3CORACOES", "3 CORACOES"),
        ("Café 3 Corações", "3 CORACOES"),
        ("MAIONESE HELLMANNS", "HELLMANNS"),
        ("MAIONESE HELLMANN'S", "HELLMANNS"),
        ("MN HELLM 2X500G L+P-", "HELLMANNS"),
        ("LTE PIRACANJ 1L", "PIRACANJUBA"),
        ("arroz tio joão 5kg", "TIO JOAO"),
    ]
)
def test_identificar_alias_marca(
    descricao,
    marca_esperada
):

    resultado = extrair_marca(descricao)

    assert resultado["identificado"] is True
    assert resultado["marca"] == marca_esperada
    assert resultado["status"] == "identificado"


# ============================================================
# 3. MARCAS DESCONHECIDAS
# ============================================================

@pytest.mark.parametrize(
    "descricao",
    [
        None,
        "",
        "BANANA NANICA",
        "BATATA LAVADA",
        "PEPINO COMUM",
        "ARROZ MARCA DESCONHECIDA 5KG",
    ]
)
def test_nao_inventar_marca(descricao):

    resultado = extrair_marca(descricao)

    assert resultado["identificado"] is False
    assert resultado["marca"] is None
    assert resultado["status"] == "nao_identificado"
    assert resultado["candidatos"] == []


# ============================================================
# 4. PROTECAO CONTRA FALSOS POSITIVOS
# ============================================================

@pytest.mark.parametrize(
    "descricao",
    [
        "TOMOGRAFIA",
        "KIMONO",
        "CAMILE",
        "DOVETAIL",
        "NATIVERE",
    ]
)
def test_nao_identificar_marca_parcial(descricao):

    resultado = extrair_marca(descricao)

    assert resultado["identificado"] is False
    assert resultado["marca"] is None
    assert resultado["status"] == "nao_identificado"


# ============================================================
# 5. MULTIPLAS MARCAS
# ============================================================

@pytest.mark.parametrize(
    "descricao, marcas_esperadas",
    [
        (
            "COMBO ARROZ KICALDO E FEIJAO CAMIL",
            ["CAMIL", "KICALDO"],
        ),
        (
            "KIT SABONETE DOVE E REXONA",
            ["DOVE", "REXONA"],
        ),
        (
            "KIT IOGURTE BATAVO E DANONE",
            ["BATAVO", "DANONE"],
        ),
    ]
)
def test_identificar_marcas_ambiguas(
    descricao,
    marcas_esperadas
):

    resultado = extrair_marca(descricao)

    assert resultado["identificado"] is False
    assert resultado["marca"] is None
    assert resultado["status"] == "ambiguo"
    assert resultado["candidatos"] == marcas_esperadas


# ============================================================
# 6. NAO DUPLICAR MARCA COM ALIASES
# ============================================================

def test_nao_duplicar_marca():

    resultado = extrair_marca(
        "CAFE 3 CORACOES 3CORACOES"
    )

    assert resultado["identificado"] is True
    assert resultado["marca"] == "3 CORACOES"
    assert resultado["candidatos"] == ["3 CORACOES"]