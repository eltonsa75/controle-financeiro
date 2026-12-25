# ============================================================
# COMPRAS INTELIGENTES
# CI-024.04.04 - Testes do motor estatistico de precos
# ============================================================

from datetime import datetime, timezone
from decimal import Decimal

import pytest

from historico_precos import RegistroHistoricoPreco

from estatisticas_precos import (
    preparar_registros_historicos,
    construir_series_historicas,
    consolidar_compras_por_serie,
    calcular_indicadores_serie,
    calcular_indicadores_historicos,
)


CNPJ_ASSAI = "06057223042338"

CNPJ_ATACADAO = "75315333026922"


# ============================================================
# Auxiliar para criar registros de teste
# ============================================================

def criar_registro(**alteracoes):

    dados = {
        "item_id": 1,
        "lancamento_id": 10,
        "usuario_id": "usuario-teste-a",
        "estabelecimento": "SUPERMERCADO TESTE",
        "cnpj_emitente": CNPJ_ASSAI,
        "data_emissao": datetime(2026, 12, 10),
        "descricao": "ARROZ",
        "descricao_normalizada": "ARROZ",
        "codigo_produto": "000123",
        "identificador_produto": (
            f"{CNPJ_ASSAI}:000123"
        ),
        "quantidade": Decimal("1"),
        "unidade": "kg",
        "preco_unitario": Decimal("10"),
        "valor_total": Decimal("10"),
        "origem_valor": "fiscal_extraido",
        "metodo_extracao": "total_explicito",
    }

    dados.update(alteracoes)

    return RegistroHistoricoPreco(**dados)


# ============================================================
# 1. Preparacao e deduplicacao
# ============================================================

def test_remover_duplicados_identicos():

    registro = criar_registro()

    resultado = preparar_registros_historicos([
        registro,
        registro,
        registro,
    ])

    assert resultado["total_recebidos"] == 3
    assert resultado["total_preparados"] == 1
    assert resultado["total_duplicados_identicos"] == 2
    assert resultado["total_revisao"] == 0


def test_bloquear_duplicados_conflitantes():

    registros = [
        criar_registro(),

        criar_registro(
            preco_unitario=Decimal("12"),
            valor_total=Decimal("12")
        ),
    ]

    resultado = preparar_registros_historicos(
        registros
    )

    assert resultado["total_preparados"] == 0
    assert resultado["total_registros_conflitantes"] == 2
    assert resultado["total_revisao"] == 2

    for item in resultado["em_revisao"]:

        assert (
            "registro_duplicado_conflitante"
            in item["motivos"]
        )


def test_isolamento_duplicidades_entre_usuarios():

    registros = [
        criar_registro(),

        criar_registro(
            usuario_id="usuario-teste-b"
        ),
    ]

    resultado = preparar_registros_historicos(
        registros
    )

    assert resultado["total_preparados"] == 2
    assert resultado["total_duplicados_identicos"] == 0
    assert resultado["total_registros_conflitantes"] == 0


@pytest.mark.parametrize(
    "alteracoes,motivo",
    [
        (
            {"cnpj_emitente": None},
            "cnpj_ausente"
        ),
        (
            {
                "data_emissao": datetime(
                    2026, 12, 10,
                    tzinfo=timezone.utc
                )
            },
            "data_com_fuso_nao_padronizado"
        ),
        (
            {"item_id": 0},
            "identidade_registro_invalida"
        ),
        (
            {"usuario_id": "   "},
            "identidade_registro_invalida"
        ),
    ]
)
def test_preparacao_registros_em_revisao(
    alteracoes,
    motivo
):

    registro = criar_registro(**alteracoes)

    resultado = preparar_registros_historicos(
        [registro]
    )

    assert resultado["total_preparados"] == 0
    assert resultado["total_revisao"] == 1

    assert motivo in resultado[
        "em_revisao"
    ][0]["motivos"]


# ============================================================
# 2. Classificacao das series financeiras
# ============================================================

@pytest.mark.parametrize(
    "alteracoes,serie_esperada",
    [
        (
            {},
            "validado"
        ),
        (
            {
                "valor_total": None,
                "origem_valor": None,
                "metodo_extracao": None,
            },
            "estimado"
        ),
        (
            {
                "origem_valor": "calculado",
                "metodo_extracao": "quantidade_x_preco",
            },
            "estimado"
        ),
        (
            {
                "origem_valor": None,
                "metodo_extracao": None,
            },
            "origem_nao_verificada"
        ),
        (
            {"metodo_extracao": None},
            None
        ),
        (
            {"valor_total": Decimal("9.95")},
            None
        ),
        (
            {
                "descricao": "MAIONESE 2X500G",
                "unidade": "pct",
            },
            None
        ),
        (
            {"valor_total": None},
            None
        ),
    ]
)
def test_classificar_series(
    alteracoes,
    serie_esperada
):

    registro = criar_registro(**alteracoes)

    resultado = construir_series_historicas(
        [registro]
    )

    if serie_esperada is None:

        assert resultado["total_series"] == 0
        assert resultado["total_revisao"] == 1

    else:

        assert resultado["total_series"] == 1
        assert resultado["total_observacoes"] == 1

        assert resultado[
            f"total_{serie_esperada}"
        ] == 1

        observacao = next(
            iter(resultado["series"].values())
        )[0]

        assert observacao[
            "tipo_serie"
        ] == serie_esperada


