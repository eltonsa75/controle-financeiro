# ============================================================
# COMPRAS INTELIGENTES
# CI-024.04 - Testes do historico de precos
# ============================================================

from dataclasses import FrozenInstanceError
from datetime import datetime
from decimal import Decimal

import pytest

from historico_precos import (
    RegistroHistoricoPreco,
    identificar_registro_historico,
    agrupar_historico_por_estabelecimento,
)


# ============================================================
# Auxiliar para criar registros de teste
# ============================================================

CNPJ_ASSAI = "06057223042338"

CNPJ_ATACADAO = "75315333026922"


def criar_registro(**alteracoes):

    dados = {
        "item_id": 1,
        "lancamento_id": 10,
        "usuario_id": "usuario-teste-a",
        "estabelecimento": "SUPERMERCADO TESTE",
        "cnpj_emitente": CNPJ_ASSAI,
        "data_emissao": datetime(2026, 12, 19),
        "descricao": "ARROZ KICALDO 5KG",
        "descricao_normalizada": "ARROZ KICALDO 5KG",
        "codigo_produto": "000123",
        "identificador_produto": (
            f"{CNPJ_ASSAI}:000123"
        ),
        "quantidade": Decimal("1"),
        "unidade": "un",
        "preco_unitario": Decimal("25.00"),
        "valor_total": Decimal("25.00"),
    }

    dados.update(alteracoes)

    return RegistroHistoricoPreco(**dados)


# ============================================================
# 1. Protecao do registro original
# ============================================================

def test_registro_imutavel():

    registro = criar_registro()

    with pytest.raises(FrozenInstanceError):

        registro.preco_unitario = Decimal("30.00")


# ============================================================
# 2. Identificacao de CNPJs
# ============================================================

@pytest.mark.parametrize(
    "cnpj_informado,cnpj_esperado",
    [
        (
            "06057223042338",
            "06057223042338"
        ),
        (
            "06.057.223/0423-38",
            "06057223042338"
        ),
        (
            "12.ABC.345/01DE-35",
            "12ABC34501DE35"
        ),
    ]
)
def test_identificar_cnpj(
    cnpj_informado,
    cnpj_esperado
):

    registro = criar_registro(
        cnpj_emitente=cnpj_informado,
        identificador_produto=(
            f"{cnpj_esperado}:000123"
        )
    )

    resultado = identificar_registro_historico(
        registro
    )

    assert resultado["identificado"] is True

    assert resultado["status"] == "identificado"

    assert resultado["cnpj_emitente"] == cnpj_esperado

    assert resultado["chave_historico"] == (
        "usuario-teste-a",
        cnpj_esperado,
        f"{cnpj_esperado}:000123",
    )

    assert resultado["motivos"] == []


# ============================================================
# 3. Preservacao do codigo comercial
# ============================================================

@pytest.mark.parametrize(
    "codigo",
    [
        "000123",
        "Ab-01",
        "A/01.2",
    ]
)
def test_preservar_codigo_comercial(codigo):

    registro = criar_registro(
        codigo_produto=codigo,
        identificador_produto=(
            f"{CNPJ_ASSAI}:{codigo}"
        )
    )

    resultado = identificar_registro_historico(
        registro
    )

    assert resultado["identificado"] is True

    assert resultado["codigo_produto"] == codigo

    assert resultado["identificador_produto"] == (
        f"{CNPJ_ASSAI}:{codigo}"
    )


# ============================================================
# 4. Registros com identificacao inconsistente
# ============================================================

@pytest.mark.parametrize(
    "alteracoes,motivo",
    [
        (
            {"item_id": 0},
            "item_id_invalido"
        ),
        (
            {"item_id": True},
            "item_id_invalido"
        ),
        (
            {"lancamento_id": 0},
            "lancamento_id_invalido"
        ),
        (
            {"usuario_id": None},
            "usuario_id_invalido"
        ),
        (
            {"usuario_id": "   "},
            "usuario_id_invalido"
        ),
        (
            {"usuario_id": " usuario-teste-a"},
            "usuario_id_invalido"
        ),
        (
            {"data_emissao": "2026-12-19"},
            "data_emissao_invalida"
        ),
        (
            {"cnpj_emitente": None},
            "cnpj_ausente"
        ),
        (
            {"cnpj_emitente": "00000000000000"},
            "cnpj_invalido"
        ),
        (
            {"codigo_produto": None},
            "codigo_produto_ausente"
        ),
        (
            {"codigo_produto": "ABC#123"},
            "codigo_produto_invalido"
        ),
        (
            {"codigo_produto": "A" * 101},
            "codigo_produto_invalido"
        ),
        (
            {"identificador_produto": None},
            "identificador_produto_ausente"
        ),
        (
            {
                "identificador_produto":
                    f"{CNPJ_ATACADAO}:000123"
            },
            "identificador_produto_inconsistente"
        ),
        (
            {
                "identificador_produto":
                    f"{CNPJ_ASSAI}:999999"
            },
            "identificador_produto_inconsistente"
        ),
        (
            {"identificador_produto": "A" * 116},
            "identificador_produto_invalido"
        ),
    ]
)
def test_identificacao_inconsistente(
    alteracoes,
    motivo
):

    registro = criar_registro(**alteracoes)

    resultado = identificar_registro_historico(
        registro
    )

    assert resultado["identificado"] is False

    assert resultado["status"] == "revisao"

    assert resultado["chave_historico"] is None

    assert motivo in resultado["motivos"]


