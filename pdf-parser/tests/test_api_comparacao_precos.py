import pytest

from decimal import Decimal
from fastapi.testclient import TestClient

from main import app


ENDPOINT = "/interno/comparacao-precos/analisar"

TOKEN_TESTE = "token-ficticio-ci024-exclusivo-para-testes"

USUARIO = "usuario-ci024-teste"

CNPJ_A = "11222333000181"
CNPJ_B = "12345678000195"
CNPJ_C = "04252011000110"


# ============================================================
# 1. Infraestrutura dos testes
# ============================================================

@pytest.fixture
def cliente(monkeypatch):

    monkeypatch.setenv(
        "CI024_COMPARACAO_INTERNAL_TOKEN",
        TOKEN_TESTE
    )

    with TestClient(app) as client:

        yield client


@pytest.fixture
def headers():

    return {
        "X-Internal-Token": TOKEN_TESTE
    }


def criar_registro(
    item_id,
    cnpj,
    estabelecimento,
    preco,
    usuario=USUARIO
):

    return {
        "item_id": item_id,
        "lancamento_id": item_id + 100,
        "usuario_id": usuario,
        "estabelecimento": estabelecimento,
        "cnpj_emitente": cnpj,

        "data_emissao": "2026-12-29T10:00:00",

        "descricao": "ARROZ KICALDO 5KG",
        "descricao_normalizada": "ARROZ KICALDO 5KG",

        "codigo_produto": "00123",
        "identificador_produto": f"{cnpj}:00123",

        "quantidade": "1",
        "unidade": "un",

        "preco_unitario": preco,
        "valor_total": preco,

        "origem_valor": "fiscal_extraido",
        "metodo_extracao": "total_explicito",

        "quantidade_refere_embalagem": False
    }


def criar_confirmacao(
    registro_a,
    registro_b,
    equivalencia_id=1
):

    return {
        "equivalencia_id": equivalencia_id,
        "versao": 2,

        "usuario_id": USUARIO,

        "identificador_a": (
            registro_a["identificador_produto"]
        ),
        "descricao_a": registro_a["descricao"],

        "identificador_b": (
            registro_b["identificador_produto"]
        ),
        "descricao_b": registro_b["descricao"],

        "revisor_id": USUARIO,

        "referencia": (
            f"equivalencia:{equivalencia_id}:versao:2"
        ),

        "data_confirmacao": "2026-12-29T15:00:00",

        "metodo": "revisao_manual",
        "versao_motor": "1.0.0"
    }


@pytest.fixture
def payload():

    registro_a = criar_registro(
        1,
        CNPJ_A,
        "MERCADO A",
        "29.90"
    )

    registro_b = criar_registro(
        2,
        CNPJ_B,
        "MERCADO B",
        "24.90"
    )

    return {
        "versao_contrato": "1.0.0",
        "usuario_id": USUARIO,

        "item_id_referencia": 1,

        "data_referencia": "2026-12-30",

        "registros": [
            registro_a,
            registro_b
        ],

        "confirmacoes": [
            criar_confirmacao(
                registro_a,
                registro_b
            )
        ]
    }


# ============================================================
# 2. Autenticação interna
# ============================================================

def test_bloquear_servico_sem_token_configurado(
    cliente,
    headers,
    payload,
    monkeypatch
):

    monkeypatch.delenv(
        "CI024_COMPARACAO_INTERNAL_TOKEN",
        raising=False
    )

    resposta = cliente.post(
        ENDPOINT,
        json=payload,
        headers=headers
    )

    assert resposta.status_code == 503


def test_bloquear_requisicao_sem_token(
    cliente,
    payload
):

    resposta = cliente.post(
        ENDPOINT,
        json=payload
    )

    assert resposta.status_code == 401


def test_bloquear_token_invalido(
    cliente,
    payload
):

    resposta = cliente.post(
        ENDPOINT,
        json=payload,
        headers={
            "X-Internal-Token": "token-invalido"
        }
    )

    assert resposta.status_code == 401


# ============================================================
# 3. Ranking e economia potencial
# ============================================================