# ============================================================
# 3. Separacao por unidade e nivel de confianca
# ============================================================

def test_series_isoladas():

    registros = [
        criar_registro(
            item_id=1,
            lancamento_id=10
        ),

        criar_registro(
            item_id=2,
            lancamento_id=11,
            origem_valor="calculado",
            metodo_extracao="quantidade_x_preco"
        ),

        criar_registro(
            item_id=3,
            lancamento_id=12,
            unidade="lt"
        ),
    ]

    resultado = construir_series_historicas(
        registros
    )

    assert resultado["total_observacoes"] == 3
    assert resultado["total_series"] == 3

    assert resultado["total_validado"] == 2
    assert resultado["total_estimado"] == 1

    assert {
        chave[4]
        for chave in resultado["series"]
    } == {"kg", "lt"}


# ============================================================
# 4. Media ponderada dentro da mesma compra
# ============================================================

def test_consolidacao_media_ponderada():

    registros = [
        criar_registro(
            item_id=1,
            quantidade=Decimal("1"),
            preco_unitario=Decimal("10"),
            valor_total=Decimal("10")
        ),

        criar_registro(
            item_id=2,
            quantidade=Decimal("3"),
            preco_unitario=Decimal("8"),
            valor_total=Decimal("24")
        ),
    ]

    resultado = consolidar_compras_por_serie(
        registros
    )

    assert resultado["total_compras_distintas"] == 1

    assert resultado[
        "total_observacoes_consolidadas"
    ] == 2

    compra = next(
        iter(resultado["series"].values())
    )[0]

    assert compra["total_itens"] == 2

    assert compra["quantidade_base"] == Decimal("4")

    assert compra["valor_total_utilizado"] == Decimal("34")

    assert compra["preco_medio_compra"] == Decimal("8.50")


# ============================================================
# 5. Compras distintas em diferentes series
# ============================================================

def test_compra_presente_em_duas_series():

    registros = [
        criar_registro(item_id=1),

        criar_registro(
            item_id=2,
            origem_valor="calculado",
            metodo_extracao="quantidade_x_preco"
        ),
    ]

    resultado = consolidar_compras_por_serie(
        registros
    )

    assert resultado["total_series"] == 2

    assert resultado["total_compras_distintas"] == 1

    assert resultado["total_compras_por_serie"] == 2


# ============================================================
# 6. Bloqueio das compras conflitantes
# ============================================================

@pytest.mark.parametrize(
    "alteracoes",
    [
        {
            "data_emissao": datetime(2026, 12, 11)
        },
        {
            "cnpj_emitente": CNPJ_ATACADAO,
            "identificador_produto": (
                f"{CNPJ_ATACADAO}:000123"
            ),
        },
    ]
)
def test_lancamento_conflitante(alteracoes):

    registros = [
        criar_registro(item_id=1),

        criar_registro(
            item_id=2,
            **alteracoes
        ),
    ]

    resultado = consolidar_compras_por_serie(
        registros
    )

    assert resultado["total_compras_distintas"] == 0
    assert resultado["total_series"] == 0
    assert resultado["total_revisao"] == 2

    for item in resultado["em_revisao"]:

        assert (
            "dados_lancamento_conflitantes"
            in item["motivos"]
        )


# ============================================================
# 7. Indicadores estatisticos consolidados
# ============================================================

def test_indicadores_estatisticos():

    registros = [

        # Primeira compra: 4kg por R$ 34
        criar_registro(
            item_id=1,
            lancamento_id=10,
            quantidade=Decimal("1"),
            preco_unitario=Decimal("10"),
            valor_total=Decimal("10")
        ),

        criar_registro(
            item_id=2,
            lancamento_id=10,
            quantidade=Decimal("3"),
            preco_unitario=Decimal("8"),
            valor_total=Decimal("24")
        ),

        # Segunda compra: 4kg por R$ 46
        criar_registro(
            item_id=3,
            lancamento_id=11,
            data_emissao=datetime(2026, 12, 19),
            quantidade=Decimal("4"),
            preco_unitario=Decimal("11.50"),
            valor_total=Decimal("46")
        ),
    ]

    resultado = calcular_indicadores_historicos(
        registros
    )

    assert resultado[
        "total_series_com_indicadores"
    ] == 1

    indicadores = next(
        iter(resultado["indicadores"].values())
    )

    assert indicadores["total_compras"] == 2
    assert indicadores["total_itens"] == 3
    assert indicadores["total_datas_distintas"] == 2

    assert indicadores["quantidade_total"] == Decimal("8")

    assert indicadores[
        "valor_total_utilizado"
    ] == Decimal("80")

    assert indicadores["menor_preco"] == Decimal("8.50")

    assert indicadores["maior_preco"] == Decimal("11.50")

    assert indicadores[
        "preco_medio_ponderado"
    ] == Decimal("10")

    assert indicadores["preco_mediano"] == Decimal("10")

    assert indicadores["ultimo_preco"] == Decimal("11.50")

    assert indicadores["possui_evolucao_temporal"] is True

    assert indicadores[
        "variacao_percentual"
    ].quantize(
        Decimal("0.01")
    ) == Decimal("35.29")