# ============================================================
# 5. Isolamento dos grupos
# ============================================================

def test_grupos_separados():

    registros = [

        # Primeira compra do produto
        criar_registro(
            item_id=1,
            lancamento_id=10
        ),

        # Segunda compra do mesmo produto
        criar_registro(
            item_id=2,
            lancamento_id=11
        ),

        # Mesmo produto, outro usuario
        criar_registro(
            item_id=3,
            usuario_id="usuario-teste-b"
        ),

        # Mesmo codigo, outro estabelecimento
        criar_registro(
            item_id=4,
            cnpj_emitente=CNPJ_ATACADAO,
            identificador_produto=(
                f"{CNPJ_ATACADAO}:000123"
            )
        ),

        # Outro produto, mesmo estabelecimento
        criar_registro(
            item_id=5,
            codigo_produto="000456",
            identificador_produto=(
                f"{CNPJ_ASSAI}:000456"
            )
        ),
    ]

    resultado = agrupar_historico_por_estabelecimento(
        registros
    )

    assert resultado["total_registros"] == 5

    assert resultado["total_identificados"] == 5

    assert resultado["total_revisao"] == 0

    assert resultado["total_grupos"] == 4

    chave = (
        "usuario-teste-a",
        CNPJ_ASSAI,
        f"{CNPJ_ASSAI}:000123",
    )

    assert len(resultado["grupos"][chave]) == 2

    assert [
        registro.item_id
        for registro in resultado["grupos"][chave]
    ] == [1, 2]


# ============================================================
# 6. Ordenacao cronologica
# ============================================================

def test_ordenacao_cronologica():

    registros = [
        criar_registro(
            item_id=3,
            lancamento_id=12,
            data_emissao=datetime(2026, 12, 19)
        ),
        criar_registro(
            item_id=2,
            lancamento_id=11,
            data_emissao=datetime(2026, 11, 10)
        ),
        criar_registro(
            item_id=1,
            lancamento_id=10,
            data_emissao=datetime(2026, 10, 15)
        ),
    ]

    resultado = agrupar_historico_por_estabelecimento(
        registros
    )

    grupo = next(
        iter(resultado["grupos"].values())
    )

    assert [
        registro.item_id
        for registro in grupo
    ] == [1, 2, 3]


# ============================================================
# 7. Separacao dos registros em revisao
# ============================================================

def test_separar_registros_em_revisao():

    registros = [
        criar_registro(
            item_id=1
        ),
        criar_registro(
            item_id=2,
            cnpj_emitente=None
        ),
        criar_registro(
            item_id=3,
            identificador_produto=None
        ),
    ]

    resultado = agrupar_historico_por_estabelecimento(
        registros
    )

    assert resultado["total_registros"] == 3

    assert resultado["total_identificados"] == 1

    assert resultado["total_revisao"] == 2

    assert resultado["total_grupos"] == 1

    revisoes = resultado["em_revisao"]

    assert revisoes[0]["registro"].item_id == 2

    assert "cnpj_ausente" in revisoes[0][
        "identificacao"
    ]["motivos"]

    assert revisoes[1]["registro"].item_id == 3

    assert "identificador_produto_ausente" in revisoes[1][
        "identificacao"
    ]["motivos"]


# ============================================================
# 8. Historico sem registros
# ============================================================

def test_historico_vazio():

    resultado = agrupar_historico_por_estabelecimento(
        []
    )

    assert resultado["total_registros"] == 0
    assert resultado["total_identificados"] == 0
    assert resultado["total_revisao"] == 0
    assert resultado["total_grupos"] == 0
    assert resultado["grupos"] == {}
    assert resultado["em_revisao"] == []