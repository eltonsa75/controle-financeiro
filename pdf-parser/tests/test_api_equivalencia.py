# ============================================================
# COMPRAS INTELIGENTES
# CI-024.06.04 - Testes da API de equivalencia
# ============================================================

import pytest

from fastapi.testclient import TestClient

import api_equivalencia

from main import app


ROTA = "/interno/equivalencias/avaliar"


@pytest.fixture
def client():

    with TestClient(
        app,
        raise_server_exceptions=False,
    ) as cliente:

        yield cliente


# ============================================================
# 1. Candidato equivalente
# ============================================================

def test_candidato_equivalente(client):

    resposta = client.post(
        ROTA,
        json={
            "descricao_a": "ARROZ KICALDO 5KG",
            "descricao_b": "ARROZ KICALDO 5000G",
        },
    )

    assert resposta.status_code == 200

    dados = resposta.json()

    assert dados["versao_contrato"] == "1.0.0"

    assert dados["versao_motor"] == (
        api_equivalencia.VERSAO_CONFIANCA_EQUIVALENCIA
    )

    assert dados["status"] == "candidato_equivalente"
    assert dados["nivel_confianca"] == "alta"

    assert dados["metodo_confianca"] == (
        "descricao_padronizada"
    )

    assert dados["equivalencia_confirmada"] is False
    assert dados["incompatibilidades"] == []


# ============================================================
# 2. Descricoes identicas
# ============================================================

def test_descricoes_identicas(client):

    resposta = client.post(
        ROTA,
        json={
            "descricao_a": "ARROZ KICALDO 5KG",
            "descricao_b": "ARROZ KICALDO 5KG",
        },
    )

    assert resposta.status_code == 200

    dados = resposta.json()

    assert dados["status"] == "candidato_equivalente"
    assert dados["nivel_confianca"] == "alta"

    assert dados["metodo_confianca"] == (
        "descricao_normalizada"
    )

    assert dados["equivalencia_confirmada"] is False


# ============================================================
# 3. Conteudos diferentes
# ============================================================

def test_conteudos_diferentes(client):

    resposta = client.post(
        ROTA,
        json={
            "descricao_a": "ARROZ KICALDO 5KG",
            "descricao_b": "ARROZ KICALDO 1KG",
        },
    )

    assert resposta.status_code == 200

    dados = resposta.json()

    assert dados["status"] == "diferente"
    assert dados["nivel_confianca"] == "incompativel"

    assert "conteudos_diferentes" in (
        dados["incompatibilidades"]
    )

    assert dados["equivalencia_confirmada"] is False


# ============================================================
# 4. Marca nao identificada
# ============================================================

def test_produtos_em_revisao(client):

    resposta = client.post(
        ROTA,
        json={
            "descricao_a": "ARROZ 5KG",
            "descricao_b": "ARROZ 5KG",
        },
    )

    assert resposta.status_code == 200

    dados = resposta.json()

    assert dados["status"] == "revisao"
    assert dados["nivel_confianca"] == "revisao"
    assert dados["equivalencia_confirmada"] is False


# ============================================================
# 5. Contrato de resposta
# ============================================================

def test_contrato_resposta(client):

    resposta = client.post(
        ROTA,
        json={
            "descricao_a": "ARROZ KICALDO 5KG",
            "descricao_b": "ARROZ KICALDO 5000G",
        },
    )

    assert resposta.status_code == 200

    dados = resposta.json()

    assert set(dados.keys()) == {
        "versao_contrato",
        "versao_motor",
        "status",
        "nivel_confianca",
        "metodo_confianca",
        "equivalencia_confirmada",
        "motivos",
        "incompatibilidades",
    }

    assert isinstance(dados["motivos"], list)

    assert isinstance(
        dados["incompatibilidades"],
        list,
    )


# ============================================================
# 6. Validacao de entradas invalidas
# ============================================================

