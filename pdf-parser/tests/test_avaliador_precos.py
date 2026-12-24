# ============================================================
# COMPRAS INTELIGENTES
# CI-024 - Testes integrados do avaliador de precos
# ============================================================

from decimal import Decimal

import pytest

from avaliador_precos import avaliar_preco_para_comparacao


# ============================================================
# 1. Precos validos para comparacao
# ============================================================

@pytest.mark.parametrize(
    "descricao,quantidade,unidade,preco,total,"
    "confirmado,preco_esperado,unidade_esperada",
    [
        (
            "CARNE BOVINA", "2", "kg", "30", "60",
            False, "30", "kg"
        ),
        (
            "QUEIJO", "500", "g", "0.04", "20",
            False, "40", "kg"
        ),
        (
            "LEITE", "2", "lt", "6", "12",
            False, "6", "lt"
        ),
        (
            "SUCO", "500", "ml", "0.01", "5",
            False, "10", "lt"
        ),
        (
            "ARROZ KICALDO 5KG", "1", "un", "25", "25",
            False, "5", "kg"
        ),
        (
            "MAIONESE HELLMANNS 2X500G", "2", "pct",
            "20", "40", True, "20", "kg"
        ),
        (
            "OVOS", "1", "dz", "12", "12",
            False, "1", "un"
        ),
    ]
)
def test_precos_validos(
    descricao,
    quantidade,
    unidade,
    preco,
    total,
    confirmado,
    preco_esperado,
    unidade_esperada
):

    resultado = avaliar_preco_para_comparacao(
        descricao=descricao,
        quantidade=quantidade,
        unidade=unidade,
        preco_unitario=preco,
        valor_total=total,
        origem_valor="fiscal_extraido",
        metodo_extracao="total_explicito",
        quantidade_refere_embalagem=confirmado
    )

    assert resultado["status"] == "validado"
    assert resultado["elegivel_comparacao"] is True
    assert resultado["nivel_confianca"] == "alta"

    assert resultado["preco_padronizado"] == Decimal(
        preco_esperado
    )

    assert resultado["unidade_base"] == unidade_esperada
    assert resultado["origem_valor"] == "fiscal_extraido"
    assert resultado["motivos"] == []


# ============================================================
# 2. Tolerancia de arredondamento fiscal
# ============================================================

@pytest.mark.parametrize(
    "quantidade,preco,total",
    [
        ("0.925", "8.99", "8.31"),
        ("1.830", "9.90", "18.11"),
    ]
)
def test_tolerancia_arredondamento(
    quantidade,
    preco,
    total
):

    resultado = avaliar_preco_para_comparacao(
        descricao="PRODUTO HORTIFRUTI",
        quantidade=quantidade,
        unidade="kg",
        preco_unitario=preco,
        valor_total=total,
        origem_valor="fiscal_extraido",
        metodo_extracao="total_pos_unitario"
    )

    assert resultado["status"] == "validado"
    assert resultado["elegivel_comparacao"] is True

    assert resultado["confianca"][
        "diferenca_financeira"
    ] == Decimal("0.01")


# ============================================================
# 3. Produtos que necessitam de revisao
# ============================================================

@pytest.mark.parametrize(
    "descricao,quantidade,unidade,preco,total,"
    "origem,metodo,motivo",
    [
        (
            "ARROZ", "2", "kg", "10", "20",
            "calculado", "quantidade_x_preco",
            "valor_calculado"
        ),
        (
            "ARROZ", "2", "kg", "10", "20",
            None, None,
            "origem_nao_verificada"
        ),
        (
            "ARROZ", "2", "kg", "10", "20",
            "fiscal_extraido", None,
            "metodo_fiscal_nao_confirmado"
        ),
        (
            "ARROZ", "2", "kg", "10", "19.95",
            "fiscal_extraido", "total_explicito",
            "divergencia_financeira"
        ),
        (
            "MAIONESE 2X500G", "1", "pct", "20", "20",
            "fiscal_extraido", "total_explicito",
            "quantidade_embalagem_nao_confirmada"
        ),
        (
            "ARROZ KICALDO", "1", "un", "25", "25",
            "fiscal_extraido", "total_explicito",
            "conteudo_embalagem_nao_identificado"
        ),
        (
            "COMBO ARROZ 5KG FEIJAO 1KG",
            "1", "pct", "30", "30",
            "fiscal_extraido", "total_explicito",
            "conteudo_embalagem_ambiguo"
        ),
        (
            "QUEIJO", "0.31", "un", "40", "12.40",
            "fiscal_extraido", "total_explicito",
            "quantidade_comercial_fracionaria"
        ),
        (
            "ARROZ", "2", "kg", "10", "0",
            "fiscal_extraido", "total_explicito",
            "valor_total_zero"
        ),
        (
            "ARROZ", "2", "kg", "0", "20",
            "fiscal_extraido", "total_explicito",
            "preco_unitario_zero"
        ),
        (
            "PRODUTO", "0.001", "kg", "1", "0.01",
            "fiscal_extraido", "total_explicito",
            "valor_calculado_zero"
        ),
    ]
)
def test_precos_em_revisao(
    descricao,
    quantidade,
    unidade,
    preco,
    total,
    origem,
    metodo,
    motivo
):

    resultado = avaliar_preco_para_comparacao(
        descricao=descricao,
        quantidade=quantidade,
        unidade=unidade,
        preco_unitario=preco,
        valor_total=total,
        origem_valor=origem,
        metodo_extracao=metodo
    )

    assert resultado["status"] == "revisao"
    assert resultado["elegivel_comparacao"] is False
    assert motivo in resultado["motivos"]


