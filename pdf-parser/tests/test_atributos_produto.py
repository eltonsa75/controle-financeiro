# ============================================================
# COMPRAS INTELIGENTES
# CI-024 - Testes de extracao de atributos
# ============================================================

from decimal import Decimal

import pytest

from atributos_produto import extrair_conteudo


@pytest.mark.parametrize(
    "descricao, individual, multiplicador, total, unidade, dimensao",
    [
        (
            "ARROZ KICALDO 5KG",
            "5000", 1, "5000", "g", "massa"
        ),
        (
            "IOGURTE BATAVO 450G MOR",
            "450", 1, "450", "g", "massa"
        ),
        (
            "LEITE PIRACANJUBA 1L",
            "1000", 1, "1000", "ml", "volume"
        ),
        (
            "REFRIGERANTE 1,5 L",
            "1500", 1, "1500", "ml", "volume"
        ),
        (
            "MN HELLM 2X500G L+P-",
            "500", 2, "1000", "g", "massa"
        ),
        (
            "SUCO 3 X 200 ML",
            "200", 3, "600", "ml", "volume"
        ),
        (
            "AGUA MINERAL 500ML",
            "500", 1, "500", "ml", "volume"
        ),
        (
            "CAFE 0.5 KG",
            "500", 1, "500", "g", "massa"
        ),
        (
            "REFRIGERANTE 2 LT",
            "2000", 1, "2000", "ml", "volume"
        ),
    ]
)
def test_extrair_conteudo_valido(
    descricao,
    individual,
    multiplicador,
    total,
    unidade,
    dimensao
):
    resultado = extrair_conteudo(descricao)

    assert resultado["identificado"] is True
    assert resultado["status"] == "identificado"

    assert resultado["conteudo_individual"] == Decimal(individual)
    assert resultado["quantidade_embalagem"] == multiplicador
    assert resultado["conteudo_total"] == Decimal(total)
    assert resultado["unidade_base"] == unidade
    assert resultado["dimensao"] == dimensao


@pytest.mark.parametrize(
    "descricao",
    [
        None,
        "",
        "ARROZ KICALDO AGULHINHA T 1",
        "SACO DE LIXO 60X70",
    ]
)
def test_nao_inventar_conteudo(descricao):

    resultado = extrair_conteudo(descricao)

    assert resultado["identificado"] is False
    assert resultado["status"] == "nao_identificado"
    assert resultado["conteudo_total"] is None


@pytest.mark.parametrize(
    "descricao",
    [
        "ARROZ 0KG",
        "MAIONESE 0X500G",
    ]
)
def test_rejeitar_conteudo_invalido(descricao):

    resultado = extrair_conteudo(descricao)

    assert resultado["identificado"] is False
    assert resultado["status"] == "invalido"
    assert resultado["conteudo_total"] is None


@pytest.mark.parametrize(
    "descricao",
    [
        "COMBO ARROZ 5KG FEIJAO 1KG",
        "KIT SHAMPOO 300ML CONDICIONADOR 200ML",
    ]
)
def test_identificar_conteudo_ambiguo(descricao):

    resultado = extrair_conteudo(descricao)

    assert resultado["identificado"] is False
    assert resultado["status"] == "ambiguo"
    assert resultado["conteudo_total"] is None

@pytest.mark.parametrize(
    "descricao",
    [
        "ARROZ 1.000G",
        "ARROZ 1,000G",
    ]
)
def test_separador_numerico_ambiguo(descricao):

    resultado = extrair_conteudo(descricao)

    assert resultado["identificado"] is False
    assert resultado["status"] == "ambiguo"
    assert resultado["conteudo_total"] is None


@pytest.mark.parametrize(
    "descricao",
    [
        "BWELL MAG 500MG 100 S",
        "CREATINA 3G POR DOSE",
        "SUPLEMENTO 5G POR PORCAO",
    ]
)
def test_dosagem_requer_revisao(descricao):

    resultado = extrair_conteudo(descricao)

    assert resultado["identificado"] is False
    assert resultado["status"] == "revisao"
    assert resultado["conteudo_total"] is None


def test_conteudo_decimal_com_tres_casas():

    resultado = extrair_conteudo("CAFE 0.500KG")

    assert resultado["identificado"] is True
    assert resultado["conteudo_total"] == Decimal("500")
    assert resultado["unidade_base"] == "g"