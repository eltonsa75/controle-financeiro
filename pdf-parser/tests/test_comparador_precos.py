from dataclasses import replace
from datetime import date, datetime, timedelta, timezone
from decimal import Decimal

import pytest

from historico_precos import RegistroHistoricoPreco

from comparador_precos import (
    ConfirmacaoEquivalencia,
    avaliar_identidade_comparacao,
    avaliar_preco_elegivel,
    avaliar_comparabilidade_precos,
    gerar_ranking_precos,
    calcular_economia_potencial,
    classificar_confianca_comparacao,
)


DATA_REFERENCIA = date(2026, 12, 24)

CNPJ_ATACADAO = "75315333026922"
CNPJ_ASSAI = "06057223042338"
CNPJ_WMS = "93209765063976"

USUARIO = "usuario_teste_ci024"


# ============================================================
# DADOS SINTETICOS
# ============================================================

def criar_registro(
    item_id=1,
    cnpj=CNPJ_ATACADAO,
    estabelecimento="ATACADAO",
    codigo="001",
    preco="25.00",
    quantidade="2",
    dias=2,
    descricao="ARROZ KICALDO 5KG",
):

    return RegistroHistoricoPreco(
        item_id=item_id,
        lancamento_id=item_id,
        usuario_id=USUARIO,
        estabelecimento=estabelecimento,
        cnpj_emitente=cnpj,
        data_emissao=(
            datetime(2026, 12, 24)
            - timedelta(days=dias)
        ),
        descricao=descricao,
        descricao_normalizada=descricao,
        codigo_produto=codigo,
        identificador_produto=f"{cnpj}:{codigo}",
        quantidade=Decimal(quantidade),
        unidade="un",
        preco_unitario=Decimal(preco),
        valor_total=(
            Decimal(preco) * Decimal(quantidade)
        ),
        origem_valor="fiscal_extraido",
        metodo_extracao="total_explicito",
        quantidade_refere_embalagem=True,
    )


def criar_confirmacao(registro_a, registro_b):

    return ConfirmacaoEquivalencia(
        usuario_id=registro_a.usuario_id,
        identificador_a=registro_a.identificador_produto,
        identificador_b=registro_b.identificador_produto,
        descricao_a=registro_a.descricao,
        descricao_b=registro_b.descricao,
        revisor_id="revisor_teste",
        referencia="evidencia_sintetica_ci024",
        data_confirmacao=datetime(2026, 12, 24),
        metodo="revisao_manual",
    )


@pytest.fixture
def registros():

    a = criar_registro()

    b = criar_registro(
        item_id=2,
        cnpj=CNPJ_ASSAI,
        estabelecimento="ASSAI",
        codigo="002",
        preco="23.00",
    )

    return a, b


# ============================================================
# 1. IDENTIDADE E EQUIVALENCIA
# ============================================================

def test_identidade_confirmada(registros):

    a, b = registros

    resultado = avaliar_identidade_comparacao(
        a,
        b,
        criar_confirmacao(a, b)
    )

    assert resultado["elegivel_identidade"] is True
    assert resultado["equivalencia_confirmada"] is True


def test_equivalencia_sem_confirmacao(registros):

    a, b = registros

    resultado = avaliar_identidade_comparacao(a, b)

    assert resultado["elegivel_identidade"] is False


def test_confirmacao_ordem_invertida(registros):

    a, b = registros

    resultado = avaliar_identidade_comparacao(
        a,
        b,
        criar_confirmacao(b, a)
    )

    assert resultado["elegivel_identidade"] is True


def test_bloquear_usuario_diferente(registros):

    a, b = registros

    b = replace(
        b,
        usuario_id="outro_usuario"
    )

    resultado = avaliar_identidade_comparacao(
        a,
        b,
        criar_confirmacao(a, b)
    )

    assert resultado["elegivel_identidade"] is False


def test_bloquear_mesmo_estabelecimento(registros):

    a, _ = registros

    b = replace(
        a,
        item_id=3,
        lancamento_id=3
    )

    resultado = avaliar_identidade_comparacao(
        a,
        b,
        criar_confirmacao(a, b)
    )

    assert resultado["elegivel_identidade"] is False


def test_bloquear_marcas_diferentes(registros):

    a, b = registros

    b = replace(
        b,
        descricao="ARROZ CAMIL 5KG"
    )

    resultado = avaliar_identidade_comparacao(
        a,
        b,
        criar_confirmacao(a, b)
    )

    assert resultado["elegivel_identidade"] is False


