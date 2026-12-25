# ============================================================
# COMPRAS INTELIGENTES
# CI-024.04.05 - Testes da qualidade historica
# ============================================================

from datetime import date, datetime, timedelta, timezone
from decimal import Decimal

import pytest

from historico_precos import RegistroHistoricoPreco

from qualidade_historico import (
    avaliar_qualidade_historica,
    avaliar_qualidade_historicos,
)


DATA_REFERENCIA = date(2026, 12, 24)

CNPJ_ASSAI = "06057223042338"


# ============================================================
# Auxiliar para criar indicadores historicos
# ============================================================

def criar_indicadores(
    dias=0,
    compras=3,
    datas=3,
    tipo="validado",
    ambiguo=False,
    **alteracoes
):

    ultima = datetime(2026, 12, 24) - timedelta(
        days=dias
    )

    primeira = ultima - timedelta(
        days=max(datas - 1, 0)
    )

    indicadores = {
        "tipo_serie": tipo,
        "total_compras": compras,
        "total_datas_distintas": datas,
        "primeira_compra": primeira,
        "ultima_compra": ultima,
        "ultimo_preco_ambiguo": ambiguo,
    }

    indicadores.update(alteracoes)

    return indicadores


# ============================================================
# 1. Classificacao da qualidade historica
# ============================================================

@pytest.mark.parametrize(
    "dias,compras,datas,tipo,ambiguo,"
    "qualidade,atualidade,motivo",
    [
        (
            0, 3, 3, "validado", False,
            "alta", "recente", None
        ),
        (
            30, 3, 3, "validado", False,
            "alta", "recente", None
        ),
        (
            31, 3, 3, "validado", False,
            "media", "intermediaria",
            "preco_nao_recente"
        ),
        (
            90, 3, 3, "validado", False,
            "media", "intermediaria",
            "preco_nao_recente"
        ),
        (
            91, 3, 3, "validado", False,
            "baixa", "desatualizada",
            "preco_desatualizado"
        ),
        (
            10, 2, 2, "validado", False,
            "media", "recente",
            "amostra_limitada"
        ),
        (
            5, 1, 1, "validado", False,
            "baixa", "recente",
            "historico_sem_evolucao"
        ),
        (
            5, 4, 1, "validado", False,
            "baixa", "recente",
            "historico_sem_evolucao"
        ),
        (
            5, 3, 3, "estimado", False,
            "baixa", "recente",
            "serie_nao_validada"
        ),
        (
            5, 3, 3, "origem_nao_verificada", False,
            "baixa", "recente",
            "serie_nao_validada"
        ),
        (
            5, 3, 3, "validado", True,
            "baixa", "recente",
            "ultimo_preco_ambiguo"
        ),
    ]
)
def test_classificacao_qualidade(
    dias,
    compras,
    datas,
    tipo,
    ambiguo,
    qualidade,
    atualidade,
    motivo
):

    indicadores = criar_indicadores(
        dias=dias,
        compras=compras,
        datas=datas,
        tipo=tipo,
        ambiguo=ambiguo
    )

    resultado = avaliar_qualidade_historica(
        indicadores,
        DATA_REFERENCIA
    )

    assert resultado["status"] == "classificado"

    assert resultado["nivel_qualidade"] == qualidade

    assert resultado["atualidade"] == atualidade

    assert resultado[
        "dias_desde_ultima_compra"
    ] == dias

    assert resultado[
        "apto_referencia_historica"
    ] is (qualidade == "alta")

    assert resultado[
        "apto_analise_temporal_validada"
    ] is (qualidade in ("alta", "media"))

    assert resultado[
        "possui_evolucao_temporal"
    ] is (datas >= 2)

    if motivo is None:

        assert resultado["motivos"] == []

    else:

        assert motivo in resultado["motivos"]


# ============================================================
# 2. Validacao dos indicadores invalidos
# ============================================================

@pytest.mark.parametrize(
    "alteracoes,motivo",
    [
        (
            {"tipo_serie": []},
            "tipo_serie_invalido"
        ),
        (
            {"total_compras": 0},
            "cobertura_historica_invalida"
        ),
        (
            {"total_datas_distintas": 4},
            "cobertura_historica_invalida"
        ),
        (
            {"total_compras": True},
            "cobertura_historica_invalida"
        ),
        (
            {"primeira_compra": "2026-12-22"},
            "datas_historicas_invalidas"
        ),
        (
            {
                "ultima_compra": datetime(
                    2026, 12, 25
                )
            },
            "datas_historicas_inconsistentes"
        ),
        (
            {
                "primeira_compra": datetime(
                    2026, 12, 25
                )
            },
            "datas_historicas_inconsistentes"
        ),
        (
            {"total_datas_distintas": 1},
            "cobertura_temporal_inconsistente"
        ),
        (
            {"ultimo_preco_ambiguo": None},
            "ambiguidade_preco_invalida"
        ),
        (
            {
                "ultima_compra": datetime(
                    2026, 12, 24,
                    tzinfo=timezone.utc
                )
            },
            "datas_historicas_inconsistentes"
        ),
    ]
)
def test_indicadores_invalidos(
    alteracoes,
    motivo
):

    indicadores = criar_indicadores(
        **alteracoes
    )

    resultado = avaliar_qualidade_historica(
        indicadores,
        DATA_REFERENCIA
    )

    assert resultado["status"] == "invalido"

    assert resultado["nivel_qualidade"] == "nenhuma"

    assert resultado[
        "apto_referencia_historica"
    ] is False

    assert resultado[
        "apto_analise_temporal_validada"
    ] is False

    assert motivo in resultado["motivos"]