@pytest.mark.parametrize(
    "payload",
    [
        {},
        {"descricao_a": "ARROZ KICALDO 5KG"},
        {"descricao_b": "ARROZ KICALDO 5KG"},

        {
            "descricao_a": "",
            "descricao_b": "ARROZ KICALDO 5KG",
        },

        {
            "descricao_a": "   ",
            "descricao_b": "ARROZ KICALDO 5KG",
        },

        {
            "descricao_a": "ARROZ KICALDO 5KG",
            "descricao_b": "",
        },

        {
            "descricao_a": "ARROZ KICALDO 5KG",
            "descricao_b": "   ",
        },

        {
            "descricao_a": None,
            "descricao_b": "ARROZ KICALDO 5KG",
        },

        {
            "descricao_a": 123,
            "descricao_b": "ARROZ KICALDO 5KG",
        },

        {
            "descricao_a": True,
            "descricao_b": "ARROZ KICALDO 5KG",
        },

        {
            "descricao_a": "A" * 256,
            "descricao_b": "ARROZ KICALDO 5KG",
        },

        {
            "descricao_a": "ARROZ KICALDO 5KG",
            "descricao_b": "B" * 256,
        },

        {
            "descricao_a": "ARROZ KICALDO 5KG",
            "descricao_b": "ARROZ KICALDO 5000G",
            "equivalencia_confirmada": True,
        },

        {
            "descricao_a": "ARROZ KICALDO 5KG",
            "descricao_b": "ARROZ KICALDO 5000G",
            "usuario_id": "usuario_externo",
        },
    ],
)
def test_requisicoes_invalidas(client, payload):

    resposta = client.post(
        ROTA,
        json=payload,
    )

    assert resposta.status_code == 422


# ============================================================
# 7. Preservacao das descricoes originais
# ============================================================

def test_preservar_descricoes_originais(
    client,
    monkeypatch,
):

    motor_original = (
        api_equivalencia.avaliar_equivalencia
    )

    descricao_a = "  ARROZ KICALDO 5KG  "
    descricao_b = "ARROZ KICALDO 5000G"

    chamadas = []

    def motor_simulado(a, b):

        chamadas.append((a, b))

        return motor_original(a, b)

    monkeypatch.setattr(
        api_equivalencia,
        "avaliar_equivalencia",
        motor_simulado,
    )

    resposta = client.post(
        ROTA,
        json={
            "descricao_a": descricao_a,
            "descricao_b": descricao_b,
        },
    )

    assert resposta.status_code == 200

    assert chamadas == [
        (descricao_a, descricao_b)
    ]


# ============================================================
# 8. Bloqueio da confirmacao automatica
# ============================================================

@pytest.mark.parametrize(
    "confirmacao_invalida",
    [True, None, 0, "false"],
)
def test_bloquear_confirmacao_automatica(
    client,
    monkeypatch,
    confirmacao_invalida,
):

    motor_original = (
        api_equivalencia.avaliar_equivalencia
    )

    def motor_simulado(a, b):

        resultado = motor_original(a, b)

        resultado["equivalencia_confirmada"] = (
            confirmacao_invalida
        )

        return resultado

    monkeypatch.setattr(
        api_equivalencia,
        "avaliar_equivalencia",
        motor_simulado,
    )

    resposta = client.post(
        ROTA,
        json={
            "descricao_a": "ARROZ KICALDO 5KG",
            "descricao_b": "ARROZ KICALDO 5000G",
        },
    )

    assert resposta.status_code == 500


# ============================================================
# 9. Respostas invalidas do motor
# ============================================================

@pytest.mark.parametrize(
    "campo, valor",
    [
        ("status", "confirmado"),
        ("nivel_confianca", "desconhecido"),
        ("metodo_confianca", "metodo_invalido"),
        ("motivos", "texto_invalido"),
        ("incompatibilidades", None),
    ],
)
def test_resposta_motor_invalida(
    client,
    monkeypatch,
    campo,
    valor,
):

    motor_original = (
        api_equivalencia.avaliar_equivalencia
    )

    def motor_simulado(a, b):

        resultado = motor_original(a, b)

        resultado[campo] = valor

        return resultado

    monkeypatch.setattr(
        api_equivalencia,
        "avaliar_equivalencia",
        motor_simulado,
    )

    resposta = client.post(
        ROTA,
        json={
            "descricao_a": "ARROZ KICALDO 5KG",
            "descricao_b": "ARROZ KICALDO 5000G",
        },
    )

    assert resposta.status_code == 500


# ============================================================
# 10. Falha interna do motor
# ============================================================

def test_falha_interna_motor(
    client,
    monkeypatch,
):

    def motor_simulado(a, b):

        raise RuntimeError(
            "Falha interna simulada"
        )

    monkeypatch.setattr(
        api_equivalencia,
        "avaliar_equivalencia",
        motor_simulado,
    )

    resposta = client.post(
        ROTA,
        json={
            "descricao_a": "ARROZ KICALDO 5KG",
            "descricao_b": "ARROZ KICALDO 5000G",
        },
    )

    assert resposta.status_code == 500

    assert "Falha interna simulada" not in resposta.text


# ============================================================
# 11. Metodo HTTP nao permitido
# ============================================================

def test_metodo_get_nao_permitido(client):

    resposta = client.get(ROTA)

    assert resposta.status_code == 405