def test_bloquear_embalagens_diferentes(registros):

    a, b = registros

    b = replace(
        b,
        descricao="ARROZ KICALDO 1KG"
    )

    resultado = avaliar_identidade_comparacao(
        a,
        b,
        criar_confirmacao(a, b)
    )

    assert resultado["elegivel_identidade"] is False


def test_confirmacao_sem_evidencia(registros):

    a, b = registros

    confirmacao = replace(
        criar_confirmacao(a, b),
        referencia=""
    )

    resultado = avaliar_identidade_comparacao(
        a,
        b,
        confirmacao
    )

    assert resultado["elegivel_identidade"] is False


def test_confirmacao_descricao_alterada(registros):

    a, b = registros

    confirmacao = replace(
        criar_confirmacao(a, b),
        descricao_b="OUTRO PRODUTO"
    )

    resultado = avaliar_identidade_comparacao(
        a,
        b,
        confirmacao
    )

    assert resultado["elegivel_identidade"] is False


# ============================================================
# 2. ELEGIBILIDADE DOS PRECOS
# ============================================================

def test_preco_elegivel():

    registro = criar_registro()

    resultado = avaliar_preco_elegivel(
        registro,
        DATA_REFERENCIA
    )

    assert resultado["elegivel_preco"] is True
    assert resultado["preco_padronizado"] == Decimal("5.00")
    assert resultado["unidade_base"] == "kg"


@pytest.mark.parametrize(
    "dias, esperado",
    [
        (0, True),
        (7, True),
        (30, True),
        (31, False),
        (-1, False),
    ]
)
def test_atualidade_preco(dias, esperado):

    registro = criar_registro(dias=dias)

    resultado = avaliar_preco_elegivel(
        registro,
        DATA_REFERENCIA
    )

    assert resultado["elegivel_preco"] is esperado


@pytest.mark.parametrize(
    "origem, metodo",
    [
        (None, None),
        ("calculado", "quantidade_x_preco"),
        ("fiscal_extraido", None),
        ("fiscal_extraido", "metodo_desconhecido"),
    ]
)
def test_bloquear_origem_nao_validada(origem, metodo):

    registro = replace(
        criar_registro(),
        origem_valor=origem,
        metodo_extracao=metodo
    )

    resultado = avaliar_preco_elegivel(
        registro,
        DATA_REFERENCIA
    )

    assert resultado["elegivel_preco"] is False


def test_bloquear_divergencia_financeira():

    registro = replace(
        criar_registro(),
        valor_total=Decimal("60.00")
    )

    resultado = avaliar_preco_elegivel(
        registro,
        DATA_REFERENCIA
    )

    assert resultado["elegivel_preco"] is False


def test_bloquear_valor_fiscal_ausente():

    registro = replace(
        criar_registro(),
        valor_total=None
    )

    resultado = avaliar_preco_elegivel(
        registro,
        DATA_REFERENCIA
    )

    assert resultado["elegivel_preco"] is False


def test_bloquear_cnpj_ausente():

    registro = replace(
        criar_registro(),
        cnpj_emitente=None
    )

    resultado = avaliar_preco_elegivel(
        registro,
        DATA_REFERENCIA
    )

    assert resultado["elegivel_preco"] is False


def test_bloquear_data_com_fuso_horario():

    registro = criar_registro()

    registro = replace(
        registro,
        data_emissao=registro.data_emissao.replace(
            tzinfo=timezone.utc
        )
    )

    resultado = avaliar_preco_elegivel(
        registro,
        DATA_REFERENCIA
    )

    assert resultado["elegivel_preco"] is False


# ============================================================
# 3. COMPARABILIDADE E CONFIANCA
# ============================================================

def test_comparacao_valida(registros):

    a, b = registros

    resultado = avaliar_comparabilidade_precos(
        a,
        b,
        DATA_REFERENCIA,
        criar_confirmacao(a, b)
    )

    assert resultado["elegivel_comparacao"] is True
    assert resultado["preco_a"] == Decimal("5.00")
    assert resultado["preco_b"] == Decimal("4.60")

    confianca = resultado["confianca_comparacao"]

    assert confianca["nivel_confianca"] == "alta"
    assert confianca["preco_atual_confirmado"] is False