def test_indicadores_ausentes():

    resultado = avaliar_qualidade_historica(
        None,
        DATA_REFERENCIA
    )

    assert resultado["status"] == "invalido"

    assert "indicadores_invalidos" in resultado[
        "motivos"
    ]


# ============================================================
# 3. Validacao da data de referencia
# ============================================================

@pytest.mark.parametrize(
    "data_invalida",
    [
        "2026-12-24",
        datetime(2026, 12, 24),
    ]
)
def test_data_referencia_invalida(data_invalida):

    resultado = avaliar_qualidade_historica(
        criar_indicadores(),
        data_invalida
    )

    assert resultado["status"] == "invalido"

    assert "data_referencia_invalida" in resultado[
        "motivos"
    ]


# ============================================================
# Auxiliar para os testes integrados
# ============================================================

def criar_registro(
    item_id,
    lancamento_id,
    data_emissao,
    codigo="000123",
    origem="fiscal_extraido",
    metodo="total_explicito"
):

    return RegistroHistoricoPreco(
        item_id=item_id,
        lancamento_id=lancamento_id,
        usuario_id="usuario-teste",
        estabelecimento="SUPERMERCADO TESTE",
        cnpj_emitente=CNPJ_ASSAI,
        data_emissao=data_emissao,
        descricao="ARROZ",
        descricao_normalizada="ARROZ",
        codigo_produto=codigo,
        identificador_produto=f"{CNPJ_ASSAI}:{codigo}",
        quantidade=Decimal("1"),
        unidade="kg",
        preco_unitario=Decimal("10"),
        valor_total=Decimal("10"),
        origem_valor=origem,
        metodo_extracao=metodo,
    )


# ============================================================
# 4. Integracao com o motor estatistico
# ============================================================

def test_qualidade_historicos_integrados():

    registros = [

        # Serie de qualidade alta
        criar_registro(
            1, 101, datetime(2026, 12, 1)
        ),

        criar_registro(
            2, 102, datetime(2026, 12, 10)
        ),

        criar_registro(
            3, 103, datetime(2026, 12, 20)
        ),

        # Serie de qualidade media
        criar_registro(
            4, 104, datetime(2026, 12, 10),
            codigo="000456"
        ),

        criar_registro(
            5, 105, datetime(2026, 12, 20),
            codigo="000456"
        ),

        # Serie estimada de qualidade baixa
        criar_registro(
            6, 106, datetime(2026, 12, 20),
            origem="calculado",
            metodo="quantidade_x_preco"
        ),

        # Serie de origem desconhecida
        criar_registro(
            7, 107, datetime(2026, 12, 20),
            origem=None,
            metodo=None
        ),
    ]

    resultado = avaliar_qualidade_historicos(
        registros,
        DATA_REFERENCIA
    )

    assert resultado["total_series_avaliadas"] == 4

    assert resultado["total_qualidade_alta"] == 1

    assert resultado["total_qualidade_media"] == 1

    assert resultado["total_qualidade_baixa"] == 2

    assert resultado["total_invalidas"] == 0

    assert resultado[
        "total_aptas_analise_temporal"
    ] == 2

    assert resultado[
        "total_aptas_referencia_historica"
    ] == 1


# ============================================================
# 5. Historico vazio
# ============================================================

def test_qualidade_historico_vazio():

    resultado = avaliar_qualidade_historicos(
        [],
        DATA_REFERENCIA
    )

    assert resultado["total_series_avaliadas"] == 0
    assert resultado["total_qualidade_alta"] == 0
    assert resultado["total_qualidade_media"] == 0
    assert resultado["total_qualidade_baixa"] == 0
    assert resultado["qualidade_series"] == {}


# ============================================================
# 6. Protecao da entrada integrada
# ============================================================

def test_historico_data_referencia_invalida():

    with pytest.raises(ValueError):

        avaliar_qualidade_historicos(
            [],
            "2026-12-24"
        )