# ============================================================
# 8. Historico com apenas uma compra
# ============================================================

def test_historico_uma_compra():

    resultado = calcular_indicadores_historicos(
        [criar_registro()]
    )

    indicadores = next(
        iter(resultado["indicadores"].values())
    )

    assert indicadores["total_compras"] == 1

    assert indicadores["menor_preco"] == Decimal("10")
    assert indicadores["maior_preco"] == Decimal("10")
    assert indicadores["ultimo_preco"] == Decimal("10")

    assert indicadores["variacao_percentual"] is None

    assert indicadores["possui_evolucao_temporal"] is False


# ============================================================
# 9. Ultimo preco ambiguo
# ============================================================

def test_ultimo_preco_ambiguo():

    registros = [
        criar_registro(
            item_id=1,
            lancamento_id=10
        ),

        criar_registro(
            item_id=2,
            lancamento_id=11,
            preco_unitario=Decimal("12"),
            valor_total=Decimal("12")
        ),
    ]

    resultado = calcular_indicadores_historicos(
        registros
    )

    indicadores = next(
        iter(resultado["indicadores"].values())
    )

    assert indicadores["total_compras"] == 2

    assert indicadores["ultimo_preco_ambiguo"] is True

    assert indicadores["ultimo_preco"] is None

    assert indicadores[
        "preco_medio_ultima_data"
    ] == Decimal("11")

    assert indicadores["variacao_percentual"] is None


# ============================================================
# 10. Compras no mesmo horario com precos iguais
# ============================================================

def test_ultimo_preco_igual_mesma_data():

    registros = [
        criar_registro(
            item_id=1,
            lancamento_id=10
        ),

        criar_registro(
            item_id=2,
            lancamento_id=11
        ),
    ]

    resultado = calcular_indicadores_historicos(
        registros
    )

    indicadores = next(
        iter(resultado["indicadores"].values())
    )

    assert indicadores["ultimo_preco"] == Decimal("10")

    assert indicadores["ultimo_preco_ambiguo"] is False

    assert indicadores["variacao_percentual"] is None


# ============================================================
# 11. Historico vazio
# ============================================================

def test_indicadores_historico_vazio():

    resultado = calcular_indicadores_historicos([])

    assert resultado["total_compras_distintas"] == 0
    assert resultado["total_series"] == 0
    assert resultado["total_series_com_indicadores"] == 0
    assert resultado["indicadores"] == {}


# ============================================================
# 12. Indicadores isolados por confiabilidade
# ============================================================

def test_indicadores_series_separadas():

    registros = [
        criar_registro(
            item_id=1,
            lancamento_id=10
        ),

        criar_registro(
            item_id=2,
            lancamento_id=11,
            preco_unitario=Decimal("15"),
            valor_total=Decimal("15"),
            origem_valor="calculado",
            metodo_extracao="quantidade_x_preco"
        ),

        criar_registro(
            item_id=3,
            lancamento_id=12,
            preco_unitario=Decimal("20"),
            valor_total=Decimal("20"),
            origem_valor=None,
            metodo_extracao=None
        ),
    ]

    resultado = calcular_indicadores_historicos(
        registros
    )

    assert resultado["total_series_com_indicadores"] == 3

    series = {
        indicadores["tipo_serie"]: indicadores
        for indicadores in resultado["indicadores"].values()
    }

    assert series["validado"][
        "preco_medio_ponderado"
    ] == Decimal("10")

    assert series["estimado"][
        "preco_medio_ponderado"
    ] == Decimal("15")

    assert series["origem_nao_verificada"][
        "preco_medio_ponderado"
    ] == Decimal("20")


# ============================================================
# 13. Bloqueio de unidades incompativeis
# ============================================================

def test_indicadores_unidades_incompativeis():

    registros = [
        criar_registro(
            item_id=1,
            lancamento_id=10,
            unidade="kg"
        ),

        criar_registro(
            item_id=2,
            lancamento_id=11,
            unidade="lt"
        ),
    ]

    resultado = consolidar_compras_por_serie(
        registros
    )

    compras = [
        compra
        for serie in resultado["series"].values()
        for compra in serie
    ]

    with pytest.raises(ValueError):

        calcular_indicadores_serie(compras)