def test_gerar_ranking_e_economia(
    cliente,
    headers,
    payload
):

    resposta = cliente.post(
        ENDPOINT,
        json=payload,
        headers=headers
    )

    assert resposta.status_code == 200

    dados = resposta.json()

    assert dados["versao_contrato"] == "1.0.0"
    assert dados["versao_motor"] == "1.0.0"

    assert dados["status"] == "classificado"

    assert dados["ranking_disponivel"] is True
    assert dados["economia_disponivel"] is True

    assert dados["preco_atual_confirmado"] is False

    assert dados["total_registros"] == 2
    assert dados["total_estabelecimentos"] == 2
    assert dados["total_comparacoes"] == 1

    assert len(dados["ranking"]) == 2

    assert dados["ranking"][0]["item_id"] == 2
    assert dados["ranking"][0]["posicao"] == 1

    assert dados["ranking"][1]["item_id"] == 1
    assert dados["ranking"][1]["posicao"] == 2

    economia = dados["economia"]

    assert economia["status"] == "economia_identificada"

    assert economia["possui_economia"] is True

    assert Decimal(
        economia["valor_compra_referencia"]
    ) == Decimal("29.90")

    assert Decimal(
        economia["valor_compra_estimado"]
    ) == Decimal("24.90")

    assert Decimal(
        economia["economia_potencial"]
    ) == Decimal("5.00")

    assert Decimal(
        economia["economia_percentual"]
    ) == Decimal("16.72")


def test_calcular_custo_adicional(
    cliente,
    headers,
    payload
):

    payload["item_id_referencia"] = 2

    resposta = cliente.post(
        ENDPOINT,
        json=payload,
        headers=headers
    )

    assert resposta.status_code == 200

    dados = resposta.json()

    assert dados["economia_disponivel"] is True

    economia = dados["economia"]

    assert economia["status"] == "custo_adicional"

    assert economia["possui_economia"] is False

    assert Decimal(
        economia["economia_potencial"]
    ) == Decimal("0.00")

    assert Decimal(
        economia["custo_adicional"]
    ) == Decimal("5.00")


def test_serializar_valores_financeiros_como_strings(
    cliente,
    headers,
    payload
):

    resposta = cliente.post(
        ENDPOINT,
        json=payload,
        headers=headers
    )

    assert resposta.status_code == 200

    dados = resposta.json()

    assert isinstance(
        dados["ranking"][0]["preco_padronizado"],
        str
    )

    assert isinstance(
        dados["economia"]["economia_potencial"],
        str
    )

    assert isinstance(
        dados["economia"]["valor_compra_referencia"],
        str
    )


# ============================================================
# 4. Bloqueio de comparações não confiáveis
# ============================================================

@pytest.mark.parametrize(
    "alteracao",
    [
        "sem_confirmacao",
        "confirmacao_duplicada",
        "origem_fiscal_ausente",
        "valor_total_ausente",
        "preco_desatualizado",
        "descricao_alterada",
        "mesmo_estabelecimento",
        "amostra_insuficiente"
    ]
)
def test_bloquear_comparacao_nao_confiavel(
    cliente,
    headers,
    payload,
    alteracao
):

    if alteracao == "sem_confirmacao":

        payload["confirmacoes"] = []

    elif alteracao == "confirmacao_duplicada":

        payload["confirmacoes"].append(
            payload["confirmacoes"][0].copy()
        )

    elif alteracao == "origem_fiscal_ausente":

        payload["registros"][1]["origem_valor"] = None
        payload["registros"][1]["metodo_extracao"] = None

    elif alteracao == "valor_total_ausente":

        payload["registros"][1]["valor_total"] = None

    elif alteracao == "preco_desatualizado":

        payload["registros"][1]["data_emissao"] = (
            "2026-10-01T10:00:00"
        )

    elif alteracao == "descricao_alterada":

        payload["registros"][1]["descricao"] = (
            "ARROZ OUTRA MARCA 5KG"
        )

    elif alteracao == "mesmo_estabelecimento":

        payload["registros"][1]["cnpj_emitente"] = CNPJ_A

        payload["registros"][1]["identificador_produto"] = (
            f"{CNPJ_A}:00123"
        )

    elif alteracao == "amostra_insuficiente":

        payload["registros"] = payload["registros"][:1]
        payload["confirmacoes"] = []

    resposta = cliente.post(
        ENDPOINT,
        json=payload,
        headers=headers
    )

    assert resposta.status_code == 200

    dados = resposta.json()

    assert dados["ranking_disponivel"] is False
    assert dados["economia_disponivel"] is False

    assert dados["ranking"] == []
    assert dados["economia"] is None

    assert dados["preco_atual_confirmado"] is False