@pytest.mark.parametrize(
    "dias_a, dias_b, elegivel, confianca",
    [
        (2, 2, True, "alta"),
        (4, 7, True, "alta"),
        (1, 5, True, "media"),
        (2, 9, True, "media"),
        (2, 10, False, None),
        (23, 30, True, "media"),
        (24, 31, False, None),
    ]
)
def test_limites_temporais_comparacao(
    registros,
    dias_a,
    dias_b,
    elegivel,
    confianca
):

    a, b = registros

    a = replace(
        a,
        data_emissao=(
            datetime(2026, 12, 24)
            - timedelta(days=dias_a)
        )
    )

    b = replace(
        b,
        data_emissao=(
            datetime(2026, 12, 24)
            - timedelta(days=dias_b)
        )
    )

    resultado = avaliar_comparabilidade_precos(
        a,
        b,
        DATA_REFERENCIA,
        criar_confirmacao(a, b)
    )

    assert resultado["elegivel_comparacao"] is elegivel

    if elegivel:

        assert (
            resultado["confianca_comparacao"]
            ["nivel_confianca"]
            == confianca
        )


def test_bloquear_confirmacao_futura(registros):

    a, b = registros

    confirmacao = replace(
        criar_confirmacao(a, b),
        data_confirmacao=datetime(2026, 12, 25)
    )

    resultado = avaliar_comparabilidade_precos(
        a,
        b,
        DATA_REFERENCIA,
        confirmacao
    )

    assert resultado["elegivel_comparacao"] is False


def test_confianca_comparacao_invalida():

    resultado = classificar_confianca_comparacao(
        None
    )

    assert resultado["apto_exibir_comparacao"] is False
    assert resultado["nivel_confianca"] == "nenhuma"


# ============================================================
# 4. RANKING
# ============================================================

def test_ranking_dois_estabelecimentos(registros):

    a, b = registros

    resultado = gerar_ranking_precos(
        [a, b],
        DATA_REFERENCIA,
        [criar_confirmacao(a, b)]
    )

    assert resultado["ranking_disponivel"] is True
    assert resultado["total_estabelecimentos"] == 2

    ranking = resultado["ranking"]

    assert ranking[0]["estabelecimento"] == "ASSAI"
    assert ranking[0]["posicao"] == 1

    assert ranking[1]["estabelecimento"] == "ATACADAO"
    assert ranking[1]["posicao"] == 2


def test_ranking_com_empate(registros):

    a, b = registros

    b = replace(
        b,
        preco_unitario=Decimal("25.00"),
        valor_total=Decimal("50.00")
    )

    resultado = gerar_ranking_precos(
        [a, b],
        DATA_REFERENCIA,
        [criar_confirmacao(a, b)]
    )

    assert resultado["ranking_disponivel"] is True

    assert [
        item["posicao"]
        for item in resultado["ranking"]
    ] == [1, 1]


def test_ranking_tres_estabelecimentos(registros):

    a, b = registros

    c = criar_registro(
        item_id=3,
        cnpj=CNPJ_WMS,
        estabelecimento="WMS",
        codigo="003",
        preco="26.50"
    )

    resultado = gerar_ranking_precos(
        [a, b, c],
        DATA_REFERENCIA,
        [
            criar_confirmacao(a, b),
            criar_confirmacao(a, c),
            criar_confirmacao(b, c),
        ]
    )

    assert resultado["ranking_disponivel"] is True
    assert resultado["total_comparacoes"] == 3

    assert [
        item["estabelecimento"]
        for item in resultado["ranking"]
    ] == [
        "ASSAI",
        "ATACADAO",
        "WMS",
    ]


def test_ranking_sem_todas_confirmacoes(registros):

    a, b = registros

    c = criar_registro(
        item_id=3,
        cnpj=CNPJ_WMS,
        estabelecimento="WMS",
        codigo="003"
    )

    resultado = gerar_ranking_precos(
        [a, b, c],
        DATA_REFERENCIA,
        [
            criar_confirmacao(a, b),
            criar_confirmacao(a, c),
        ]
    )

    assert resultado["ranking_disponivel"] is False


def test_ranking_estabelecimento_duplicado(registros):

    a, b = registros

    resultado = gerar_ranking_precos(
        [a, b, a],
        DATA_REFERENCIA,
        [criar_confirmacao(a, b)]
    )

    assert resultado["ranking_disponivel"] is False


def test_ranking_amostra_insuficiente(registros):

    a, _ = registros

    resultado = gerar_ranking_precos(
        [a],
        DATA_REFERENCIA
    )

    assert resultado["ranking_disponivel"] is False


# ============================================================
# 5. ECONOMIA POTENCIAL
# ============================================================

def test_calcular_economia_potencial(registros):

    a, b = registros

    resultado = calcular_economia_potencial(
        a,
        b,
        DATA_REFERENCIA,
        criar_confirmacao(a, b)
    )

    assert resultado["economia_disponivel"] is True
    assert resultado["possui_economia"] is True

    assert resultado["quantidade_base"] == Decimal("10")
    assert resultado["valor_compra_referencia"] == Decimal("50.00")
    assert resultado["valor_compra_estimado"] == Decimal("46.00")
    assert resultado["economia_potencial"] == Decimal("4.00")
    assert resultado["economia_percentual"] == Decimal("8.00")