# ============================================================
# 4. Protecao da origem dos valores calculados
# ============================================================

def test_fallback_sem_valor_total():

    resultado = avaliar_preco_para_comparacao(
        descricao="ARROZ",
        quantidade="2",
        unidade="kg",
        preco_unitario="10"
    )

    assert resultado["status"] == "revisao"
    assert resultado["elegivel_comparacao"] is False
    assert resultado["origem_valor"] == "calculado"
    assert resultado["nivel_confianca"] == "media"

    assert resultado[
        "preco_padronizado"
    ] == Decimal("10")

    assert resultado["normalizacao"][
        "valor_total_utilizado"
    ] == Decimal("20")

    assert "valor_calculado" in resultado["motivos"]


def test_fallback_nao_pode_ser_promovido_para_fiscal():

    resultado = avaliar_preco_para_comparacao(
        descricao="ARROZ",
        quantidade="2",
        unidade="kg",
        preco_unitario="10",
        valor_total=None,
        origem_valor="fiscal_extraido",
        metodo_extracao="total_explicito"
    )

    assert resultado["status"] == "revisao"
    assert resultado["elegivel_comparacao"] is False
    assert resultado["origem_valor"] == "calculado"

    assert (
        "origem_incompativel_com_total_ausente"
        in resultado["motivos"]
    )


# ============================================================
# 5. Validacao de dados invalidos
# ============================================================

@pytest.mark.parametrize(
    "quantidade,unidade,preco,total,motivo",
    [
        ("-1", "kg", "10", "20", "quantidade_invalida"),
        ("0", "kg", "10", "20", "quantidade_invalida"),
        ("NaN", "kg", "10", "20", "quantidade_invalida"),
        ("2", "xyz", "10", "20", "unidade_desconhecida"),
        ("2", "kg", "-10", "20", "preco_unitario_invalido"),
        ("2", "kg", "10", "-20", "valor_total_invalido"),
        ("2", "kg", "10", "20.001", "valor_total_precisao_invalida"),
    ]
)
def test_precos_invalidos(
    quantidade,
    unidade,
    preco,
    total,
    motivo
):

    resultado = avaliar_preco_para_comparacao(
        descricao="PRODUTO TESTE",
        quantidade=quantidade,
        unidade=unidade,
        preco_unitario=preco,
        valor_total=total,
        origem_valor="fiscal_extraido",
        metodo_extracao="total_explicito"
    )

    assert resultado["status"] == "invalido"
    assert resultado["elegivel_comparacao"] is False
    assert motivo in resultado["motivos"]


# ============================================================
# 6. Protecao contra metadados invalidos
# ============================================================

@pytest.mark.parametrize(
    "origem,metodo",
    [
        (123, "total_explicito"),
        ("fiscal_extraido", ["total_explicito"]),
        ("fiscal_extraido", {"metodo": "total_explicito"}),
    ]
)
def test_metadados_invalidos(origem, metodo):

    resultado = avaliar_preco_para_comparacao(
        descricao="ARROZ",
        quantidade="2",
        unidade="kg",
        preco_unitario="10",
        valor_total="20",
        origem_valor=origem,
        metodo_extracao=metodo
    )

    assert resultado["status"] == "revisao"
    assert resultado["elegivel_comparacao"] is False

    assert (
        "metadados_origem_invalidos"
        in resultado["motivos"]
    )


# ============================================================
# 7. Regressao contra dupla conversao de quantidade
# ============================================================

def test_nao_multiplicar_novamente_produto_vendido_por_kg():

    resultado = avaliar_preco_para_comparacao(
        descricao="QUEIJO MUSSARELA 500G",
        quantidade="1.5",
        unidade="kg",
        preco_unitario="40",
        valor_total="60",
        origem_valor="fiscal_extraido",
        metodo_extracao="total_explicito"
    )

    assert resultado["status"] == "validado"
    assert resultado["elegivel_comparacao"] is True
    assert resultado["quantidade_base"] == Decimal("1.5")
    assert resultado["preco_padronizado"] == Decimal("40")

    assert resultado["normalizacao"][
        "origem_quantidade"
    ] == "unidade_informada"