# ============================================================
# 5. Isolamento e validação do contrato
# ============================================================

@pytest.mark.parametrize(
    "alteracao",
    [
        "usuario_diferente",
        "confirmacao_outro_usuario",
        "referencia_inexistente",
        "item_duplicado",
        "versao_invalida",
        "campo_desconhecido",
        "decimal_nan",
        "decimal_infinito",
        "decimal_enviado_como_numero",
        "data_invalida",
        "data_com_fuso",
        "revisor_diferente",
        "auditoria_invalida"
    ]
)
def test_rejeitar_contrato_invalido(
    cliente,
    headers,
    payload,
    alteracao
):

    if alteracao == "usuario_diferente":

        payload["registros"][1]["usuario_id"] = (
            "outro-usuario"
        )

    elif alteracao == "confirmacao_outro_usuario":

        payload["confirmacoes"][0]["usuario_id"] = (
            "outro-usuario"
        )

        payload["confirmacoes"][0]["revisor_id"] = (
            "outro-usuario"
        )

    elif alteracao == "referencia_inexistente":

        payload["item_id_referencia"] = 999

    elif alteracao == "item_duplicado":

        payload["registros"][1]["item_id"] = 1

    elif alteracao == "versao_invalida":

        payload["versao_contrato"] = "2.0.0"

    elif alteracao == "campo_desconhecido":

        payload["campo_nao_autorizado"] = True

    elif alteracao == "decimal_nan":

        payload["registros"][0]["preco_unitario"] = "NaN"

    elif alteracao == "decimal_infinito":

        payload["registros"][0]["quantidade"] = "Infinity"

    elif alteracao == "decimal_enviado_como_numero":

        payload["registros"][0]["preco_unitario"] = 29.90

    elif alteracao == "data_invalida":

        payload["data_referencia"] = "2026-02-31"

    elif alteracao == "data_com_fuso":

        payload["registros"][0]["data_emissao"] = (
            "2026-12-29T10:00:00+00:00"
        )

    elif alteracao == "revisor_diferente":

        payload["confirmacoes"][0]["revisor_id"] = (
            "outro-revisor"
        )

    elif alteracao == "auditoria_invalida":

        payload["confirmacoes"][0]["referencia"] = (
            "referencia-fabricada"
        )

    resposta = cliente.post(
        ENDPOINT,
        json=payload,
        headers=headers
    )

    assert resposta.status_code == 422


# ============================================================
# 6. Confirmações entre múltiplos estabelecimentos
# ============================================================

@pytest.mark.parametrize(
    "confirmar_todos",
    [True, False]
)
def test_ranking_tres_estabelecimentos(
    cliente,
    headers,
    payload,
    confirmar_todos
):

    registro_a = payload["registros"][0]
    registro_b = payload["registros"][1]

    registro_c = criar_registro(
        3,
        CNPJ_C,
        "MERCADO C",
        "22.90"
    )

    payload["registros"].append(registro_c)

    payload["confirmacoes"].append(
        criar_confirmacao(
            registro_a,
            registro_c,
            equivalencia_id=2
        )
    )

    if confirmar_todos:

        payload["confirmacoes"].append(
            criar_confirmacao(
                registro_b,
                registro_c,
                equivalencia_id=3
            )
        )

    resposta = cliente.post(
        ENDPOINT,
        json=payload,
        headers=headers
    )

    assert resposta.status_code == 200

    dados = resposta.json()

    assert dados["ranking_disponivel"] is confirmar_todos

    assert dados["economia_disponivel"] is confirmar_todos

    if confirmar_todos:

        assert dados["total_comparacoes"] == 3

        assert dados["ranking"][0]["item_id"] == 3

        assert Decimal(
            dados["economia"]["economia_potencial"]
        ) == Decimal("7.00")

    else:

        assert dados["ranking"] == []
        assert dados["economia"] is None