def test_calcular_custo_adicional(registros):

    a, b = registros

    resultado = calcular_economia_potencial(
        b,
        a,
        DATA_REFERENCIA,
        criar_confirmacao(b, a)
    )

    assert resultado["economia_disponivel"] is True
    assert resultado["possui_economia"] is False
    assert resultado["economia_potencial"] == Decimal("0.00")
    assert resultado["custo_adicional"] == Decimal("4.00")


def test_economia_precos_iguais(registros):

    a, b = registros

    b = replace(
        b,
        preco_unitario=Decimal("25.00"),
        valor_total=Decimal("50.00")
    )

    resultado = calcular_economia_potencial(
        a,
        b,
        DATA_REFERENCIA,
        criar_confirmacao(a, b)
    )

    assert resultado["economia_disponivel"] is True
    assert resultado["possui_economia"] is False
    assert resultado["economia_potencial"] == Decimal("0.00")
    assert resultado["economia_percentual"] == Decimal("0.00")


def test_economia_sem_confirmacao(registros):

    a, b = registros

    resultado = calcular_economia_potencial(
        a,
        b,
        DATA_REFERENCIA
    )

    assert resultado["economia_disponivel"] is False


def test_economia_quantidades_diferentes(registros):

    a, b = registros

    b = replace(
        b,
        quantidade=Decimal("1"),
        valor_total=Decimal("23.00")
    )

    resultado = calcular_economia_potencial(
        a,
        b,
        DATA_REFERENCIA,
        criar_confirmacao(a, b)
    )

    # A simulacao deve utilizar os 10 kg da compra
    # original, e nao os 5 kg da compra alternativa.

    assert resultado["economia_disponivel"] is True
    assert resultado["valor_compra_estimado"] == Decimal("46.00")
    assert resultado["economia_potencial"] == Decimal("4.00")

    # ============================================================
# 6. TESTES COMPLEMENTARES DE SEGURANCA E PRECISAO
# ============================================================

def test_ranking_bloquear_usuarios_diferentes(registros):

    a, b = registros

    b = replace(
        b,
        usuario_id="outro_usuario"
    )

    resultado = gerar_ranking_precos(
        [a, b],
        DATA_REFERENCIA,
        [criar_confirmacao(a, b)]
    )

    assert resultado["ranking_disponivel"] is False
    assert resultado["ranking"] == []


def test_ranking_confirmacao_duplicada(registros):

    a, b = registros

    confirmacao = criar_confirmacao(a, b)

    resultado = gerar_ranking_precos(
        [a, b],
        DATA_REFERENCIA,
        [confirmacao, confirmacao]
    )

    assert resultado["ranking_disponivel"] is False


def test_economia_precisao_percentual(registros):

    a, b = registros

    a = replace(
        a,
        preco_unitario=Decimal("24.99"),
        valor_total=Decimal("49.98")
    )

    b = replace(
        b,
        preco_unitario=Decimal("23.33"),
        valor_total=Decimal("46.66")
    )

    resultado = calcular_economia_potencial(
        a,
        b,
        DATA_REFERENCIA,
        criar_confirmacao(a, b)
    )

    assert resultado["economia_disponivel"] is True
    assert resultado["economia_potencial"] == Decimal("3.32")
    assert resultado["economia_percentual"] == Decimal("6.64")


def test_economia_preservar_valor_fiscal_original(registros):

    a, b = registros

    a = replace(
        a,
        valor_total=Decimal("50.01")
    )

    resultado = calcular_economia_potencial(
        a,
        b,
        DATA_REFERENCIA,
        criar_confirmacao(a, b)
    )

    assert resultado["economia_disponivel"] is True

    assert resultado[
        "valor_compra_referencia"
    ] == Decimal("50.01")

    assert resultado[
        "economia_potencial"
    ] == Decimal("4.01")


def test_confianca_intervalo_inconsistente(registros):

    a, b = registros

    comparacao = avaliar_comparabilidade_precos(
        a,
        b,
        DATA_REFERENCIA,
        criar_confirmacao(a, b)
    )

    assert comparacao["elegivel_comparacao"] is True

    comparacao["intervalo_dias"] = 5

    resultado = classificar_confianca_comparacao(
        comparacao
    )

    assert resultado["apto_exibir_comparacao"] is False
    assert resultado["nivel_confianca"] == "nenhuma"